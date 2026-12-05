using CompanyCRM.Application.Interfaces;
using CompanyCRM.Infrastructure.BackgroundJobs;
using CompanyCRM.Infrastructure.Email;
using CompanyCRM.Infrastructure.ExternalSync;
using CompanyCRM.Infrastructure.Identity;
using CompanyCRM.Infrastructure.Persistence;
using CompanyCRM.Infrastructure.Services;
using Hangfire;
using Hangfire.MemoryStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CompanyCRM.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCrmInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. Dual-Mode Database Registration (PostgreSQL with SQLite fallback)
        services.AddSingleton<DatabaseConnectionProbe>();

        services.AddDbContext<CrmDbContext>((sp, options) =>
        {
            var probe = sp.GetRequiredService<DatabaseConnectionProbe>();
            var connInfo = probe.DetermineConnection();

            if (connInfo.ProviderType == DatabaseProviderType.PostgreSql)
            {
                options.UseNpgsql(connInfo.ConnectionString, npgsqlOptions =>
                {
                    npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
                });
            }
            else
            {
                options.UseSqlite(connInfo.ConnectionString, sqliteOptions =>
                {
                    sqliteOptions.CommandTimeout(30);
                });
            }
        });

        // 2. Database Seeder
        services.AddScoped<DatabaseSeeder>();

        // Repositories
        services.AddScoped<IEmployeeRepository, Persistence.Repositories.EmployeeRepository>();
        services.AddScoped<IProjectRepository, Persistence.Repositories.ProjectRepository>();
        services.AddScoped<IWorkItemRepository, Persistence.Repositories.WorkItemRepository>();
        services.AddScoped<IPlanningRepository, Persistence.Repositories.PlanningRepository>();

        // 3. External Issue Tracker Integrations & Simulators (Azure DevOps, Jira, GitHub)
        services.AddSingleton<AzureDevOpsSimulator>();
        services.AddHttpClient<AzureDevOpsIssueTrackerProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddSingleton<JiraSimulator>();
        services.AddHttpClient<JiraIssueTrackerProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddSingleton<GitHubSimulator>();
        services.AddHttpClient<GitHubIssueTrackerProvider>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddScoped<IIssueTrackerProvider>(sp => sp.GetRequiredService<AzureDevOpsIssueTrackerProvider>());
        services.AddScoped<IIssueTrackerProvider>(sp => sp.GetRequiredService<JiraIssueTrackerProvider>());
        services.AddScoped<IIssueTrackerProvider>(sp => sp.GetRequiredService<GitHubIssueTrackerProvider>());

        // 4. Sync Orchestrator Service
        services.AddScoped<ISyncOrchestratorService>(sp =>
        {
            var dbContext = sp.GetRequiredService<CrmDbContext>();
            var providers = sp.GetServices<IIssueTrackerProvider>();
            var logger = sp.GetRequiredService<ILogger<SyncOrchestratorService>>();
            return new SyncOrchestratorService(dbContext, providers, logger);
        });

        // 5. Work Item Review Service
        services.AddScoped<IWorkItemReviewService, WorkItemReviewService>();

        // 6. Management Analytics, Invoicing, Billing & Retainers Services
        services.AddScoped<IManagementAnalyticsService, ManagementAnalyticsService>();
        services.AddScoped<IInvoiceService, InvoiceService>();
        services.AddHttpClient<StripeBillingService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<IStripeBillingService>(sp => sp.GetRequiredService<StripeBillingService>());
        services.AddScoped<IAccountingExportService, AccountingExportService>();
        services.AddScoped<IRetainerService, RetainerService>();

        // 6b. AI-Assisted Operations (Phase 3)
        services.AddHttpClient<Ai.OpenAiCompatibleLlmClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<ILlmClient>(sp => sp.GetRequiredService<Ai.OpenAiCompatibleLlmClient>());
        services.AddScoped<IStandupAggregatorService, StandupAggregatorService>();
        services.AddScoped<ISprintRetrospectiveService, SprintRetrospectiveService>();
        services.AddScoped<ICapacityBalancerService, CapacityBalancerService>();

        // 7. Email Notifications (MailKit with MailPit SMTP & In-App DB log), Chat Webhooks, & Mobile Push
        services.AddScoped<IEmailNotificationService, MailKitEmailNotificationService>();
        services.AddHttpClient<SlackTeamsWebhookNotificationService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IChatWebhookNotificationService>(sp => sp.GetRequiredService<SlackTeamsWebhookNotificationService>());

        services.AddSingleton<PushNotificationSimulator>();
        services.AddHttpClient<PushNotificationService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IPushNotificationService>(sp => sp.GetRequiredService<PushNotificationService>());
        services.AddScoped<IMobileSyncService, MobileSyncService>();

        // 7b. Multi-Tenancy, Enterprise SSO (Keycloak + Simulator), & Workflow Engine (Phase 5)
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<SimulatedIdentityBrokerService>();
        services.AddHttpClient<Identity.KeycloakIdentityBrokerService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IIdentityBrokerService, Identity.DualModeIdentityBrokerService>();
        services.AddScoped<IWorkflowEngineService, WorkflowEngineService>();

        // 8. Background Jobs & Hangfire Configuration
        services.AddScoped<IPlanningCutoffJob, DailyPlanCutoffReminderJob>();
        services.AddScoped<DailyPlanCutoffReminderJob>();
        services.AddScoped<ExternalSyncReconciliationJob>();
        services.AddScoped<MonthlyInvoiceGenerationJob>();
        services.AddScoped<BudgetOverageMonitorJob>();
        services.AddScoped<DailyStandupBriefingJob>();

        services.AddHangfire((sp, hangfireConfig) =>
        {
            hangfireConfig
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseMemoryStorage();
        });

        services.AddHangfireServer(options =>
        {
            options.WorkerCount = Math.Max(Environment.ProcessorCount, 2);
        });

        return services;
    }
}
