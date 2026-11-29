using CompanyCRM.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure.BackgroundJobs;

public class DailyStandupBriefingJob(
    IStandupAggregatorService standupAggregator,
    ILogger<DailyStandupBriefingJob> logger)
{
    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var existing = await standupAggregator.GetBriefingsAsync(today, projectId: null, ct);

        if (existing.Count > 0)
        {
            logger.LogDebug("Daily standup briefing already generated for {Date}. Skipping.", today);
            return;
        }

        logger.LogInformation("Generating scheduled morning standup briefing for {Date}...", today);
        await standupAggregator.GenerateBriefingAsync(today, projectId: null, dispatchNotifications: true, ct);
    }
}
