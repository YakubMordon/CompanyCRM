using System.Security.Claims;
using CompanyCRM.Application.Modules.Vacations.DTOs;
using CompanyCRM.Application.Modules.Vacations.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CompanyCRM.Api.Modules.Vacations.Controllers;

[ApiController]
[Route("api/vacations")]
[Authorize]
public class VacationsController : ControllerBase
{
    private readonly IVacationService _vacationService;

    public VacationsController(IVacationService vacationService)
    {
        _vacationService = vacationService;
    }

    private Guid GetCallerId()
    {
        var val = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (Guid.TryParse(val, out var id)) return id;
        throw new UnauthorizedAccessException("User identity is not recognized.");
    }

    private AppRole GetCallerRole()
    {
        if (User.IsInRole("HigherManagement")) return AppRole.HigherManagement;
        if (User.IsInRole("TeamLead")) return AppRole.TeamLead;
        return AppRole.Employee;
    }

    [HttpGet("my-balances")]
    public async Task<ActionResult<IReadOnlyList<VacationBalanceDto>>> GetMyBalances(
        [FromQuery] int? year = null,
        CancellationToken ct = default)
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var balances = await _vacationService.GetEmployeeBalancesAsync(GetCallerId(), targetYear, ct);
        return Ok(balances);
    }

    [HttpGet("leave-types")]
    public async Task<ActionResult<IReadOnlyList<LeaveTypeDto>>> GetLeaveTypes(
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var types = await _vacationService.GetLeaveTypesAsync(includeInactive, ct);
        return Ok(types);
    }

    [HttpPost("leave-types")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<LeaveTypeDto>> CreateLeaveType(
        [FromBody] LeaveTypeDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var created = await _vacationService.CreateLeaveTypeAsync(dto, ct);
            return Ok(created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("leave-types/{id:guid}")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<LeaveTypeDto>> UpdateLeaveType(
        [FromRoute] Guid id,
        [FromBody] LeaveTypeDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.UpdateLeaveTypeAsync(id, dto, ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("leave-types/{id:guid}")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<IActionResult> DeactivateLeaveType(
        [FromRoute] Guid id,
        CancellationToken ct = default)
    {
        try
        {
            await _vacationService.DeactivateLeaveTypeAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpGet("settings")]
    public async Task<ActionResult<VacationSettingsDto>> GetSettings(CancellationToken ct = default)
    {
        var settings = await _vacationService.GetSettingsAsync(ct);
        return Ok(settings);
    }

    [HttpPut("settings")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<VacationSettingsDto>> UpdateSettings(
        [FromBody] VacationSettingsDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.UpdateSettingsAsync(dto, ct);
            return Ok(updated);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("holidays")]
    public async Task<ActionResult<IReadOnlyList<PublicHolidayDto>>> GetHolidays(
        [FromQuery] int? year = null,
        CancellationToken ct = default)
    {
        var holidays = await _vacationService.GetHolidaysAsync(year, ct);
        return Ok(holidays);
    }

    [HttpPost("holidays")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<PublicHolidayDto>> AddHoliday(
        [FromBody] CreatePublicHolidayDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var created = await _vacationService.AddHolidayAsync(dto, ct);
            return Ok(created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("holidays/{id:guid}")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<IActionResult> DeleteHoliday(
        [FromRoute] Guid id,
        CancellationToken ct = default)
    {
        try
        {
            await _vacationService.DeleteHolidayAsync(id, ct);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }

    [HttpGet("requests")]
    public async Task<ActionResult<IReadOnlyList<VacationRequestDto>>> GetRequests(
        [FromQuery] int? year = null,
        [FromQuery] VacationRequestStatus? status = null,
        [FromQuery] Guid? employeeId = null,
        CancellationToken ct = default)
    {
        var callerId = GetCallerId();
        var role = GetCallerRole();

        // Employees can only view their own requests
        var effectiveEmployeeId = role == AppRole.Employee ? callerId : employeeId;
        var requests = await _vacationService.GetRequestsAsync(effectiveEmployeeId, year, status, ct);
        return Ok(requests);
    }

    [HttpPost("requests")]
    public async Task<ActionResult<VacationRequestDto>> CreateRequest(
        [FromBody] CreateVacationRequestDto request,
        CancellationToken ct = default)
    {
        try
        {
            var created = await _vacationService.CreateRequestAsync(GetCallerId(), request, ct);
            return CreatedAtAction(nameof(GetRequests), new { employeeId = created.EmployeeId }, created);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("requests/{id:guid}/cancel")]
    public async Task<ActionResult<VacationRequestDto>> CancelRequest(
        [FromRoute] Guid id,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.CancelRequestAsync(
                id,
                GetCallerId(),
                GetCallerRole() == AppRole.HigherManagement,
                ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("requests/{id:guid}/approve")]
    [Authorize(Roles = "TeamLead,HigherManagement")]
    public async Task<ActionResult<VacationRequestDto>> ApproveRequest(
        [FromRoute] Guid id,
        [FromBody] ReviewVacationRequestDto? review = null,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.ApproveRequestAsync(
                id,
                GetCallerId(),
                GetCallerRole(),
                review,
                ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("requests/{id:guid}/reject")]
    [Authorize(Roles = "TeamLead,HigherManagement")]
    public async Task<ActionResult<VacationRequestDto>> RejectRequest(
        [FromRoute] Guid id,
        [FromBody] ReviewVacationRequestDto? review = null,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.RejectRequestAsync(
                id,
                GetCallerId(),
                GetCallerRole(),
                review,
                ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("allowances")]
    [Authorize(Roles = "TeamLead,HigherManagement")]
    public async Task<ActionResult<IReadOnlyList<VacationBalanceDto>>> GetAllowances(
        [FromQuery] int? year = null,
        CancellationToken ct = default)
    {
        var targetYear = year ?? DateTime.UtcNow.Year;
        var balances = await _vacationService.GetAllBalancesAsync(targetYear, ct);
        return Ok(balances);
    }

    [HttpPut("allowances/{employeeId:guid}")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<VacationBalanceDto>> SetYearlyAllowance(
        [FromRoute] Guid employeeId,
        [FromBody] SetYearlyAllowanceDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.SetYearlyAllowanceAsync(employeeId, GetCallerId(), dto, ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("allowances/{employeeId:guid}/adjust")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<VacationBalanceDto>> AdjustVacationDays(
        [FromRoute] Guid employeeId,
        [FromBody] AdjustVacationDaysDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var updated = await _vacationService.AdjustVacationDaysAsync(employeeId, GetCallerId(), dto, ct);
            return Ok(updated);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("allowances/grant-year")]
    [Authorize(Roles = "HigherManagement")]
    public async Task<ActionResult<BulkGrantResultDto>> BulkGrantYearlyVacation(
        [FromBody] BulkGrantYearlyVacationDto dto,
        CancellationToken ct = default)
    {
        try
        {
            var result = await _vacationService.BulkGrantYearlyVacationAsync(GetCallerId(), dto, ct);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpGet("allowances/{employeeId:guid}/history")]
    public async Task<ActionResult<IReadOnlyList<VacationBalanceAdjustmentDto>>> GetAdjustmentHistory(
        [FromRoute] Guid employeeId,
        [FromQuery] int? year = null,
        CancellationToken ct = default)
    {
        var callerId = GetCallerId();
        var role = GetCallerRole();
        if (employeeId != callerId && role != AppRole.HigherManagement)
        {
            return Forbid();
        }

        var history = await _vacationService.GetAdjustmentHistoryAsync(employeeId, year, ct);
        return Ok(history);
    }

    [HttpGet("calendar")]
    public async Task<ActionResult<IReadOnlyList<TeamVacationCalendarEntryDto>>> GetTeamCalendar(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        try
        {
            var entries = await _vacationService.GetTeamCalendarAsync(targetYear, targetMonth, ct);
            return Ok(entries);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
