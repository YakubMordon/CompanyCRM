using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Identity;

/// <summary>
/// Deterministic in-memory OIDC/SAML 2.0 simulator used when Keycloak is not running
/// (e.g. standalone local dev or integration tests).
/// </summary>
public class SimulatedIdentityBrokerService : IIdentityBrokerService
{
    private readonly CrmDbContext _dbContext;

    public SimulatedIdentityBrokerService(CrmDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> IsLiveBrokerAvailableAsync(CancellationToken ct = default)
        => Task.FromResult(false);

    public Task<SsoLoginInitiationDto> InitiateSsoLoginAsync(
        Guid tenantId,
        string providerAlias,
        string redirectUri,
        CancellationToken ct = default)
    {
        var state = Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant();
        var sep = redirectUri.Contains('?') ? "&" : "?";
        var simulatedCode = $"sim_{providerAlias}_{tenantId:N}";
        var authUrl = $"{redirectUri}{sep}code={Uri.EscapeDataString(simulatedCode)}&state={state}&provider={Uri.EscapeDataString(providerAlias)}&simulated=true";

        return Task.FromResult(new SsoLoginInitiationDto(
            authUrl,
            state,
            providerAlias,
            IsSimulatedMode: true
        ));
    }

    public async Task<SsoCallbackResultDto> ExchangeCodeAsync(
        Guid tenantId,
        string providerAlias,
        string code,
        string redirectUri,
        CancellationToken ct = default)
    {
        var config = await _dbContext.TenantSsoConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.KeycloakIdpAlias == providerAlias && c.IsEnabled, ct);

        if (config == null)
        {
            return new SsoCallbackResultDto(
                false,
                string.Empty,
                string.Empty,
                AppRole.Employee,
                tenantId,
                false,
                ErrorMessage: $"SSO provider '{providerAlias}' is not configured or enabled for this tenant.");
        }

        if (string.IsNullOrWhiteSpace(code) || !code.StartsWith("sim_", StringComparison.OrdinalIgnoreCase))
        {
            return new SsoCallbackResultDto(
                false,
                string.Empty,
                string.Empty,
                AppRole.Employee,
                tenantId,
                false,
                ErrorMessage: "Invalid simulated authorization code.");
        }

        var email = $"sso.{providerAlias}@tenant-{tenantId.ToString("N")[..6]}.local";
        var fullName = $"SSO User ({config.DisplayName})";

        return new SsoCallbackResultDto(
            true,
            email,
            fullName,
            config.DefaultProvisionedRole,
            tenantId,
            ProvisionedNewUser: false
        );
    }

    public async Task<TenantSsoConfigDto> UpsertIdentityProviderAsync(
        Guid tenantId,
        UpsertTenantSsoConfigRequest request,
        CancellationToken ct = default)
    {
        var alias = request.KeycloakIdpAlias.Trim().ToLowerInvariant();
        var existing = await _dbContext.TenantSsoConfigs
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.TenantId == tenantId && c.KeycloakIdpAlias == alias, ct);

        if (existing == null)
        {
            existing = new TenantSsoConfig
            {
                TenantId = tenantId,
                KeycloakIdpAlias = alias
            };
            _dbContext.TenantSsoConfigs.Add(existing);
        }

        existing.ProviderType = request.ProviderType;
        existing.DisplayName = request.DisplayName.Trim();
        existing.AuthorityOrEntityId = request.AuthorityOrEntityId;
        existing.ClientId = request.ClientId;
        existing.ClientSecret = request.ClientSecret;
        existing.MetadataUrl = request.MetadataUrl;
        existing.SamlCertificatePem = request.SamlCertificatePem;
        existing.AutoProvisionUsers = request.AutoProvisionUsers;
        existing.DefaultProvisionedRole = request.DefaultProvisionedRole;
        existing.IsEnabled = request.IsEnabled;
        existing.IsSimulatedMode = true;
        existing.UpdatedAt = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(ct);

        return new TenantSsoConfigDto(
            existing.Id,
            existing.TenantId,
            existing.ProviderType,
            existing.DisplayName,
            existing.KeycloakIdpAlias,
            existing.AuthorityOrEntityId,
            existing.ClientId,
            existing.MetadataUrl,
            existing.AutoProvisionUsers,
            existing.DefaultProvisionedRole,
            existing.IsEnabled,
            existing.IsSimulatedMode
        );
    }
}
