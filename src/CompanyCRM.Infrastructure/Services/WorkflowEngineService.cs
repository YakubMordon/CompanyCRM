using System.Text.Json;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Services;

public class WorkflowEngineService : IWorkflowEngineService
{
    private readonly CrmDbContext _dbContext;
    private readonly ITenantContext _tenantContext;

    public WorkflowEngineService(CrmDbContext dbContext, ITenantContext tenantContext)
    {
        _dbContext = dbContext;
        _tenantContext = tenantContext;
    }

    public async Task<WorkflowDefinitionDto> GetEffectiveWorkflowAsync(Guid? projectId, CancellationToken ct = default)
    {
        WorkflowDefinition? workflow = null;
        if (projectId.HasValue)
        {
            workflow = await _dbContext.WorkflowDefinitions
                .Include(w => w.States)
                .Include(w => w.Transitions)
                .FirstOrDefaultAsync(w => w.ProjectId == projectId.Value, ct);
        }

        workflow ??= await _dbContext.WorkflowDefinitions
            .Include(w => w.States)
            .Include(w => w.Transitions)
            .FirstOrDefaultAsync(w => w.ProjectId == null && w.IsDefault, ct);

        if (workflow == null)
        {
            workflow = BuildDefaultWorkflowEntity(_tenantContext.TenantId, null, "Default Enterprise Workflow");
            _dbContext.WorkflowDefinitions.Add(workflow);
            await _dbContext.SaveChangesAsync(ct);
        }

        return ToDto(workflow);
    }

    public async Task<IReadOnlyList<WorkflowDefinitionDto>> GetAllWorkflowsAsync(CancellationToken ct = default)
    {
        var list = await _dbContext.WorkflowDefinitions
            .Include(w => w.States)
            .Include(w => w.Transitions)
            .OrderBy(w => w.Name)
            .ToListAsync(ct);

        return list.Select(ToDto).ToList();
    }

    public async Task<WorkflowDefinitionDto> SaveWorkflowAsync(SaveWorkflowDefinitionRequest request, CancellationToken ct = default)
    {
        WorkflowDefinition workflow;
        if (request.Id.HasValue)
        {
            workflow = await _dbContext.WorkflowDefinitions
                .Include(w => w.States)
                .Include(w => w.Transitions)
                .FirstOrDefaultAsync(w => w.Id == request.Id.Value, ct)
                ?? throw new KeyNotFoundException($"Workflow {request.Id.Value} not found.");

            _dbContext.WorkflowTransitions.RemoveRange(workflow.Transitions);
            _dbContext.WorkflowStates.RemoveRange(workflow.States);
            workflow.Transitions.Clear();
            workflow.States.Clear();
        }
        else
        {
            workflow = new WorkflowDefinition
            {
                TenantId = _tenantContext.TenantId
            };
            _dbContext.WorkflowDefinitions.Add(workflow);
        }

        workflow.ProjectId = request.ProjectId;
        workflow.Name = request.Name.Trim();
        workflow.Description = request.Description;
        workflow.IsDefault = request.IsDefault;
        workflow.UpdatedAt = DateTimeOffset.UtcNow;

        var keyToState = new Dictionary<string, WorkflowState>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in request.States.OrderBy(x => x.SortOrder))
        {
            var state = new WorkflowState
            {
                Id = s.Id ?? Guid.NewGuid(),
                TenantId = _tenantContext.TenantId,
                WorkflowDefinitionId = workflow.Id,
                Key = s.Key.Trim().ToLowerInvariant(),
                Name = s.Name.Trim(),
                ColorHex = string.IsNullOrWhiteSpace(s.ColorHex) ? "#64748b" : s.ColorHex,
                SortOrder = s.SortOrder,
                MappedCoreStatus = s.MappedCoreStatus,
                IsInitial = s.IsInitial,
                IsTerminal = s.IsTerminal,
                RequiresReview = s.RequiresReview
            };
            workflow.States.Add(state);
            keyToState[state.Key] = state;
        }

        foreach (var t in request.Transitions)
        {
            if (!keyToState.TryGetValue(t.FromStateKey.Trim(), out var fromState) ||
                !keyToState.TryGetValue(t.ToStateKey.Trim(), out var toState))
            {
                continue;
            }

            workflow.Transitions.Add(new WorkflowTransition
            {
                TenantId = _tenantContext.TenantId,
                WorkflowDefinitionId = workflow.Id,
                FromStateId = fromState.Id,
                ToStateId = toState.Id,
                Name = t.Name.Trim(),
                AllowedRolesJson = JsonSerializer.Serialize(t.AllowedRoles.Select(r => r.ToString())),
                RequireComment = t.RequireComment
            });
        }

        await _dbContext.SaveChangesAsync(ct);
        return ToDto(workflow);
    }

    public async Task<WorkflowDefinitionDto> CloneDefaultWorkflowAsync(Guid? projectId, string name, CancellationToken ct = default)
    {
        var clone = BuildDefaultWorkflowEntity(_tenantContext.TenantId, projectId, name);
        _dbContext.WorkflowDefinitions.Add(clone);
        await _dbContext.SaveChangesAsync(ct);
        return ToDto(clone);
    }

    public async Task<bool> CanTransitionAsync(Guid workItemId, Guid targetStateId, AppRole callerRole, CancellationToken ct = default)
    {
        var item = await _dbContext.WorkItems.FirstOrDefaultAsync(w => w.Id == workItemId, ct);
        if (item == null) return false;

        var workflow = await GetEffectiveWorkflowAsync(item.ProjectId, ct);
        var currentStateId = item.WorkflowStateId
            ?? workflow.States.FirstOrDefault(s => s.MappedCoreStatus == item.Status)?.Id;

        if (!currentStateId.HasValue) return false;
        if (currentStateId.Value == targetStateId) return true;

        var transition = workflow.Transitions.FirstOrDefault(t =>
            t.FromStateId == currentStateId.Value && t.ToStateId == targetStateId);

        if (transition == null) return false;
        return transition.AllowedRoles.Count == 0 || transition.AllowedRoles.Contains(callerRole);
    }

    public async Task<WorkItemDto> TransitionWorkItemAsync(
        Guid workItemId,
        Guid targetStateId,
        Guid actorId,
        AppRole actorRole,
        string? comment,
        CancellationToken ct = default)
    {
        var item = await _dbContext.WorkItems
            .Include(w => w.Project)
            .Include(w => w.CreatedBy)
            .Include(w => w.Assignee)
            .Include(w => w.Reviewer)
            .FirstOrDefaultAsync(w => w.Id == workItemId, ct)
            ?? throw new KeyNotFoundException($"Work item {workItemId} not found.");

        var workflow = await GetEffectiveWorkflowAsync(item.ProjectId, ct);
        var targetState = workflow.States.FirstOrDefault(s => s.Id == targetStateId)
            ?? throw new KeyNotFoundException($"Target workflow state {targetStateId} not found.");

        var currentStateId = item.WorkflowStateId
            ?? workflow.States.FirstOrDefault(s => s.MappedCoreStatus == item.Status)?.Id;

        if (currentStateId.HasValue && currentStateId.Value != targetStateId)
        {
            var transition = workflow.Transitions.FirstOrDefault(t =>
                t.FromStateId == currentStateId.Value && t.ToStateId == targetStateId);

            if (transition == null)
            {
                throw new InvalidOperationException($"Transition to '{targetState.Name}' is not allowed from the current state.");
            }

            if (transition.AllowedRoles.Count > 0 && !transition.AllowedRoles.Contains(actorRole))
            {
                throw new UnauthorizedAccessException($"Role '{actorRole}' is not permitted to perform transition '{transition.Name}'.");
            }

            if (transition.RequireComment && string.IsNullOrWhiteSpace(comment))
            {
                throw new InvalidOperationException($"Transition '{transition.Name}' requires a comment.");
            }
        }

        var oldStatus = item.Status;
        item.WorkflowStateId = targetState.Id;
        item.Status = targetState.MappedCoreStatus;
        item.UpdatedAt = DateTimeOffset.UtcNow;

        _dbContext.WorkItemHistories.Add(new WorkItemHistory
        {
            WorkItemId = item.Id,
            ChangedById = actorId,
            Action = "WorkflowTransition",
            FieldName = "WorkflowState",
            OldValue = oldStatus.ToString(),
            NewValue = targetState.Name,
            Note = comment ?? $"Moved to {targetState.Name}",
            ChangedAt = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(ct);

        return new WorkItemDto(
            item.Id,
            item.ProjectId,
            item.Project.Code,
            item.Code,
            item.Title,
            item.Description,
            item.Type,
            item.Status,
            item.Priority,
            item.EstimatedHours,
            item.StoryPoints,
            item.SprintName,
            item.BoardPosition,
            item.CreatedById,
            item.CreatedBy.FullName,
            item.AssigneeId,
            item.Assignee?.FullName,
            item.Assignee?.AvatarUrl,
            item.ReviewerId,
            item.Reviewer?.FullName,
            item.ReviewStatus,
            item.ReviewLatestComment,
            item.ReviewedAt,
            item.ExternalSource,
            item.ExternalId,
            item.ExternalUrl,
            item.LastSyncedAt,
            item.LastSyncedContentHash,
            item.LastSyncOrigin,
            0,
            0,
            false,
            item.CreatedAt,
            item.UpdatedAt
        );
    }

    public static WorkflowDefinition BuildDefaultWorkflowEntity(Guid tenantId, Guid? projectId, string name)
    {
        var wf = new WorkflowDefinition
        {
            TenantId = tenantId,
            ProjectId = projectId,
            Name = name,
            Description = "Standard 5-column Kanban workflow mapped to core WorkItemStatus",
            IsDefault = projectId == null
        };

        var backlog = new WorkflowState { TenantId = tenantId, WorkflowDefinitionId = wf.Id, Key = "backlog", Name = "Backlog", ColorHex = "#64748b", SortOrder = 1, MappedCoreStatus = WorkItemStatus.Backlog, IsInitial = true };
        var todo = new WorkflowState { TenantId = tenantId, WorkflowDefinitionId = wf.Id, Key = "todo", Name = "To Do", ColorHex = "#3b82f6", SortOrder = 2, MappedCoreStatus = WorkItemStatus.Todo };
        var inProgress = new WorkflowState { TenantId = tenantId, WorkflowDefinitionId = wf.Id, Key = "in_progress", Name = "In Progress", ColorHex = "#f59e0b", SortOrder = 3, MappedCoreStatus = WorkItemStatus.InProgress };
        var inVerify = new WorkflowState { TenantId = tenantId, WorkflowDefinitionId = wf.Id, Key = "in_verify", Name = "In Verify", ColorHex = "#8b5cf6", SortOrder = 4, MappedCoreStatus = WorkItemStatus.InVerify, RequiresReview = true };
        var done = new WorkflowState { TenantId = tenantId, WorkflowDefinitionId = wf.Id, Key = "done", Name = "Done", ColorHex = "#10b981", SortOrder = 5, MappedCoreStatus = WorkItemStatus.Done, IsTerminal = true };

        wf.States.Add(backlog);
        wf.States.Add(todo);
        wf.States.Add(inProgress);
        wf.States.Add(inVerify);
        wf.States.Add(done);

        var states = new[] { backlog, todo, inProgress, inVerify, done };
        foreach (var from in states)
        {
            foreach (var to in states)
            {
                if (from.Id == to.Id) continue;
                wf.Transitions.Add(new WorkflowTransition
                {
                    TenantId = tenantId,
                    WorkflowDefinitionId = wf.Id,
                    FromStateId = from.Id,
                    ToStateId = to.Id,
                    Name = $"{from.Name} → {to.Name}",
                    AllowedRolesJson = "[\"Employee\",\"TeamLead\",\"HigherManagement\"]"
                });
            }
        }

        return wf;
    }

    private static WorkflowDefinitionDto ToDto(WorkflowDefinition wf)
    {
        return new WorkflowDefinitionDto(
            wf.Id,
            wf.TenantId,
            wf.ProjectId,
            wf.Name,
            wf.Description,
            wf.IsDefault,
            wf.States.OrderBy(s => s.SortOrder).Select(s => new WorkflowStateDto(
                s.Id, s.Key, s.Name, s.ColorHex, s.SortOrder, s.MappedCoreStatus, s.IsInitial, s.IsTerminal, s.RequiresReview
            )).ToList(),
            wf.Transitions.Select(t =>
            {
                var roles = JsonSerializer.Deserialize<List<string>>(t.AllowedRolesJson) ?? new List<string>();
                var parsedRoles = roles
                    .Select(r => Enum.TryParse<AppRole>(r, true, out var ar) ? ar : (AppRole?)null)
                    .Where(r => r.HasValue)
                    .Select(r => r!.Value)
                    .ToList();

                return new WorkflowTransitionDto(t.Id, t.FromStateId, t.ToStateId, t.Name, parsedRoles, t.RequireComment);
            }).ToList()
        );
    }
}
