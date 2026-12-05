using CompanyCRM.Domain.Common;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Domain.Entities;

public class PushSubscription : BaseEntity<Guid>
{
    public PushSubscription()
    {
        Id = Guid.NewGuid();
    }

    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string DeviceId { get; set; } = string.Empty;
    public PushPlatform Platform { get; set; } = PushPlatform.Expo;
    public string PushToken { get; set; } = string.Empty;

    // Optional Web Push VAPID keys
    public string? P256dh { get; set; }
    public string? AuthSecret { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTimeOffset? LastNotifiedAt { get; set; }
}
