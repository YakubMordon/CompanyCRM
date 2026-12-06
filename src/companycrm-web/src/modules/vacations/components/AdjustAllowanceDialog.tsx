import React, { useState, useEffect } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import Tabs from '@mui/material/Tabs';
import Tab from '@mui/material/Tab';
import Box from '@mui/material/Box';
import Alert from '@mui/material/Alert';
import Typography from '@mui/material/Typography';
import List from '@mui/material/List';
import ListItem from '@mui/material/ListItem';
import ListItemText from '@mui/material/ListItemText';
import Divider from '@mui/material/Divider';
import {
  VacationBalanceDto,
  VacationBalanceAdjustmentDto,
  vacationsApi,
} from '@/modules/vacations/api/vacationsApi';

interface AdjustAllowanceDialogProps {
  open: boolean;
  balance: VacationBalanceDto | null;
  year: number;
  onClose: () => void;
  onSuccess: () => void;
}

export const AdjustAllowanceDialog: React.FC<AdjustAllowanceDialogProps> = ({
  open,
  balance,
  year,
  onClose,
  onSuccess,
}) => {
  const [tab, setTab] = useState<number>(0); // 0 = Set Annual, 1 = Adjust (+/-), 2 = History
  const [entitledDays, setEntitledDays] = useState<string>('20');
  const [carriedOverDays, setCarriedOverDays] = useState<string>('0');
  const [deltaDays, setDeltaDays] = useState<string>('1');
  const [reason, setReason] = useState<string>('');
  const [history, setHistory] = useState<VacationBalanceAdjustmentDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  useEffect(() => {
    if (open && balance) {
      setError(null);
      setEntitledDays(String(balance.entitledDays));
      setCarriedOverDays(String(balance.carriedOverDays));
      setDeltaDays('1');
      setReason('');
      vacationsApi
        .getAdjustmentHistory(balance.employeeId, year)
        .then(setHistory)
        .catch(() => setHistory([]));
    }
  }, [open, balance, year]);

  const handleSubmit = async () => {
    if (!balance) return;
    setError(null);
    if (!reason.trim()) {
      setError('A reason is required.');
      return;
    }

    setIsSubmitting(true);
    try {
      if (tab === 0) {
        await vacationsApi.setYearlyAllowance(balance.employeeId, {
          leaveTypeId: balance.leaveTypeId,
          year,
          entitledDays: Number(entitledDays),
          carriedOverDays: Number(carriedOverDays),
          reason: reason.trim(),
        });
      } else if (tab === 1) {
        await vacationsApi.adjustVacationDays(balance.employeeId, {
          leaveTypeId: balance.leaveTypeId,
          year,
          deltaDays: Number(deltaDays),
          reason: reason.trim(),
        });
      }
      onSuccess();
      onClose();
    } catch (err: any) {
      setError(err?.response?.data?.message || err?.message || 'Failed to update allowance.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle sx={{ fontWeight: 700 }}>
        Manage {balance?.leaveTypeName ?? 'Vacation'} Days — {balance?.employeeName} ({year})
      </DialogTitle>
      <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
        <Tabs value={tab} onChange={(_e, v) => setTab(v)}>
          <Tab label="Set Yearly Allowance" />
          <Tab label="Adjust Days (+/-)" />
          <Tab label={`History (${history.length})`} />
        </Tabs>

        {error && <Alert severity="error">{error}</Alert>}

        {tab === 0 && (
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: 1 }}>
            <TextField
              label="Annual Entitled Days"
              type="number"
              size="small"
              inputProps={{ step: 0.5, min: 0 }}
              value={entitledDays}
              onChange={(e) => setEntitledDays(e.target.value)}
            />
            <TextField
              label="Carried Over Days"
              type="number"
              size="small"
              inputProps={{ step: 0.5, min: 0 }}
              value={carriedOverDays}
              onChange={(e) => setCarriedOverDays(e.target.value)}
            />
            <TextField
              label="Reason"
              size="small"
              required
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </Box>
        )}

        {tab === 1 && (
          <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: 1 }}>
            <Typography variant="body2" color="text.secondary">
              Current Total Allowance: <strong>{balance?.totalAllowanceDays ?? 0}</strong> days
            </Typography>
            <TextField
              label="Delta Days (e.g. +3 or -2)"
              type="number"
              size="small"
              inputProps={{ step: 0.5 }}
              value={deltaDays}
              onChange={(e) => setDeltaDays(e.target.value)}
            />
            <TextField
              label="Reason"
              size="small"
              required
              value={reason}
              onChange={(e) => setReason(e.target.value)}
            />
          </Box>
        )}

        {tab === 2 && (
          <List dense sx={{ maxHeight: 280, overflow: 'auto' }}>
            {history.length === 0 ? (
              <Typography variant="body2" color="text.secondary" sx={{ py: 2 }}>
                No adjustments recorded for {year}.
              </Typography>
            ) : (
              history.map((item, idx) => (
                <React.Fragment key={item.id}>
                  <ListItem alignItems="flex-start">
                    <ListItemText
                      primary={`${item.adjustmentType}: ${item.deltaDays >= 0 ? '+' : ''}${item.deltaDays} days (${item.previousTotalDays} → ${item.newTotalDays})`}
                      secondary={`${item.reason} • By ${item.changedByName} on ${new Date(item.changedAt).toLocaleDateString()}`}
                    />
                  </ListItem>
                  {idx < history.length - 1 && <Divider />}
                </React.Fragment>
              ))
            )}
          </List>
        )}
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isSubmitting}>
          Close
        </Button>
        {tab !== 2 && (
          <Button variant="contained" onClick={handleSubmit} disabled={isSubmitting}>
            {isSubmitting ? 'Saving...' : 'Save Changes'}
          </Button>
        )}
      </DialogActions>
    </Dialog>
  );
};
