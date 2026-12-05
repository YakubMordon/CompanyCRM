using CompanyCRM.Domain.Common;

namespace CompanyCRM.Domain.Entities;

public class PushNotificationLog : BaseEntity<Guid>
{
    public PushNotificationLog()
    {
        Id = Guid.NewGuid();
    }

    public Guid EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public Guid? SubscriptionId { get; set; }
    public PushSubscription? Subscription { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public string DeliveryStatus { get; set; } = "Simulated";
    public bool IsSimulated { get; set; } = true;
    public string? ErrorMessage { get; set; }
    public DateTimeOffset SentAt { get; set; } = DateTimeOffset.UtcNow;
}
