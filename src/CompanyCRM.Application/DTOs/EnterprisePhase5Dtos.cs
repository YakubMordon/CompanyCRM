using CompanyCRM.Domain.Enums;

namespace CompanyCRM.Application.DTOs;

// ── Organization & Multi-Tenancy ──
public record OrganizationDto(
    Guid Id,
    string Name,
    string Slug,
    string? CustomDomain,
    bool IsCustomDomainVerified,
    string? DomainVerificationToken,
    bool IsActive,
    TenantPlanTier PlanTier,
    string? KeycloakOrgId,
    DateTimeOffset CreatedAt
);

public record CreateOrganizationRequest(
    string Name,
    string Slug,
    string? CustomDomain,
    TenantPlanTier PlanTier = TenantPlanTier.Enterprise
);

public record UpdateCustomDomainRequest(string CustomDomain);

public record VerifyCustomDomainResult(
    Guid OrganizationId,
    string CustomDomain,
    bool IsVerified,
    string VerificationRecordName,
    string ExpectedTxtValue,
    string Message
);

// ── Enterprise SSO (Keycloak / SAML 2.0 / Okta / Entra ID) ──
public record TenantSsoConfigDto(
    Guid Id,
    Guid TenantId,
    SsoProviderType ProviderType,
    string DisplayName,
    string KeycloakIdpAlias,
    string? AuthorityOrEntityId,
    string? ClientId,
    string? MetadataUrl,
    bool AutoProvisionUsers,
    AppRole DefaultProvisionedRole,
    bool IsEnabled,
    bool IsSimulatedMode
);

public record UpsertTenantSsoConfigRequest(
    SsoProviderType ProviderType,
    string DisplayName,
    string KeycloakIdpAlias,
    string? AuthorityOrEntityId,
    string? ClientId,
    string? ClientSecret,
    string? MetadataUrl,
    string? SamlCertificatePem,
    bool AutoProvisionUsers = true,
    AppRole DefaultProvisionedRole = AppRole.Employee,
    bool IsEnabled = true
);

public record SsoLoginInitiationDto(
    string AuthorizationUrl,
    string State,
    string ProviderAlias,
    bool IsSimulatedMode
);

public record SsoInitiateRequest(
    string TenantSlug,
    string ProviderAlias,
    string RedirectUri
);

public record SsoCallbackRequest(
    string TenantSlug,
    string ProviderAlias,
    string Code,
    string RedirectUri,
    string? SimulatedEmail = null,
    string? SimulatedFullName = null
);

public record SsoCallbackResultDto(
    bool Success,
    string Email,
    string FullName,
    AppRole Role,
    Guid TenantId,
    bool ProvisionedNewUser,
    string? Token = null,
    DateTimeOffset? ExpiresAt = null,
    CurrentUserDto? User = null,
    string? ErrorMessage = null
);

// ── Customizable Workflow State Machine ──
public record WorkflowStateDto(
    Guid Id,
    string Key,
    string Name,
    string ColorHex,
    int SortOrder,
    WorkItemStatus MappedCoreStatus,
    bool IsInitial,
    bool IsTerminal,
    bool RequiresReview
);

public record WorkflowTransitionDto(
    Guid Id,
    Guid FromStateId,
    Guid ToStateId,
    string Name,
    IReadOnlyList<AppRole> AllowedRoles,
    bool RequireComment
);

public record WorkflowDefinitionDto(
    Guid Id,
    Guid TenantId,
    Guid? ProjectId,
    string Name,
    string? Description,
    bool IsDefault,
    IReadOnlyList<WorkflowStateDto> States,
    IReadOnlyList<WorkflowTransitionDto> Transitions
);

public record SaveWorkflowStateInput(
    Guid? Id,
    string Key,
    string Name,
    string ColorHex,
    int SortOrder,
    WorkItemStatus MappedCoreStatus,
    bool IsInitial,
    bool IsTerminal,
    bool RequiresReview
);

public record SaveWorkflowTransitionInput(
    string FromStateKey,
    string ToStateKey,
    string Name,
    IReadOnlyList<AppRole> AllowedRoles,
    bool RequireComment
);

public record SaveWorkflowDefinitionRequest(
    Guid? Id,
    Guid? ProjectId,
    string Name,
    string? Description,
    bool IsDefault,
    IReadOnlyList<SaveWorkflowStateInput> States,
    IReadOnlyList<SaveWorkflowTransitionInput> Transitions
);

public record WorkflowTransitionWorkItemRequest(
    Guid TargetStateId,
    string? Comment = null
);
