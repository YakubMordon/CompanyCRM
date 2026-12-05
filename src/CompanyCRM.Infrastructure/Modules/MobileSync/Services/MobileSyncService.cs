using System.Text.Json;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.Modules.MobileSync.Services;

public class MobileSyncService : IMobileSyncService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly CrmDbContext _dbContext;
    private readonly ILogger<MobileSyncService> _logger;

    public MobileSyncService(CrmDbContext dbContext, ILogger<MobileSyncService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<MobileSyncPullResponseDto> PullDeltaAsync(
        Guid employeeId,
        DateTimeOffset? since,
        CancellationToken ct = default)
    {
        var serverTimestamp = DateTimeOffset.UtcNow;

        var projects = await _dbContext.Projects
            .AsNoTracking()
            .ToListAsync(ct);

        var workItems = await _dbContext.WorkItems
            .AsNoTracking()
            .ToListAsync(ct);

        var timeEntries = await _dbContext.TimeEntries
            .AsNoTracking()
            .Where(t => t.EmployeeId == employeeId)
            .ToListAsync(ct);

        var dailyPlans = await _dbContext.DailyPlans
            .AsNoTracking()
            .Include(dp => dp.Items)
            .Where(dp => dp.EmployeeId == employeeId)
            .ToListAsync(ct);

        var weeklyPlans = await _dbContext.WeeklyPlans
            .AsNoTracking()
            .Where(wp => wp.EmployeeId == employeeId)
            .ToListAsync(ct);

        if (since.HasValue)
        {
            var cutoff = since.Value;
            projects = projects.Where(p => p.UpdatedAt >= cutoff).ToList();
            workItems = workItems.Where(w => w.UpdatedAt >= cutoff).ToList();
            timeEntries = timeEntries.Where(t => t.UpdatedAt >= cutoff).ToList();
            dailyPlans = dailyPlans.Where(dp => dp.UpdatedAt >= cutoff).ToList();
            weeklyPlans = weeklyPlans.Where(wp => wp.UpdatedAt >= cutoff).ToList();
        }

        return new MobileSyncPullResponseDto(
            ServerTimestamp: serverTimestamp,
            Projects: projects.Select(p => new MobileProjectDto(
                p.Id, p.Code, p.Name, p.Description, p.IsActive, p.UpdatedAt)).ToList(),
            WorkItems: workItems.Select(w => new MobileWorkItemDto(
                w.Id, w.ProjectId, w.Code, w.Title, w.Description,
                w.Type, w.Status, w.Priority, w.EstimatedHours, w.StoryPoints,
                w.SprintName, w.AssigneeId, w.UpdatedAt)).ToList(),
            TimeEntries: timeEntries.Select(t => new MobileTimeEntryDto(
                t.Id, t.WorkItemId, t.EmployeeId, t.StartedAt, t.EndedAt,
                t.DurationMinutes, t.LoggedDate, t.IsRunning, t.IsBillable,
                t.Notes, t.UpdatedAt)).ToList(),
            DailyPlans: dailyPlans.Select(dp => new MobileDailyPlanDto(
                dp.Id, dp.EmployeeId, dp.PlanDate, dp.SubmittedAt,
                dp.IsSubmittedOnTime, dp.Blockers, dp.SummaryNotes,
                dp.Items.Select(i => new MobileDailyPlanItemDto(
                    i.Id, i.WorkItemId, i.CustomTaskTitle ?? string.Empty, i.PlannedHours, i.IsCompleted)).ToList(),
                dp.UpdatedAt)).ToList(),
            WeeklyPlans: weeklyPlans.Select(wp => new MobileWeeklyPlanDto(
                wp.Id, wp.EmployeeId, wp.ProjectId, wp.WeekStartDate,
                wp.GoalsMarkdown, 0m, wp.UpdatedAt)).ToList()
        );
    }

    public async Task<MobileSyncPushResultDto> PushMutationsAsync(
        Guid employeeId,
        MobileSyncPushRequestDto request,
        CancellationToken ct = default)
    {
        var results = new List<MutationApplyResultDto>();
        int applied = 0, duplicates = 0, conflicts = 0, failed = 0;

        var incomingIds = request.Mutations.Select(m => m.MutationId).Distinct().ToList();
        var existingReceipts = await _dbContext.MobileMutationReceipts
            .AsNoTracking()
            .Where(r => incomingIds.Contains(r.MutationId))
            .Select(r => r.MutationId)
            .ToHashSetAsync(ct);

        foreach (var mutation in request.Mutations)
        {
            if (existingReceipts.Contains(mutation.MutationId))
            {
                duplicates++;
                results.Add(new MutationApplyResultDto(
                    mutation.MutationId, mutation.EntityType, mutation.EntityId,
                    mutation.Action, "DuplicateIgnored", "Mutation already processed."));
                continue;
            }

            try
            {
                var applyResult = await ApplyMutationAsync(employeeId, mutation, ct);
                results.Add(applyResult);

                switch (applyResult.Status)
                {
                    case "Applied":
                        applied++;
                        existingReceipts.Add(mutation.MutationId);
                        _dbContext.MobileMutationReceipts.Add(new MobileMutationReceipt
                        {
                            MutationId = mutation.MutationId,
                            EmployeeId = employeeId,
                            EntityType = mutation.EntityType,
                            EntityId = mutation.EntityId,
                            Action = mutation.Action,
                            ResultStatus = "Applied",
                            ProcessedAt = DateTimeOffset.UtcNow
                        });
                        await _dbContext.SaveChangesAsync(ct);
                        break;
                    case "Conflict":
                        conflicts++;
                        break;
                    default:
                        failed++;
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to apply offline mutation {MutationId} ({Action})",
                    mutation.MutationId, mutation.Action);
                failed++;
                results.Add(new MutationApplyResultDto(
                    mutation.MutationId, mutation.EntityType, mutation.EntityId,
                    mutation.Action, "Failed", ex.Message));
            }
        }

        return new MobileSyncPushResultDto(
            ServerTimestamp: DateTimeOffset.UtcNow,
            AppliedCount: applied,
            DuplicateCount: duplicates,
            ConflictCount: conflicts,
            FailedCount: failed,
            Results: results);
    }

    private async Task<MutationApplyResultDto> ApplyMutationAsync(
        Guid employeeId,
        OfflineMutationDto mutation,
        CancellationToken ct)
    {
        switch (mutation.Action)
        {
            case "UpdateWorkItemStatus":
            {
                var payload = JsonSerializer.Deserialize<UpdateWorkItemStatusPayload>(mutation.PayloadJson, JsonOptions)
                    ?? throw new InvalidOperationException("Invalid UpdateWorkItemStatus payload.");

                var workItem = await _dbContext.WorkItems.FirstOrDefaultAsync(w => w.Id == mutation.EntityId, ct);
                if (workItem == null)
                    return Fail(mutation, "WorkItem not found.");

                if (mutation.ExpectedUpdatedAt.HasValue && workItem.UpdatedAt > mutation.ExpectedUpdatedAt.Value)
                    return Conflict(mutation, "WorkItem was modified on the server.", workItem.UpdatedAt);

                if (payload.FromStatus.HasValue && workItem.Status != payload.FromStatus.Value)
                    return Conflict(mutation, $"WorkItem status is {workItem.Status}, expected {payload.FromStatus.Value}.", workItem.UpdatedAt);

                if (!workItem.TryTransitionKanban(payload.Status, out var reason))
                    return Conflict(mutation, reason ?? $"WorkItem cannot transition from status {workItem.Status}.", workItem.UpdatedAt);

                workItem.Status = payload.Status;
                workItem.UpdatedAt = DateTimeOffset.UtcNow;
                await _dbContext.SaveChangesAsync(ct);
                return Applied(mutation, workItem.UpdatedAt);
            }

            case "StartTimer":
            {
                var payload = JsonSerializer.Deserialize<StartTimerPayload>(mutation.PayloadJson, JsonOptions)
                    ?? throw new InvalidOperationException("Invalid StartTimer payload.");

                var runningTimers = await _dbContext.TimeEntries
                    .Where(t => t.EmployeeId == employeeId && t.IsRunning)
                    .ToListAsync(ct);

                foreach (var running in runningTimers)
                {
                    running.StopTimer(mutation.ClientTimestamp);
                }

                var entry = new TimeEntry
                {
                    Id = mutation.EntityId != Guid.Empty ? mutation.EntityId : Guid.NewGuid(),
                    WorkItemId = payload.WorkItemId,
                    EmployeeId = employeeId,
                    StartedAt = mutation.ClientTimestamp,
                    LoggedDate = DateOnly.FromDateTime(mutation.ClientTimestamp.UtcDateTime),
                    IsRunning = true,
                    IsBillable = payload.IsBillable,
                    Notes = payload.Notes,
                    UpdatedAt = DateTimeOffset.UtcNow
                };

                _dbContext.TimeEntries.Add(entry);
                await _dbContext.SaveChangesAsync(ct);
                return Applied(mutation, entry.UpdatedAt);
            }

            case "StopTimer":
            {
                var payload = JsonSerializer.Deserialize<StopTimerPayload>(mutation.PayloadJson, JsonOptions);
                var entry = await _dbContext.TimeEntries
                    .FirstOrDefaultAsync(t => t.Id == mutation.EntityId && t.EmployeeId == employeeId, ct);

                if (entry == null)
                    return Fail(mutation, "TimeEntry not found.");

                if (entry.IsRunning)
                {
                    entry.StopTimer(mutation.ClientTimestamp, payload?.Notes);
                    await _dbContext.SaveChangesAsync(ct);
                }

                return Applied(mutation, entry.UpdatedAt);
            }

            case "LogTimeEntry":
            {
                var payload = JsonSerializer.Deserialize<LogTimeEntryPayload>(mutation.PayloadJson, JsonOptions)
                    ?? throw new InvalidOperationException("Invalid LogTimeEntry payload.");

                var entry = new TimeEntry
                {
                    Id = mutation.EntityId != Guid.Empty ? mutation.EntityId : Guid.NewGuid(),
                    WorkItemId = payload.WorkItemId,
                    EmployeeId = employeeId,
                    StartedAt = mutation.ClientTimestamp.AddMinutes(-Math.Max(1, payload.DurationMinutes)),
                    EndedAt = mutation.ClientTimestamp,
                    DurationMinutes = Math.Max(1, payload.DurationMinutes),
                    LoggedDate = payload.LoggedDate ?? DateOnly.FromDateTime(mutation.ClientTimestamp.UtcDateTime),
                    IsRunning = false,
                    IsBillable = payload.IsBillable,
                    Notes = payload.Notes,
                    UpdatedAt = DateTimeOffset.UtcNow
                };

                _dbContext.TimeEntries.Add(entry);
                await _dbContext.SaveChangesAsync(ct);
                return Applied(mutation, entry.UpdatedAt);
            }

            case "SubmitDailyPlan":
            {
                var payload = JsonSerializer.Deserialize<SubmitDailyPlanPayload>(mutation.PayloadJson, JsonOptions)
                    ?? throw new InvalidOperationException("Invalid SubmitDailyPlan payload.");

                var config = await _dbContext.PlanningCutoffConfigs
                    .FirstOrDefaultAsync(c => c.ProjectId == null, ct)
                    ?? new PlanningCutoffConfig
                    {
                        CutoffTimeLocal = new TimeOnly(10, 0, 0),
                        TimeZoneId = "UTC",
                        IsReminderEnabled = true
                    };

                var plan = await _dbContext.DailyPlans
                    .Include(dp => dp.Items)
                    .FirstOrDefaultAsync(dp => dp.EmployeeId == employeeId && dp.PlanDate == payload.PlanDate, ct);

                if (plan == null)
                {
                    plan = new DailyPlan
                    {
                        Id = mutation.EntityId != Guid.Empty ? mutation.EntityId : Guid.NewGuid(),
                        EmployeeId = employeeId,
                        PlanDate = payload.PlanDate
                    };
                    _dbContext.DailyPlans.Add(plan);
                }
                else
                {
                    if (mutation.ExpectedUpdatedAt.HasValue && plan.UpdatedAt > mutation.ExpectedUpdatedAt.Value)
                        return Conflict(mutation, "DailyPlan was modified on the server.", plan.UpdatedAt);

                    _dbContext.DailyPlanItems.RemoveRange(plan.Items);
                    plan.Items.Clear();
                }

                plan.Blockers = payload.Blockers;
                plan.SummaryNotes = payload.SummaryNotes;
                plan.EvaluateSubmissionTiming(config, mutation.ClientTimestamp);
                plan.UpdatedAt = DateTimeOffset.UtcNow;

                foreach (var item in payload.Items)
                {
                    plan.Items.Add(new DailyPlanItem
                    {
                        DailyPlanId = plan.Id,
                        WorkItemId = item.WorkItemId,
                        CustomTaskTitle = item.Title,
                        PlannedHours = item.PlannedHours,
                        IsCompleted = item.IsCompleted
                    });
                }

                await _dbContext.SaveChangesAsync(ct);
                return Applied(mutation, plan.UpdatedAt);
            }

            case "SubmitWeeklyPlan":
            {
                var payload = JsonSerializer.Deserialize<SubmitWeeklyPlanPayload>(mutation.PayloadJson, JsonOptions)
                    ?? throw new InvalidOperationException("Invalid SubmitWeeklyPlan payload.");

                var plan = await _dbContext.WeeklyPlans
                    .FirstOrDefaultAsync(wp =>
                        wp.EmployeeId == employeeId &&
                        wp.WeekStartDate == payload.WeekStartDate &&
                        wp.ProjectId == payload.ProjectId, ct);

                if (plan == null)
                {
                    plan = new WeeklyPlan
                    {
                        Id = mutation.EntityId != Guid.Empty ? mutation.EntityId : Guid.NewGuid(),
                        EmployeeId = employeeId,
                        ProjectId = payload.ProjectId,
                        WeekStartDate = payload.WeekStartDate
                    };
                    _dbContext.WeeklyPlans.Add(plan);
                }
                else if (mutation.ExpectedUpdatedAt.HasValue && plan.UpdatedAt > mutation.ExpectedUpdatedAt.Value)
                {
                    return Conflict(mutation, "WeeklyPlan was modified on the server.", plan.UpdatedAt);
                }

                plan.GoalsMarkdown = payload.GoalsMarkdown ?? string.Empty;
                plan.UpdatedAt = DateTimeOffset.UtcNow;

                await _dbContext.SaveChangesAsync(ct);
                return Applied(mutation, plan.UpdatedAt);
            }

            default:
                return Fail(mutation, $"Unsupported offline action '{mutation.Action}'.");
        }
    }

    private static MutationApplyResultDto Applied(OfflineMutationDto m, DateTimeOffset serverUpdatedAt) =>
        new(m.MutationId, m.EntityType, m.EntityId, m.Action, "Applied", null, serverUpdatedAt);

    private static MutationApplyResultDto Conflict(OfflineMutationDto m, string message, DateTimeOffset serverUpdatedAt) =>
        new(m.MutationId, m.EntityType, m.EntityId, m.Action, "Conflict", message, serverUpdatedAt);

    private static MutationApplyResultDto Fail(OfflineMutationDto m, string message) =>
        new(m.MutationId, m.EntityType, m.EntityId, m.Action, "Failed", message);

    private sealed record UpdateWorkItemStatusPayload(WorkItemStatus Status, WorkItemStatus? FromStatus = null);
    private sealed record StartTimerPayload(Guid WorkItemId, bool IsBillable = true, string? Notes = null);
    private sealed record StopTimerPayload(string? Notes = null);
    private sealed record LogTimeEntryPayload(Guid WorkItemId, int DurationMinutes, DateOnly? LoggedDate = null, bool IsBillable = true, string? Notes = null);
    private sealed record SubmitDailyPlanItemPayload(Guid? WorkItemId, string Title, decimal PlannedHours, bool IsCompleted = false);
    private sealed record SubmitDailyPlanPayload(DateOnly PlanDate, string? Blockers, string? SummaryNotes, IReadOnlyList<SubmitDailyPlanItemPayload> Items);
    private sealed record SubmitWeeklyPlanPayload(DateOnly WeekStartDate, Guid? ProjectId, string? GoalsMarkdown, decimal TargetHours);
}
