import React, { useState, useMemo } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';
import Tabs from '@mui/material/Tabs';
import Tab from '@mui/material/Tab';
import Button from '@mui/material/Button';
import Card from '@mui/material/Card';
import CardContent from '@mui/material/CardContent';
import Chip from '@mui/material/Chip';
import Table from '@mui/material/Table';
import TableHead from '@mui/material/TableHead';
import TableBody from '@mui/material/TableBody';
import TableRow from '@mui/material/TableRow';
import TableCell from '@mui/material/TableCell';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import TextField from '@mui/material/TextField';
import FormControl from '@mui/material/FormControl';
import InputLabel from '@mui/material/InputLabel';
import Select from '@mui/material/Select';
import MenuItem from '@mui/material/MenuItem';
import FormControlLabel from '@mui/material/FormControlLabel';
import Switch from '@mui/material/Switch';
import Checkbox from '@mui/material/Checkbox';
import Alert from '@mui/material/Alert';
import AddIcon from '@mui/icons-material/Add';
import DeleteIcon from '@mui/icons-material/Delete';
import EditIcon from '@mui/icons-material/Edit';
import CheckIcon from '@mui/icons-material/Check';
import CloseIcon from '@mui/icons-material/Close';
import { useAuth } from '@/shared/contexts/AuthContext';
import {
  vacationsApi,
  VacationRequestDto,
  VacationBalanceDto,
  LeaveTypeDto,
  VacationSettingsDto,
  SoleApproverFallback,
} from '@/modules/vacations/api/vacationsApi';
import { RequestVacationDialog } from '@/modules/vacations/components/RequestVacationDialog';
import { ReviewVacationDialog } from '@/modules/vacations/components/ReviewVacationDialog';
import { AdjustAllowanceDialog } from '@/modules/vacations/components/AdjustAllowanceDialog';
import { BulkGrantVacationDialog } from '@/modules/vacations/components/BulkGrantVacationDialog';
import { LeaveTypeDialog } from '@/modules/vacations/components/LeaveTypeDialog';

const DAY_LABELS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const EMPTY_LEAVE_TYPES: LeaveTypeDto[] = [];
const EMPTY_HOLIDAYS: never[] = [];
const EMPTY_BALANCES: VacationBalanceDto[] = [];
const EMPTY_REQUESTS: VacationRequestDto[] = [];
const EMPTY_CALENDAR: never[] = [];

const statusColor = (status: VacationRequestDto['status']) => {
  switch (status) {
    case 'Approved':
      return 'success';
    case 'Rejected':
      return 'error';
    case 'Cancelled':
      return 'default';
    default:
      return 'warning';
  }
};

export const VacationsPage: React.FC = () => {
  const { currentUser, role } = useAuth();
  const queryClient = useQueryClient();
  const isTeamLead = role === 'TeamLead';
  const isHigherMgmt = role === 'HigherManagement';
  const canReview = isTeamLead || isHigherMgmt;

  const now = new Date();
  const [year, setYear] = useState(now.getFullYear());
  const [month, setMonth] = useState(now.getMonth() + 1);
  const [tab, setTab] = useState(0);

  const [requestOpen, setRequestOpen] = useState(false);
  const [reviewTarget, setReviewTarget] = useState<{
    req: VacationRequestDto;
    mode: 'approve' | 'reject';
  } | null>(null);
  const [adjustTarget, setAdjustTarget] = useState<VacationBalanceDto | null>(null);
  const [bulkGrantOpen, setBulkGrantOpen] = useState(false);
  const [leaveTypeDialog, setLeaveTypeDialog] = useState<{
    open: boolean;
    item: LeaveTypeDto | null;
  }>({ open: false, item: null });

  const [newHolidayDate, setNewHolidayDate] = useState('');
  const [newHolidayName, setNewHolidayName] = useState('');
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [settingsSaved, setSettingsSaved] = useState(false);

  const { data: leaveTypes = EMPTY_LEAVE_TYPES } = useQuery({
    queryKey: ['vacations', 'leave-types', isHigherMgmt],
    queryFn: () => vacationsApi.getLeaveTypes(isHigherMgmt),
    enabled: Boolean(currentUser),
    staleTime: 30_000,
  });
  const activeLeaveTypes = useMemo(() => leaveTypes.filter((t) => t.isActive), [leaveTypes]);

  const { data: settings } = useQuery({
    queryKey: ['vacations', 'settings'],
    queryFn: () => vacationsApi.getSettings(),
    enabled: Boolean(currentUser),
    staleTime: 30_000,
  });

  const { data: holidays = EMPTY_HOLIDAYS } = useQuery({
    queryKey: ['vacations', 'holidays', year],
    queryFn: () => vacationsApi.getHolidays(year),
    enabled: Boolean(currentUser),
    staleTime: 30_000,
  });

  const { data: myBalances = EMPTY_BALANCES } = useQuery({
    queryKey: ['vacations', 'my-balances', year],
    queryFn: () => vacationsApi.getMyBalances(year),
    enabled: Boolean(currentUser),
    staleTime: 30_000,
  });

  const { data: myRequests = EMPTY_REQUESTS } = useQuery({
    queryKey: ['vacations', 'my-requests', year, currentUser?.id],
    queryFn: () => vacationsApi.getRequests({ year, employeeId: currentUser?.id }),
    enabled: Boolean(currentUser?.id),
    staleTime: 30_000,
  });

  const { data: pendingRequests = EMPTY_REQUESTS } = useQuery({
    queryKey: ['vacations', 'pending-requests'],
    queryFn: () => vacationsApi.getRequests({ status: 'Pending' }),
    enabled: canReview,
    staleTime: 30_000,
  });

  const { data: allAllowances = EMPTY_BALANCES } = useQuery({
    queryKey: ['vacations', 'allowances', year],
    queryFn: () => vacationsApi.getAllowances(year),
    enabled: canReview,
    staleTime: 30_000,
  });

  const { data: calendarEntries = EMPTY_CALENDAR } = useQuery({
    queryKey: ['vacations', 'calendar', year, month],
    queryFn: () => vacationsApi.getTeamCalendar(year, month),
    enabled: Boolean(currentUser),
    staleTime: 30_000,
  });

  const refreshAll = () => {
    queryClient.invalidateQueries({ queryKey: ['vacations'] });
  };

  const handleCancel = async (id: string) => {
    await vacationsApi.cancelRequest(id);
    refreshAll();
  };

  const handleSaveSettings = async (next: VacationSettingsDto) => {
    setSettingsError(null);
    setSettingsSaved(false);
    try {
      await vacationsApi.updateSettings(next);
      setSettingsSaved(true);
      refreshAll();
    } catch (err: any) {
      setSettingsError(err?.response?.data?.message || 'Failed to save settings.');
    }
  };

  const handleAddHoliday = async () => {
    if (!newHolidayDate || !newHolidayName.trim()) return;
    await vacationsApi.addHoliday({ date: newHolidayDate, name: newHolidayName.trim() });
    setNewHolidayDate('');
    setNewHolidayName('');
    refreshAll();
  };

  const firstTrackedType = activeLeaveTypes.find((t) => t.tracksBalance);

  return (
    <Box sx={{ p: 3, display: 'flex', flexDirection: 'column', gap: 2.5 }}>
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 2 }}>
        <Box>
          <Typography variant="h4" fontWeight={700}>
            Vacations &amp; Leave
          </Typography>
          <Typography variant="body2" color="text.secondary">
            Request time off, view team availability, and manage leave policies.
          </Typography>
        </Box>
        <Box sx={{ display: 'flex', gap: 1.5, alignItems: 'center' }}>
          <TextField
            label="Year"
            type="number"
            size="small"
            value={year}
            onChange={(e) => setYear(Number(e.target.value) || now.getFullYear())}
            sx={{ width: 100 }}
          />
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => setRequestOpen(true)}>
            Request Leave
          </Button>
        </Box>
      </Box>

      <Tabs value={tab} onChange={(_e, v) => setTab(v)}>
        <Tab label="My Leave" />
        <Tab label="Team Calendar" />
        {canReview && <Tab label={`Approvals (${pendingRequests.length})`} />}
        {canReview && <Tab label="Allowances" />}
        {isHigherMgmt && <Tab label="Settings" />}
      </Tabs>

      {tab === 0 && (
        <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2.5 }}>
          <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(220px, 1fr))', gap: 2 }}>
            {myBalances.map((b) => (
              <Card key={b.leaveTypeId} variant="outlined">
                <CardContent>
                  <Typography variant="subtitle2" color="text.secondary">
                    {b.leaveTypeName} ({b.year})
                  </Typography>
                  <Typography variant="h4" fontWeight={700} sx={{ my: 0.5 }}>
                    {b.remainingDays} d
                  </Typography>
                  <Typography variant="caption" color="text.secondary">
                    Allowance: {b.totalAllowanceDays} • Used: {b.usedDays} • Pending: {b.pendingDays}
                  </Typography>
                </CardContent>
              </Card>
            ))}
          </Box>

          <Card variant="outlined">
            <CardContent>
              <Typography variant="h6" fontWeight={600} sx={{ mb: 1.5 }}>
                My Requests ({year})
              </Typography>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Type</TableCell>
                    <TableCell>Dates</TableCell>
                    <TableCell>Days</TableCell>
                    <TableCell>Status</TableCell>
                    <TableCell>Reason</TableCell>
                    <TableCell>Reviewer</TableCell>
                    <TableCell align="right">Actions</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {myRequests.length === 0 ? (
                    <TableRow>
                      <TableCell colSpan={7} align="center">
                        No leave requests for {year}.
                      </TableCell>
                    </TableRow>
                  ) : (
                    myRequests.map((r) => (
                      <TableRow key={r.id}>
                        <TableCell>
                          <Chip
                            size="small"
                            label={r.leaveTypeName}
                            sx={{ bgcolor: r.leaveTypeColor, color: '#fff' }}
                          />
                        </TableCell>
                        <TableCell>
                          {r.startDate} – {r.endDate} {r.isHalfDay ? '(Half)' : ''}
                        </TableCell>
                        <TableCell>{r.totalDays}</TableCell>
                        <TableCell>
                          <Chip size="small" label={r.status} color={statusColor(r.status)} />
                        </TableCell>
                        <TableCell>{r.reason || '—'}</TableCell>
                        <TableCell>
                          {r.autoApproved ? 'Auto-approved' : r.reviewedByName || '—'}
                        </TableCell>
                        <TableCell align="right">
                          {(r.status === 'Pending' || r.status === 'Approved') && (
                            <Button size="small" color="error" onClick={() => handleCancel(r.id)}>
                              Cancel
                            </Button>
                          )}
                        </TableCell>
                      </TableRow>
                    ))
                  )}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        </Box>
      )}

      {tab === 1 && (
        <Card variant="outlined">
          <CardContent sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <Typography variant="h6" fontWeight={600}>
                Team Leave Calendar
              </Typography>
              <FormControl size="small" sx={{ width: 140 }}>
                <InputLabel>Month</InputLabel>
                <Select value={month} label="Month" onChange={(e) => setMonth(Number(e.target.value))}>
                  {Array.from({ length: 12 }, (_, i) => i + 1).map((m) => (
                    <MenuItem key={m} value={m}>
                      {new Date(2000, m - 1, 1).toLocaleString('en', { month: 'long' })}
                    </MenuItem>
                  ))}
                </Select>
              </FormControl>
            </Box>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Employee</TableCell>
                  <TableCell>Department</TableCell>
                  <TableCell>Type</TableCell>
                  <TableCell>Dates</TableCell>
                  <TableCell>Days</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {calendarEntries.length === 0 ? (
                  <TableRow>
                    <TableCell colSpan={5} align="center">
                      No approved leave in this month.
                    </TableCell>
                  </TableRow>
                ) : (
                  calendarEntries.map((e) => (
                    <TableRow key={e.requestId}>
                      <TableCell>{e.employeeName}</TableCell>
                      <TableCell>{e.department}</TableCell>
                      <TableCell>
                        <Chip
                          size="small"
                          label={e.leaveTypeName}
                          sx={{ bgcolor: e.leaveTypeColor, color: '#fff' }}
                        />
                      </TableCell>
                      <TableCell>
                        {e.startDate} – {e.endDate} {e.isHalfDay ? '(Half)' : ''}
                      </TableCell>
                      <TableCell>{e.totalDays}</TableCell>
                    </TableRow>
                  ))
                )}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}

      {canReview && tab === 2 && (
        <Card variant="outlined">
          <CardContent>
            <Typography variant="h6" fontWeight={600} sx={{ mb: 1.5 }}>
              Pending Approvals
            </Typography>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Employee</TableCell>
                  <TableCell>Type</TableCell>
                  <TableCell>Dates</TableCell>
                  <TableCell>Days</TableCell>
                  <TableCell>Reason</TableCell>
                  <TableCell align="right">Actions</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {pendingRequests.length === 0 ? (
                  <TableRow>
                    <TableCell colSpan={6} align="center">
                      No pending requests.
                    </TableCell>
                  </TableRow>
                ) : (
                  pendingRequests.map((r) => {
                    const isOwn = r.employeeId === currentUser?.id;
                    return (
                      <TableRow key={r.id}>
                        <TableCell>
                          {r.employeeName} ({r.department})
                        </TableCell>
                        <TableCell>
                          <Chip
                            size="small"
                            label={r.leaveTypeName}
                            sx={{ bgcolor: r.leaveTypeColor, color: '#fff' }}
                          />
                        </TableCell>
                        <TableCell>
                          {r.startDate} – {r.endDate}
                        </TableCell>
                        <TableCell>{r.totalDays}</TableCell>
                        <TableCell>{r.reason || '—'}</TableCell>
                        <TableCell align="right">
                          <Tooltip title={isOwn ? 'You cannot review your own request' : 'Approve'}>
                            <span>
                              <IconButton
                                size="small"
                                color="success"
                                disabled={isOwn}
                                onClick={() => setReviewTarget({ req: r, mode: 'approve' })}
                              >
                                <CheckIcon fontSize="small" />
                              </IconButton>
                            </span>
                          </Tooltip>
                          <Tooltip title={isOwn ? 'You cannot review your own request' : 'Reject'}>
                            <span>
                              <IconButton
                                size="small"
                                color="error"
                                disabled={isOwn}
                                onClick={() => setReviewTarget({ req: r, mode: 'reject' })}
                              >
                                <CloseIcon fontSize="small" />
                              </IconButton>
                            </span>
                          </Tooltip>
                        </TableCell>
                      </TableRow>
                    );
                  })
                )}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}

      {canReview && tab === 3 && (
        <Card variant="outlined">
          <CardContent>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 1.5 }}>
              <Typography variant="h6" fontWeight={600}>
                Employee Leave Allowances ({year})
              </Typography>
              {isHigherMgmt && firstTrackedType && (
                <Button variant="outlined" onClick={() => setBulkGrantOpen(true)}>
                  Bulk Grant Yearly
                </Button>
              )}
            </Box>
            <Table size="small">
              <TableHead>
                <TableRow>
                  <TableCell>Employee</TableCell>
                  <TableCell>Leave Type</TableCell>
                  <TableCell align="right">Entitled</TableCell>
                  <TableCell align="right">Carried</TableCell>
                  <TableCell align="right">Adjusted</TableCell>
                  <TableCell align="right">Used</TableCell>
                  <TableCell align="right">Remaining</TableCell>
                  {isHigherMgmt && <TableCell align="right">Edit</TableCell>}
                </TableRow>
              </TableHead>
              <TableBody>
                {allAllowances.map((b) => (
                  <TableRow key={`${b.employeeId}-${b.leaveTypeId}`}>
                    <TableCell>{b.employeeName}</TableCell>
                    <TableCell>{b.leaveTypeName}</TableCell>
                    <TableCell align="right">{b.entitledDays}</TableCell>
                    <TableCell align="right">{b.carriedOverDays}</TableCell>
                    <TableCell align="right">{b.adjustedDays}</TableCell>
                    <TableCell align="right">{b.usedDays}</TableCell>
                    <TableCell align="right">
                      <strong>{b.remainingDays}</strong>
                    </TableCell>
                    {isHigherMgmt && (
                      <TableCell align="right">
                        <IconButton size="small" onClick={() => setAdjustTarget(b)}>
                          <EditIcon fontSize="small" />
                        </IconButton>
                      </TableCell>
                    )}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}

      {isHigherMgmt && tab === 4 && (
        <Box sx={{ display: 'flex', flexDirection: 'column', gap: 2.5 }}>
          <Card variant="outlined">
            <CardContent>
              <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 1.5 }}>
                <Typography variant="h6" fontWeight={600}>
                  Leave Types
                </Typography>
                <Button
                  variant="contained"
                  size="small"
                  startIcon={<AddIcon />}
                  onClick={() => setLeaveTypeDialog({ open: true, item: null })}
                >
                  Add Leave Type
                </Button>
              </Box>
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Name</TableCell>
                    <TableCell>Code</TableCell>
                    <TableCell>Paid</TableCell>
                    <TableCell>Tracks Balance</TableCell>
                    <TableCell>Default Days</TableCell>
                    <TableCell>Status</TableCell>
                    <TableCell align="right">Actions</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {leaveTypes.map((t) => (
                    <TableRow key={t.id}>
                      <TableCell>
                        <Chip size="small" label={t.name} sx={{ bgcolor: t.color, color: '#fff' }} />
                      </TableCell>
                      <TableCell>{t.code}</TableCell>
                      <TableCell>{t.isPaid ? 'Yes' : 'No'}</TableCell>
                      <TableCell>{t.tracksBalance ? 'Yes' : 'Unlimited'}</TableCell>
                      <TableCell>{t.tracksBalance ? t.defaultAnnualDays : '—'}</TableCell>
                      <TableCell>{t.isActive ? 'Active' : 'Inactive'}</TableCell>
                      <TableCell align="right">
                        <IconButton size="small" onClick={() => setLeaveTypeDialog({ open: true, item: t })}>
                          <EditIcon fontSize="small" />
                        </IconButton>
                        {t.isActive && (
                          <IconButton
                            size="small"
                            color="error"
                            onClick={async () => {
                              await vacationsApi.deactivateLeaveType(t.id);
                              refreshAll();
                            }}
                          >
                            <DeleteIcon fontSize="small" />
                          </IconButton>
                        )}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>

          {settings && (
            <Card variant="outlined">
              <CardContent sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
                <Typography variant="h6" fontWeight={600}>
                  Policy &amp; Working Week
                </Typography>
                {settingsError && <Alert severity="error">{settingsError}</Alert>}
                {settingsSaved && <Alert severity="success">Settings saved.</Alert>}
                <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
                  {DAY_LABELS.map((label, idx) => (
                    <FormControlLabel
                      key={label}
                      control={
                        <Checkbox
                          checked={settings.workingDays.includes(idx)}
                          onChange={(e) => {
                            const next = e.target.checked
                              ? [...settings.workingDays, idx]
                              : settings.workingDays.filter((d) => d !== idx);
                            handleSaveSettings({ ...settings, workingDays: next });
                          }}
                        />
                      }
                      label={label}
                    />
                  ))}
                </Box>
                <Box sx={{ display: 'flex', gap: 2, flexWrap: 'wrap', alignItems: 'center' }}>
                  <FormControl size="small" sx={{ minWidth: 240 }}>
                    <InputLabel>Sole HigherManagement Fallback</InputLabel>
                    <Select
                      value={settings.soleApproverFallback}
                      label="Sole HigherManagement Fallback"
                      onChange={(e) =>
                        handleSaveSettings({
                          ...settings,
                          soleApproverFallback: e.target.value as SoleApproverFallback,
                        })
                      }
                    >
                      <MenuItem value="Block">Block (requires another HigherManagement)</MenuItem>
                      <MenuItem value="AutoApprove">Auto-approve with audit flag</MenuItem>
                    </Select>
                  </FormControl>
                  <FormControlLabel
                    control={
                      <Switch
                        checked={settings.carryOverEnabled}
                        onChange={(e) =>
                          handleSaveSettings({ ...settings, carryOverEnabled: e.target.checked })
                        }
                      />
                    }
                    label="Allow carry-over"
                  />
                </Box>
              </CardContent>
            </Card>
          )}

          <Card variant="outlined">
            <CardContent sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
              <Typography variant="h6" fontWeight={600}>
                Public Holidays ({year})
              </Typography>
              <Box sx={{ display: 'flex', gap: 1.5, alignItems: 'center' }}>
                <TextField
                  label="Date"
                  type="date"
                  size="small"
                  value={newHolidayDate}
                  onChange={(e) => setNewHolidayDate(e.target.value)}
                  InputLabelProps={{ shrink: true }}
                />
                <TextField
                  label="Holiday Name"
                  size="small"
                  value={newHolidayName}
                  onChange={(e) => setNewHolidayName(e.target.value)}
                />
                <Button variant="outlined" onClick={handleAddHoliday}>
                  Add
                </Button>
              </Box>
              <Table size="small">
                <TableBody>
                  {holidays.map((h) => (
                    <TableRow key={h.id}>
                      <TableCell>{h.date}</TableCell>
                      <TableCell>{h.name}</TableCell>
                      <TableCell align="right">
                        <IconButton
                          size="small"
                          color="error"
                          onClick={async () => {
                            await vacationsApi.deleteHoliday(h.id);
                            refreshAll();
                          }}
                        >
                          <DeleteIcon fontSize="small" />
                        </IconButton>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        </Box>
      )}

      <RequestVacationDialog
        open={requestOpen}
        onClose={() => setRequestOpen(false)}
        onSuccess={refreshAll}
        leaveTypes={activeLeaveTypes}
        balances={myBalances}
        settings={settings}
        holidays={holidays}
      />

      <ReviewVacationDialog
        open={Boolean(reviewTarget)}
        mode={reviewTarget?.mode ?? 'approve'}
        request={reviewTarget?.req ?? null}
        onClose={() => setReviewTarget(null)}
        onSuccess={refreshAll}
      />

      <AdjustAllowanceDialog
        open={Boolean(adjustTarget)}
        balance={adjustTarget}
        year={year}
        onClose={() => setAdjustTarget(null)}
        onSuccess={refreshAll}
      />

      {firstTrackedType && (
        <BulkGrantVacationDialog
          open={bulkGrantOpen}
          defaultYear={year}
          leaveTypeId={firstTrackedType.id}
          leaveTypeName={firstTrackedType.name}
          onClose={() => setBulkGrantOpen(false)}
          onSuccess={refreshAll}
        />
      )}

      <LeaveTypeDialog
        open={leaveTypeDialog.open}
        leaveType={leaveTypeDialog.item}
        onClose={() => setLeaveTypeDialog({ open: false, item: null })}
        onSuccess={refreshAll}
      />
    </Box>
  );
};
