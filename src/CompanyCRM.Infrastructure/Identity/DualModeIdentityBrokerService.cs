using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;

namespace CompanyCRM.Infrastructure.Identity;

/// <summary>
/// Dual-mode identity broker: uses live Keycloak when reachable, otherwise falls back
/// to the deterministic in-memory simulator.
/// </summary>
public class DualModeIdentityBrokerService : IIdentityBrokerService
{
    private readonly KeycloakIdentityBrokerService _keycloak;
    private readonly SimulatedIdentityBrokerService _simulator;

    public DualModeIdentityBrokerService(
        KeycloakIdentityBrokerService keycloak,
        SimulatedIdentityBrokerService simulator)
    {
        _keycloak = keycloak;
        _simulator = simulator;
    }

    public Task<bool> IsLiveBrokerAvailableAsync(CancellationToken ct = default)
        => _keycloak.IsLiveBrokerAvailableAsync(ct);

    public async Task<SsoLoginInitiationDto> InitiateSsoLoginAsync(
        Guid tenantId,
        string providerAlias,
        string redirectUri,
        CancellationToken ct = default)
    {
        if (await _keycloak.IsLiveBrokerAvailableAsync(ct))
        {
            return await _keycloak.InitiateSsoLoginAsync(tenantId, providerAlias, redirectUri, ct);
        }

        return await _simulator.InitiateSsoLoginAsync(tenantId, providerAlias, redirectUri, ct);
    }

    public async Task<SsoCallbackResultDto> ExchangeCodeAsync(
        Guid tenantId,
        string providerAlias,
        string code,
        string redirectUri,
        CancellationToken ct = default)
    {
        if (!code.StartsWith("sim_", StringComparison.OrdinalIgnoreCase) &&
            await _keycloak.IsLiveBrokerAvailableAsync(ct))
        {
            return await _keycloak.ExchangeCodeAsync(tenantId, providerAlias, code, redirectUri, ct);
        }

        return await _simulator.ExchangeCodeAsync(tenantId, providerAlias, code, redirectUri, ct);
    }

    public async Task<TenantSsoConfigDto> UpsertIdentityProviderAsync(
        Guid tenantId,
        UpsertTenantSsoConfigRequest request,
        CancellationToken ct = default)
    {
        if (await _keycloak.IsLiveBrokerAvailableAsync(ct))
        {
            return await _keycloak.UpsertIdentityProviderAsync(tenantId, request, ct);
        }

        return await _simulator.UpsertIdentityProviderAsync(tenantId, request, ct);
    }
}
