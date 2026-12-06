import React, { useState } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import Alert from '@mui/material/Alert';
import Typography from '@mui/material/Typography';
import { VacationRequestDto, vacationsApi } from '@/modules/vacations/api/vacationsApi';

interface ReviewVacationDialogProps {
  open: boolean;
  mode: 'approve' | 'reject';
  request: VacationRequestDto | null;
  onClose: () => void;
  onSuccess: () => void;
}

export const ReviewVacationDialog: React.FC<ReviewVacationDialogProps> = ({
  open,
  mode,
  request,
  onClose,
  onSuccess,
}) => {
  const [comment, setComment] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleSubmit = async () => {
    if (!request) return;
    setError(null);
    setIsSubmitting(true);
    try {
      if (mode === 'approve') {
        await vacationsApi.approveRequest(request.id, comment.trim() || undefined);
      } else {
        await vacationsApi.rejectRequest(request.id, comment.trim() || undefined);
      }
      setComment('');
      onSuccess();
      onClose();
    } catch (err: any) {
      setError(err?.response?.data?.message || err?.message || 'Action failed.');
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle sx={{ fontWeight: 700 }}>
        {mode === 'approve' ? 'Approve Vacation Request' : 'Reject Vacation Request'}
      </DialogTitle>
      <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2, pt: 1 }}>
        {error && <Alert severity="error">{error}</Alert>}
        {request && (
          <Typography variant="body2" color="text.secondary">
            <strong>{request.employeeName}</strong> — {request.startDate} to {request.endDate} (
            {request.totalDays} days)
          </Typography>
        )}
        <TextField
          label="Reviewer Comment (optional)"
          multiline
          rows={3}
          size="small"
          fullWidth
          value={comment}
          onChange={(e) => setComment(e.target.value)}
        />
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={isSubmitting}>
          Cancel
        </Button>
        <Button
          variant="contained"
          color={mode === 'approve' ? 'success' : 'error'}
          onClick={handleSubmit}
          disabled={isSubmitting}
        >
          {isSubmitting ? 'Saving...' : mode === 'approve' ? 'Approve' : 'Reject'}
        </Button>
      </DialogActions>
    </Dialog>
  );
};
