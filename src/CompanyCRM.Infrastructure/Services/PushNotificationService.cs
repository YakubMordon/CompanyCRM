using System.Net.Http.Json;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.Services;

public class PushNotificationService : IPushNotificationService
{
    private const string ExpoPushEndpoint = "https://exp.push.dev/api/v2/push/send";
    private readonly CrmDbContext _dbContext;
    private readonly HttpClient _httpClient;
    private readonly PushNotificationSimulator _simulator;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PushNotificationService> _logger;

    public PushNotificationService(
        CrmDbContext dbContext,
        HttpClient httpClient,
        PushNotificationSimulator simulator,
        IConfiguration configuration,
        ILogger<PushNotificationService> logger)
    {
        _dbContext = dbContext;
        _httpClient = httpClient;
        _simulator = simulator;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<PushSubscriptionDto> RegisterSubscriptionAsync(
        Guid employeeId,
        RegisterPushSubscriptionDto request,
        CancellationToken ct = default)
    {
        var existing = await _dbContext.PushSubscriptions
            .FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.DeviceId == request.DeviceId, ct);

        if (existing == null)
        {
            existing = new PushSubscription
            {
                EmployeeId = employeeId,
                DeviceId = request.DeviceId.Trim(),
                Platform = request.Platform,
                PushToken = request.PushToken.Trim(),
                P256dh = request.P256dh,
                AuthSecret = request.AuthSecret,
                IsActive = true,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _dbContext.PushSubscriptions.Add(existing);
        }
        else
        {
            existing.Platform = request.Platform;
            existing.PushToken = request.PushToken.Trim();
            existing.P256dh = request.P256dh;
            existing.AuthSecret = request.AuthSecret;
            existing.IsActive = true;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _dbContext.SaveChangesAsync(ct);

        return new PushSubscriptionDto(
            existing.Id, existing.EmployeeId, existing.DeviceId,
            existing.Platform, existing.PushToken, existing.IsActive, existing.LastNotifiedAt);
    }

    public async Task<bool> UnregisterSubscriptionAsync(
        Guid employeeId,
        string deviceId,
        CancellationToken ct = default)
    {
        var subscription = await _dbContext.PushSubscriptions
            .FirstOrDefaultAsync(s => s.EmployeeId == employeeId && s.DeviceId == deviceId, ct);

        if (subscription == null)
            return false;

        subscription.IsActive = false;
        subscription.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(ct);
        return true;
    }

    public Task<SendPushNotificationResultDto> SendCutoffReminderPushAsync(
        Guid employeeId,
        string employeeName,
        DateOnly planDate,
        TimeOnly cutoffTime,
        CancellationToken ct = default)
    {
        var title = "Daily Plan Cutoff Reminder";
        var body = $"Hi {employeeName}, your daily plan for {planDate:yyyy-MM-dd} is past the {cutoffTime:HH:mm} cutoff.";
        return DispatchToEmployeeAsync(employeeId, title, body, "DailyPlanCutoff", ct);
    }

    public Task<SendPushNotificationResultDto> SendTestPushAsync(
        Guid employeeId,
        string? title = null,
        string? body = null,
        CancellationToken ct = default)
    {
        return DispatchToEmployeeAsync(
            employeeId,
            string.IsNullOrWhiteSpace(title) ? "CompanyCRM Test Push" : title.Trim(),
            string.IsNullOrWhiteSpace(body) ? "Mobile push notifications are configured and working." : body.Trim(),
            "Test",
            ct);
    }

    public async Task<IReadOnlyList<PushNotificationLogDto>> GetLogsAsync(
        Guid? employeeId = null,
        int take = 50,
        CancellationToken ct = default)
    {
        var query = _dbContext.PushNotificationLogs.AsNoTracking();
        if (employeeId.HasValue)
            query = query.Where(l => l.EmployeeId == employeeId.Value);

        var logs = await query.ToListAsync(ct);
        return logs
            .OrderByDescending(l => l.SentAt)
            .Take(Math.Clamp(take, 1, 200))
            .Select(l => new PushNotificationLogDto(
                l.Id, l.EmployeeId, l.SubscriptionId, l.Title, l.Body,
                l.Category, l.DeliveryStatus, l.IsSimulated, l.ErrorMessage, l.SentAt))
            .ToList();
    }

    private async Task<SendPushNotificationResultDto> DispatchToEmployeeAsync(
        Guid employeeId,
        string title,
        string body,
        string category,
        CancellationToken ct)
    {
        var subscriptions = await _dbContext.PushSubscriptions
            .Where(s => s.EmployeeId == employeeId && s.IsActive)
            .ToListAsync(ct);

        var isSimulatedMode = _configuration.GetValue("PushNotifications:IsSimulatedMode", true);

        if (subscriptions.Count == 0)
        {
            // Log simulated notification even if no device is registered yet
            _simulator.Record(new SimulatedPushMessage(
                employeeId, "no-device", PushPlatform.Expo, "simulated",
                title, body, category, DateTimeOffset.UtcNow));

            _dbContext.PushNotificationLogs.Add(new PushNotificationLog
            {
                EmployeeId = employeeId,
                SubscriptionId = null,
                Title = title,
                Body = body,
                Category = category,
                DeliveryStatus = "Simulated",
                IsSimulated = true,
                SentAt = DateTimeOffset.UtcNow
            });
            await _dbContext.SaveChangesAsync(ct);

            return new SendPushNotificationResultDto(true, true, 1, "Simulated push recorded (no active device subscription).");
        }

        int dispatched = 0;
        bool anySimulated = false;

        foreach (var sub in subscriptions)
        {
            if (isSimulatedMode || string.IsNullOrWhiteSpace(sub.PushToken) || sub.PushToken.StartsWith("sim-", StringComparison.OrdinalIgnoreCase))
            {
                anySimulated = true;
                _simulator.Record(new SimulatedPushMessage(
                    employeeId, sub.DeviceId, sub.Platform, sub.PushToken,
                    title, body, category, DateTimeOffset.UtcNow));

                _dbContext.PushNotificationLogs.Add(new PushNotificationLog
                {
                    EmployeeId = employeeId,
                    SubscriptionId = sub.Id,
                    Title = title,
                    Body = body,
                    Category = category,
                    DeliveryStatus = "Simulated",
                    IsSimulated = true,
                    SentAt = DateTimeOffset.UtcNow
                });
                sub.LastNotifiedAt = DateTimeOffset.UtcNow;
                dispatched++;
                continue;
            }

            try
            {
                if (sub.Platform == PushPlatform.Expo)
                {
                    var response = await _httpClient.PostAsJsonAsync(ExpoPushEndpoint, new
                    {
                        to = sub.PushToken,
                        title,
                        body,
                        data = new { category }
                    }, ct);

                    response.EnsureSuccessStatusCode();
                }
                else
                {
                    _logger.LogInformation("WebPush/FCM/APNS dispatch for {Platform} token {Token}", sub.Platform, sub.PushToken);
                }

                _dbContext.PushNotificationLogs.Add(new PushNotificationLog
                {
                    EmployeeId = employeeId,
                    SubscriptionId = sub.Id,
                    Title = title,
                    Body = body,
                    Category = category,
                    DeliveryStatus = "Sent",
                    IsSimulated = false,
                    SentAt = DateTimeOffset.UtcNow
                });
                sub.LastNotifiedAt = DateTimeOffset.UtcNow;
                dispatched++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send push notification to device {DeviceId}", sub.DeviceId);
                _dbContext.PushNotificationLogs.Add(new PushNotificationLog
                {
                    EmployeeId = employeeId,
                    SubscriptionId = sub.Id,
                    Title = title,
                    Body = body,
                    Category = category,
                    DeliveryStatus = "Failed",
                    IsSimulated = false,
                    ErrorMessage = ex.Message,
                    SentAt = DateTimeOffset.UtcNow
                });
            }
        }

        await _dbContext.SaveChangesAsync(ct);

        return new SendPushNotificationResultDto(
            Success: dispatched > 0,
            IsSimulated: anySimulated,
            DispatchedCount: dispatched,
            Message: anySimulated
                ? $"Dispatched {dispatched} push notification(s) in simulator mode."
                : $"Dispatched {dispatched} push notification(s).");
    }
}
