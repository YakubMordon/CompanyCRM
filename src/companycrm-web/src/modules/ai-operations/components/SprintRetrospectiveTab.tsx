import React, { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import Box from '@mui/material/Box';
import Paper from '@mui/material/Paper';
import Typography from '@mui/material/Typography';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import Grid from '@mui/material/Grid';
import Chip from '@mui/material/Chip';
import Alert from '@mui/material/Alert';
import CircularProgress from '@mui/material/CircularProgress';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemText from '@mui/material/ListItemText';
import PsychologyIcon from '@mui/icons-material/Psychology';
import { aiApi } from '@/modules/ai-operations/api/aiApi';
import { BottleneckSeverity, SentimentLevel, SprintRetrospectiveDto } from '@/shared/types';
import { getApiErrorMessage } from '@/shared/validation/errorMessage';

interface SprintRetrospectiveTabProps {
  projectId?: string;
}

const SENTIMENT_COLORS: Record<SentimentLevel, 'success' | 'info' | 'warning' | 'error'> = {
  Positive: 'success',
  Mixed: 'info',
  Strained: 'warning',
  Critical: 'error',
};

const SEVERITY_COLORS: Record<BottleneckSeverity, 'default' | 'warning' | 'error'> = {
  Low: 'default',
  Medium: 'warning',
  High: 'error',
  Critical: 'error',
};

export const SprintRetrospectiveTab: React.FC<SprintRetrospectiveTabProps> = ({ projectId }) => {
  const [sprintName, setSprintName] = useState<string>('');
  const [report, setReport] = useState<SprintRetrospectiveDto | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const analyzeMutation = useMutation({
    mutationFn: () => {
      if (!projectId) {
        throw new Error('Please select a specific project from the header scope to run a sprint retrospective.');
      }
      return aiApi.analyzeSprintRetrospective({
        projectId,
        sprintName: sprintName.trim() || null,
      });
    },
    onSuccess: (data) => {
      setErrorMsg(null);
      setReport(data);
    },
    onError: (err) => setErrorMsg(getApiErrorMessage(err)),
  });

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Paper sx={{ p: 2.5, display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 2 }}>
        <TextField
          label="Sprint Name (optional)"
          size="small"
          placeholder="Auto-detect latest sprint"
          value={sprintName}
          onChange={(e) => setSprintName(e.target.value)}
          sx={{ minWidth: 240 }}
        />
        <Button
          variant="contained"
          disabled={!projectId || analyzeMutation.isPending}
          startIcon={analyzeMutation.isPending ? <CircularProgress size={16} color="inherit" /> : <PsychologyIcon />}
          onClick={() => analyzeMutation.mutate()}
        >
          Analyze Sprint Sentiment & Bottlenecks
        </Button>
        {!projectId && (
          <Typography variant="caption" color="warning.main">
            Select a specific project in the top header to run retrospective analysis.
          </Typography>
        )}
      </Paper>

      {errorMsg && <Alert severity="error">{errorMsg}</Alert>}

      {report && (
        <Grid container spacing={3}>
          <Grid item xs={12}>
            <Paper sx={{ p: 3 }}>
              <Box sx={{ display: 'flex', flexWrap: 'wrap', justifyContent: 'space-between', alignItems: 'center', gap: 2, mb: 2 }}>
                <Box>
                  <Typography variant="h6" sx={{ fontWeight: 700 }}>
                    {report.projectName} — {report.sprintName}
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    {report.narrativeSummary}
                  </Typography>
                </Box>
                <Box sx={{ display: 'flex', gap: 1, alignItems: 'center' }}>
                  <Chip
                    label={`Sentiment: ${report.sentimentLevel} (${report.sentimentScore.toFixed(2)})`}
                    color={SENTIMENT_COLORS[report.sentimentLevel]}
                    sx={{ fontWeight: 700 }}
                  />
                  <Chip
                    size="small"
                    label={`${report.metrics.completedItems}/${report.metrics.totalItems} Done`}
                    variant="outlined"
                  />
                  <Chip
                    size="small"
                    label={`${report.metrics.loggedHours}h / ${report.metrics.estimatedHours}h Est.`}
                    variant="outlined"
                  />
                </Box>
              </Box>
            </Paper>
          </Grid>

          <Grid item xs={12} md={6}>
            <Paper sx={{ p: 2.5, height: '100%' }}>
              <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1.5 }}>
                Detected Bottlenecks ({report.bottlenecks.length})
              </Typography>
              {report.bottlenecks.length === 0 ? (
                <Alert severity="success">No critical delivery bottlenecks detected.</Alert>
              ) : (
                <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1.5 }}>
                  {report.bottlenecks.map((b, idx) => (
                    <Paper key={idx} variant="outlined" sx={{ p: 1.5 }}>
                      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 0.5 }}>
                        <Typography variant="subtitle2" sx={{ fontWeight: 700 }}>
                          {b.title}
                        </Typography>
                        <Chip size="small" label={b.severity} color={SEVERITY_COLORS[b.severity]} />
                      </Box>
                      <Typography variant="body2" color="text.secondary">
                        {b.description}
                      </Typography>
                      {b.affectedWorkItemCodes.length > 0 && (
                        <Box sx={{ display: 'flex', gap: 0.5, flexWrap: 'wrap', mt: 1 }}>
                          {b.affectedWorkItemCodes.map((code) => (
                            <Chip key={code} size="small" label={code} variant="outlined" />
                          ))}
                        </Box>
                      )}
                    </Paper>
                  ))}
                </Box>
              )}
            </Paper>
          </Grid>

          <Grid item xs={12} md={6}>
            <Paper sx={{ p: 2.5, height: '100%', display: 'flex', flexDirection: 'column', gap: 2 }}>
              <Box>
                <Typography variant="subtitle2" sx={{ fontWeight: 700, color: 'success.main' }}>
                  What Went Well
                </Typography>
                <List dense disablePadding>
                  {report.wentWell.map((item, i) => (
                    <ListItem key={i} disableGutters sx={{ py: 0.25 }}>
                      <ListItemText primary={`• ${item}`} />
                    </ListItem>
                  ))}
                </List>
              </Box>
              <Box>
                <Typography variant="subtitle2" sx={{ fontWeight: 700, color: 'warning.main' }}>
                  Needs Improvement
                </Typography>
                <List dense disablePadding>
                  {report.needsImprovement.map((item, i) => (
                    <ListItem key={i} disableGutters sx={{ py: 0.25 }}>
                      <ListItemText primary={`• ${item}`} />
                    </ListItem>
                  ))}
                </List>
              </Box>
              <Box>
                <Typography variant="subtitle2" sx={{ fontWeight: 700, color: 'primary.main' }}>
                  Recommended Action Items
                </Typography>
                <List dense disablePadding>
                  {report.actionItems.map((item, i) => (
                    <ListItem key={i} disableGutters sx={{ py: 0.25 }}>
                      <ListItemText primary={`• ${item}`} />
                    </ListItem>
                  ))}
                </List>
              </Box>
            </Paper>
          </Grid>
        </Grid>
      )}
    </Box>
  );
};
