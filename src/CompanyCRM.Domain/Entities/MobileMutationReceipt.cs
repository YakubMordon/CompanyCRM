using CompanyCRM.Domain.Common;

namespace CompanyCRM.Domain.Entities;

public class MobileMutationReceipt : BaseEntity<Guid>
{
    public MobileMutationReceipt()
    {
        Id = Guid.NewGuid();
    }

    public Guid MutationId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string ResultStatus { get; set; } = "Applied";
    public DateTimeOffset ProcessedAt { get; set; } = DateTimeOffset.UtcNow;
}
