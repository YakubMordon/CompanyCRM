
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CompanyCRM.Infrastructure.Modules.Billing.BackgroundJobs;

public class BudgetOverageMonitorJob(
    IRetainerService retainerService,
    ILogger<BudgetOverageMonitorJob>? logger = null)
{
    private readonly ILogger<BudgetOverageMonitorJob> _logger = logger ?? NullLogger<BudgetOverageMonitorJob>.Instance;

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Running budget overage monitor job");
        var result = await retainerService.EvaluateBudgetOveragesAsync(ct: ct);
        _logger.LogInformation("Budget overage monitor job completed ({Result})", result);
    }
}
