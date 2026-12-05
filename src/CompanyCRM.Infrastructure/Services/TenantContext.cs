using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;

namespace CompanyCRM.Infrastructure.Services;

public class TenantContext : ITenantContext
{
    public Guid TenantId { get; private set; } = Organization.DefaultTenantId;
    public string TenantSlug { get; private set; } = "default";
    public bool IsResolved { get; private set; }

    public void SetTenant(Guid tenantId, string tenantSlug)
    {
        TenantId = tenantId == Guid.Empty ? Organization.DefaultTenantId : tenantId;
        TenantSlug = string.IsNullOrWhiteSpace(tenantSlug) ? "default" : tenantSlug;
        IsResolved = true;
    }

    public IDisposable BeginScope(Guid tenantId, string tenantSlug = "scoped")
    {
        var previousId = TenantId;
        var previousSlug = TenantSlug;
        var previousResolved = IsResolved;

        SetTenant(tenantId, tenantSlug);
        return new TenantScope(() =>
        {
            TenantId = previousId;
            TenantSlug = previousSlug;
            IsResolved = previousResolved;
        });
    }

    private sealed class TenantScope(Action onDispose) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            onDispose();
        }
    }
}
