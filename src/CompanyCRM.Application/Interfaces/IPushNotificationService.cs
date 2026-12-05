using CompanyCRM.Application.DTOs;

namespace CompanyCRM.Application.Interfaces;

public interface IPushNotificationService
{
    Task<PushSubscriptionDto> RegisterSubscriptionAsync(
        Guid employeeId,
        RegisterPushSubscriptionDto request,
        CancellationToken ct = default);

    Task<bool> UnregisterSubscriptionAsync(
        Guid employeeId,
        string deviceId,
        CancellationToken ct = default);

    Task<SendPushNotificationResultDto> SendCutoffReminderPushAsync(
        Guid employeeId,
        string employeeName,
        DateOnly planDate,
        TimeOnly cutoffTime,
        CancellationToken ct = default);

    Task<SendPushNotificationResultDto> SendTestPushAsync(
        Guid employeeId,
        string? title = null,
        string? body = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<PushNotificationLogDto>> GetLogsAsync(
        Guid? employeeId = null,
        int take = 50,
        CancellationToken ct = default);
}
