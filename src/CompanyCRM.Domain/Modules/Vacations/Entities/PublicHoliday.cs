namespace CompanyCRM.Domain.Modules.Vacations.Entities;

public class PublicHoliday : BaseEntity<Guid>, ITenantScoped
{
    public PublicHoliday()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public DateOnly Date { get; set; }
    public string Name { get; set; } = string.Empty;
}
