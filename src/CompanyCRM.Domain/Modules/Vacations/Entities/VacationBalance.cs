namespace CompanyCRM.Domain.Modules.Vacations.Entities;

public class VacationBalance : BaseEntity<Guid>, ITenantScoped
{
    public VacationBalance()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public decimal EntitledDays { get; set; }
    public decimal CarriedOverDays { get; set; }
    public decimal AdjustedDays { get; set; }
    public string? Notes { get; set; }

    public LeaveTypeDefinition? LeaveType { get; set; }
    public Employee? Employee { get; set; }
    public ICollection<VacationBalanceAdjustment> Adjustments { get; set; } = new List<VacationBalanceAdjustment>();

    public decimal GetTotalAllowanceDays() => EntitledDays + CarriedOverDays + AdjustedDays;
}

