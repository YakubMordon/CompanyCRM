using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CompanyCRM.Api.Modules.Notifications.Hubs;

[Authorize]
public class CrmHub : Hub<ICrmHubClient>
{
    public const string UnscopedGroup = "unscoped";
    private readonly ILogger<CrmHub> _logger;

    public CrmHub(ILogger<CrmHub> logger)
    {
        _logger = logger;
    }

    public static string ProjectGroup(Guid projectId) => $"project_{projectId}";

    public static IReadOnlyList<string> ProjectAndUnscopedGroups(Guid projectId) =>
        projectId == Guid.Empty
            ? new[] { UnscopedGroup }
            : new[] { ProjectGroup(projectId), UnscopedGroup };

    public override async Task OnConnectedAsync()
    {
        _logger.LogInformation("SignalR client connected: {ConnectionId} (User: {User})", Context.ConnectionId, Context.UserIdentifier ?? "unknown");
        await Groups.AddToGroupAsync(Context.ConnectionId, UnscopedGroup);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (exception is not null)
        {
            _logger.LogWarning(exception, "SignalR client disconnected with error: {ConnectionId}", Context.ConnectionId);
        }
        else
        {
            _logger.LogInformation("SignalR client disconnected: {ConnectionId}", Context.ConnectionId);
        }
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinProject(string projectId)
    {
        if (string.IsNullOrWhiteSpace(projectId)) return;
        var trimmed = projectId.Trim();
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, UnscopedGroup);
        await Groups.AddToGroupAsync(Context.ConnectionId, $"project_{trimmed}");
        _logger.LogDebug("SignalR client {ConnectionId} joined project group {ProjectId}", Context.ConnectionId, trimmed);
    }

    public async Task LeaveProject(string projectId)
    {
        if (string.IsNullOrWhiteSpace(projectId)) return;
        var trimmed = projectId.Trim();
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"project_{trimmed}");
        _logger.LogDebug("SignalR client {ConnectionId} left project group {ProjectId}", Context.ConnectionId, trimmed);
    }
}
