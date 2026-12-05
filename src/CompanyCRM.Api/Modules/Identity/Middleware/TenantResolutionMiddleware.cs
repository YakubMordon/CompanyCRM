using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Api.Modules.Identity.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantResolutionMiddleware> _logger;

    public TenantResolutionMiddleware(RequestDelegate next, ILogger<TenantResolutionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, CrmDbContext dbContext)
    {
        var ct = context.RequestAborted;

        var org = await ResolveFromJwtClaimAsync(context, dbContext, ct)
                  ?? await ResolveFromTenantIdHeaderAsync(context, dbContext, ct)
                  ?? await ResolveFromTenantSlugHeaderAsync(context, dbContext, ct)
                  ?? await ResolveFromHostHeaderAsync(context, dbContext, ct);

        if (org != null)
        {
            tenantContext.SetTenant(org.Id, org.Slug);
        }
        else
        {
            tenantContext.SetTenant(Organization.DefaultTenantId, "default");
        }

        await _next(context);
    }

    private async Task<Organization?> ResolveFromJwtClaimAsync(
        HttpContext context, CrmDbContext dbContext, CancellationToken ct)
    {
        var claimValue = context.User.FindFirst("tenant_id")?.Value;
        if (!Guid.TryParse(claimValue, out var tenantId))
        {
            return null;
        }

        var org = await FindActiveOrganizationByIdAsync(dbContext, tenantId, ct);
        if (org != null)
        {
            _logger.LogDebug("Resolved tenant {TenantSlug} ({TenantId}) from JWT claim", org.Slug, org.Id);
            return org;
        }

        _logger.LogWarning("JWT tenant_id claim {ClaimTenantId} did not match an active organization", tenantId);
        return null;
    }

    private async Task<Organization?> ResolveFromTenantIdHeaderAsync(
        HttpContext context, CrmDbContext dbContext, CancellationToken ct)
    {
        if (!context.Request.Headers.TryGetValue("X-Tenant-Id", out var headerValue) ||
            !Guid.TryParse(headerValue.FirstOrDefault(), out var tenantId))
        {
            return null;
        }

        var org = await FindActiveOrganizationByIdAsync(dbContext, tenantId, ct);
        if (org != null)
        {
            _logger.LogDebug("Resolved tenant {TenantSlug} ({TenantId}) from X-Tenant-Id header", org.Slug, org.Id);
            return org;
        }

        _logger.LogWarning("X-Tenant-Id header {HeaderTenantId} did not match an active organization", tenantId);
        return null;
    }

    private static async Task<Organization?> ResolveFromTenantSlugHeaderAsync(
        HttpContext context, CrmDbContext dbContext, CancellationToken ct)
    {
        if (!context.Request.Headers.TryGetValue("X-Tenant-Slug", out var headerValue))
        {
            return null;
        }

        var slug = headerValue.FirstOrDefault()?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug))
        {
            return null;
        }

        return await dbContext.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Slug == slug && o.IsActive, ct);
    }

    private static async Task<Organization?> ResolveFromHostHeaderAsync(
        HttpContext context, CrmDbContext dbContext, CancellationToken ct)
    {
        var host = context.Request.Host.Host?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(host) || host is "localhost" or "127.0.0.1")
        {
            return null;
        }

        return await dbContext.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.CustomDomain == host && o.IsActive, ct);
    }

    private static Task<Organization?> FindActiveOrganizationByIdAsync(
        CrmDbContext dbContext, Guid tenantId, CancellationToken ct) =>
        dbContext.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == tenantId && o.IsActive, ct);
}
