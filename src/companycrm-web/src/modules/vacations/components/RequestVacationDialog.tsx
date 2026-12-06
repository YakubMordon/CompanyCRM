import React, { useState, useMemo, useEffect } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import FormControl from '@mui/material/FormControl';
import InputLabel from '@mui/material/InputLabel';
import Select from '@mui/material/Select';
import MenuItem from '@mui/material/MenuItem';
import FormControlLabel from '@mui/material/FormControlLabel';
import Switch from '@mui/material/Switch';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import {
  LeaveTypeDto,
  VacationBalanceDto,
  VacationSettingsDto,
  PublicHolidayDto,
  vacationsApi,
} from '@/modules/vacations/api/vacationsApi';

interface RequestVacationDialogProps {
  open: boolean;
  onClose: () => void;
  onSuccess: () => void;
  leaveTypes: LeaveTypeDto[];
  balances: VacationBalanceDto[];
  settings?: VacationSettingsDto;
  holidays?: PublicHolidayDto[];
}

function countWorkingDays(
  startStr: string,
  endStr: string,
  isHalfDay: boolean,
  workingDays: number[],
  holidayDates: Set<string>
): number {
  if (!startStr || !endStr) return 0;
  const start = new Date(`${startStr}T00:00:00`);
  const end = new Date(`${endStr}T00:00:00`);
  if (end < start) return 0;

  const isWork = (d: Date) => {
    const iso = d.toISOString().slice(0, 10);
    return workingDays.includes(d.getDay()) && !holidayDates.has(iso);
  };

  if (isHalfDay) {
    if (startStr !== endStr) return 0;
    return isWork(start) ? 0.5 : 0;
  }

  let count = 0;
  const cur = new Date(start);
  while (cur <= end) {
    if (isWork(cur)) count += 1;
    cur.setDate(cur.getDate() + 1);
  }
  return count;
}

export const RequestVacationDialog: React.FC<RequestVacationDialogProps> = ({
  open,
  onClose,
  onSuccess,
  leaveTypes,
  balances,
  settings,
  holidays = [],
}) => {
  const today = new Date().toISOString().slice(0, 10);
  const [leaveTypeId, setLeaveTypeId] = useState<string>('');
  const [startDate, setStartDate] = useState(today);
  const [endDate, setEndDate] = useState(today);
  const [isHalfDay, setIsHalfDay] = useState(false);
  const [reason, setReason] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  useEffect(() => {
    if (open && leaveTypes.length > 0 && !leaveTypes.some((t) => t.id === leaveTypeId)) {
      setLeaveTypeId(leaveTypes[0].id);
    }
  }, [open, leaveTypes, leaveTypeId]);

  const selectedType = leaveTypes.find((t) => t.id === leaveTypeId);
  const selectedBalance = balances.find((b) => b.leaveTypeId === leaveTypeId);

  const workingDays = settings?.workingDays ?? [1, 2, 3, 4, 5];
  const holidaySet = useMemo(() => new Set(holidays.map((h) => h.date)), [holidays]);

  const isSingleDay = startDate === endDate;
  const effectiveHalfDay = Boolean(selectedType?.allowHalfDay && isSingleDay && isHalfDay);
  const businessDays = useMemo(
    () => countWorkingDays(startDate, endDate, effectiveHalfDay, workingDays, holidaySet),
    [startDate, endDate, effectiveHalfDay, workingDays, holidaySet]
  );

  const handleSubmit = async () => {
    setError(null);
    if (!leaveTypeId) {
      setError('Please select a leave type.');
      return;
    }
    if (businessDays <= 0) {
      setError('Selected range must include at least one working day.');
      return;
    }
    if (selectedType?.requiresReason && !reason.trim()) {
      setError(`A reason is required for ${selectedType.name}.`);
      return;
    }

    setIsSubmitting(true);
    try {
      await vacationsApi.createRequest({
        leaveTypeId,
        startDate,
        endDate,
        isHalfDay: effectiveHalfDay,
        reason: reason.trim() || null,
      });
      setReason('');
      onSuccess();
      onClose();
    } catch (err: any) {
      setError(err?.response?.data?.message || err?.message || 'Failed to submit request.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle sx={{ fontWeight: 700 }}>Request Vacation / Leave</DialogTitle>
      <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: 1 }}>
        {error && <Alert severity="error">{error}</Alert>}

        <FormControl fullWidth size="small" sx={{ mt: 1 }}>
          <InputLabel>Leave Type</InputLabel>
          <Select
            value={leaveTypeId}
            label="Leave Type"
            onChange={(e) => setLeaveTypeId(e.target.value)}
          >
            {leaveTypes.map((t) => (
              <MenuItem key={t.id} value={t.id}>
                {t.name} {!t.isPaid ? '(Unpaid)' : ''} {t.tracksBalance ? '— tracked' : ''}
              </MenuItem>
            ))}
          </Select>
        </FormControl>

        {selectedType && (
          <Typography variant="caption" color="text.secondary">
            {selectedType.requiresApproval ? 'Requires approval' : 'Auto-approved'}
            {selectedType.minNoticeDays > 0 ? ` • Min ${selectedType.minNoticeDays}d notice` : ''}
            {selectedType.maxDaysPerRequest ? ` • Max ${selectedType.maxDaysPerRequest}d/request` : ''}
            {selectedType.allowRetroactive ? ' • Past dates allowed' : ''}
          </Typography>
        )}

        <Box sx={{ display: 'flex', gap: 2 }}>
          <TextField
            label="Start Date"
            type="date"
            size="small"
            fullWidth
            value={startDate}
            onChange={(e) => {
              setStartDate(e.target.value);
              if (e.target.value > endDate) setEndDate(e.target.value);
            }}
            InputLabelProps={{ shrink: true }}
          />
          <TextField
            label="End Date"
            type="date"
            size="small"
            fullWidth
            value={endDate}
            onChange={(e) => setEndDate(e.target.value)}
            InputLabelProps={{ shrink: true }}
          />
        </Box>

        <FormControlLabel
          control={
            <Switch
              checked={effectiveHalfDay}
              disabled={!isSingleDay || !selectedType?.allowHalfDay}
              onChange={(e) => setIsHalfDay(e.target.checked)}
            />
          }
          label="Half-day (0.5 day, single-day requests only)"
        />

        <Box sx={{ p: 1.5, borderRadius: 1.5, bgcolor: 'action.hover' }}>
          <Typography variant="body2">
            Calculated Working Days: <strong>{businessDays}</strong> day(s)
          </Typography>
          {selectedType?.tracksBalance && selectedBalance && (
            <Typography variant="caption" color="text.secondary">
              Available {selectedType.name} Balance: {selectedBalance.remainingDays} day(s)
            </Typography>
          )}
        </Box>

        <TextField
          label={selectedType?.requiresReason ? 'Reason (required)' : 'Reason / Notes (optional)'}
          required={selectedType?.requiresReason}
          multiline
          rows={3}
          size="small"
          fullWidth
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isSubmitting}>
          Cancel
        </Button>
        <Button variant="contained" onClick={handleSubmit} disabled={isSubmitting}>
          {isSubmitting ? 'Submitting...' : 'Submit Request'}
        </Button>
      </DialogActions>
    </Dialog>
  );
};
