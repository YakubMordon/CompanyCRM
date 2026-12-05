using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Application.DTOs;

public record MobileProjectDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    DateTimeOffset UpdatedAt
);

public record MobileWorkItemDto(
    Guid Id,
    Guid ProjectId,
    string Code,
    string Title,
    string? Description,
    WorkItemType Type,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    decimal EstimatedHours,
    int StoryPoints,
    string? SprintName,
    Guid? AssigneeId,
    DateTimeOffset UpdatedAt
);

public record MobileTimeEntryDto(
    Guid Id,
    Guid WorkItemId,
    Guid EmployeeId,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int DurationMinutes,
    DateOnly LoggedDate,
    bool IsRunning,
    bool IsBillable,
    string? Notes,
    DateTimeOffset UpdatedAt
);

public record MobileDailyPlanItemDto(
    Guid Id,
    Guid? WorkItemId,
    string Title,
    decimal PlannedHours,
    bool IsCompleted
);

public record MobileDailyPlanDto(
    Guid Id,
    Guid EmployeeId,
    DateOnly PlanDate,
    DateTimeOffset SubmittedAt,
    bool IsSubmittedOnTime,
    string? Blockers,
    string? SummaryNotes,
    IReadOnlyList<MobileDailyPlanItemDto> Items,
    DateTimeOffset UpdatedAt
);

public record MobileWeeklyPlanDto(
    Guid Id,
    Guid EmployeeId,
    Guid? ProjectId,
    DateOnly WeekStartDate,
    string? GoalsMarkdown,
    decimal TargetHours,
    DateTimeOffset UpdatedAt
);

public record MobileSyncPullResponseDto(
    DateTimeOffset ServerTimestamp,
    IReadOnlyList<MobileProjectDto> Projects,
    IReadOnlyList<MobileWorkItemDto> WorkItems,
    IReadOnlyList<MobileTimeEntryDto> TimeEntries,
    IReadOnlyList<MobileDailyPlanDto> DailyPlans,
    IReadOnlyList<MobileWeeklyPlanDto> WeeklyPlans
);

public record OfflineMutationDto(
    Guid MutationId,
    string EntityType,
    Guid EntityId,
    string Action,
    string PayloadJson,
    DateTimeOffset ClientTimestamp,
    DateTimeOffset? ExpectedUpdatedAt = null
);

public record MobileSyncPushRequestDto(
    IReadOnlyList<OfflineMutationDto> Mutations
);

public record MutationApplyResultDto(
    Guid MutationId,
    string EntityType,
    Guid EntityId,
    string Action,
    string Status, // "Applied", "DuplicateIgnored", "Conflict", "Failed"
    string? Message = null,
    DateTimeOffset? ServerUpdatedAt = null
);

public record MobileSyncPushResultDto(
    DateTimeOffset ServerTimestamp,
    int AppliedCount,
    int DuplicateCount,
    int ConflictCount,
    int FailedCount,
    IReadOnlyList<MutationApplyResultDto> Results
);
