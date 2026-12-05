import React, { useEffect, useState } from 'react';
import {
  Box,
  Typography,
  Tabs,
  Tab,
  Paper,
  Stack,
  TextField,
  Button,
  Chip,
  Alert,
  MenuItem,
  Divider,
} from '@mui/material';
import { enterpriseApi, OrganizationDto, TenantSsoConfigDto, WorkflowDefinitionDto } from '@/modules/identity/api/enterpriseApi';

export const EnterpriseSettingsPage: React.FC = () => {
  const [tab, setTab] = useState(0);
  const [tenants, setTenants] = useState<OrganizationDto[]>([]);
  const [ssoStatus, setSsoStatus] = useState<{ keyCloakLive: boolean; mode: string } | null>(null);
  const [providers, setProviders] = useState<TenantSsoConfigDto[]>([]);
  const [workflow, setWorkflow] = useState<WorkflowDefinitionDto | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const [newOrgName, setNewOrgName] = useState('');
  const [newOrgSlug, setNewOrgSlug] = useState('');
  const [newOrgDomain, setNewOrgDomain] = useState('');

  const [newStateName, setNewStateName] = useState('');
  const [newStateCoreStatus, setNewStateCoreStatus] = useState('InProgress');

  const loadAll = async () => {
    try {
      const [t, s, p, w] = await Promise.all([
        enterpriseApi.getTenants(),
        enterpriseApi.getSsoStatus(),
        enterpriseApi.getSsoProviders(),
        enterpriseApi.getEffectiveWorkflow(),
      ]);
      setTenants(t);
      setSsoStatus(s);
      setProviders(p);
      setWorkflow(w);
    } catch (err: any) {
      setMessage(err?.message || 'Failed to load enterprise settings');
    }
  };

  useEffect(() => {
    loadAll();
  }, []);

  const handleCreateTenant = async () => {
    if (!newOrgName || !newOrgSlug) return;
    await enterpriseApi.createTenant({
      name: newOrgName,
      slug: newOrgSlug,
      customDomain: newOrgDomain || undefined,
    });
    setNewOrgName('');
    setNewOrgSlug('');
    setNewOrgDomain('');
    setMessage('Organization created.');
    await loadAll();
  };

  const handleAddWorkflowState = async () => {
    if (!workflow || !newStateName.trim()) return;
    const key = newStateName.trim().toLowerCase().replace(/\s+/g, '_');
    const updatedStates = [
      ...workflow.states.map(s => ({
        id: s.id,
        key: s.key,
        name: s.name,
        colorHex: s.colorHex,
        sortOrder: s.sortOrder,
        mappedCoreStatus: s.mappedCoreStatus,
        isInitial: s.isInitial,
        isTerminal: s.isTerminal,
        requiresReview: s.requiresReview,
      })),
      {
        id: null,
        key,
        name: newStateName.trim(),
        colorHex: '#06b6d4',
        sortOrder: workflow.states.length + 1,
        mappedCoreStatus: newStateCoreStatus,
        isInitial: false,
        isTerminal: false,
        requiresReview: false,
      },
    ];

    const saved = await enterpriseApi.saveWorkflow({
      id: workflow.id,
      projectId: workflow.projectId,
      name: workflow.name,
      description: workflow.description,
      isDefault: workflow.isDefault,
      states: updatedStates,
      transitions: workflow.transitions.map(t => ({
        fromStateKey: workflow.states.find(s => s.id === t.fromStateId)?.key || '',
        toStateKey: workflow.states.find(s => s.id === t.toStateId)?.key || '',
        name: t.name,
        allowedRoles: t.allowedRoles,
        requireComment: t.requireComment,
      })),
    });
    setWorkflow(saved);
    setNewStateName('');
    setMessage(`Added workflow state "${saved.states[saved.states.length - 1]?.name}".`);
  };

  return (
    <Box sx={{ p: 3 }}>
      <Typography variant="h4" fontWeight={700} gutterBottom>
        Enterprise Multi-Tenant &amp; Identity Settings
      </Typography>
      {message && (
        <Alert severity="info" sx={{ mb: 2 }} onClose={() => setMessage(null)}>
          {message}
        </Alert>
      )}

      <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ mb: 3 }}>
        <Tab label="Organizations & Custom Domains" />
        <Tab label="Enterprise SSO (Keycloak / SAML / Okta)" />
        <Tab label="Workflow State Machine Builder" />
      </Tabs>

      {tab === 0 && (
        <Paper sx={{ p: 3 }}>
          <Typography variant="h6" gutterBottom>
            Create Organization
          </Typography>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 3 }}>
            <TextField label="Organization Name" value={newOrgName} onChange={e => setNewOrgName(e.target.value)} size="small" />
            <TextField label="Slug (e.g. acme)" value={newOrgSlug} onChange={e => setNewOrgSlug(e.target.value)} size="small" />
            <TextField label="Custom Domain (optional)" value={newOrgDomain} onChange={e => setNewOrgDomain(e.target.value)} size="small" />
            <Button variant="contained" onClick={handleCreateTenant}>Create</Button>
          </Stack>
          <Divider sx={{ my: 2 }} />
          <Stack spacing={1.5}>
            {tenants.map(t => (
              <Paper key={t.id} variant="outlined" sx={{ p: 2, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <Box>
                  <Typography fontWeight={600}>{t.name} ({t.slug})</Typography>
                  <Typography variant="body2" color="text.secondary">
                    Domain: {t.customDomain || 'None'}
                  </Typography>
                </Box>
                <Stack direction="row" spacing={1}>
                  <Chip label={t.planTier} size="small" color="primary" />
                  <Chip label={t.isCustomDomainVerified ? 'Domain Verified' : 'Pending DNS'} size="small" color={t.isCustomDomainVerified ? 'success' : 'warning'} />
                </Stack>
              </Paper>
            ))}
          </Stack>
        </Paper>
      )}

      {tab === 1 && (
        <Paper sx={{ p: 3 }}>
          <Stack direction="row" spacing={2} alignItems="center" sx={{ mb: 2 }}>
            <Typography variant="h6">Identity Broker Mode:</Typography>
            <Chip
              label={ssoStatus ? `${ssoStatus.mode} (${ssoStatus.keyCloakLive ? 'Live' : 'Simulator Fallback'})` : 'Loading...'}
              color={ssoStatus?.keyCloakLive ? 'success' : 'info'}
            />
          </Stack>
          <Stack spacing={1.5}>
            {providers.map(p => (
              <Paper key={p.id} variant="outlined" sx={{ p: 2, display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <Box>
                  <Typography fontWeight={600}>{p.displayName}</Typography>
                  <Typography variant="body2" color="text.secondary">
                    Provider: {p.providerType} · Alias: {p.keycloakIdpAlias}
                  </Typography>
                </Box>
                <Chip label={p.isEnabled ? 'Enabled' : 'Disabled'} color={p.isEnabled ? 'success' : 'default'} size="small" />
              </Paper>
            ))}
          </Stack>
        </Paper>
      )}

      {tab === 2 && workflow && (
        <Paper sx={{ p: 3 }}>
          <Typography variant="h6" gutterBottom>
            {workflow.name}
          </Typography>
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 3 }}>
            <TextField label="New State Name" value={newStateName} onChange={e => setNewStateName(e.target.value)} size="small" />
            <TextField
              select
              label="Core Status Mapping"
              value={newStateCoreStatus}
              onChange={e => setNewStateCoreStatus(e.target.value)}
              size="small"
              sx={{ minWidth: 180 }}
            >
              {['Backlog', 'Todo', 'InProgress', 'InVerify', 'Done'].map(s => (
                <MenuItem key={s} value={s}>{s}</MenuItem>
              ))}
            </TextField>
            <Button variant="contained" onClick={handleAddWorkflowState}>Add State</Button>
          </Stack>
          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
            {workflow.states.map(s => (
              <Chip
                key={s.id}
                label={`${s.sortOrder}. ${s.name} (${s.mappedCoreStatus})`}
                sx={{ borderColor: s.colorHex, borderWidth: 2, borderStyle: 'solid' }}
                variant="outlined"
              />
            ))}
          </Stack>
        </Paper>
      )}
    </Box>
  );
};
