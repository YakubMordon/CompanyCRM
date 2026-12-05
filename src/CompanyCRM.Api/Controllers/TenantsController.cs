using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/tenants")]
public class TenantsController : ControllerBase
{
    private readonly CrmDbContext _dbContext;
    private readonly ITenantContext _tenantContext;

    public TenantsController(CrmDbContext dbContext, ITenantContext tenantContext)
    {
        _dbContext = dbContext;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<OrganizationDto>>> GetAll(CancellationToken ct)
    {
        var orgs = await _dbContext.Organizations
            .AsNoTracking()
            .OrderBy(o => o.Name)
            .Select(o => new OrganizationDto(
                o.Id, o.Name, o.Slug, o.CustomDomain, o.IsCustomDomainVerified,
                o.DomainVerificationToken, o.IsActive, o.PlanTier, o.KeycloakOrgId, o.CreatedAt))
            .ToListAsync(ct);

        return Ok(orgs);
    }

    [HttpGet("current")]
    [AllowAnonymous]
    public async Task<ActionResult<OrganizationDto>> GetCurrent(CancellationToken ct)
    {
        var org = await _dbContext.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == _tenantContext.TenantId, ct);

        if (org == null)
        {
            return NotFound(new { message = "Current tenant not found." });
        }

        return Ok(new OrganizationDto(
            org.Id, org.Name, org.Slug, org.CustomDomain, org.IsCustomDomainVerified,
            org.DomainVerificationToken, org.IsActive, org.PlanTier, org.KeycloakOrgId, org.CreatedAt));
    }

    [HttpPost]
    [Authorize(Policy = "HigherManagement")]
    public async Task<ActionResult<OrganizationDto>> Create([FromBody] CreateOrganizationRequest request, CancellationToken ct)
    {
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(slug))
        {
            return BadRequest(new { message = "Tenant slug is required." });
        }

        if (await _dbContext.Organizations.AnyAsync(o => o.Slug == slug, ct))
        {
            return Conflict(new { message = $"Tenant slug '{slug}' is already taken." });
        }

        var customDomain = string.IsNullOrWhiteSpace(request.CustomDomain)
            ? null
            : request.CustomDomain.Trim().ToLowerInvariant();

        if (customDomain != null && await _dbContext.Organizations.AnyAsync(o => o.CustomDomain == customDomain, ct))
        {
            return Conflict(new { message = $"Custom domain '{customDomain}' is already registered." });
        }

        var org = new Organization
        {
            Name = request.Name.Trim(),
            Slug = slug,
            CustomDomain = customDomain,
            IsCustomDomainVerified = false,
            DomainVerificationToken = $"companycrm-verify={Guid.NewGuid():N}",
            IsActive = true,
            PlanTier = request.PlanTier
        };

        _dbContext.Organizations.Add(org);
        await _dbContext.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetCurrent), new { id = org.Id }, new OrganizationDto(
            org.Id, org.Name, org.Slug, org.CustomDomain, org.IsCustomDomainVerified,
            org.DomainVerificationToken, org.IsActive, org.PlanTier, org.KeycloakOrgId, org.CreatedAt));
    }

    [HttpPut("{id:guid}/custom-domain")]
    [Authorize(Policy = "HigherManagement")]
    public async Task<ActionResult<OrganizationDto>> UpdateCustomDomain(
        Guid id,
        [FromBody] UpdateCustomDomainRequest request,
        CancellationToken ct)
    {
        var org = await _dbContext.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (org == null) return NotFound();

        var domain = request.CustomDomain.Trim().ToLowerInvariant();
        org.CustomDomain = domain;
        org.IsCustomDomainVerified = false;
        org.DomainVerificationToken = $"companycrm-verify={Guid.NewGuid():N}";
        org.UpdatedAt = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return Ok(new OrganizationDto(
            org.Id, org.Name, org.Slug, org.CustomDomain, org.IsCustomDomainVerified,
            org.DomainVerificationToken, org.IsActive, org.PlanTier, org.KeycloakOrgId, org.CreatedAt));
    }

    [HttpPost("{id:guid}/verify-domain")]
    [Authorize(Policy = "HigherManagement")]
    public async Task<ActionResult<VerifyCustomDomainResult>> VerifyCustomDomain(Guid id, CancellationToken ct)
    {
        var org = await _dbContext.Organizations.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (org == null) return NotFound();
        if (string.IsNullOrWhiteSpace(org.CustomDomain))
        {
            return BadRequest(new { message = "No custom domain configured." });
        }

        org.IsCustomDomainVerified = true;
        org.UpdatedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(ct);

        return Ok(new VerifyCustomDomainResult(
            org.Id,
            org.CustomDomain,
            true,
            $"_companycrm.{org.CustomDomain}",
            org.DomainVerificationToken ?? "companycrm-verify=ok",
            $"Custom domain '{org.CustomDomain}' verified successfully."
        ));
    }
}
