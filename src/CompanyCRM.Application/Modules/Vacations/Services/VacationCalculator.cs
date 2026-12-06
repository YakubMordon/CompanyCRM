namespace CompanyCRM.Application.Modules.Vacations.Services;

/// <summary>
/// Pure working-day and year-boundary calculator for leave requests.
/// </summary>
public static class VacationCalculator
{
    public static bool IsBusinessDay(DateOnly date)
        => date.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday;

    public static decimal CalculateBusinessDays(DateOnly startDate, DateOnly endDate, bool isHalfDay, VacationCalendar? calendar = null)
    {
        calendar ??= VacationCalendar.Default;

        if (endDate < startDate)
        {
            throw new ArgumentException("End date cannot be earlier than start date.");
        }

        if (isHalfDay)
        {
            if (startDate != endDate)
            {
                throw new ArgumentException("Half-day leave can only be requested for a single day.");
            }

            if (!calendar.IsWorkingDay(startDate))
            {
                throw new ArgumentException("Half-day leave cannot be requested on a non-working day.");
            }

            return 0.5m;
        }

        var count = 0m;
        for (var day = startDate; day <= endDate; day = day.AddDays(1))
        {
            if (calendar.IsWorkingDay(day))
            {
                count += 1.0m;
            }
        }

        if (count <= 0m)
        {
            throw new ArgumentException("Selected date range contains no working days.");
        }

        return count;
    }

    public static Dictionary<int, decimal> SplitBusinessDaysByYear(DateOnly startDate, DateOnly endDate, bool isHalfDay, VacationCalendar? calendar = null)
    {
        calendar ??= VacationCalendar.Default;
        _ = CalculateBusinessDays(startDate, endDate, isHalfDay, calendar);

        var result = new Dictionary<int, decimal>();
        if (isHalfDay)
        {
            result[startDate.Year] = 0.5m;
            return result;
        }

        for (var day = startDate; day <= endDate; day = day.AddDays(1))
        {
            if (!calendar.IsWorkingDay(day)) continue;
            result[day.Year] = result.GetValueOrDefault(day.Year) + 1.0m;
        }

        return result;
    }
}
