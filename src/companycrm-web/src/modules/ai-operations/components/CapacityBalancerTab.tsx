import React, { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import Box from '@mui/material/Box';
import Paper from '@mui/material/Paper';
import Typography from '@mui/material/Typography';
import Button from '@mui/material/Button';
import Chip from '@mui/material/Chip';
import Alert from '@mui/material/Alert';
import CircularProgress from '@mui/material/CircularProgress';
import LinearProgress from '@mui/material/LinearProgress';
import Grid from '@mui/material/Grid';
import PersonAddIcon from '@mui/icons-material/PersonAdd';
import RefreshIcon from '@mui/icons-material/Refresh';
import { aiApi } from '@/modules/ai-operations/api/aiApi';
import { getApiErrorMessage } from '@/shared/validation/errorMessage';

interface CapacityBalancerTabProps {
  projectId?: string;
}

export const CapacityBalancerTab: React.FC<CapacityBalancerTabProps> = ({ projectId }) => {
  const queryClient = useQueryClient();
  const [feedback, setFeedback] = useState<{ type: 'success' | 'error'; text: string } | null>(null);

  const { data: recommendations = [], isLoading, refetch } = useQuery({
    queryKey: ['ai-capacity-recommendations', projectId],
    queryFn: () => aiApi.getCapacityRecommendations({ projectId, maxCandidates: 3 }),
  });

  const assignMutation = useMutation({
    mutationFn: (vars: { workItemId: string; assigneeId: string; code: string; name: string }) =>
      aiApi.assignRecommendedDeveloper({ workItemId: vars.workItemId, assigneeId: vars.assigneeId }),
    onSuccess: (_data, vars) => {
      setFeedback({ type: 'success', text: `Assigned ${vars.code} to ${vars.name}.` });
      queryClient.invalidateQueries({ queryKey: ['ai-capacity-recommendations'] });
      queryClient.invalidateQueries({ queryKey: ['workItems'] });
    },
    onError: (err) => setFeedback({ type: 'error', text: getApiErrorMessage(err) }),
  });

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2.5 }}>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <Typography variant="body2" color="text.secondary">
          Matches unassigned and backlog work items against the 5-tier Skills Matrix and remaining weekly capacity.
        </Typography>
        <Button size="small" startIcon={<RefreshIcon />} onClick={() => refetch()}>
          Refresh Matches
        </Button>
      </Box>

      {feedback && <Alert severity={feedback.type} onClose={() => setFeedback(null)}>{feedback.text}</Alert>}

      {isLoading ? (
        <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}>
          <CircularProgress />
        </Box>
      ) : recommendations.length === 0 ? (
        <Alert severity="info">No unassigned or backlog work items found for this scope.</Alert>
      ) : (
        recommendations.map((rec) => (
          <Paper key={rec.workItemId} sx={{ p: 2.5 }}>
            <Box sx={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 1, mb: 2 }}>
              <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                <Chip size="small" label={rec.workItemCode} color="primary" />
                <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>
                  {rec.title}
                </Typography>
              </Box>
              <Box sx={{ display: 'flex', gap: 1 }}>
                <Chip size="small" label={rec.type} variant="outlined" />
                <Chip size="small" label={rec.priority} variant="outlined" />
                <Chip size="small" label={`${rec.estimatedHours}h est.`} variant="outlined" />
              </Box>
            </Box>

            <Grid container spacing={2}>
              {rec.candidates.map((cand) => (
                <Grid item xs={12} md={4} key={cand.employeeId}>
                  <Paper variant="outlined" sx={{ p: 2, height: '100%', display: 'flex', flexDirection: 'column', justifyContent: 'space-between', gap: 1.5 }}>
                    <Box>
                      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 0.5 }}>
                        <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                          {cand.fullName}
                        </Typography>
                        <Chip
                          size="small"
                          label={`${cand.overallMatchScore}% Match`}
                          color={cand.overallMatchScore >= 75 ? 'success' : cand.overallMatchScore >= 50 ? 'primary' : 'default'}
                        />
                      </Box>
                      <Typography variant="caption" color="text.secondary" display="block" sx={{ mb: 1 }}>
                        {cand.jobTitle} • {cand.seniorityRank}
                      </Typography>

                      <Box sx={{ mb: 1 }}>
                        <Typography variant="caption" color="text.secondary">
                          Capacity: {cand.availableHours}h free / {cand.weeklyCapacityHours}h ({cand.projectedUtilizationPercent}% proj.)
                        </Typography>
                        <LinearProgress
                          variant="determinate"
                          value={Math.min(100, cand.projectedUtilizationPercent)}
                          color={cand.projectedUtilizationPercent > 100 ? 'error' : 'primary'}
                          sx={{ height: 6, borderRadius: 3, mt: 0.5 }}
                        />
                      </Box>

                      {cand.matchedSkills.length > 0 && (
                        <Box sx={{ display: 'flex', gap: 0.5, flexWrap: 'wrap', mb: 1 }}>
                          {cand.matchedSkills.slice(0, 3).map((s) => (
                            <Chip key={s.skillName} size="small" label={`${s.skillName} L${s.proficiencyLevel}`} variant="outlined" />
                          ))}
                        </Box>
                      )}

                      <Typography variant="caption" color="text.secondary">
                        {cand.rationale}
                      </Typography>
                    </Box>

                    <Button
                      size="small"
                      variant="contained"
                      startIcon={<PersonAddIcon />}
                      disabled={assignMutation.isPending}
                      onClick={() =>
                        assignMutation.mutate({
                          workItemId: rec.workItemId,
                          assigneeId: cand.employeeId,
                          code: rec.workItemCode,
                          name: cand.fullName,
                        })
                      }
                    >
                      Assign Developer
                    </Button>
                  </Paper>
                </Grid>
              ))}
            </Grid>
          </Paper>
        ))
      )}
    </Box>
  );
};
