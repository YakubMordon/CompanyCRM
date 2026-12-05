using CompanyCRM.Domain.Common;
using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Domain.Entities;

public class TenantSsoConfig : BaseEntity<Guid>, ITenantScoped
{
    public TenantSsoConfig()
    {
        Id = Guid.NewGuid();
    }

    public Guid TenantId { get; set; }
    public Organization? Organization { get; set; }

    public SsoProviderType ProviderType { get; set; } = SsoProviderType.Oidc;
    public string DisplayName { get; set; } = string.Empty;
    public string KeycloakIdpAlias { get; set; } = string.Empty;
    public string? AuthorityOrEntityId { get; set; }
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? MetadataUrl { get; set; }
    public string? SamlCertificatePem { get; set; }
    public bool AutoProvisionUsers { get; set; } = true;
    public AppRole DefaultProvisionedRole { get; set; } = AppRole.Employee;
    public bool IsEnabled { get; set; } = true;
    public bool IsSimulatedMode { get; set; } = true;
}
