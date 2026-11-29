using CompanyCRM.Domain.Common;

namespace CompanyCRM.Domain.Entities;

public class AiStandupBriefing : BaseEntity<Guid>
{
    public AiStandupBriefing()
    {
        Id = Guid.NewGuid();
    }

    public DateOnly BriefingDate { get; set; }
    public Guid? ProjectId { get; set; }
    public Project? Project { get; set; }

    public string ExecutiveSummaryMarkdown { get; set; } = string.Empty;
    public string HighlightsJson { get; set; } = "[]";
    public string BlockersJson { get; set; } = "[]";

    public int TotalEmployees { get; set; }
    public int SubmittedCount { get; set; }
    public int OnTimeCount { get; set; }
    public decimal TotalPlannedHours { get; set; }

    public bool IsSimulated { get; set; } = true;
    public string ModelUsed { get; set; } = "simulated";
    public DateTimeOffset GeneratedAt { get; set; } = DateTimeOffset.UtcNow;
}
