using CompanyCRM.Application.DTOs;

namespace CompanyCRM.Application.Interfaces;

/// <summary>
/// Abstraction over Enterprise SSO Identity Brokering (Keycloak in production/Aspire, or built-in simulator).
/// </summary>
public interface IIdentityBrokerService
{
    Task<bool> IsLiveBrokerAvailableAsync(CancellationToken ct = default);

    Task<SsoLoginInitiationDto> InitiateSsoLoginAsync(
        Guid tenantId,
        string providerAlias,
        string redirectUri,
        CancellationToken ct = default);

    Task<SsoCallbackResultDto> ExchangeCodeAsync(
        Guid tenantId,
        string providerAlias,
        string code,
        string redirectUri,
        CancellationToken ct = default);

    Task<TenantSsoConfigDto> UpsertIdentityProviderAsync(
        Guid tenantId,
        UpsertTenantSsoConfigRequest request,
        CancellationToken ct = default);
}
