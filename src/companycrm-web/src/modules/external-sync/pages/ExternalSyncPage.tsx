import React from 'react';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import { useProject } from '@/shared/contexts/ProjectContext';
import { ExternalConfigCard } from '@/modules/external-sync/components/ExternalConfigCard';
import { ChatWebhookConfigCard } from '@/modules/external-sync/components/ChatWebhookConfigCard';
import { SyncLogFeed } from '@/modules/external-sync/components/SyncLogFeed';
import { ConflictResolver } from '@/modules/external-sync/components/ConflictResolver';

export const ExternalSyncPage: React.FC = () => {
  const { activeProject } = useProject();

  if (!activeProject) {
    return (
      <Box sx={{ p: 4, textAlign: 'center' }}>
        <Typography variant="h6" color="text.secondary">
          Please select a project to configure external issue tracker sync.
        </Typography>
      </Box>
    );
  }

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Box>
        <Typography variant="h5" sx={{ fontWeight: 700 }}>
          External Synchronization & Conflict Deduplication
        </Typography>
        <Typography variant="body2" color="text.secondary">
          Two-way Azure DevOps, Jira, and GitHub sync with SHA-256 loop prevention and token similarity deduplication.
        </Typography>
      </Box>

      {/* Provider Configuration */}
      <ExternalConfigCard projectId={activeProject.id} />

      {/* Slack & Microsoft Teams Alerts */}
      <ChatWebhookConfigCard projectId={activeProject.id} />

      {/* Sync Operations & Live Feed */}
      <SyncLogFeed projectId={activeProject.id} />

      {/* Conflict & Deduplication Resolver */}
      <ConflictResolver projectId={activeProject.id} />
    </Box>
  );
};
