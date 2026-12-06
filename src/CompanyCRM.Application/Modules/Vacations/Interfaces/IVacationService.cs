namespace CompanyCRM.Application.Modules.Vacations.Interfaces;

public interface IVacationService
{
    // Configuration
    Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive, CancellationToken ct = default);
    Task<LeaveTypeDto> CreateLeaveTypeAsync(LeaveTypeDto dto, CancellationToken ct = default);
    Task<LeaveTypeDto> UpdateLeaveTypeAsync(Guid id, LeaveTypeDto dto, CancellationToken ct = default);
    Task DeactivateLeaveTypeAsync(Guid id, CancellationToken ct = default);
    Task<VacationSettingsDto> GetSettingsAsync(CancellationToken ct = default);
    Task<VacationSettingsDto> UpdateSettingsAsync(VacationSettingsDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<PublicHolidayDto>> GetHolidaysAsync(int? year, CancellationToken ct = default);
    Task<PublicHolidayDto> AddHolidayAsync(CreatePublicHolidayDto dto, CancellationToken ct = default);
    Task DeleteHolidayAsync(Guid id, CancellationToken ct = default);

    // Balances (one per tracked leave type)
    Task<IReadOnlyList<VacationBalanceDto>> GetEmployeeBalancesAsync(Guid employeeId, int year, CancellationToken ct = default);
    Task<IReadOnlyList<VacationBalanceDto>> GetAllBalancesAsync(int year, CancellationToken ct = default);

    // Requests
    Task<IReadOnlyList<VacationRequestDto>> GetRequestsAsync(
        Guid? employeeId,
        int? year,
        VacationRequestStatus? status,
        CancellationToken ct = default);
    Task<VacationRequestDto> CreateRequestAsync(Guid employeeId, CreateVacationRequestDto request, CancellationToken ct = default);
    Task<VacationRequestDto> CancelRequestAsync(Guid requestId, Guid callerId, bool isHigherManagement, CancellationToken ct = default);
    Task<VacationRequestDto> ApproveRequestAsync(Guid requestId, Guid reviewerId, AppRole reviewerRole, ReviewVacationRequestDto? review, CancellationToken ct = default);
    Task<VacationRequestDto> RejectRequestAsync(Guid requestId, Guid reviewerId, AppRole reviewerRole, ReviewVacationRequestDto? review, CancellationToken ct = default);

    // Allowance management (HigherManagement)
    Task<VacationBalanceDto> SetYearlyAllowanceAsync(Guid employeeId, Guid managerId, SetYearlyAllowanceDto dto, CancellationToken ct = default);
    Task<VacationBalanceDto> AdjustVacationDaysAsync(Guid employeeId, Guid managerId, AdjustVacationDaysDto dto, CancellationToken ct = default);
    Task<BulkGrantResultDto> BulkGrantYearlyVacationAsync(Guid managerId, BulkGrantYearlyVacationDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<VacationBalanceAdjustmentDto>> GetAdjustmentHistoryAsync(Guid employeeId, int? year, CancellationToken ct = default);

    Task<IReadOnlyList<TeamVacationCalendarEntryDto>> GetTeamCalendarAsync(int year, int month, CancellationToken ct = default);
}
