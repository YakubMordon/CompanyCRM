using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Application.DTOs;

public record GenerateStandupBriefingRequestDto(
    DateOnly Date,
    Guid? ProjectId = null,
    bool DispatchNotifications = false
);

public record StandupBlockerDto(
    Guid EmployeeId,
    string EmployeeName,
    string Department,
    string BlockerText,
    string Severity
);

public record StandupBriefingDto(
    Guid Id,
    DateOnly BriefingDate,
    Guid? ProjectId,
    string? ProjectName,
    string ExecutiveSummaryMarkdown,
    IReadOnlyList<string> KeyHighlights,
    IReadOnlyList<StandupBlockerDto> Blockers,
    int TotalEmployees,
    int SubmittedCount,
    int OnTimeCount,
    decimal TotalPlannedHours,
    bool IsSimulated,
    string ModelUsed,
    DateTimeOffset GeneratedAt
);

public record SprintRetrospectiveRequestDto(
    Guid ProjectId,
    string? SprintName = null
);

public record SprintBottleneckDto(
    string Category,
    string Title,
    string Description,
    BottleneckSeverity Severity,
    IReadOnlyList<string> AffectedWorkItemCodes
);

public record SprintMetricsSnapshotDto(
    int TotalItems,
    int CompletedItems,
    int BlockedOrClarificationItems,
    int OverBudgetItems,
    decimal EstimatedHours,
    decimal LoggedHours,
    int LateDailyPlansCount
);

public record SprintRetrospectiveDto(
    Guid ProjectId,
    string ProjectName,
    string SprintName,
    decimal SentimentScore,
    SentimentLevel SentimentLevel,
    string NarrativeSummary,
    IReadOnlyList<SprintBottleneckDto> Bottlenecks,
    IReadOnlyList<string> WentWell,
    IReadOnlyList<string> NeedsImprovement,
    IReadOnlyList<string> ActionItems,
    SprintMetricsSnapshotDto Metrics,
    bool IsSimulated,
    DateTimeOffset GeneratedAt
);

public record MatchedSkillDto(
    string SkillName,
    string Category,
    int ProficiencyLevel,
    decimal YearsOfExperience
);

public record DeveloperCandidateMatchDto(
    Guid EmployeeId,
    string FullName,
    string Department,
    string JobTitle,
    SeniorityRank SeniorityRank,
    decimal OverallMatchScore,
    decimal SkillMatchScore,
    decimal CapacityScore,
    decimal WeeklyCapacityHours,
    decimal CurrentlyAllocatedHours,
    decimal AvailableHours,
    decimal ProjectedUtilizationPercent,
    IReadOnlyList<MatchedSkillDto> MatchedSkills,
    string Rationale
);

public record WorkItemCapacityRecommendationDto(
    Guid WorkItemId,
    string WorkItemCode,
    string Title,
    WorkItemType Type,
    WorkItemPriority Priority,
    decimal EstimatedHours,
    IReadOnlyList<DeveloperCandidateMatchDto> Candidates
);

public record ApplyCapacityAssignmentRequestDto(
    Guid WorkItemId,
    Guid AssigneeId
);
