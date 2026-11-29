using System.Text;
using System.Text.Json;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.Services;

public class StandupAggregatorService(
    CrmDbContext dbContext,
    ILlmClient llmClient,
    ILogger<StandupAggregatorService> logger) : IStandupAggregatorService
{
    public async Task<StandupBriefingDto> GenerateBriefingAsync(
        DateOnly date,
        Guid? projectId = null,
        bool dispatchNotifications = false,
        CancellationToken ct = default)
    {
        Project? project = null;
        if (projectId.HasValue)
        {
            project = await dbContext.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == projectId.Value, ct)
                ?? throw new KeyNotFoundException($"Project '{projectId.Value}' not found.");
        }

        List<Employee> targetEmployees;
        if (projectId.HasValue)
        {
            targetEmployees = await dbContext.ProjectMembers
                .AsNoTracking()
                .Where(pm => pm.ProjectId == projectId.Value)
                .Select(pm => pm.Employee)
                .OrderBy(e => e.FullName)
                .ToListAsync(ct);
        }
        else
        {
            targetEmployees = await dbContext.Employees
                .AsNoTracking()
                .OrderBy(e => e.FullName)
                .ToListAsync(ct);
        }

        var targetIds = targetEmployees.Select(e => e.Id).ToHashSet();

        var plans = await dbContext.DailyPlans
            .AsNoTracking()
            .Include(dp => dp.Employee)
            .Include(dp => dp.Items)
                .ThenInclude(i => i.WorkItem)
            .Where(dp => dp.PlanDate == date && targetIds.Contains(dp.EmployeeId))
            .OrderBy(dp => dp.Employee.FullName)
            .ToListAsync(ct);

        var submittedCount = plans.Count;
        var onTimeCount = plans.Count(p => p.IsSubmittedOnTime);
        var totalPlannedHours = plans.Sum(p => p.Items.Sum(i => i.PlannedHours));

        var blockers = plans
            .Where(p => !string.IsNullOrWhiteSpace(p.Blockers))
            .Select(p => new StandupBlockerDto(
                p.EmployeeId,
                p.Employee.FullName,
                p.Employee.Department,
                p.Blockers!.Trim(),
                ClassifyBlockerSeverity(p.Blockers!)))
            .ToList();

        var highlights = BuildDeterministicHighlights(plans, targetEmployees.Count, totalPlannedHours, blockers);
        var deterministicMarkdown = BuildDeterministicBriefingMarkdown(
            date,
            project?.Name,
            targetEmployees.Count,
            submittedCount,
            onTimeCount,
            totalPlannedHours,
            plans,
            blockers);

        var prompt = BuildLlmPrompt(date, project?.Name, plans, targetEmployees.Count);
        var llmResult = await llmClient.CompleteAsync(
            "You are an engineering operations assistant. Summarize daily standup plans into a concise executive morning briefing in Markdown.",
            prompt,
            ct);

        var summaryMarkdown = !llmResult.IsSimulated && !string.IsNullOrWhiteSpace(llmResult.Content)
            ? llmResult.Content.Trim()
            : deterministicMarkdown;

        var entity = new AiStandupBriefing
        {
            BriefingDate = date,
            ProjectId = projectId,
            ExecutiveSummaryMarkdown = summaryMarkdown,
            HighlightsJson = JsonSerializer.Serialize(highlights),
            BlockersJson = JsonSerializer.Serialize(blockers),
            TotalEmployees = targetEmployees.Count,
            SubmittedCount = submittedCount,
            OnTimeCount = onTimeCount,
            TotalPlannedHours = totalPlannedHours,
            IsSimulated = llmResult.IsSimulated,
            ModelUsed = llmResult.ModelUsed,
            GeneratedAt = DateTimeOffset.UtcNow
        };

        dbContext.AiStandupBriefings.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        if (dispatchNotifications)
        {
            await DispatchBriefingAsync(entity, project?.Name, ct);
        }

        return MapToDto(entity, project?.Name, highlights, blockers);
    }

    public async Task<IReadOnlyList<StandupBriefingDto>> GetBriefingsAsync(
        DateOnly? date = null,
        Guid? projectId = null,
        CancellationToken ct = default)
    {
        var query = dbContext.AiStandupBriefings
            .AsNoTracking()
            .Include(b => b.Project)
            .AsQueryable();

        if (date.HasValue)
        {
            query = query.Where(b => b.BriefingDate == date.Value);
        }

        if (projectId.HasValue)
        {
            query = query.Where(b => b.ProjectId == projectId.Value);
        }

        var entities = await query
            .OrderByDescending(b => b.BriefingDate)
            .Take(30)
            .ToListAsync(ct);

        return entities
            .OrderByDescending(b => b.BriefingDate)
            .ThenByDescending(b => b.GeneratedAt)
            .Select(e =>
            {
                var highlights = DeserializeOrDefault<List<string>>(e.HighlightsJson) ?? [];
                var blockers = DeserializeOrDefault<List<StandupBlockerDto>>(e.BlockersJson) ?? [];
                return MapToDto(e, e.Project?.Name, highlights, blockers);
            }).ToList();
    }

    private async Task DispatchBriefingAsync(AiStandupBriefing briefing, string? projectName, CancellationToken ct)
    {
        var scopeLabel = string.IsNullOrWhiteSpace(projectName) ? "Company-Wide" : projectName;
        var leadsCount = await dbContext.Employees
            .AsNoTracking()
            .CountAsync(e => e.Role == AppRole.HigherManagement || e.Role == AppRole.TeamLead, ct);

        logger.LogInformation(
            "Dispatched Morning Standup Briefing for {Scope} ({Date}) to {LeadCount} lead/management recipients.",
            scopeLabel,
            briefing.BriefingDate,
            leadsCount);
    }

    private static string ClassifyBlockerSeverity(string blockerText)
    {
        var lower = blockerText.ToLowerInvariant();
        if (lower.Contains("critical") || lower.Contains("outage") || lower.Contains("blocked") || lower.Contains("prod"))
            return "High";
        if (lower.Contains("waiting") || lower.Contains("review") || lower.Contains("clarification"))
            return "Medium";
        return "Low";
    }

    private static List<string> BuildDeterministicHighlights(
        IReadOnlyList<DailyPlan> plans,
        int totalEmployees,
        decimal totalPlannedHours,
        IReadOnlyList<StandupBlockerDto> blockers)
    {
        var highlights = new List<string>
        {
            $"{plans.Count} of {totalEmployees} team members submitted daily plans ({totalPlannedHours:0.#}h total planned)."
        };

        var lateCount = plans.Count(p => !p.IsSubmittedOnTime);
        if (lateCount > 0)
        {
            highlights.Add($"{lateCount} submission(s) arrived after the planning cutoff.");
        }

        if (blockers.Count > 0)
        {
            highlights.Add($"{blockers.Count} active blocker(s) flagged requiring lead attention.");
        }
        else if (plans.Count > 0)
        {
            highlights.Add("No blockers reported across submitted plans.");
        }

        var topItems = plans
            .SelectMany(p => p.Items)
            .Where(i => i.WorkItem != null)
            .GroupBy(i => i.WorkItem!.Code)
            .OrderByDescending(g => g.Sum(x => x.PlannedHours))
            .Take(3)
            .Select(g => $"{g.Key} ({g.Sum(x => x.PlannedHours):0.#}h)")
            .ToList();

        if (topItems.Count > 0)
        {
            highlights.Add($"Top focus work items: {string.Join(", ", topItems)}.");
        }

        return highlights;
    }

    private static string BuildDeterministicBriefingMarkdown(
        DateOnly date,
        string? projectName,
        int totalEmployees,
        int submittedCount,
        int onTimeCount,
        decimal totalPlannedHours,
        IReadOnlyList<DailyPlan> plans,
        IReadOnlyList<StandupBlockerDto> blockers)
    {
        var sb = new StringBuilder();
        var scope = string.IsNullOrWhiteSpace(projectName) ? "All Projects" : projectName;
        sb.AppendLine($"### Executive Morning Briefing — {scope} ({date:yyyy-MM-dd})");
        sb.AppendLine();
        sb.AppendLine($"- **Participation**: {submittedCount}/{totalEmployees} submitted ({onTimeCount} on time)");
        sb.AppendLine($"- **Total Planned Capacity**: {totalPlannedHours:0.#} hours");
        sb.AppendLine($"- **Reported Blockers**: {blockers.Count}");
        sb.AppendLine();

        if (plans.Count == 0)
        {
            sb.AppendLine("_No daily plans have been submitted for this date yet._");
            return sb.ToString();
        }

        sb.AppendLine("#### Team Focus");
        foreach (var plan in plans)
        {
            var taskSummary = plan.Items.Count > 0
                ? string.Join(", ", plan.Items.Select(i => i.WorkItem != null ? $"{i.WorkItem.Code} ({i.PlannedHours:0.#}h)" : $"{i.CustomTaskTitle} ({i.PlannedHours:0.#}h)"))
                : "No line items";
            sb.AppendLine($"- **{plan.Employee.FullName}** ({plan.Employee.Department}): {taskSummary}");
        }

        if (blockers.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("#### Blockers & Risks");
            foreach (var b in blockers)
            {
                sb.AppendLine($"- **[{b.Severity}] {b.EmployeeName}**: {b.BlockerText}");
            }
        }

        return sb.ToString();
    }

    private static string BuildLlmPrompt(DateOnly date, string? projectName, IReadOnlyList<DailyPlan> plans, int totalEmployees)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Date: {date:yyyy-MM-dd}, Project: {projectName ?? "All"}, Expected: {totalEmployees}, Submitted: {plans.Count}");
        foreach (var p in plans)
        {
            sb.AppendLine($"Employee: {p.Employee.FullName} ({p.Employee.Department}), OnTime: {p.IsSubmittedOnTime}, Blockers: {p.Blockers ?? "None"}, Notes: {p.SummaryNotes ?? "None"}");
            foreach (var item in p.Items)
            {
                sb.AppendLine($"  - {item.WorkItem?.Code ?? "Custom"}: {item.WorkItem?.Title ?? item.CustomTaskTitle} ({item.PlannedHours}h)");
            }
        }
        return sb.ToString();
    }

    private static T? DeserializeOrDefault<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch
        {
            return default;
        }
    }

    private static StandupBriefingDto MapToDto(
        AiStandupBriefing entity,
        string? projectName,
        IReadOnlyList<string> highlights,
        IReadOnlyList<StandupBlockerDto> blockers) =>
        new(
            entity.Id,
            entity.BriefingDate,
            entity.ProjectId,
            projectName,
            entity.ExecutiveSummaryMarkdown,
            highlights,
            blockers,
            entity.TotalEmployees,
            entity.SubmittedCount,
            entity.OnTimeCount,
            entity.TotalPlannedHours,
            entity.IsSimulated,
            entity.ModelUsed,
            entity.GeneratedAt);
}
