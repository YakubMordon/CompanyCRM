using CompanyCRM.Application.Modules.Vacations.Services;
using CompanyCRM.Domain.Modules.Vacations.Entities;
using CompanyCRM.Domain.Shared.Enums;
using Xunit;

namespace CompanyCRM.Tests.Modules.Vacations;

public class VacationPolicyTests
{
    [Fact]
    public void VacationApprovalPolicy_DeniesSelfApproval_ForAllRoles()
    {
        var userId = Guid.NewGuid();
        foreach (var role in Enum.GetValues<AppRole>())
        {
            var decision = VacationApprovalPolicy.CanReview(userId, role, userId, role);
            Assert.False(decision.IsAllowed);
        }
    }

    [Fact]
    public void VacationApprovalPolicy_TeamLeadCannotApproveAnotherTeamLeadOrHigherMgmt()
    {
        var tl = Guid.NewGuid();
        var otherTl = Guid.NewGuid();
        var hm = Guid.NewGuid();

        Assert.False(VacationApprovalPolicy.CanReview(tl, AppRole.TeamLead, otherTl, AppRole.TeamLead).IsAllowed);
        Assert.False(VacationApprovalPolicy.CanReview(tl, AppRole.TeamLead, hm, AppRole.HigherManagement).IsAllowed);
    }

    [Fact]
    public void VacationApprovalPolicy_HigherMgmtCanApproveOtherHigherMgmt()
    {
        var hm1 = Guid.NewGuid();
        var hm2 = Guid.NewGuid();

        Assert.True(VacationApprovalPolicy.CanReview(hm1, AppRole.HigherManagement, hm2, AppRole.HigherManagement).IsAllowed);
    }

    [Fact]
    public void VacationCalculator_SkipsWeekendsAndPublicHolidays()
    {
        // Mon 2026-01-05 .. Fri 2026-01-09, with Wed 2026-01-07 as a holiday => 4 days
        var calendar = new VacationCalendar(0b0111110, new[] { new DateOnly(2026, 1, 7) });
        var days = VacationCalculator.CalculateBusinessDays(
            new DateOnly(2026, 1, 5),
            new DateOnly(2026, 1, 9),
            isHalfDay: false,
            calendar);

        Assert.Equal(4m, days);
    }

    [Fact]
    public void VacationPolicyValidator_EnforcesNoticeReasonAndRetroactiveRules()
    {
        var today = new DateOnly(2026, 6, 1);
        var type = new LeaveTypeDefinition
        {
            Name = "Annual",
            IsActive = true,
            MinNoticeDays = 7,
            RequiresReason = true,
            AllowRetroactive = false
        };

        // Too little notice
        Assert.NotNull(VacationPolicyValidator.Validate(type, new DateOnly(2026, 6, 3), new DateOnly(2026, 6, 3), false, 1m, "Trip", today));
        // Missing reason
        Assert.NotNull(VacationPolicyValidator.Validate(type, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 10), false, 1m, "  ", today));
        // Past date
        Assert.NotNull(VacationPolicyValidator.Validate(type, new DateOnly(2026, 5, 20), new DateOnly(2026, 5, 20), false, 1m, "Trip", today));
        // Valid
        Assert.Null(VacationPolicyValidator.Validate(type, new DateOnly(2026, 6, 10), new DateOnly(2026, 6, 10), false, 1m, "Trip", today));
    }
}
