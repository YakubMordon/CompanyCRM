using System.Security.Claims;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/notifications/push")]
[Authorize]
public class PushNotificationsController : ControllerBase
{
    private readonly IPushNotificationService _pushService;

    public PushNotificationsController(IPushNotificationService pushService)
    {
        _pushService = pushService;
    }

    [HttpPost("subscribe")]
    public async Task<ActionResult<PushSubscriptionDto>> Subscribe(
        [FromBody] RegisterPushSubscriptionDto request,
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var sub = await _pushService.RegisterSubscriptionAsync(employeeId, request, ct);
        return Ok(sub);
    }

    [HttpDelete("subscribe/{deviceId}")]
    public async Task<IActionResult> Unsubscribe(
        [FromRoute] string deviceId,
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var removed = await _pushService.UnregisterSubscriptionAsync(employeeId, deviceId, ct);
        return removed ? NoContent() : NotFound();
    }

    [HttpGet("logs")]
    public async Task<ActionResult<IReadOnlyList<PushNotificationLogDto>>> GetLogs(
        [FromQuery] int take = 50,
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var logs = await _pushService.GetLogsAsync(employeeId, take, ct);
        return Ok(logs);
    }

    [HttpPost("test")]
    public async Task<ActionResult<SendPushNotificationResultDto>> SendTestPush(
        CancellationToken ct = default)
    {
        if (!TryGetCallerId(out var employeeId))
            return Unauthorized(new { message = "Caller identity is not authenticated." });

        var result = await _pushService.SendTestPushAsync(employeeId, ct: ct);
        return Ok(result);
    }

    private bool TryGetCallerId(out Guid employeeId)
    {
        var callerIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(callerIdStr, out employeeId);
    }
}
