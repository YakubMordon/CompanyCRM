import { apiClient } from '@/shared/api/apiClient';

export interface OrganizationDto {
  id: string;
  name: string;
  slug: string;
  customDomain?: string;
  isCustomDomainVerified: boolean;
  domainVerificationToken?: string;
  isActive: boolean;
  planTier: string;
  createdAt: string;
}

export interface TenantSsoConfigDto {
  id: string;
  tenantId: string;
  providerType: string;
  displayName: string;
  keycloakIdpAlias: string;
  authorityOrEntityId?: string;
  clientId?: string;
  metadataUrl?: string;
  autoProvisionUsers: boolean;
  defaultProvisionedRole: string;
  isEnabled: boolean;
  isSimulatedMode: boolean;
}

export interface WorkflowStateDto {
  id: string;
  key: string;
  name: string;
  colorHex: string;
  sortOrder: number;
  mappedCoreStatus: string;
  isInitial: boolean;
  isTerminal: boolean;
  requiresReview: boolean;
}

export interface WorkflowTransitionDto {
  id: string;
  fromStateId: string;
  toStateId: string;
  name: string;
  allowedRoles: string[];
  requireComment: boolean;
}

export interface WorkflowDefinitionDto {
  id: string;
  tenantId: string;
  projectId?: string;
  name: string;
  description?: string;
  isDefault: boolean;
  states: WorkflowStateDto[];
  transitions: WorkflowTransitionDto[];
}

export const enterpriseApi = {
  // Tenants
  getTenants: () => apiClient<OrganizationDto[]>({ url: '/tenants', method: 'GET' }).then(r => r.data),
  getCurrentTenant: () => apiClient<OrganizationDto>({ url: '/tenants/current', method: 'GET' }).then(r => r.data),
  createTenant: (data: { name: string; slug: string; customDomain?: string }) =>
    apiClient<OrganizationDto>({ url: '/tenants', method: 'POST', data }).then(r => r.data),
  verifyDomain: (id: string) =>
    apiClient<{ isVerified: boolean; message: string }>({ url: `/tenants/${id}/verify-domain`, method: 'POST' }).then(r => r.data),

  // SSO
  getSsoStatus: () => apiClient<{ keyCloakLive: boolean; mode: string }>({ url: '/sso/status', method: 'GET' }).then(r => r.data),
  getSsoProviders: (tenantSlug?: string) =>
    apiClient<TenantSsoConfigDto[]>({ url: '/sso/providers', method: 'GET', params: { tenantSlug } }).then(r => r.data),
  upsertSsoConfig: (data: any) =>
    apiClient<TenantSsoConfigDto>({ url: '/sso/config', method: 'PUT', data }).then(r => r.data),
  initiateSso: (data: { tenantSlug: string; providerAlias: string; redirectUri: string }) =>
    apiClient<{ authorizationUrl: string; isSimulatedMode: boolean }>({ url: '/sso/initiate', method: 'POST', data }).then(r => r.data),

  // Workflows
  getEffectiveWorkflow: (projectId?: string) =>
    apiClient<WorkflowDefinitionDto>({ url: '/workflows/effective', method: 'GET', params: { projectId } }).then(r => r.data),
  saveWorkflow: (data: any) =>
    apiClient<WorkflowDefinitionDto>({ url: '/workflows', method: 'POST', data }).then(r => r.data),
};
