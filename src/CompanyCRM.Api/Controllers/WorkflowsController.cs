using System.Security.Claims;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/workflows")]
[Authorize]
public class WorkflowsController : ControllerBase
{
    private readonly IWorkflowEngineService _workflowEngine;

    public WorkflowsController(IWorkflowEngineService workflowEngine)
    {
        _workflowEngine = workflowEngine;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WorkflowDefinitionDto>>> GetAll(CancellationToken ct)
    {
        return Ok(await _workflowEngine.GetAllWorkflowsAsync(ct));
    }

    [HttpGet("effective")]
    public async Task<ActionResult<WorkflowDefinitionDto>> GetEffective([FromQuery] Guid? projectId, CancellationToken ct)
    {
        return Ok(await _workflowEngine.GetEffectiveWorkflowAsync(projectId, ct));
    }

    [HttpPost]
    [Authorize(Policy = "TeamLeadOrAbove")]
    public async Task<ActionResult<WorkflowDefinitionDto>> Save([FromBody] SaveWorkflowDefinitionRequest request, CancellationToken ct)
    {
        return Ok(await _workflowEngine.SaveWorkflowAsync(request, ct));
    }

    [HttpPost("clone-default")]
    [Authorize(Policy = "TeamLeadOrAbove")]
    public async Task<ActionResult<WorkflowDefinitionDto>> CloneDefault(
        [FromQuery] Guid? projectId,
        [FromQuery] string name = "Custom Project Workflow",
        CancellationToken ct = default)
    {
        return Ok(await _workflowEngine.CloneDefaultWorkflowAsync(projectId, name, ct));
    }

    [HttpPost("work-items/{workItemId:guid}/transition")]
    public async Task<ActionResult<WorkItemDto>> TransitionWorkItem(
        Guid workItemId,
        [FromBody] WorkflowTransitionWorkItemRequest request,
        CancellationToken ct)
    {
        var callerIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var actorId = Guid.TryParse(callerIdStr, out var parsed) ? parsed : Guid.Empty;
        var roleStr = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role");
        var role = Enum.TryParse<AppRole>(roleStr, true, out var parsedRole) ? parsedRole : AppRole.Employee;

        try
        {
            var updated = await _workflowEngine.TransitionWorkItemAsync(workItemId, request.TargetStateId, actorId, role, request.Comment, ct);
            return Ok(updated);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Forbid(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
