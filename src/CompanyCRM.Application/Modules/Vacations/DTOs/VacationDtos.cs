namespace CompanyCRM.Application.Modules.Vacations.DTOs;

public record LeaveTypeDto(
    Guid Id,
    string Code,
    string Name,
    string Color,
    bool IsActive,
    bool IsPaid,
    bool TracksBalance,
    decimal DefaultAnnualDays,
    bool AllowNegativeBalance,
    bool RequiresApproval,
    bool RequiresReason,
    decimal? MaxDaysPerRequest,
    int MinNoticeDays,
    bool AllowRetroactive,
    bool AllowHalfDay,
    bool CountsAgainstCapacity,
    int SortOrder
);

public record VacationSettingsDto(
    int[] WorkingDays,
    decimal HoursPerDay,
    SoleApproverFallback SoleApproverFallback,
    bool CarryOverEnabled,
    decimal MaxCarryOverDays
);

public record PublicHolidayDto(Guid Id, DateOnly Date, string Name);

public record CreatePublicHolidayDto(DateOnly Date, string Name);

public record VacationBalanceDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string Department,
    Guid LeaveTypeId,
    string LeaveTypeName,
    int Year,
    decimal EntitledDays,
    decimal CarriedOverDays,
    decimal AdjustedDays,
    decimal TotalAllowanceDays,
    decimal UsedDays,
    decimal PendingDays,
    decimal RemainingDays,
    DateTimeOffset UpdatedAt
);

public record VacationBalanceAdjustmentDto(
    Guid Id,
    Guid EmployeeId,
    Guid LeaveTypeId,
    int Year,
    VacationAdjustmentType AdjustmentType,
    decimal DeltaDays,
    decimal PreviousTotalDays,
    decimal NewTotalDays,
    string Reason,
    Guid ChangedByEmployeeId,
    string ChangedByName,
    DateTimeOffset ChangedAt
);

public record VacationRequestDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    string Department,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string LeaveTypeColor,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    decimal TotalDays,
    VacationRequestStatus Status,
    string? Reason,
    Guid? ReviewedByEmployeeId,
    string? ReviewedByName,
    DateTimeOffset? ReviewedAt,
    string? ReviewerComment,
    bool AutoApproved,
    DateTimeOffset CreatedAt
);

public record CreateVacationRequestDto(
    Guid LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay = false,
    string? Reason = null
);

public record ReviewVacationRequestDto(
    string? Comment = null
);

public record SetYearlyAllowanceDto(
    Guid LeaveTypeId,
    int Year,
    decimal EntitledDays,
    decimal CarriedOverDays,
    string Reason
);

public record AdjustVacationDaysDto(
    Guid LeaveTypeId,
    int Year,
    decimal DeltaDays,
    string Reason
);

public record BulkGrantYearlyVacationDto(
    Guid LeaveTypeId,
    int Year,
    decimal? DefaultEntitledDays = null,
    bool CarryOverUnused = false,
    decimal? MaxCarryOverDays = null,
    bool OverwriteExisting = false,
    string Reason = "Annual vacation grant"
);

public record BulkGrantResultDto(
    int Year,
    int EmployeesProcessed,
    int CreatedCount,
    int UpdatedCount,
    int SkippedCount
);

public record TeamVacationCalendarEntryDto(
    Guid RequestId,
    Guid EmployeeId,
    string EmployeeName,
    string Department,
    Guid LeaveTypeId,
    string LeaveTypeName,
    string LeaveTypeColor,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsHalfDay,
    decimal TotalDays
);
