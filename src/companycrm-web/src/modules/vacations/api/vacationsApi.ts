import { apiClient } from '@/shared/api/apiClient';

export type VacationRequestStatus = 'Pending' | 'Approved' | 'Rejected' | 'Cancelled';
export type VacationAdjustmentType =
  | 'AnnualGrant'
  | 'ManualAdjustment'
  | 'CarryOver'
  | 'CarryOverExpiry'
  | 'PolicyDefault';
export type SoleApproverFallback = 'Block' | 'AutoApprove';

export interface LeaveTypeDto {
  id: string;
  code: string;
  name: string;
  color: string;
  isActive: boolean;
  isPaid: boolean;
  tracksBalance: boolean;
  defaultAnnualDays: number;
  allowNegativeBalance: boolean;
  requiresApproval: boolean;
  requiresReason: boolean;
  maxDaysPerRequest?: number | null;
  minNoticeDays: number;
  allowRetroactive: boolean;
  allowHalfDay: boolean;
  countsAgainstCapacity: boolean;
  sortOrder: number;
}

export interface VacationSettingsDto {
  workingDays: number[];
  hoursPerDay: number;
  soleApproverFallback: SoleApproverFallback;
  carryOverEnabled: boolean;
  maxCarryOverDays: number;
}

export interface PublicHolidayDto {
  id: string;
  date: string;
  name: string;
}

export interface CreatePublicHolidayDto {
  date: string;
  name: string;
}

export interface VacationBalanceDto {
  id: string;
  employeeId: string;
  employeeName: string;
  department: string;
  leaveTypeId: string;
  leaveTypeName: string;
  year: number;
  entitledDays: number;
  carriedOverDays: number;
  adjustedDays: number;
  totalAllowanceDays: number;
  usedDays: number;
  pendingDays: number;
  remainingDays: number;
  updatedAt: string;
}

export interface VacationBalanceAdjustmentDto {
  id: string;
  employeeId: string;
  leaveTypeId: string;
  year: number;
  adjustmentType: VacationAdjustmentType;
  deltaDays: number;
  previousTotalDays: number;
  newTotalDays: number;
  reason: string;
  changedByEmployeeId: string;
  changedByName: string;
  changedAt: string;
}

export interface VacationRequestDto {
  id: string;
  employeeId: string;
  employeeName: string;
  department: string;
  leaveTypeId: string;
  leaveTypeName: string;
  leaveTypeColor: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  totalDays: number;
  status: VacationRequestStatus;
  reason?: string | null;
  reviewedByEmployeeId?: string | null;
  reviewedByName?: string | null;
  reviewedAt?: string | null;
  reviewerComment?: string | null;
  autoApproved: boolean;
  createdAt: string;
}

export interface CreateVacationRequestDto {
  leaveTypeId: string;
  startDate: string;
  endDate: string;
  isHalfDay?: boolean;
  reason?: string | null;
}

export interface SetYearlyAllowanceDto {
  leaveTypeId: string;
  year: number;
  entitledDays: number;
  carriedOverDays: number;
  reason: string;
}

export interface AdjustVacationDaysDto {
  leaveTypeId: string;
  year: number;
  deltaDays: number;
  reason: string;
}

export interface BulkGrantYearlyVacationDto {
  leaveTypeId: string;
  year: number;
  defaultEntitledDays?: number | null;
  carryOverUnused: boolean;
  maxCarryOverDays?: number | null;
  overwriteExisting: boolean;
  reason: string;
}

export interface BulkGrantResultDto {
  year: number;
  employeesProcessed: number;
  createdCount: number;
  updatedCount: number;
  skippedCount: number;
}

export interface TeamVacationCalendarEntryDto {
  requestId: string;
  employeeId: string;
  employeeName: string;
  department: string;
  leaveTypeId: string;
  leaveTypeName: string;
  leaveTypeColor: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  totalDays: number;
}

export const vacationsApi = {
  getLeaveTypes: async (includeInactive = false): Promise<LeaveTypeDto[]> => {
    const { data } = await apiClient.get<LeaveTypeDto[]>('/vacations/leave-types', {
      params: { includeInactive },
    });
    return data;
  },

  createLeaveType: async (payload: Omit<LeaveTypeDto, 'id'>): Promise<LeaveTypeDto> => {
    const { data } = await apiClient.post<LeaveTypeDto>('/vacations/leave-types', payload);
    return data;
  },

  updateLeaveType: async (id: string, payload: LeaveTypeDto): Promise<LeaveTypeDto> => {
    const { data } = await apiClient.put<LeaveTypeDto>(`/vacations/leave-types/${id}`, payload);
    return data;
  },

  deactivateLeaveType: async (id: string): Promise<void> => {
    await apiClient.delete(`/vacations/leave-types/${id}`);
  },

  getSettings: async (): Promise<VacationSettingsDto> => {
    const { data } = await apiClient.get<VacationSettingsDto>('/vacations/settings');
    return data;
  },

  updateSettings: async (payload: VacationSettingsDto): Promise<VacationSettingsDto> => {
    const { data } = await apiClient.put<VacationSettingsDto>('/vacations/settings', payload);
    return data;
  },

  getHolidays: async (year?: number): Promise<PublicHolidayDto[]> => {
    const { data } = await apiClient.get<PublicHolidayDto[]>('/vacations/holidays', {
      params: year ? { year } : undefined,
    });
    return data;
  },

  addHoliday: async (payload: CreatePublicHolidayDto): Promise<PublicHolidayDto> => {
    const { data } = await apiClient.post<PublicHolidayDto>('/vacations/holidays', payload);
    return data;
  },

  deleteHoliday: async (id: string): Promise<void> => {
    await apiClient.delete(`/vacations/holidays/${id}`);
  },

  getMyBalances: async (year?: number): Promise<VacationBalanceDto[]> => {
    const { data } = await apiClient.get<VacationBalanceDto[]>('/vacations/my-balances', {
      params: year ? { year } : undefined,
    });
    return data;
  },

  getRequests: async (params?: {
    year?: number;
    status?: VacationRequestStatus;
    employeeId?: string;
  }): Promise<VacationRequestDto[]> => {
    const { data } = await apiClient.get<VacationRequestDto[]>('/vacations/requests', { params });
    return data;
  },

  createRequest: async (payload: CreateVacationRequestDto): Promise<VacationRequestDto> => {
    const { data } = await apiClient.post<VacationRequestDto>('/vacations/requests', payload);
    return data;
  },

  cancelRequest: async (id: string): Promise<VacationRequestDto> => {
    const { data } = await apiClient.post<VacationRequestDto>(`/vacations/requests/${id}/cancel`);
    return data;
  },

  approveRequest: async (id: string, comment?: string): Promise<VacationRequestDto> => {
    const { data } = await apiClient.post<VacationRequestDto>(`/vacations/requests/${id}/approve`, {
      comment: comment || null,
    });
    return data;
  },

  rejectRequest: async (id: string, comment?: string): Promise<VacationRequestDto> => {
    const { data } = await apiClient.post<VacationRequestDto>(`/vacations/requests/${id}/reject`, {
      comment: comment || null,
    });
    return data;
  },

  getAllowances: async (year?: number): Promise<VacationBalanceDto[]> => {
    const { data } = await apiClient.get<VacationBalanceDto[]>('/vacations/allowances', {
      params: year ? { year } : undefined,
    });
    return data;
  },

  setYearlyAllowance: async (
    employeeId: string,
    payload: SetYearlyAllowanceDto
  ): Promise<VacationBalanceDto> => {
    const { data } = await apiClient.put<VacationBalanceDto>(
      `/vacations/allowances/${employeeId}`,
      payload
    );
    return data;
  },

  adjustVacationDays: async (
    employeeId: string,
    payload: AdjustVacationDaysDto
  ): Promise<VacationBalanceDto> => {
    const { data } = await apiClient.post<VacationBalanceDto>(
      `/vacations/allowances/${employeeId}/adjust`,
      payload
    );
    return data;
  },

  bulkGrantYearlyVacation: async (
    payload: BulkGrantYearlyVacationDto
  ): Promise<BulkGrantResultDto> => {
    const { data } = await apiClient.post<BulkGrantResultDto>(
      '/vacations/allowances/grant-year',
      payload
    );
    return data;
  },

  getAdjustmentHistory: async (
    employeeId: string,
    year?: number
  ): Promise<VacationBalanceAdjustmentDto[]> => {
    const { data } = await apiClient.get<VacationBalanceAdjustmentDto[]>(
      `/vacations/allowances/${employeeId}/history`,
      { params: year ? { year } : undefined }
    );
    return data;
  },

  getTeamCalendar: async (
    year: number,
    month: number
  ): Promise<TeamVacationCalendarEntryDto[]> => {
    const { data } = await apiClient.get<TeamVacationCalendarEntryDto[]>('/vacations/calendar', {
      params: { year, month },
    });
    return data;
  },
};
