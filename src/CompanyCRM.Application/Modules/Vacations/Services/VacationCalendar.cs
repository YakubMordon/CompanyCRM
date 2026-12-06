namespace CompanyCRM.Application.Modules.Vacations.Services;

/// <summary>
/// Tenant working-week and holiday calendar used to count leave days.
/// </summary>
public sealed class VacationCalendar
{
    private readonly int _workingDaysMask;
    private readonly HashSet<DateOnly> _holidays;

    public VacationCalendar(int workingDaysMask, IEnumerable<DateOnly>? holidays = null)
    {
        _workingDaysMask = workingDaysMask;
        _holidays = holidays is null ? new HashSet<DateOnly>() : new HashSet<DateOnly>(holidays);
    }

    public static VacationCalendar Default { get; } = new(0b0111110);

    public bool IsWorkingDay(DateOnly date)
        => (_workingDaysMask & (1 << (int)date.DayOfWeek)) != 0 && !_holidays.Contains(date);
}
