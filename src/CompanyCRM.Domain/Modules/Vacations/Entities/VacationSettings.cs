namespace CompanyCRM.Domain.Modules.Vacations.Entities;

/// <summary>
/// Per-tenant vacation policy settings (one row per tenant).
/// </summary>
public class VacationSettings : BaseEntity<Guid>, ITenantScoped
{
    public VacationSettings()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }

    /// <summary>Bitmask over DayOfWeek (bit n = (DayOfWeek)n is a working day). Default Mon-Fri.</summary>
    public int WorkingDaysMask { get; set; } = 0b0111110;
    public decimal HoursPerDay { get; set; } = 8m;
    public SoleApproverFallback SoleApproverFallback { get; set; } = SoleApproverFallback.Block;
    public bool CarryOverEnabled { get; set; } = true;
    public decimal MaxCarryOverDays { get; set; } = 5m;

    public bool IsWorkingDay(DayOfWeek day) => (WorkingDaysMask & (1 << (int)day)) != 0;
}
