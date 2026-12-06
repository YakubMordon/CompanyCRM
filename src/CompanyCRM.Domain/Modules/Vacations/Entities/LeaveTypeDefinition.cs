namespace CompanyCRM.Domain.Modules.Vacations.Entities;

/// <summary>
/// Tenant-configurable leave type (annual vacation, sick leave, unpaid leave, custom...).
/// </summary>
public class LeaveTypeDefinition : BaseEntity<Guid>, ITenantScoped
{
    public LeaveTypeDefinition()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#1976d2";
    public bool IsActive { get; set; } = true;
    public bool IsPaid { get; set; } = true;

    /// <summary>When false the type has no balance limit (e.g. unpaid leave).</summary>
    public bool TracksBalance { get; set; } = true;
    public decimal DefaultAnnualDays { get; set; }
    public bool AllowNegativeBalance { get; set; }
    public bool RequiresApproval { get; set; } = true;
    public bool RequiresReason { get; set; }
    public decimal? MaxDaysPerRequest { get; set; }

    /// <summary>Minimum days between today and start date. 0 allows same-day requests.</summary>
    public int MinNoticeDays { get; set; }

    /// <summary>When true, past start dates are allowed (e.g. sick leave filed afterwards).</summary>
    public bool AllowRetroactive { get; set; }
    public bool AllowHalfDay { get; set; } = true;
    public bool CountsAgainstCapacity { get; set; } = true;
    public int SortOrder { get; set; }
}
