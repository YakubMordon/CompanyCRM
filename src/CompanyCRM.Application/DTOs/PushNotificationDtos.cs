using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Application.DTOs;

public record RegisterPushSubscriptionDto(
    string DeviceId,
    PushPlatform Platform,
    string PushToken,
    string? P256dh = null,
    string? AuthSecret = null
);

public record PushSubscriptionDto(
    Guid Id,
    Guid EmployeeId,
    string DeviceId,
    PushPlatform Platform,
    string PushToken,
    bool IsActive,
    DateTimeOffset? LastNotifiedAt
);

public record SendPushNotificationResultDto(
    bool Success,
    bool IsSimulated,
    int DispatchedCount,
    string Message
);

public record PushNotificationLogDto(
    Guid Id,
    Guid EmployeeId,
    Guid? SubscriptionId,
    string Title,
    string Body,
    string Category,
    string DeliveryStatus,
    bool IsSimulated,
    string? ErrorMessage,
    DateTimeOffset SentAt
);
