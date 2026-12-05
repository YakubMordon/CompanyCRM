namespace CompanyCRM.Domain.Shared.Common;

/// <summary>
/// Marker interface for entities that are isolated per organization/tenant.
/// </summary>
public interface ITenantScoped
{
    Guid TenantId { get; set; }
}
