import React, { useState } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import FormControlLabel from '@mui/material/FormControlLabel';
import Switch from '@mui/material/Switch';
import Alert from '@mui/material/Alert';
import { vacationsApi } from '@/modules/vacations/api/vacationsApi';

interface BulkGrantVacationDialogProps {
  open: boolean;
  defaultYear: number;
  leaveTypeId: string;
  leaveTypeName: string;
  onClose: () => void;
  onSuccess: () => void;
}

export const BulkGrantVacationDialog: React.FC<BulkGrantVacationDialogProps> = ({
  open,
  defaultYear,
  leaveTypeId,
  leaveTypeName,
  onClose,
  onSuccess,
}) => {
  const [year, setYear] = useState(String(defaultYear));
  const [defaultEntitledDays, setDefaultEntitledDays] = useState('20');
  const [carryOverUnused, setCarryOverUnused] = useState(true);
  const [maxCarryOverDays, setMaxCarryOverDays] = useState('5');
  const [overwriteExisting, setOverwriteExisting] = useState(false);
  const [reason, setReason] = useState('Annual vacation grant');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleSubmit = async () => {
    setError(null);
    setIsSubmitting(true);
    try {
      await vacationsApi.bulkGrantYearlyVacation({
        leaveTypeId,
        year: Number(year),
        defaultEntitledDays: Number(defaultEntitledDays),
        carryOverUnused,
        maxCarryOverDays: Number(maxCarryOverDays),
        overwriteExisting,
        reason: reason.trim() || `${leaveTypeName} grant`,
      });
      onSuccess();
      onClose();
    } catch (err: any) {
      setError(err?.response?.data?.message || err?.message || 'Bulk grant failed.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
      <DialogTitle sx={{ fontWeight: 700 }}>Grant Yearly Vacation (All Employees)</DialogTitle>
      <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: 1 }}>
        {error && <Alert severity="error">{error}</Alert>}

        <TextField
          label="Year"
          type="number"
          size="small"
          sx={{ mt: 1 }}
          value={year}
          onChange={(e) => setYear(e.target.value)}
        />
        <TextField
          label="Default Annual Entitled Days"
          type="number"
          size="small"
          inputProps={{ step: 0.5, min: 0 }}
          value={defaultEntitledDays}
          onChange={(e) => setDefaultEntitledDays(e.target.value)}
        />
        <FormControlLabel
          control={
            <Switch checked={carryOverUnused} onChange={(e) => setCarryOverUnused(e.target.checked)} />
          }
          label="Carry over unused days from previous year"
        />
        {carryOverUnused && (
          <TextField
            label="Max Carry-Over Days"
            type="number"
            size="small"
            inputProps={{ step: 0.5, min: 0 }}
            value={maxCarryOverDays}
            onChange={(e) => setMaxCarryOverDays(e.target.value)}
          />
        )}
        <FormControlLabel
          control={
            <Switch
              checked={overwriteExisting}
              onChange={(e) => setOverwriteExisting(e.target.checked)}
            />
          }
          label="Overwrite existing balances for this year"
        />
        <TextField
          label="Reason"
          size="small"
          value={reason}
          onChange={(e) => setReason(e.target.value)}
        />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isSubmitting}>
          Cancel
        </Button>
        <Button variant="contained" onClick={handleSubmit} disabled={isSubmitting}>
          {isSubmitting ? 'Granting...' : 'Grant Vacation'}
        </Button>
      </DialogActions>
    </Dialog>
  );
};
