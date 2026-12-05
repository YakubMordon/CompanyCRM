using System.Security.Claims;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/mobile/sync")]
[Authorize]
public class MobileSyncController : ControllerBase
{
    private readonly IMobileSyncService _mobileSyncService;

    public MobileSyncController(IMobileSyncService mobileSyncService)
    {
        _mobileSyncService = mobileSyncService;
    }

    [HttpGet("pull")]
    public async Task<ActionResult<MobileSyncPullResponseDto>> PullDelta(
        [FromQuery] DateTimeOffset? since = null,
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var result = await _mobileSyncService.PullDeltaAsync(employeeId, since, ct);
        return Ok(result);
    }

    [HttpPost("push")]
    public async Task<ActionResult<MobileSyncPushResultDto>> PushMutations(
        [FromBody] MobileSyncPushRequestDto request,
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var result = await _mobileSyncService.PushMutationsAsync(employeeId, request, ct);
        return Ok(result);
    }

    private bool TryGetCallerId(out Guid employeeId)
    {
        var callerIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(callerIdStr, out employeeId);
    }
}
