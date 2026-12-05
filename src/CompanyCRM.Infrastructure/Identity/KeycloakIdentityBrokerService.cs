using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Application.Interfaces;
using CompanyCRM.Domain.Entities;
using CompanyCRM.Domain.Enums;
using CompanyCRM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.Identity;

/// <summary>
/// Live Keycloak (Apache 2.0) Identity Broker integration using OIDC + Admin REST API
/// for SAML 2.0, Okta, and Microsoft Entra ID federation.
/// </summary>
public class KeycloakIdentityBrokerService : IIdentityBrokerService
{
    private readonly HttpClient _httpClient;
    private readonly CrmDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly ILogger<KeycloakIdentityBrokerService> _logger;

    public KeycloakIdentityBrokerService(
        HttpClient httpClient,
        CrmDbContext dbContext,
        IConfiguration configuration,
        ILogger<KeycloakIdentityBrokerService> logger)
    {
        _httpClient = httpClient;
        _dbContext = dbContext;
        _configuration = configuration;
        _logger = logger;
    }

    private string BaseUrl => (_configuration["Keycloak:Authority"]
        ?? _configuration["services:keycloak:http:0"]
        ?? "http://localhost:8080").TrimEnd('/');

    private string Realm => _configuration["Keycloak:Realm"] ?? "companycrm";
    private string ClientId => _configuration["Keycloak:ClientId"] ?? "companycrm-web";

    public async Task<bool> IsLiveBrokerAvailableAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            var resp = await _httpClient.GetAsync($"{BaseUrl}/realms/{Realm}/.well-known/openid-configuration", cts.Token);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public Task<SsoLoginInitiationDto> InitiateSsoLoginAsync(
        Guid tenantId,
        string providerAlias,
        string redirectUri,
        CancellationToken ct = default)
    {
        var state = Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant();
        var authUrl = $"{BaseUrl}/realms/{Realm}/protocol/openid-connect/auth" +
                      $"?client_id={Uri.EscapeDataString(ClientId)}" +
                      $"&response_type=code" +
                      $"&scope=openid%20profile%20email" +
                      $"&redirect_uri={Uri.EscapeDataString(redirectUri)}" +
                      $"&state={state}" +
                      $"&kc_idp_hint={Uri.EscapeDataString(providerAlias)}";

        return Task.FromResult(new SsoLoginInitiationDto(
            authUrl,
            state,
            providerAlias,
            IsSimulatedMode: false
        ));
    }

    public async Task<SsoCallbackResultDto> ExchangeCodeAsync(
        Guid tenantId,
        string providerAlias,
        string code,
        string redirectUri,
        CancellationToken ct = default)
    {
        var tokenEndpoint = $"{BaseUrl}/realms/{Realm}/protocol/openid-connect/token";
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = ClientId,
            ["code"] = code,
            ["redirect_uri"] = redirectUri
        };

        var clientSecret = _configuration["Keycloak:ClientSecret"];
        if (!string.IsNullOrWhiteSpace(clientSecret))
        {
            form["client_secret"] = clientSecret;
        }

        var response = await _httpClient.PostAsync(tokenEndpoint, new FormUrlEncodedContent(form), ct);
        if (!response.IsSuccessStatusCode)
        {
            var err = await response.Content.ReadAsStringAsync(ct);
            _logger.LogWarning("Keycloak code exchange failed: {Status} {Body}", response.StatusCode, err);
            return new SsoCallbackResultDto(false, string.Empty, string.Empty, AppRole.Employee, tenantId, false, ErrorMessage: "Keycloak token exchange failed.");
        }

        using var tokenJson = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var accessToken = tokenJson.RootElement.GetProperty("access_token").GetString() ?? string.Empty;

        // Fetch userinfo from Keycloak
        using var userInfoReq = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/realms/{Realm}/protocol/openid-connect/userinfo");
        userInfoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        var userInfoResp = await _httpClient.SendAsync(userInfoReq, ct);
        if (!userInfoResp.IsSuccessStatusCode)
        {
            return new SsoCallbackResultDto(false, string.Empty, string.Empty, AppRole.Employee, tenantId, false, ErrorMessage: "Failed to fetch userinfo from Keycloak.");
        }

        using var userJson = await JsonDocument.ParseAsync(await userInfoResp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var email = userJson.RootElement.TryGetProperty("email", out var e) ? e.GetString() ?? string.Empty : string.Empty;
        var name = userJson.RootElement.TryGetProperty("name", out var n) ? n.GetString() ?? email : email;

        return new SsoCallbackResultDto(
            true,
            email,
            name,
            AppRole.Employee,
            tenantId,
            false,
            Token: accessToken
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
            existing = new TenantSsoConfig { TenantId = tenantId, KeycloakIdpAlias = alias };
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
        existing.IsSimulatedMode = false;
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
