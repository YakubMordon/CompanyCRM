using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Api.Middleware;

public class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext, CrmDbContext dbContext)
    {
        // 1. Authenticated JWT claim takes highest priority
        var claimTenantId = context.User.FindFirst("tenant_id")?.Value;
        if (Guid.TryParse(claimTenantId, out var parsedClaimTenantId))
        {
            var org = await dbContext.Organizations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == parsedClaimTenantId && o.IsActive);

            if (org != null)
            {
                tenantContext.SetTenant(org.Id, org.Slug);
                await _next(context);
                return;
            }
        }

        // 2. Explicit header (X-Tenant-Id or X-Tenant-Slug)
        if (context.Request.Headers.TryGetValue("X-Tenant-Id", out var headerId) &&
            Guid.TryParse(headerId.FirstOrDefault(), out var parsedHeaderId))
        {
            var org = await dbContext.Organizations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == parsedHeaderId && o.IsActive);

            if (org != null)
            {
                tenantContext.SetTenant(org.Id, org.Slug);
                await _next(context);
                return;
            }
        }

        if (context.Request.Headers.TryGetValue("X-Tenant-Slug", out var headerSlug) &&
            !string.IsNullOrWhiteSpace(headerSlug.FirstOrDefault()))
        {
            var slug = headerSlug.First()!.Trim().ToLowerInvariant();
            var org = await dbContext.Organizations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Slug == slug && o.IsActive);

            if (org != null)
            {
                tenantContext.SetTenant(org.Id, org.Slug);
                await _next(context);
                return;
            }
        }

        // 3. Custom domain or subdomain resolution from Host header
        var host = context.Request.Host.Host?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(host) && host != "localhost" && host != "127.0.0.1")
        {
            var org = await dbContext.Organizations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.CustomDomain == host && o.IsActive);

            if (org != null)
            {
                tenantContext.SetTenant(org.Id, org.Slug);
                await _next(context);
                return;
            }
        }

        // 4. Default organization fallback
        tenantContext.SetTenant(Organization.DefaultTenantId, "default");
        await _next(context);
    }
}
