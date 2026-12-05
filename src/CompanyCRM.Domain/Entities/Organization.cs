using CompanyCRM.Domain.Common;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Domain.Entities;

public class Organization : BaseEntity<Guid>
{
    public static readonly Guid DefaultTenantId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public Organization()
    {
        Id = Guid.NewGuid();
    }

    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? CustomDomain { get; set; }
    public bool IsCustomDomainVerified { get; set; } = false;
    public string? DomainVerificationToken { get; set; }
    public bool IsActive { get; set; } = true;
    public TenantPlanTier PlanTier { get; set; } = TenantPlanTier.Enterprise;
    public string? KeycloakOrgId { get; set; }

    public ICollection<TenantSsoConfig> SsoConfigs { get; set; } = new List<TenantSsoConfig>();
    public ICollection<WorkflowDefinition> Workflows { get; set; } = new List<WorkflowDefinition>();
}
