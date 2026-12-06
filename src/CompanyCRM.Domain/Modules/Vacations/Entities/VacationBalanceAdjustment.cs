namespace CompanyCRM.Domain.Modules.Vacations.Entities;

public class VacationBalanceAdjustment : BaseEntity<Guid>, ITenantScoped
{
    public VacationBalanceAdjustment()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid VacationBalanceId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public int Year { get; set; }
    public VacationAdjustmentType AdjustmentType { get; set; }
    public decimal DeltaDays { get; set; }
    public decimal PreviousTotalDays { get; set; }
    public decimal NewTotalDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid ChangedByEmployeeId { get; set; }
    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;

    public VacationBalance? VacationBalance { get; set; }
    public Employee? Employee { get; set; }
    public Employee? ChangedByEmployee { get; set; }
}

