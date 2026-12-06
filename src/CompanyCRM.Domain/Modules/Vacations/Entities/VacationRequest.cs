namespace CompanyCRM.Domain.Modules.Vacations.Entities;

public class VacationRequest : BaseEntity<Guid>, ITenantScoped
{
    public VacationRequest()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid LeaveTypeId { get; set; }
    public bool AutoApproved { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsHalfDay { get; set; }
    public decimal TotalDays { get; set; }
    public VacationRequestStatus Status { get; set; } = VacationRequestStatus.Pending;
    public string? Reason { get; set; }
    public Guid? ReviewedByEmployeeId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewerComment { get; set; }

    public LeaveTypeDefinition? LeaveType { get; set; }
    public Employee? Employee { get; set; }
    public Employee? ReviewedByEmployee { get; set; }
}

