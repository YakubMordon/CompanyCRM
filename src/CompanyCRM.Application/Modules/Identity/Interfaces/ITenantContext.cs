namespace CompanyCRM.Application.Modules.Identity.Interfaces;

/// <summary>
/// Scoped accessor for the current organization/tenant context.
/// </summary>
public interface ITenantContext
{
    Guid TenantId { get; }
    string TenantSlug { get; }
    bool IsResolved { get; }

    void SetTenant(Guid tenantId, string tenantSlug);

    /// <summary>
    /// Temporarily switches the tenant context for background jobs or seeding.
    /// </summary>
    IDisposable BeginScope(Guid tenantId, string tenantSlug = "scoped");
}
