using CompanyCRM.Application.DTOs;

namespace CompanyCRM.Application.Interfaces;

public record LlmCompletionResult(
    string Content,
    bool IsSimulated,
    string ModelUsed
);

public interface ILlmClient
{
    bool IsSimulatedMode { get; }
    string ModelName { get; }
    Task<LlmCompletionResult> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}

public interface IStandupAggregatorService
{
    Task<StandupBriefingDto> GenerateBriefingAsync(
        DateOnly date,
        Guid? projectId = null,
        bool dispatchNotifications = false,
        CancellationToken ct = default);

    Task<IReadOnlyList<StandupBriefingDto>> GetBriefingsAsync(
        DateOnly? date = null,
        Guid? projectId = null,
        CancellationToken ct = default);
}

public interface ISprintRetrospectiveService
{
    Task<SprintRetrospectiveDto> AnalyzeSprintAsync(
        Guid projectId,
        string? sprintName = null,
        CancellationToken ct = default);
}

public interface ICapacityBalancerService
{
    Task<IReadOnlyList<WorkItemCapacityRecommendationDto>> GetRecommendationsAsync(
        Guid? projectId = null,
        Guid? workItemId = null,
        int maxCandidates = 3,
        CancellationToken ct = default);

    Task<WorkItemDto> AssignRecommendedDeveloperAsync(
        Guid workItemId,
        Guid assigneeId,
        Guid actorId,
        CancellationToken ct = default);
}
