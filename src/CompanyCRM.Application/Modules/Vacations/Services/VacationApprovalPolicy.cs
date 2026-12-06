namespace CompanyCRM.Application.Modules.Vacations.Services;

public enum ApprovalOutcome
{
    /// <summary>Reviewer may approve/reject.</summary>
    Allowed = 0,
    Denied = 1
}

public sealed record ApprovalDecision(ApprovalOutcome Outcome, string? Reason = null)
{
    public bool IsAllowed => Outcome == ApprovalOutcome.Allowed;
}

/// <summary>
/// Pure approval rules: nobody reviews their own request; TeamLead/HigherManagement requests
/// require a HigherManagement reviewer; Employee requests may be reviewed by TeamLead or HigherManagement.
/// </summary>
public static class VacationApprovalPolicy
{
    public static ApprovalDecision CanReview(
        Guid reviewerId,
        AppRole reviewerRole,
        Guid requesterId,
        AppRole requesterRole)
    {
        if (reviewerId == requesterId)
        {
            return new ApprovalDecision(ApprovalOutcome.Denied, "You cannot review your own leave request.");
        }

        if (reviewerRole == AppRole.Employee)
        {
            return new ApprovalDecision(ApprovalOutcome.Denied, "Only TeamLead or HigherManagement can review leave requests.");
        }

        if (requesterRole != AppRole.Employee && reviewerRole != AppRole.HigherManagement)
        {
            return new ApprovalDecision(ApprovalOutcome.Denied, "Requests from TeamLead or HigherManagement must be reviewed by HigherManagement.");
        }

        return new ApprovalDecision(ApprovalOutcome.Allowed);
    }

    /// <summary>
    /// True when the requester can never be reviewed because no eligible reviewer other than themselves exists.
    /// </summary>
    public static bool HasNoEligibleReviewer(AppRole requesterRole, int otherHigherManagementCount, int otherTeamLeadCount)
    {
        if (requesterRole == AppRole.Employee)
        {
            return otherHigherManagementCount + otherTeamLeadCount == 0;
        }

        return otherHigherManagementCount == 0;
    }
}
