import React, { useState } from 'react';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import Tabs from '@mui/material/Tabs';
import Tab from '@mui/material/Tab';
import AutoAwesomeIcon from '@mui/icons-material/AutoAwesome';
import SummarizeIcon from '@mui/icons-material/Summarize';
import PsychologyIcon from '@mui/icons-material/Psychology';
import BalanceIcon from '@mui/icons-material/Balance';
import { useAuth } from '@/shared/contexts/AuthContext';
import { useProject } from '@/shared/contexts/ProjectContext';
import { ForbiddenView } from '@/modules/billing/components/ForbiddenView';
import { StandupBriefingTab } from '@/modules/ai-operations/components/StandupBriefingTab';
import { SprintRetrospectiveTab } from '@/modules/ai-operations/components/SprintRetrospectiveTab';
import { CapacityBalancerTab } from '@/modules/ai-operations/components/CapacityBalancerTab';

export const AiOperationsPage: React.FC = () => {
  const { role } = useAuth();
  const { activeProject } = useProject();
  const [activeTab, setActiveTab] = useState<number>(0);

  if (role !== 'TeamLead' && role !== 'HigherManagement') {
    return <ForbiddenView />;
  }

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Box>
        <Typography variant="h5" sx={{ fontWeight: 700, display: 'flex', alignItems: 'center', gap: 1 }}>
          <AutoAwesomeIcon color="primary" />
          AI Operations & Delivery Intelligence
        </Typography>
        <Typography variant="body2" color="text.secondary">
          Automated standup briefings, sprint retrospective sentiment & bottleneck detection, and skill-based capacity balancing.
        </Typography>
      </Box>

      <Box sx={{ borderBottom: 1, borderColor: 'divider' }}>
        <Tabs value={activeTab} onChange={(_e, val) => setActiveTab(val)}>
          <Tab
            icon={<SummarizeIcon />}
            iconPosition="start"
            label="Daily Standup Briefings"
            sx={{ fontWeight: 600 }}
          />
          <Tab
            icon={<PsychologyIcon />}
            iconPosition="start"
            label="Sprint Retrospectives"
            sx={{ fontWeight: 600 }}
          />
          <Tab
            icon={<BalanceIcon />}
            iconPosition="start"
            label="Capacity Balancer"
            sx={{ fontWeight: 600 }}
          />
        </Tabs>
      </Box>

      {activeTab === 0 && <StandupBriefingTab projectId={activeProject?.id} />}
      {activeTab === 1 && <SprintRetrospectiveTab projectId={activeProject?.id} />}
      {activeTab === 2 && <CapacityBalancerTab projectId={activeProject?.id} />}
    </Box>
  );
};
