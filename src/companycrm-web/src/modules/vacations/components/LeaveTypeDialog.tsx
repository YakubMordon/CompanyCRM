import React, { useState, useEffect } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import FormControlLabel from '@mui/material/FormControlLabel';
import Switch from '@mui/material/Switch';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import { LeaveTypeDto, vacationsApi } from '@/modules/vacations/api/vacationsApi';

interface LeaveTypeDialogProps {
  open: boolean;
  leaveType: LeaveTypeDto | null;
  onClose: () => void;
  onSuccess: () => void;
}

export const LeaveTypeDialog: React.FC<LeaveTypeDialogProps> = ({
  open,
  leaveType,
  onClose,
  onSuccess,
}) => {
  const isEdit = Boolean(leaveType);
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [color, setColor] = useState('#1976d2');
  const [isPaid, setIsPaid] = useState(true);
  const [tracksBalance, setTracksBalance] = useState(true);
  const [defaultAnnualDays, setDefaultAnnualDays] = useState('20');
  const [allowNegativeBalance, setAllowNegativeBalance] = useState(false);
  const [requiresApproval, setRequiresApproval] = useState(true);
  const [requiresReason, setRequiresReason] = useState(false);
  const [maxDaysPerRequest, setMaxDaysPerRequest] = useState('');
  const [minNoticeDays, setMinNoticeDays] = useState('0');
  const [allowRetroactive, setAllowRetroactive] = useState(false);
  const [allowHalfDay, setAllowHalfDay] = useState(true);
  const [countsAgainstCapacity, setCountsAgainstCapacity] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  useEffect(() => {
    if (open) {
      setError(null);
      if (leaveType) {
        setCode(leaveType.code);
        setName(leaveType.name);
        setColor(leaveType.color);
        setIsPaid(leaveType.isPaid);
        setTracksBalance(leaveType.tracksBalance);
        setDefaultAnnualDays(String(leaveType.defaultAnnualDays));
        setAllowNegativeBalance(leaveType.allowNegativeBalance);
        setRequiresApproval(leaveType.requiresApproval);
        setRequiresReason(leaveType.requiresReason);
        setMaxDaysPerRequest(leaveType.maxDaysPerRequest != null ? String(leaveType.maxDaysPerRequest) : '');
        setMinNoticeDays(String(leaveType.minNoticeDays));
        setAllowRetroactive(leaveType.allowRetroactive);
        setAllowHalfDay(leaveType.allowHalfDay);
        setCountsAgainstCapacity(leaveType.countsAgainstCapacity);
      } else {
        setCode('');
        setName('');
        setColor('#1976d2');
        setIsPaid(true);
        setTracksBalance(true);
        setDefaultAnnualDays('20');
        setAllowNegativeBalance(false);
        setRequiresApproval(true);
        setRequiresReason(false);
        setMaxDaysPerRequest('');
        setMinNoticeDays('0');
        setAllowRetroactive(false);
        setAllowHalfDay(true);
        setCountsAgainstCapacity(true);
      }
    }
  }, [open, leaveType]);

  const handleSubmit = async () => {
    setError(null);
    if (!code.trim() || !name.trim()) {
      setError('Code and Name are required.');
      return;
    }

    const payload: Omit<LeaveTypeDto, 'id'> = {
      code: code.trim().toUpperCase(),
      name: name.trim(),
      color: color.trim() || '#1976d2',
      isActive: leaveType?.isActive ?? true,
      isPaid,
      tracksBalance,
      defaultAnnualDays: Number(defaultAnnualDays) || 0,
      allowNegativeBalance,
      requiresApproval,
      requiresReason,
      maxDaysPerRequest: maxDaysPerRequest ? Number(maxDaysPerRequest) : null,
      minNoticeDays: Number(minNoticeDays) || 0,
      allowRetroactive,
      allowHalfDay,
      countsAgainstCapacity,
      sortOrder: leaveType?.sortOrder ?? 10,
    };

    setIsSubmitting(true);
    try {
      if (leaveType) {
        await vacationsApi.updateLeaveType(leaveType.id, { ...payload, id: leaveType.id });
      } else {
        await vacationsApi.createLeaveType(payload);
      }
      onSuccess();
      onClose();
    } catch (err: any) {
      setError(err?.response?.data?.message || err?.message || 'Failed to save leave type.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle sx={{ fontWeight: 700 }}>
        {isEdit ? `Edit Leave Type — ${leaveType?.name}` : 'Create Leave Type'}
      </DialogTitle>
      <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 1.5, pt: 1 }}>
        {error && <Alert severity="error">{error}</Alert>}

        <Box sx={{ display: 'flex', gap: 2, mt: 1 }}>
          <TextField
            label="Code"
            size="small"
            value={code}
            disabled={isEdit}
            onChange={(e) => setCode(e.target.value)}
            sx={{ width: 140 }}
            placeholder="ANNUAL"
          />
          <TextField
            label="Name"
            size="small"
            fullWidth
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
          <TextField
            label="Color"
            type="color"
            size="small"
            value={color}
            onChange={(e) => setColor(e.target.value)}
            sx={{ width: 90 }}
            InputLabelProps={{ shrink: true }}
          />
        </Box>

        <Box sx={{ display: 'flex', gap: 2 }}>
          <TextField
            label="Default Annual Days"
            type="number"
            size="small"
            fullWidth
            value={defaultAnnualDays}
            disabled={!tracksBalance}
            onChange={(e) => setDefaultAnnualDays(e.target.value)}
          />
          <TextField
            label="Min Notice (days)"
            type="number"
            size="small"
            fullWidth
            value={minNoticeDays}
            onChange={(e) => setMinNoticeDays(e.target.value)}
          />
          <TextField
            label="Max Days / Request"
            type="number"
            size="small"
            fullWidth
            value={maxDaysPerRequest}
            onChange={(e) => setMaxDaysPerRequest(e.target.value)}
            placeholder="No limit"
          />
        </Box>

        <Box sx={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 0.5 }}>
          <FormControlLabel
            control={<Switch checked={isPaid} onChange={(e) => setIsPaid(e.target.checked)} />}
            label="Paid leave"
          />
          <FormControlLabel
            control={<Switch checked={tracksBalance} onChange={(e) => setTracksBalance(e.target.checked)} />}
            label="Tracks balance"
          />
          <FormControlLabel
            control={<Switch checked={requiresApproval} onChange={(e) => setRequiresApproval(e.target.checked)} />}
            label="Requires approval"
          />
          <FormControlLabel
            control={<Switch checked={requiresReason} onChange={(e) => setRequiresReason(e.target.checked)} />}
            label="Requires reason"
          />
          <FormControlLabel
            control={<Switch checked={allowHalfDay} onChange={(e) => setAllowHalfDay(e.target.checked)} />}
            label="Allow half-day"
          />
          <FormControlLabel
            control={<Switch checked={allowRetroactive} onChange={(e) => setAllowRetroactive(e.target.checked)} />}
            label="Allow past dates"
          />
          <FormControlLabel
            control={<Switch checked={allowNegativeBalance} onChange={(e) => setAllowNegativeBalance(e.target.checked)} />}
            label="Allow negative balance"
          />
          <FormControlLabel
            control={<Switch checked={countsAgainstCapacity} onChange={(e) => setCountsAgainstCapacity(e.target.checked)} />}
            label="Counts against capacity"
          />
        </Box>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isSubmitting}>Cancel</Button>
        <Button variant="contained" onClick={handleSubmit} disabled={isSubmitting}>
          {isSubmitting ? 'Saving...' : 'Save'}
        </Button>
      </DialogActions>
    </Dialog>
  );
};
