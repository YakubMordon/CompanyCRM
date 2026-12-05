import React, { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import Box from '@mui/material/Box';
import Paper from '@mui/material/Paper';
import Typography from '@mui/material/Typography';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import FormControlLabel from '@mui/material/FormControlLabel';
import Switch from '@mui/material/Switch';
import Grid from '@mui/material/Grid';
import Chip from '@mui/material/Chip';
import Alert from '@mui/material/Alert';
import CircularProgress from '@mui/material/CircularProgress';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemText from '@mui/material/ListItemText';
import Divider from '@mui/material/Divider';
import AutoAwesomeIcon from '@mui/icons-material/AutoAwesome';
import WarningAmberIcon from '@mui/icons-material/WarningAmber';
import CheckCircleOutlineIcon from '@mui/icons-material/CheckCircleOutline';
import { aiApi } from '@/modules/ai-operations/api/aiApi';
import { StandupBriefingDto } from '@/shared/types';
import { getApiErrorMessage } from '@/shared/validation/errorMessage';

interface StandupBriefingTabProps {
  projectId?: string;
}

export const StandupBriefingTab: React.FC<StandupBriefingTabProps> = ({ projectId }) => {
  const queryClient = useQueryClient();
  const todayStr = new Date().toISOString().slice(0, 10);
  const [selectedDate, setSelectedDate] = useState<string>(todayStr);
  const [dispatchNotifications, setDispatchNotifications] = useState<boolean>(false);
  const [activeBriefing, setActiveBriefing] = useState<StandupBriefingDto | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);

  const { data: briefings = [], isLoading } = useQuery({
    queryKey: ['ai-standup-briefings', projectId],
    queryFn: () => aiApi.getStandupBriefings({ projectId }),
  });

  const generateMutation = useMutation({
    mutationFn: () =>
      aiApi.generateStandupBriefing({
        date: selectedDate,
        projectId: projectId || null,
        dispatchNotifications,
      }),
    onSuccess: (data) => {
      setErrorMsg(null);
      setActiveBriefing(data);
      queryClient.invalidateQueries({ queryKey: ['ai-standup-briefings'] });
    },
    onError: (err) => setErrorMsg(getApiErrorMessage(err)),
  });

  const displayed = activeBriefing || briefings[0] || null;

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 3 }}>
      <Paper sx={{ p: 2.5, display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 2 }}>
        <TextField
          label="Standup Date"
          type="date"
          size="small"
          value={selectedDate}
          onChange={(e) => setSelectedDate(e.target.value)}
          InputLabelProps={{ shrink: true }}
        />
        <FormControlLabel
          control={
            <Switch
              checked={dispatchNotifications}
              onChange={(e) => setDispatchNotifications(e.target.checked)}
            />
          }
          label="Dispatch to Slack/Teams & Email"
        />
        <Button
          variant="contained"
          startIcon={generateMutation.isPending ? <CircularProgress size={16} color="inherit" /> : <AutoAwesomeIcon />}
          disabled={generateMutation.isPending}
          onClick={() => generateMutation.mutate()}
        >
          Generate Morning Briefing
        </Button>
      </Paper>

      {errorMsg && <Alert severity="error">{errorMsg}</Alert>}

      {isLoading ? (
        <Box sx={{ display: 'flex', justifyContent: 'center', py: 4 }}>
          <CircularProgress />
        </Box>
      ) : displayed ? (
        <Grid container spacing={3}>
          <Grid item xs={12} md={8}>
            <Paper sx={{ p: 3 }}>
              <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 2 }}>
                <Typography variant="h6" sx={{ fontWeight: 700 }}>
                  Executive Briefing — {displayed.briefingDate}
                </Typography>
                <Box sx={{ display: 'flex', gap: 1 }}>
                  <Chip
                    size="small"
                    label={displayed.isSimulated ? 'AI Simulator' : displayed.modelUsed}
                    color={displayed.isSimulated ? 'default' : 'primary'}
                  />
                  <Chip
                    size="small"
                    label={`${displayed.submittedCount}/${displayed.totalEmployees} Submitted`}
                    color="success"
                    variant="outlined"
                  />
                  <Chip
                    size="small"
                    label={`${displayed.totalPlannedHours}h Planned`}
                    variant="outlined"
                  />
                </Box>
              </Box>

              <Typography
                component="pre"
                sx={{
                  whiteSpace: 'pre-wrap',
                  fontFamily: 'inherit',
                  fontSize: '0.92rem',
                  lineHeight: 1.6,
                  bgcolor: 'action.hover',
                  p: 2,
                  borderRadius: 1.5,
                }}
              >
                {displayed.executiveSummaryMarkdown}
              </Typography>

              {displayed.keyHighlights.length > 0 && (
                <Box sx={{ mt: 2.5 }}>
                  <Typography variant="subtitle2" sx={{ fontWeight: 700, mb: 1 }}>
                    Key Highlights
                  </Typography>
                  <List dense disablePadding>
                    {displayed.keyHighlights.map((h, idx) => (
                      <ListItem key={idx} disableGutters sx={{ py: 0.25 }}>
                        <CheckCircleOutlineIcon color="success" fontSize="small" sx={{ mr: 1 }} />
                        <ListItemText primary={h} />
                      </ListItem>
                    ))}
                  </List>
                </Box>
              )}
            </Paper>
          </Grid>

          <Grid item xs={12} md={4}>
            <Paper sx={{ p: 2.5, mb: 2 }}>
              <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1.5, display: 'flex', alignItems: 'center', gap: 1 }}>
                <WarningAmberIcon color="warning" fontSize="small" />
                Reported Blockers ({displayed.blockers.length})
              </Typography>
              {displayed.blockers.length === 0 ? (
                <Typography variant="body2" color="text.secondary">
                  No blockers reported for this date.
                </Typography>
              ) : (
                <List dense disablePadding>
                  {displayed.blockers.map((b, i) => (
                    <React.Fragment key={`${b.employeeId}-${i}`}>
                      {i > 0 && <Divider sx={{ my: 1 }} />}
                      <ListItem disableGutters alignItems="flex-start">
                        <ListItemText
                          primary={
                            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                              <Typography variant="body2" sx={{ fontWeight: 600 }}>
                                {b.employeeName}
                              </Typography>
                              <Chip
                                size="small"
                                label={b.severity}
                                color={b.severity === 'High' ? 'error' : b.severity === 'Medium' ? 'warning' : 'default'}
                              />
                            </Box>
                          }
                          secondary={b.blockerText}
                        />
                      </ListItem>
                    </React.Fragment>
                  ))}
                </List>
              )}
            </Paper>

            <Paper sx={{ p: 2.5 }}>
              <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1 }}>
                Recent Briefings
              </Typography>
              <List dense disablePadding>
                {briefings.slice(0, 5).map((b) => (
                  <ListItem
                    key={b.id}
                    disableGutters
                    sx={{ cursor: 'pointer', borderRadius: 1, px: 1, '&:hover': { bgcolor: 'action.hover' } }}
                    onClick={() => setActiveBriefing(b)}
                  >
                    <ListItemText
                      primary={`${b.briefingDate} — ${b.projectName || 'All Projects'}`}
                      secondary={`${b.submittedCount}/${b.totalEmployees} plans • ${b.blockers.length} blockers`}
                    />
                  </ListItem>
                ))}
              </List>
            </Paper>
          </Grid>
        </Grid>
      ) : (
        <Alert severity="info">
          No standup briefings generated yet. Click "Generate Morning Briefing" to compile today&apos;s daily plans.
        </Alert>
      )}
    </Box>
  );
};
