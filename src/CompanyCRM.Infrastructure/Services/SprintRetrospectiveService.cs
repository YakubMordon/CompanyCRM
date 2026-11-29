using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Services;

public class SprintRetrospectiveService(
    CrmDbContext dbContext,
    ILlmClient llmClient) : ISprintRetrospectiveService
{
    public async Task<SprintRetrospectiveDto> AnalyzeSprintAsync(
        Guid projectId,
        string? sprintName = null,
        CancellationToken ct = default)
    {
        var project = await dbContext.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId, ct)
            ?? throw new KeyNotFoundException($"Project '{projectId}' not found.");

        var workItemsQuery = dbContext.WorkItems
            .AsNoTracking()
            .Include(w => w.TimeEntries)
            .Where(w => w.ProjectId == projectId);

        var allProjectItems = await workItemsQuery.ToListAsync(ct);

        var resolvedSprint = sprintName;
        if (string.IsNullOrWhiteSpace(resolvedSprint))
        {
            resolvedSprint = allProjectItems
                .Where(w => !string.IsNullOrWhiteSpace(w.SprintName))
                .Select(w => w.SprintName!)
                .OrderByDescending(s => s)
                .FirstOrDefault() ?? "Current Sprint";
        }

        var sprintItems = allProjectItems
            .Where(w => string.IsNullOrWhiteSpace(sprintName)
                ? (w.SprintName == resolvedSprint || resolvedSprint == "Current Sprint")
                : string.Equals(w.SprintName, resolvedSprint, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var totalItems = sprintItems.Count;
        var completedItems = sprintItems.Count(w => w.Status == WorkItemStatus.Done);
        var blockedOrClarificationItems = sprintItems.Count(w =>
            w.Status == WorkItemStatus.ClarificationRequested ||
            w.Status == WorkItemStatus.Denied ||
            w.ReviewStatus == ReviewStatus.ClarificationNeeded ||
            w.ReviewStatus == ReviewStatus.Denied);

        var overBudgetItems = sprintItems.Where(w =>
        {
            var logged = w.TimeEntries.Sum(t => (decimal)t.DurationMinutes / 60m);
            return w.EstimatedHours > 0 && logged > w.EstimatedHours * 1.15m;
        }).ToList();

        var estimatedHours = Math.Round(sprintItems.Sum(w => w.EstimatedHours), 1);
        var loggedHours = Math.Round(sprintItems.Sum(w => w.TimeEntries.Sum(t => (decimal)t.DurationMinutes / 60m)), 1);

        var memberIds = await dbContext.ProjectMembers
            .AsNoTracking()
            .Where(pm => pm.ProjectId == projectId)
            .Select(pm => pm.EmployeeId)
            .ToListAsync(ct);

        var recentPlans = await dbContext.DailyPlans
            .AsNoTracking()
            .Where(dp => memberIds.Contains(dp.EmployeeId))
            .OrderByDescending(dp => dp.PlanDate)
            .Take(50)
            .ToListAsync(ct);

        var latePlansCount = recentPlans.Count(p => !p.IsSubmittedOnTime);
        var blockerPlansCount = recentPlans.Count(p => !string.IsNullOrWhiteSpace(p.Blockers));

        var bottlenecks = DetectBottlenecks(sprintItems, overBudgetItems, blockedOrClarificationItems, latePlansCount, blockerPlansCount);
        var sentimentScore = ComputeSentimentScore(totalItems, completedItems, blockedOrClarificationItems, overBudgetItems.Count, blockerPlansCount);
        var sentimentLevel = ClassifySentiment(sentimentScore);

        var metrics = new SprintMetricsSnapshotDto(
            totalItems,
            completedItems,
            blockedOrClarificationItems,
            overBudgetItems.Count,
            estimatedHours,
            loggedHours,
            latePlansCount);

        var wentWell = BuildWentWell(totalItems, completedItems, estimatedHours, loggedHours, latePlansCount);
        var needsImprovement = BuildNeedsImprovement(bottlenecks, overBudgetItems.Count, latePlansCount);
        var actionItems = BuildActionItems(bottlenecks);

        var llmResult = await llmClient.CompleteAsync(
            "You are an Agile Coach. Summarize sprint health, sentiment, and top bottlenecks concisely.",
            $"Project: {project.Name}, Sprint: {resolvedSprint}, Items: {completedItems}/{totalItems} done, Sentiment: {sentimentScore:0.00} ({sentimentLevel}), Bottlenecks: {bottlenecks.Count}",
            ct);

        var narrative = !llmResult.IsSimulated && !string.IsNullOrWhiteSpace(llmResult.Content)
            ? llmResult.Content.Trim()
            : BuildDeterministicNarrative(project.Name, resolvedSprint, sentimentLevel, sentimentScore, metrics, bottlenecks);

        return new SprintRetrospectiveDto(
            project.Id,
            project.Name,
            resolvedSprint,
            sentimentScore,
            sentimentLevel,
            narrative,
            bottlenecks,
            wentWell,
            needsImprovement,
            actionItems,
            metrics,
            llmResult.IsSimulated,
            DateTimeOffset.UtcNow);
    }

    private static List<SprintBottleneckDto> DetectBottlenecks(
        IReadOnlyList<Domain.Entities.WorkItem> sprintItems,
        IReadOnlyList<Domain.Entities.WorkItem> overBudgetItems,
        int blockedOrClarificationCount,
        int latePlansCount,
        int blockerPlansCount)
    {
        var bottlenecks = new List<SprintBottleneckDto>();

        if (blockedOrClarificationCount > 0)
        {
            var codes = sprintItems
                .Where(w => w.Status is WorkItemStatus.ClarificationRequested or WorkItemStatus.Denied
                         || w.ReviewStatus is ReviewStatus.ClarificationNeeded or ReviewStatus.Denied)
                .Select(w => w.Code)
                .Take(5)
                .ToList();

            bottlenecks.Add(new SprintBottleneckDto(
                "Review Governance",
                "Review & Clarification Churn",
                $"{blockedOrClarificationCount} work item(s) required clarification or were denied during review.",
                blockedOrClarificationCount >= 3 ? BottleneckSeverity.High : BottleneckSeverity.Medium,
                codes));
        }

        if (overBudgetItems.Count > 0)
        {
            bottlenecks.Add(new SprintBottleneckDto(
                "Estimation Accuracy",
                "Effort Overrun on Active Tasks",
                $"{overBudgetItems.Count} work item(s) exceeded their estimated hours by more than 15%.",
                overBudgetItems.Count >= 3 ? BottleneckSeverity.High : BottleneckSeverity.Medium,
                overBudgetItems.Select(w => w.Code).Take(5).ToList()));
        }

        var inVerifyItems = sprintItems.Where(w => w.Status == WorkItemStatus.InVerify).ToList();
        if (inVerifyItems.Count >= 3)
        {
            bottlenecks.Add(new SprintBottleneckDto(
                "QA & Verification",
                "Verification Queue Congestion",
                $"{inVerifyItems.Count} work items are queued in InVerify awaiting QA sign-off.",
                BottleneckSeverity.Medium,
                inVerifyItems.Select(w => w.Code).Take(5).ToList()));
        }

        if (blockerPlansCount >= 2 || latePlansCount >= 3)
        {
            bottlenecks.Add(new SprintBottleneckDto(
                "Team Cadence",
                "Recurring Daily Blockers / Late Check-Ins",
                $"Detected {blockerPlansCount} daily plan(s) with blockers and {latePlansCount} late submission(s).",
                blockerPlansCount >= 3 ? BottleneckSeverity.High : BottleneckSeverity.Low,
                Array.Empty<string>()));
        }

        return bottlenecks;
    }

    private static decimal ComputeSentimentScore(
        int totalItems,
        int completedItems,
        int blockedCount,
        int overBudgetCount,
        int blockerPlansCount)
    {
        if (totalItems == 0) return 0.25m;

        var completionRatio = (decimal)completedItems / totalItems;
        var score = (completionRatio * 1.2m) - 0.2m;
        score -= blockedCount * 0.12m;
        score -= overBudgetCount * 0.08m;
        score -= blockerPlansCount * 0.05m;

        return Math.Clamp(Math.Round(score, 2), -1.0m, 1.0m);
    }

    private static SentimentLevel ClassifySentiment(decimal score) => score switch
    {
        >= 0.35m => SentimentLevel.Positive,
        >= 0.0m => SentimentLevel.Mixed,
        >= -0.4m => SentimentLevel.Strained,
        _ => SentimentLevel.Critical
    };

    private static List<string> BuildWentWell(int total, int completed, decimal est, decimal logged, int latePlans)
    {
        var list = new List<string>();
        if (total > 0 && (decimal)completed / total >= 0.5m)
            list.Add($"Strong delivery throughput with {completed}/{total} sprint items completed.");
        if (est > 0 && logged <= est * 1.05m)
            list.Add($"Overall sprint effort stayed within estimate ({logged:0.#}h logged vs {est:0.#}h estimated).");
        if (latePlans == 0)
            list.Add("100% on-time daily standup plan compliance.");
        if (list.Count == 0)
            list.Add("Team maintained active collaboration across review and implementation stages.");
        return list;
    }

    private static List<string> BuildNeedsImprovement(IReadOnlyList<SprintBottleneckDto> bottlenecks, int overBudgetCount, int latePlans)
    {
        var list = bottlenecks.Select(b => $"{b.Title}: {b.Description}").ToList();
        if (overBudgetCount == 0 && latePlans > 0)
            list.Add($"{latePlans} daily plan(s) were submitted after the morning cutoff.");
        if (list.Count == 0)
            list.Add("No major systemic bottlenecks detected; continue monitoring WIP limits.");
        return list;
    }

    private static List<string> BuildActionItems(IReadOnlyList<SprintBottleneckDto> bottlenecks)
    {
        var actions = new List<string>();
        foreach (var b in bottlenecks)
        {
            actions.Add(b.Category switch
            {
                "Review Governance" => "Schedule a 15-minute acceptance criteria refinement before submitting items to Review Queue.",
                "Estimation Accuracy" => "Break down stories > 16h into smaller subtasks and recalibrate story point baselines.",
                "QA & Verification" => "Allocate dedicated QA pairing blocks to clear InVerify backlog.",
                _ => "Triage recurring daily blockers in the next morning standup."
            });
        }

        if (actions.Count == 0)
        {
            actions.Add("Maintain current sprint cadence and review capacity balance before next sprint kickoff.");
        }

        return actions.Distinct().ToList();
    }

    private static string BuildDeterministicNarrative(
        string projectName,
        string sprintName,
        SentimentLevel level,
        decimal score,
        SprintMetricsSnapshotDto metrics,
        IReadOnlyList<SprintBottleneckDto> bottlenecks)
    {
        return $"**{projectName} ({sprintName})** shows **{level}** sprint sentiment (score `{score:+0.00;-0.00;0.00}`). " +
               $"{metrics.CompletedItems} of {metrics.TotalItems} work items are Done, with {metrics.LoggedHours:0.#}h logged against {metrics.EstimatedHours:0.#}h estimated. " +
               (bottlenecks.Count > 0
                   ? $"Detected {bottlenecks.Count} delivery bottleneck(s), led by **{bottlenecks[0].Title}**."
                   : "No critical delivery bottlenecks were detected.");
    }
}
