using CompanyCRM.Api.Services;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Api.Controllers;

[ApiController]
[Route("api/sso")]
public class SsoController : ControllerBase
{
    private readonly CrmDbContext _dbContext;
    private readonly ITenantContext _tenantContext;
    private readonly IIdentityBrokerService _identityBroker;
    private readonly ITokenService _tokenService;

    public SsoController(
        CrmDbContext dbContext,
        ITenantContext tenantContext,
        IIdentityBrokerService identityBroker,
        ITokenService tokenService)
    {
        _dbContext = dbContext;
        _tenantContext = tenantContext;
        _identityBroker = identityBroker;
        _tokenService = tokenService;
    }

    [HttpGet("status")]
    [AllowAnonymous]
    public async Task<ActionResult<object>> GetBrokerStatus(CancellationToken ct)
    {
        var live = await _identityBroker.IsLiveBrokerAvailableAsync(ct);
        return Ok(new
        {
            keyCloakLive = live,
            mode = live ? "Keycloak" : "Simulated"
        });
    }

    [HttpGet("providers")]
    [AllowAnonymous]
    public async Task<ActionResult<IReadOnlyList<TenantSsoConfigDto>>> GetProviders([FromQuery] string? tenantSlug, CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        if (!string.IsNullOrWhiteSpace(tenantSlug))
        {
            var org = await _dbContext.Organizations.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Slug == tenantSlug.Trim().ToLowerInvariant(), ct);
            if (org != null) tenantId = org.Id;
        }

        var configs = await _dbContext.TenantSsoConfigs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .OrderBy(c => c.DisplayName)
            .Select(c => new TenantSsoConfigDto(
                c.Id, c.TenantId, c.ProviderType, c.DisplayName, c.KeycloakIdpAlias,
                c.AuthorityOrEntityId, c.ClientId, c.MetadataUrl, c.AutoProvisionUsers,
                c.DefaultProvisionedRole, c.IsEnabled, c.IsSimulatedMode))
            .ToListAsync(ct);

        return Ok(configs);
    }

    [HttpPut("config")]
    [Authorize(Policy = "HigherManagement")]
    public async Task<ActionResult<TenantSsoConfigDto>> UpsertConfig([FromBody] UpsertTenantSsoConfigRequest request, CancellationToken ct)
    {
        var result = await _identityBroker.UpsertIdentityProviderAsync(_tenantContext.TenantId, request, ct);
        return Ok(result);
    }

    [HttpPost("initiate")]
    [AllowAnonymous]
    public async Task<ActionResult<SsoLoginInitiationDto>> Initiate([FromBody] SsoInitiateRequest request, CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        if (!string.IsNullOrWhiteSpace(request.TenantSlug))
        {
            var org = await _dbContext.Organizations.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Slug == request.TenantSlug.Trim().ToLowerInvariant(), ct);
            if (org != null) tenantId = org.Id;
        }

        var initiation = await _identityBroker.InitiateSsoLoginAsync(tenantId, request.ProviderAlias, request.RedirectUri, ct);
        return Ok(initiation);
    }

    [HttpPost("callback")]
    [AllowAnonymous]
    public async Task<ActionResult<SsoCallbackResultDto>> Callback([FromBody] SsoCallbackRequest request, CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        if (!string.IsNullOrWhiteSpace(request.TenantSlug))
        {
            var org = await _dbContext.Organizations.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Slug == request.TenantSlug.Trim().ToLowerInvariant(), ct);
            if (org != null) tenantId = org.Id;
        }

        var result = await _identityBroker.ExchangeCodeAsync(tenantId, request.ProviderAlias, request.Code, request.RedirectUri, ct);
        if (!result.Success)
        {
            return Unauthorized(result);
        }

        var email = string.IsNullOrWhiteSpace(request.SimulatedEmail) ? result.Email : request.SimulatedEmail.Trim().ToLowerInvariant();
        var fullName = string.IsNullOrWhiteSpace(request.SimulatedFullName) ? result.FullName : request.SimulatedFullName.Trim();

        using var _ = _tenantContext.BeginScope(tenantId);
        var employee = await _dbContext.Employees
            .FirstOrDefaultAsync(e => e.Email.ToLower() == email.ToLower(), ct);

        var provisioned = false;
        if (employee == null)
        {
            employee = new Employee
            {
                TenantId = tenantId,
                Email = email,
                FullName = fullName,
                Department = "Enterprise SSO",
                JobTitle = "SSO Member",
                Role = result.Role
            };
            _dbContext.Employees.Add(employee);
            await _dbContext.SaveChangesAsync(ct);
            provisioned = true;
        }

        var (token, expiresAt) = _tokenService.GenerateToken(employee);
        var userDto = new CurrentUserDto(
            employee.Id,
            employee.FullName,
            employee.Email,
            employee.AvatarUrl,
            employee.Department,
            employee.JobTitle,
            employee.SeniorityRank,
            employee.Role,
            Array.Empty<string>(),
            employee.LayoutPreferencesJson
        );

        return Ok(result with
        {
            Email = employee.Email,
            FullName = employee.FullName,
            Role = employee.Role,
            ProvisionedNewUser = provisioned,
            Token = token,
            ExpiresAt = expiresAt,
            User = userDto
        });
    }
}
