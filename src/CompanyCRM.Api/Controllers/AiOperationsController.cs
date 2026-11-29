using System.Security.Claims;
using CompanyCRM.Api.Hubs;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize(Policy = "TeamLeadOrAbove")]
public class AiOperationsController : ControllerBase
{
    private readonly IStandupAggregatorService _standupAggregator;
    private readonly ISprintRetrospectiveService _retrospectiveService;
    private readonly ICapacityBalancerService _capacityBalancer;
    private readonly IHubContext<CrmHub, ICrmHubClient> _hubContext;

    public AiOperationsController(
        IStandupAggregatorService standupAggregator,
        ISprintRetrospectiveService retrospectiveService,
        ICapacityBalancerService capacityBalancer,
        IHubContext<CrmHub, ICrmHubClient> hubContext)
    {
        _standupAggregator = standupAggregator;
        _retrospectiveService = retrospectiveService;
        _capacityBalancer = capacityBalancer;
        _hubContext = hubContext;
    }

    private Guid GetCallerId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (Guid.TryParse(val, out var id)) return id;
        throw new UnauthorizedAccessException("User identity is not recognized.");
    }

    [HttpGet("standup-briefings")]
    public async Task<ActionResult<IReadOnlyList<StandupBriefingDto>>> GetStandupBriefings(
        [FromQuery] DateOnly? date = null,
        [FromQuery] Guid? projectId = null,
        CancellationToken ct = default)
    {
        var briefings = await _standupAggregator.GetBriefingsAsync(date, projectId, ct);
        return Ok(briefings);
    }

    [HttpPost("standup-briefings/generate")]
    public async Task<ActionResult<StandupBriefingDto>> GenerateStandupBriefing(
        [FromBody] GenerateStandupBriefingRequestDto request,
        CancellationToken ct = default)
    {
        var briefing = await _standupAggregator.GenerateBriefingAsync(
            request.Date,
            request.ProjectId,
            request.DispatchNotifications,
            ct);

        return Ok(briefing);
    }

    [HttpPost("retrospective")]
    public async Task<ActionResult<SprintRetrospectiveDto>> AnalyzeSprintRetrospective(
        [FromBody] SprintRetrospectiveRequestDto request,
        CancellationToken ct = default)
    {
        var result = await _retrospectiveService.AnalyzeSprintAsync(request.ProjectId, request.SprintName, ct);
        return Ok(result);
    }

    [HttpGet("capacity-balancer/recommendations")]
    public async Task<ActionResult<IReadOnlyList<WorkItemCapacityRecommendationDto>>> GetCapacityRecommendations(
        [FromQuery] Guid? projectId = null,
        [FromQuery] Guid? workItemId = null,
        [FromQuery] int maxCandidates = 3,
        CancellationToken ct = default)
    {
        var recommendations = await _capacityBalancer.GetRecommendationsAsync(projectId, workItemId, maxCandidates, ct);
        return Ok(recommendations);
    }

    [HttpPost("capacity-balancer/assign")]
    public async Task<ActionResult<WorkItemDto>> AssignRecommendedDeveloper(
        [FromBody] ApplyCapacityAssignmentRequestDto request,
        CancellationToken ct = default)
    {
        var callerId = GetCallerId();
        var updated = await _capacityBalancer.AssignRecommendedDeveloperAsync(
            request.WorkItemId,
            request.AssigneeId,
            callerId,
            ct);

        await _hubContext.Clients.All.WorkItemUpdated(updated);
        return Ok(updated);
    }
}
