using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Application.Services;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Services;

public class CapacityBalancerService(CrmDbContext dbContext) : ICapacityBalancerService
{
    private static readonly WorkItemStatus[] ActiveStatuses =
    [
        WorkItemStatus.Todo,
        WorkItemStatus.InProgress,
        WorkItemStatus.InVerify
    ];

    public async Task<IReadOnlyList<WorkItemCapacityRecommendationDto>> GetRecommendationsAsync(
        Guid? projectId = null,
        Guid? workItemId = null,
        int maxCandidates = 3,
        CancellationToken ct = default)
    {
        var boundedMax = Math.Clamp(maxCandidates, 1, 10);

        var itemsQuery = dbContext.WorkItems
            .AsNoTracking()
            .Where(w => w.Status != WorkItemStatus.Done && w.Status != WorkItemStatus.Denied);

        if (workItemId.HasValue)
        {
            itemsQuery = itemsQuery.Where(w => w.Id == workItemId.Value);
        }
        else
        {
            itemsQuery = itemsQuery.Where(w => w.AssigneeId == null || w.Status == WorkItemStatus.Backlog);
            if (projectId.HasValue)
            {
                itemsQuery = itemsQuery.Where(w => w.ProjectId == projectId.Value);
            }
        }

        var targetItems = (await itemsQuery
            .OrderByDescending(w => w.Priority)
            .Take(20)
            .ToListAsync(ct))
            .OrderByDescending(w => w.Priority)
            .ThenBy(w => w.CreatedAt)
            .ToList();

        if (targetItems.Count == 0)
        {
            return Array.Empty<WorkItemCapacityRecommendationDto>();
        }

        var employees = await dbContext.Employees
            .AsNoTracking()
            .Include(e => e.Skills)
            .Include(e => e.AssignedWorkItems.Where(w => ActiveStatuses.Contains(w.Status)))
            .Where(e => e.Role != AppRole.HigherManagement) // Operational contributors & leads
            .OrderBy(e => e.FullName)
            .ToListAsync(ct);

        var results = new List<WorkItemCapacityRecommendationDto>(targetItems.Count);

        foreach (var item in targetItems)
        {
            var candidates = employees
                .Select(emp =>
                {
                    var allocated = emp.AssignedWorkItems.Sum(w => w.EstimatedHours);
                    return CapacityScoringEngine.ScoreCandidate(item, emp, allocated);
                })
                .OrderByDescending(c => c.OverallMatchScore)
                .ThenByDescending(c => c.AvailableHours)
                .Take(boundedMax)
                .ToList();

            results.Add(new WorkItemCapacityRecommendationDto(
                item.Id,
                item.Code,
                item.Title,
                item.Type,
                item.Priority,
                item.EstimatedHours,
                candidates));
        }

        return results;
    }

    public async Task<WorkItemDto> AssignRecommendedDeveloperAsync(
        Guid workItemId,
        Guid assigneeId,
        Guid actorId,
        CancellationToken ct = default)
    {
        var item = await dbContext.WorkItems
            .Include(w => w.Project)
            .Include(w => w.CreatedBy)
            .Include(w => w.Assignee)
            .Include(w => w.Reviewer)
            .FirstOrDefaultAsync(w => w.Id == workItemId, ct)
            ?? throw new KeyNotFoundException($"WorkItem '{workItemId}' not found.");

        var assignee = await dbContext.Employees
            .FirstOrDefaultAsync(e => e.Id == assigneeId, ct)
            ?? throw new KeyNotFoundException($"Employee '{assigneeId}' not found.");

        var oldAssigneeName = item.Assignee?.FullName ?? "Unassigned";
        item.AssigneeId = assignee.Id;
        item.Assignee = assignee;
        item.UpdatedAt = DateTimeOffset.UtcNow;

        dbContext.WorkItemHistories.Add(new WorkItemHistory
        {
            WorkItemId = item.Id,
            ChangedById = actorId,
            FieldName = nameof(WorkItem.AssigneeId),
            OldValue = oldAssigneeName,
            NewValue = assignee.FullName,
            Action = "AiCapacityAssigned",
            ChangedAt = DateTimeOffset.UtcNow
        });

        await dbContext.SaveChangesAsync(ct);

        return new WorkItemDto(
            item.Id,
            item.ProjectId,
            item.Project?.Name ?? string.Empty,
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
            item.CreatedBy?.FullName ?? string.Empty,
            item.AssigneeId,
            assignee.FullName,
            assignee.AvatarUrl,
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
            item.UpdatedAt);
    }
}
