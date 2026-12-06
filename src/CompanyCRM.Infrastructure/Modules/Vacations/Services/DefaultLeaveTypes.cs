namespace CompanyCRM.Infrastructure.Modules.Vacations.Services;

/// <summary>Default leave types created for a tenant on first use.</summary>
public static class DefaultLeaveTypes
{
    public static IReadOnlyList<LeaveTypeDefinition> Create() => new[]
    {
        new LeaveTypeDefinition
        {
            Code = "ANNUAL", Name = "Annual Vacation", Color = "#2e7d32", IsPaid = true,
            TracksBalance = true, DefaultAnnualDays = 20m, MinNoticeDays = 0, SortOrder = 0
        },
        new LeaveTypeDefinition
        {
            Code = "SICK", Name = "Sick Leave", Color = "#ed6c02", IsPaid = true,
            TracksBalance = false, AllowRetroactive = true, SortOrder = 1
        },
        new LeaveTypeDefinition
        {
            Code = "UNPAID", Name = "Unpaid Leave", Color = "#9e9e9e", IsPaid = false,
            TracksBalance = false, SortOrder = 2
        }
    };
}
