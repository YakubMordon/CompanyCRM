namespace CompanyCRM.Application.Modules.Vacations.Services;

/// <summary>
/// Pure validation of a leave request against its leave type's configured rules.
/// Balance checks are performed separately by the service (they need data access).
/// </summary>
public static class VacationPolicyValidator
{
    /// <summary>Returns an error message, or null when the request satisfies the type's rules.</summary>
    public static string? Validate(
        LeaveTypeDefinition type,
        DateOnly startDate,
        DateOnly endDate,
        bool isHalfDay,
        decimal totalDays,
        string? reason,
        DateOnly today)
    {
        if (!type.IsActive)
        {
            return $"Leave type '{type.Name}' is not active.";
        }

        if (isHalfDay && !type.AllowHalfDay)
        {
            return $"Half-day requests are not allowed for '{type.Name}'.";
        }

        if (type.RequiresReason && string.IsNullOrWhiteSpace(reason))
        {
            return $"A reason is required for '{type.Name}'.";
        }

        if (type.MaxDaysPerRequest.HasValue && totalDays > type.MaxDaysPerRequest.Value)
        {
            return $"'{type.Name}' is limited to {type.MaxDaysPerRequest.Value:0.##} days per request.";
        }

        if (startDate < today && !type.AllowRetroactive)
        {
            return $"'{type.Name}' cannot be requested for past dates.";
        }

        if (startDate >= today && type.MinNoticeDays > 0 && startDate.DayNumber - today.DayNumber < type.MinNoticeDays)
        {
            return $"'{type.Name}' requires at least {type.MinNoticeDays} day(s) notice.";
        }

        return null;
    }
}
