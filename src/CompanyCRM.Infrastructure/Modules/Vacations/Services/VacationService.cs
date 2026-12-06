using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Services;

public class VacationService : IVacationService
{
    private readonly CrmDbContext _db;

    public VacationService(CrmDbContext db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------ configuration

    public async Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive, CancellationToken ct = default)
    {
        await EnsureDefaultsAsync(ct);
        var query = _db.LeaveTypeDefinitions.AsNoTracking().AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(t => t.IsActive);
        }

        var items = await query.OrderBy(t => t.SortOrder).ThenBy(t => t.Name).ToListAsync(ct);
        return items.Select(MapLeaveType).ToList();
    }

    public async Task<LeaveTypeDto> CreateLeaveTypeAsync(LeaveTypeDto dto, CancellationToken ct = default)
    {
        await EnsureDefaultsAsync(ct);
        ValidateLeaveType(dto);

        var code = dto.Code.Trim().ToUpperInvariant();
        if (await _db.LeaveTypeDefinitions.AnyAsync(t => t.Code == code, ct))
        {
            throw new InvalidOperationException($"Leave type with code '{code}' already exists.");
        }

        var entity = new LeaveTypeDefinition { Code = code, CreatedAt = DateTimeOffset.UtcNow };
        ApplyLeaveType(entity, dto);
        _db.LeaveTypeDefinitions.Add(entity);
        await _db.SaveChangesAsync(ct);
        return MapLeaveType(entity);
    }

    public async Task<LeaveTypeDto> UpdateLeaveTypeAsync(Guid id, LeaveTypeDto dto, CancellationToken ct = default)
    {
        ValidateLeaveType(dto);
        var entity = await _db.LeaveTypeDefinitions.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new KeyNotFoundException($"Leave type '{id}' not found.");

        ApplyLeaveType(entity, dto);
        await _db.SaveChangesAsync(ct);
        return MapLeaveType(entity);
    }

    public async Task DeactivateLeaveTypeAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.LeaveTypeDefinitions.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new KeyNotFoundException($"Leave type '{id}' not found.");

        // Soft-disable only: existing requests and balances keep referencing the type.
        entity.IsActive = false;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<VacationSettingsDto> GetSettingsAsync(CancellationToken ct = default)
    {
        var settings = await GetOrCreateSettingsAsync(ct);
        return MapSettings(settings);
    }

    public async Task<VacationSettingsDto> UpdateSettingsAsync(VacationSettingsDto dto, CancellationToken ct = default)
    {
        if (dto.WorkingDays is null || dto.WorkingDays.Length == 0 || dto.WorkingDays.Any(d => d is < 0 or > 6))
        {
            throw new ArgumentException("At least one working day (0=Sunday..6=Saturday) is required.");
        }

        if (dto.HoursPerDay is <= 0 or > 24)
        {
            throw new ArgumentException("HoursPerDay must be between 0 and 24.");
        }

        if (dto.MaxCarryOverDays < 0)
        {
            throw new ArgumentException("MaxCarryOverDays must be non-negative.");
        }

        var settings = await GetOrCreateSettingsAsync(ct);
        settings.WorkingDaysMask = dto.WorkingDays.Distinct().Aggregate(0, (mask, d) => mask | (1 << d));
        settings.HoursPerDay = dto.HoursPerDay;
        settings.SoleApproverFallback = dto.SoleApproverFallback;
        settings.CarryOverEnabled = dto.CarryOverEnabled;
        settings.MaxCarryOverDays = dto.MaxCarryOverDays;
        settings.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return MapSettings(settings);
    }

    public async Task<IReadOnlyList<PublicHolidayDto>> GetHolidaysAsync(int? year, CancellationToken ct = default)
    {
        var query = _db.PublicHolidays.AsNoTracking().AsQueryable();
        if (year.HasValue)
        {
            var start = new DateOnly(year.Value, 1, 1);
            var end = new DateOnly(year.Value, 12, 31);
            query = query.Where(h => h.Date >= start && h.Date <= end);
        }

        var items = await query.OrderBy(h => h.Date).ToListAsync(ct);
        return items.Select(h => new PublicHolidayDto(h.Id, h.Date, h.Name)).ToList();
    }

    public async Task<PublicHolidayDto> AddHolidayAsync(CreatePublicHolidayDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ArgumentException("Holiday name is required.");
        }

        if (await _db.PublicHolidays.AnyAsync(h => h.Date == dto.Date, ct))
        {
            throw new InvalidOperationException($"A holiday already exists on {dto.Date:yyyy-MM-dd}.");
        }

        var entity = new PublicHoliday { Date = dto.Date, Name = dto.Name.Trim(), CreatedAt = DateTimeOffset.UtcNow };
        _db.PublicHolidays.Add(entity);
        await _db.SaveChangesAsync(ct);
        return new PublicHolidayDto(entity.Id, entity.Date, entity.Name);
    }

    public async Task DeleteHolidayAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.PublicHolidays.FirstOrDefaultAsync(h => h.Id == id, ct)
            ?? throw new KeyNotFoundException($"Holiday '{id}' not found.");
        _db.PublicHolidays.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }

    // ------------------------------------------------------------------ balances

    public async Task<IReadOnlyList<VacationBalanceDto>> GetEmployeeBalancesAsync(Guid employeeId, int year, CancellationToken ct = default)
    {
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new KeyNotFoundException($"Employee '{employeeId}' not found.");
        }

        return await ComputeBalancesAsync(employeeId, null, year, ct);
    }

    public Task<IReadOnlyList<VacationBalanceDto>> GetAllBalancesAsync(int year, CancellationToken ct = default)
        => ComputeBalancesAsync(null, null, year, ct);

    private async Task<VacationBalanceDto> GetBalanceAsync(Guid employeeId, Guid leaveTypeId, int year, CancellationToken ct)
    {
        var list = await ComputeBalancesAsync(employeeId, leaveTypeId, year, ct);
        return list.FirstOrDefault()
            ?? throw new KeyNotFoundException("Employee or tracked leave type not found.");
    }

    private async Task<IReadOnlyList<VacationBalanceDto>> ComputeBalancesAsync(
        Guid? employeeId, Guid? leaveTypeId, int year, CancellationToken ct)
    {
        await EnsureDefaultsAsync(ct);

        var typeQuery = _db.LeaveTypeDefinitions.AsNoTracking().Where(t => t.TracksBalance);
        if (leaveTypeId.HasValue)
        {
            typeQuery = typeQuery.Where(t => t.Id == leaveTypeId.Value);
        }
        else
        {
            typeQuery = typeQuery.Where(t => t.IsActive);
        }

        var types = await typeQuery.OrderBy(t => t.SortOrder).ThenBy(t => t.Name).ToListAsync(ct);

        var employeeQuery = _db.Employees.AsNoTracking().AsQueryable();
        if (employeeId.HasValue)
        {
            employeeQuery = employeeQuery.Where(e => e.Id == employeeId.Value);
        }

        var employees = await employeeQuery.OrderBy(e => e.FullName).ToListAsync(ct);

        var balanceQuery = _db.VacationBalances.AsNoTracking().Where(b => b.Year == year);
        if (employeeId.HasValue)
        {
            balanceQuery = balanceQuery.Where(b => b.EmployeeId == employeeId.Value);
        }

        var balances = (await balanceQuery.ToListAsync(ct))
            .ToDictionary(b => (b.EmployeeId, b.LeaveTypeId));

        var calendar = await LoadCalendarAsync(ct);
        var yearStart = new DateOnly(year, 1, 1);
        var yearEnd = new DateOnly(year, 12, 31);

        var requestQuery = _db.VacationRequests.AsNoTracking()
            .Where(r => (r.Status == VacationRequestStatus.Approved || r.Status == VacationRequestStatus.Pending) &&
                        r.StartDate <= yearEnd && r.EndDate >= yearStart);
        if (employeeId.HasValue)
        {
            requestQuery = requestQuery.Where(r => r.EmployeeId == employeeId.Value);
        }

        var used = new Dictionary<(Guid, Guid), decimal>();
        var pending = new Dictionary<(Guid, Guid), decimal>();
        foreach (var req in await requestQuery.ToListAsync(ct))
        {
            var days = SafeSplit(req, calendar).GetValueOrDefault(year);
            if (days <= 0) continue;

            var key = (req.EmployeeId, req.LeaveTypeId);
            if (req.Status == VacationRequestStatus.Approved) used[key] = used.GetValueOrDefault(key) + days;
            else pending[key] = pending.GetValueOrDefault(key) + days;
        }

        var result = new List<VacationBalanceDto>();
        foreach (var emp in employees)
        {
            foreach (var type in types)
            {
                balances.TryGetValue((emp.Id, type.Id), out var bal);
                var entitled = bal?.EntitledDays ?? 0m;
                var carried = bal?.CarriedOverDays ?? 0m;
                var adjusted = bal?.AdjustedDays ?? 0m;
                var total = entitled + carried + adjusted;
                var u = used.GetValueOrDefault((emp.Id, type.Id));
                var p = pending.GetValueOrDefault((emp.Id, type.Id));

                result.Add(new VacationBalanceDto(
                    bal?.Id ?? Guid.Empty, emp.Id, emp.FullName, emp.Department,
                    type.Id, type.Name, year, entitled, carried, adjusted, total, u, p,
                    total - u - p, bal?.UpdatedAt ?? emp.UpdatedAt));
            }
        }

        return result;
    }

    // ------------------------------------------------------------------ requests

    public async Task<IReadOnlyList<VacationRequestDto>> GetRequestsAsync(
        Guid? employeeId, int? year, VacationRequestStatus? status, CancellationToken ct = default)
    {
        var query = _db.VacationRequests
            .AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.ReviewedByEmployee)
            .Include(r => r.LeaveType)
            .AsQueryable();

        if (employeeId.HasValue)
        {
            query = query.Where(r => r.EmployeeId == employeeId.Value);
        }

        if (year.HasValue)
        {
            var yearStart = new DateOnly(year.Value, 1, 1);
            var yearEnd = new DateOnly(year.Value, 12, 31);
            query = query.Where(r => r.StartDate <= yearEnd && r.EndDate >= yearStart);
        }

        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        var items = (await query
            .OrderByDescending(r => r.StartDate)
            .ToListAsync(ct))
            .OrderByDescending(r => r.StartDate)
            .ThenByDescending(r => r.CreatedAt)
            .ToList();

        return items.Select(MapRequestDto).ToList();
    }

    public async Task<VacationRequestDto> CreateRequestAsync(
        Guid employeeId, CreateVacationRequestDto request, CancellationToken ct = default)
    {
        await EnsureDefaultsAsync(ct);

        var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId, ct)
            ?? throw new KeyNotFoundException($"Employee '{employeeId}' not found.");
        var type = await _db.LeaveTypeDefinitions.FirstOrDefaultAsync(t => t.Id == request.LeaveTypeId, ct)
            ?? throw new KeyNotFoundException($"Leave type '{request.LeaveTypeId}' not found.");
        var settings = await GetOrCreateSettingsAsync(ct);
        var calendar = await LoadCalendarAsync(ct);

        var totalDays = VacationCalculator.CalculateBusinessDays(request.StartDate, request.EndDate, request.IsHalfDay, calendar);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var policyError = VacationPolicyValidator.Validate(
            type, request.StartDate, request.EndDate, request.IsHalfDay, totalDays, request.Reason, today);
        if (policyError != null)
        {
            throw new InvalidOperationException(policyError);
        }

        var hasOverlap = await _db.VacationRequests.AnyAsync(r =>
            r.EmployeeId == employeeId &&
            (r.Status == VacationRequestStatus.Pending || r.Status == VacationRequestStatus.Approved) &&
            r.StartDate <= request.EndDate &&
            r.EndDate >= request.StartDate, ct);
        if (hasOverlap)
        {
            throw new InvalidOperationException("You already have a pending or approved leave request overlapping these dates.");
        }

        if (type.TracksBalance && !type.AllowNegativeBalance)
        {
            var daysByYear = VacationCalculator.SplitBusinessDaysByYear(request.StartDate, request.EndDate, request.IsHalfDay, calendar);
            foreach (var (yr, daysNeeded) in daysByYear)
            {
                var balance = await GetBalanceAsync(employeeId, type.Id, yr, ct);
                if (balance.RemainingDays < daysNeeded)
                {
                    throw new InvalidOperationException(
                        $"Insufficient {type.Name} balance for {yr}. Requested: {daysNeeded:0.##} days, available: {balance.RemainingDays:0.##} days.");
                }
            }
        }

        var status = VacationRequestStatus.Pending;
        var autoApproved = false;
        if (!type.RequiresApproval)
        {
            status = VacationRequestStatus.Approved;
            autoApproved = true;
        }
        else if (settings.SoleApproverFallback == SoleApproverFallback.AutoApprove)
        {
            var otherHm = await _db.Employees.CountAsync(e => e.Id != employeeId && e.Role == AppRole.HigherManagement, ct);
            var otherTl = await _db.Employees.CountAsync(e => e.Id != employeeId && e.Role == AppRole.TeamLead, ct);
            if (VacationApprovalPolicy.HasNoEligibleReviewer(employee.Role, otherHm, otherTl))
            {
                status = VacationRequestStatus.Approved;
                autoApproved = true;
            }
        }

        var entity = new VacationRequest
        {
            EmployeeId = employeeId,
            LeaveTypeId = type.Id,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsHalfDay = request.IsHalfDay,
            TotalDays = totalDays,
            Status = status,
            AutoApproved = autoApproved,
            Reason = request.Reason?.Trim(),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        if (autoApproved)
        {
            entity.ReviewedAt = DateTimeOffset.UtcNow;
            entity.ReviewerComment = "Auto-approved by policy.";
        }

        _db.VacationRequests.Add(entity);
        await _db.SaveChangesAsync(ct);

        entity.Employee = employee;
        entity.LeaveType = type;
        return MapRequestDto(entity);
    }

    public async Task<VacationRequestDto> CancelRequestAsync(
        Guid requestId, Guid callerId, bool isHigherManagement, CancellationToken ct = default)
    {
        var entity = await LoadRequestAsync(requestId, ct);

        if (entity.EmployeeId != callerId && !isHigherManagement)
        {
            throw new UnauthorizedAccessException("You can only cancel your own vacation requests.");
        }

        if (entity.Status == VacationRequestStatus.Cancelled)
        {
            throw new InvalidOperationException("Vacation request is already cancelled.");
        }

        if (entity.Status == VacationRequestStatus.Rejected)
        {
            throw new InvalidOperationException("Rejected vacation requests cannot be cancelled.");
        }

        if (entity.Status == VacationRequestStatus.Approved && !isHigherManagement &&
            entity.StartDate <= DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new InvalidOperationException("Approved vacation that has already started can only be cancelled by HigherManagement.");
        }

        entity.Status = VacationRequestStatus.Cancelled;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return MapRequestDto(entity);
    }

    public Task<VacationRequestDto> ApproveRequestAsync(
        Guid requestId, Guid reviewerId, AppRole reviewerRole, ReviewVacationRequestDto? review, CancellationToken ct = default)
        => ReviewAsync(requestId, reviewerId, reviewerRole, review, VacationRequestStatus.Approved, ct);

    public Task<VacationRequestDto> RejectRequestAsync(
        Guid requestId, Guid reviewerId, AppRole reviewerRole, ReviewVacationRequestDto? review, CancellationToken ct = default)
        => ReviewAsync(requestId, reviewerId, reviewerRole, review, VacationRequestStatus.Rejected, ct);

    private async Task<VacationRequestDto> ReviewAsync(
        Guid requestId, Guid reviewerId, AppRole reviewerRole, ReviewVacationRequestDto? review,
        VacationRequestStatus newStatus, CancellationToken ct)
    {
        var entity = await LoadRequestAsync(requestId, ct);

        if (entity.Status != VacationRequestStatus.Pending)
        {
            throw new InvalidOperationException($"Only pending requests can be reviewed. Current status: {entity.Status}.");
        }

        var requesterRole = entity.Employee?.Role ?? AppRole.Employee;
        var decision = VacationApprovalPolicy.CanReview(reviewerId, reviewerRole, entity.EmployeeId, requesterRole);
        if (!decision.IsAllowed)
        {
            throw new UnauthorizedAccessException(decision.Reason);
        }

        var reviewer = await _db.Employees.FirstOrDefaultAsync(e => e.Id == reviewerId, ct)
            ?? throw new KeyNotFoundException($"Reviewer '{reviewerId}' not found.");

        entity.Status = newStatus;
        entity.ReviewedByEmployeeId = reviewerId;
        entity.ReviewedAt = DateTimeOffset.UtcNow;
        entity.ReviewerComment = review?.Comment?.Trim();
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        entity.ReviewedByEmployee = reviewer;
        return MapRequestDto(entity);
    }

    // ------------------------------------------------------------------ allowance management

    public async Task<VacationBalanceDto> SetYearlyAllowanceAsync(
        Guid employeeId, Guid managerId, SetYearlyAllowanceDto dto, CancellationToken ct = default)
    {
        if (dto.EntitledDays < 0 || dto.CarriedOverDays < 0)
        {
            throw new ArgumentException("Entitled days and carried over days must be non-negative.");
        }

        if (string.IsNullOrWhiteSpace(dto.Reason))
        {
            throw new ArgumentException("A reason is required when setting yearly vacation allowance.");
        }

        await EnsureEmployeeAndTrackedTypeAsync(employeeId, dto.LeaveTypeId, ct);

        var balance = await _db.VacationBalances
            .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == dto.LeaveTypeId && b.Year == dto.Year, ct);
        var previousTotal = balance?.GetTotalAllowanceDays() ?? 0m;

        if (balance == null)
        {
            balance = new VacationBalance
            {
                EmployeeId = employeeId,
                LeaveTypeId = dto.LeaveTypeId,
                Year = dto.Year,
                EntitledDays = dto.EntitledDays,
                CarriedOverDays = dto.CarriedOverDays,
                Notes = dto.Reason.Trim(),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _db.VacationBalances.Add(balance);
        }
        else
        {
            balance.EntitledDays = dto.EntitledDays;
            balance.CarriedOverDays = dto.CarriedOverDays;
            balance.Notes = dto.Reason.Trim();
            balance.UpdatedAt = DateTimeOffset.UtcNow;
        }

        AddAdjustment(balance, VacationAdjustmentType.AnnualGrant, previousTotal, balance.GetTotalAllowanceDays(), dto.Reason, managerId);
        await _db.SaveChangesAsync(ct);
        return await GetBalanceAsync(employeeId, dto.LeaveTypeId, dto.Year, ct);
    }

    public async Task<VacationBalanceDto> AdjustVacationDaysAsync(
        Guid employeeId, Guid managerId, AdjustVacationDaysDto dto, CancellationToken ct = default)
    {
        if (dto.DeltaDays == 0)
        {
            throw new ArgumentException("DeltaDays cannot be zero.");
        }

        if (string.IsNullOrWhiteSpace(dto.Reason))
        {
            throw new ArgumentException("A reason is required when adjusting vacation days.");
        }

        var type = await EnsureEmployeeAndTrackedTypeAsync(employeeId, dto.LeaveTypeId, ct);

        var balance = await _db.VacationBalances
            .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == dto.LeaveTypeId && b.Year == dto.Year, ct);
        if (balance == null)
        {
            balance = new VacationBalance
            {
                EmployeeId = employeeId,
                LeaveTypeId = dto.LeaveTypeId,
                Year = dto.Year,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            _db.VacationBalances.Add(balance);
        }

        var previousTotal = balance.GetTotalAllowanceDays();
        var newTotal = previousTotal + dto.DeltaDays;
        if (newTotal < 0 && !type.AllowNegativeBalance)
        {
            throw new InvalidOperationException($"Adjustment would result in negative total allowance ({newTotal:0.##} days).");
        }

        balance.AdjustedDays += dto.DeltaDays;
        balance.UpdatedAt = DateTimeOffset.UtcNow;

        AddAdjustment(balance, VacationAdjustmentType.ManualAdjustment, previousTotal, newTotal, dto.Reason, managerId);
        await _db.SaveChangesAsync(ct);
        return await GetBalanceAsync(employeeId, dto.LeaveTypeId, dto.Year, ct);
    }

    public async Task<BulkGrantResultDto> BulkGrantYearlyVacationAsync(
        Guid managerId, BulkGrantYearlyVacationDto dto, CancellationToken ct = default)
    {
        var type = await _db.LeaveTypeDefinitions.FirstOrDefaultAsync(t => t.Id == dto.LeaveTypeId, ct)
            ?? throw new KeyNotFoundException($"Leave type '{dto.LeaveTypeId}' not found.");
        if (!type.TracksBalance)
        {
            throw new ArgumentException($"Leave type '{type.Name}' does not track a balance.");
        }

        var settings = await GetOrCreateSettingsAsync(ct);
        var entitledDays = dto.DefaultEntitledDays ?? type.DefaultAnnualDays;
        if (entitledDays < 0)
        {
            throw new ArgumentException("Entitled days must be non-negative.");
        }

        var maxCarry = Math.Max(0m, dto.MaxCarryOverDays ?? settings.MaxCarryOverDays);
        var carryEnabled = dto.CarryOverUnused && settings.CarryOverEnabled;
        var reason = string.IsNullOrWhiteSpace(dto.Reason) ? "Annual vacation grant" : dto.Reason.Trim();

        var employees = await _db.Employees.AsNoTracking().ToListAsync(ct);
        var existingBalances = await _db.VacationBalances
            .Where(b => b.Year == dto.Year && b.LeaveTypeId == type.Id)
            .ToDictionaryAsync(b => b.EmployeeId, ct);
        var previousYear = carryEnabled
            ? (await ComputeBalancesAsync(null, type.Id, dto.Year - 1, ct)).ToDictionary(b => b.EmployeeId)
            : new Dictionary<Guid, VacationBalanceDto>();

        int created = 0, updated = 0, skipped = 0;
        foreach (var emp in employees)
        {
            var carryOver = 0m;
            if (carryEnabled && previousYear.TryGetValue(emp.Id, out var prev) && prev.RemainingDays > 0)
            {
                carryOver = Math.Min(prev.RemainingDays, maxCarry);
            }

            if (existingBalances.TryGetValue(emp.Id, out var existing))
            {
                if (!dto.OverwriteExisting)
                {
                    skipped++;
                    continue;
                }

                var prevTotal = existing.GetTotalAllowanceDays();
                existing.EntitledDays = entitledDays;
                if (carryEnabled) existing.CarriedOverDays = carryOver;
                existing.UpdatedAt = DateTimeOffset.UtcNow;
                AddAdjustment(existing, VacationAdjustmentType.AnnualGrant, prevTotal, existing.GetTotalAllowanceDays(), reason, managerId);
                updated++;
            }
            else
            {
                var bal = new VacationBalance
                {
                    EmployeeId = emp.Id,
                    LeaveTypeId = type.Id,
                    Year = dto.Year,
                    EntitledDays = entitledDays,
                    CarriedOverDays = carryOver,
                    Notes = reason,
                    CreatedAt = DateTimeOffset.UtcNow,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                _db.VacationBalances.Add(bal);
                AddAdjustment(bal, VacationAdjustmentType.AnnualGrant, 0m, bal.GetTotalAllowanceDays(), reason, managerId);
                created++;
            }
        }

        await _db.SaveChangesAsync(ct);
        return new BulkGrantResultDto(dto.Year, employees.Count, created, updated, skipped);
    }

    public async Task<IReadOnlyList<VacationBalanceAdjustmentDto>> GetAdjustmentHistoryAsync(
        Guid employeeId, int? year, CancellationToken ct = default)
    {
        var query = _db.VacationBalanceAdjustments
            .AsNoTracking()
            .Include(a => a.ChangedByEmployee)
            .Where(a => a.EmployeeId == employeeId);

        if (year.HasValue)
        {
            query = query.Where(a => a.Year == year.Value);
        }

        var items = (await query.ToListAsync(ct))
            .OrderByDescending(a => a.ChangedAt)
            .ToList();
        return items.Select(a => new VacationBalanceAdjustmentDto(
            a.Id, a.EmployeeId, a.LeaveTypeId, a.Year, a.AdjustmentType, a.DeltaDays,
            a.PreviousTotalDays, a.NewTotalDays, a.Reason, a.ChangedByEmployeeId,
            a.ChangedByEmployee?.FullName ?? "Manager", a.ChangedAt)).ToList();
    }

    public async Task<IReadOnlyList<TeamVacationCalendarEntryDto>> GetTeamCalendarAsync(
        int year, int month, CancellationToken ct = default)
    {
        if (month is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month), "Month must be between 1 and 12.");
        }

        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = new DateOnly(year, month, DateTime.DaysInMonth(year, month));

        var approved = await _db.VacationRequests
            .AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.LeaveType)
            .Where(r => r.Status == VacationRequestStatus.Approved &&
                        r.StartDate <= monthEnd && r.EndDate >= monthStart)
            .OrderBy(r => r.StartDate)
            .ThenBy(r => r.Employee!.FullName)
            .ToListAsync(ct);

        return approved.Select(r => new TeamVacationCalendarEntryDto(
            r.Id, r.EmployeeId, r.Employee?.FullName ?? "Employee", r.Employee?.Department ?? string.Empty,
            r.LeaveTypeId, r.LeaveType?.Name ?? "Leave", r.LeaveType?.Color ?? "#1976d2",
            r.StartDate, r.EndDate, r.IsHalfDay, r.TotalDays)).ToList();
    }

    // ------------------------------------------------------------------ helpers

    private async Task EnsureDefaultsAsync(CancellationToken ct)
    {
        if (await _db.LeaveTypeDefinitions.AnyAsync(ct))
        {
            return;
        }

        _db.LeaveTypeDefinitions.AddRange(DefaultLeaveTypes.Create());
        await _db.SaveChangesAsync(ct);
    }

    private async Task<VacationSettings> GetOrCreateSettingsAsync(CancellationToken ct)
    {
        var settings = await _db.VacationSettings.FirstOrDefaultAsync(ct);
        if (settings != null)
        {
            return settings;
        }

        settings = new VacationSettings { CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        _db.VacationSettings.Add(settings);
        await _db.SaveChangesAsync(ct);
        return settings;
    }

    private async Task<VacationCalendar> LoadCalendarAsync(CancellationToken ct)
    {
        var settings = await GetOrCreateSettingsAsync(ct);
        var holidays = await _db.PublicHolidays.AsNoTracking().Select(h => h.Date).ToListAsync(ct);
        return new VacationCalendar(settings.WorkingDaysMask, holidays);
    }

    private async Task<LeaveTypeDefinition> EnsureEmployeeAndTrackedTypeAsync(Guid employeeId, Guid leaveTypeId, CancellationToken ct)
    {
        if (!await _db.Employees.AnyAsync(e => e.Id == employeeId, ct))
        {
            throw new KeyNotFoundException($"Employee '{employeeId}' not found.");
        }

        var type = await _db.LeaveTypeDefinitions.AsNoTracking().FirstOrDefaultAsync(t => t.Id == leaveTypeId, ct)
            ?? throw new KeyNotFoundException($"Leave type '{leaveTypeId}' not found.");
        if (!type.TracksBalance)
        {
            throw new ArgumentException($"Leave type '{type.Name}' does not track a balance.");
        }

        return type;
    }

    private async Task<VacationRequest> LoadRequestAsync(Guid requestId, CancellationToken ct)
        => await _db.VacationRequests
               .Include(r => r.Employee)
               .Include(r => r.ReviewedByEmployee)
               .Include(r => r.LeaveType)
               .FirstOrDefaultAsync(r => r.Id == requestId, ct)
           ?? throw new KeyNotFoundException($"Vacation request '{requestId}' not found.");

    private void AddAdjustment(
        VacationBalance balance, VacationAdjustmentType type, decimal previousTotal, decimal newTotal,
        string reason, Guid managerId)
    {
        _db.VacationBalanceAdjustments.Add(new VacationBalanceAdjustment
        {
            VacationBalanceId = balance.Id,
            EmployeeId = balance.EmployeeId,
            LeaveTypeId = balance.LeaveTypeId,
            Year = balance.Year,
            AdjustmentType = type,
            DeltaDays = newTotal - previousTotal,
            PreviousTotalDays = previousTotal,
            NewTotalDays = newTotal,
            Reason = reason.Trim(),
            ChangedByEmployeeId = managerId,
            ChangedAt = DateTimeOffset.UtcNow
        });
    }

    private static Dictionary<int, decimal> SafeSplit(VacationRequest req, VacationCalendar calendar)
    {
        try
        {
            return VacationCalculator.SplitBusinessDaysByYear(req.StartDate, req.EndDate, req.IsHalfDay, calendar);
        }
        catch (ArgumentException)
        {
            // A later calendar change (e.g. new holiday) can leave an old request with no working days.
            return new Dictionary<int, decimal>();
        }
    }

    private static void ValidateLeaveType(LeaveTypeDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ArgumentException("Leave type code and name are required.");
        }

        if (dto.DefaultAnnualDays < 0 || dto.MinNoticeDays < 0 || dto.MaxDaysPerRequest is <= 0)
        {
            throw new ArgumentException("Leave type numeric limits must be positive values.");
        }
    }

    private static void ApplyLeaveType(LeaveTypeDefinition e, LeaveTypeDto d)
    {
        e.Name = d.Name.Trim();
        e.Color = string.IsNullOrWhiteSpace(d.Color) ? "#1976d2" : d.Color.Trim();
        e.IsActive = d.IsActive;
        e.IsPaid = d.IsPaid;
        e.TracksBalance = d.TracksBalance;
        e.DefaultAnnualDays = d.DefaultAnnualDays;
        e.AllowNegativeBalance = d.AllowNegativeBalance;
        e.RequiresApproval = d.RequiresApproval;
        e.RequiresReason = d.RequiresReason;
        e.MaxDaysPerRequest = d.MaxDaysPerRequest;
        e.MinNoticeDays = d.MinNoticeDays;
        e.AllowRetroactive = d.AllowRetroactive;
        e.AllowHalfDay = d.AllowHalfDay;
        e.CountsAgainstCapacity = d.CountsAgainstCapacity;
        e.SortOrder = d.SortOrder;
        e.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static LeaveTypeDto MapLeaveType(LeaveTypeDefinition t) => new(
        t.Id, t.Code, t.Name, t.Color, t.IsActive, t.IsPaid, t.TracksBalance, t.DefaultAnnualDays,
        t.AllowNegativeBalance, t.RequiresApproval, t.RequiresReason, t.MaxDaysPerRequest,
        t.MinNoticeDays, t.AllowRetroactive, t.AllowHalfDay, t.CountsAgainstCapacity, t.SortOrder);

    private static VacationSettingsDto MapSettings(VacationSettings s) => new(
        Enumerable.Range(0, 7).Where(d => (s.WorkingDaysMask & (1 << d)) != 0).ToArray(),
        s.HoursPerDay, s.SoleApproverFallback, s.CarryOverEnabled, s.MaxCarryOverDays);

    private static VacationRequestDto MapRequestDto(VacationRequest r) => new(
        r.Id, r.EmployeeId, r.Employee?.FullName ?? "Employee", r.Employee?.Department ?? string.Empty,
        r.LeaveTypeId, r.LeaveType?.Name ?? "Leave", r.LeaveType?.Color ?? "#1976d2",
        r.StartDate, r.EndDate, r.IsHalfDay, r.TotalDays, r.Status, r.Reason,
        r.ReviewedByEmployeeId, r.ReviewedByEmployee?.FullName, r.ReviewedAt, r.ReviewerComment,
        r.AutoApproved, r.CreatedAt);
}
