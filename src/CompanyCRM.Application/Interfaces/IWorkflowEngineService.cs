using CompanyCRM.Application.DTOs;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Application.Interfaces;

public interface IWorkflowEngineService
{
    Task<WorkflowDefinitionDto> GetEffectiveWorkflowAsync(Guid? projectId, CancellationToken ct = default);
    Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllWorkflowsAsync(CancellationToken ct = default);
    Task<WorkflowDefinitionDto> SaveWorkflowAsync(SaveWorkflowDefinitionRequest request, CancellationToken ct = default);
    Task<WorkflowDefinitionDto> CloneDefaultWorkflowAsync(Guid? projectId, string name, CancellationToken ct = default);
    Task<bool> CanTransitionAsync(Guid workItemId, Guid targetStateId, AppRole callerRole, CancellationToken ct = default);
    Task<WorkItemDto> TransitionWorkItemAsync(Guid workItemId, Guid targetStateId, Guid actorId, AppRole actorRole, string? comment, CancellationToken ct = default);
}
