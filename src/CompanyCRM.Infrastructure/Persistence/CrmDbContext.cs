using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace CompanyCRM.Infrastructure.Persistence;

public class CrmDbContext : DbContext
{
    private readonly ITenantContext? _tenantContext;

    public CrmDbContext(DbContextOptions<CrmDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    private Guid CurrentTenantId => _tenantContext?.TenantId ?? Organization.DefaultTenantId;

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<TenantSsoConfig> TenantSsoConfigs => Set<TenantSsoConfig>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowState> WorkflowStates => Set<WorkflowState>();
    public DbSet<WorkflowTransition> WorkflowTransitions => Set<WorkflowTransition>();

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();
    public DbSet<WorkItemHistory> WorkItemHistories => Set<WorkItemHistory>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeSkill> EmployeeSkills => Set<EmployeeSkill>();
    public DbSet<WeeklyPlan> WeeklyPlans => Set<WeeklyPlan>();
    public DbSet<DailyPlan> DailyPlans => Set<DailyPlan>();
    public DbSet<DailyPlanItem> DailyPlanItems => Set<DailyPlanItem>();
    public DbSet<PlanningCutoffConfig> PlanningCutoffConfigs => Set<PlanningCutoffConfig>();
    public DbSet<DailyPlanReminderLog> DailyPlanReminderLogs => Set<DailyPlanReminderLog>();
    public DbSet<SyncConflict> SyncConflicts => Set<SyncConflict>();
    public DbSet<EmailNotificationLog> EmailNotificationLogs => Set<EmailNotificationLog>();
    public DbSet<ChatWebhookConfig> ChatWebhookConfigs => Set<ChatWebhookConfig>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<ClientRetainer> ClientRetainers => Set<ClientRetainer>();
    public DbSet<BudgetOverageAlertLog> BudgetOverageAlertLogs => Set<BudgetOverageAlertLog>();
    public DbSet<AiStandupBriefing> AiStandupBriefings => Set<AiStandupBriefing>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<PushNotificationLog> PushNotificationLogs => Set<PushNotificationLog>();
    public DbSet<MobileMutationReceipt> MobileMutationReceipts => Set<MobileMutationReceipt>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<VacationBalance> VacationBalances => Set<VacationBalance>();
    public DbSet<VacationBalanceAdjustment> VacationBalanceAdjustments => Set<VacationBalanceAdjustment>();
    public DbSet<VacationRequest> VacationRequests => Set<VacationRequest>();
    public DbSet<LeaveTypeDefinition> LeaveTypeDefinitions => Set<LeaveTypeDefinition>();
    public DbSet<VacationSettings> VacationSettings => Set<VacationSettings>();
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CrmDbContext).Assembly);

        modelBuilder.Entity<Organization>(b =>
        {
            b.HasIndex(o => o.Slug).IsUnique();
            b.HasIndex(o => o.CustomDomain).IsUnique();
        });

        modelBuilder.Entity<WorkflowTransition>(b =>
        {
            b.HasOne(t => t.FromState)
                .WithMany()
                .HasForeignKey(t => t.FromStateId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(t => t.ToState)
                .WithMany()
                .HasForeignKey(t => t.ToStateId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Apply global tenant isolation filter to all ITenantScoped entities
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantScoped).IsAssignableFrom(entityType.ClrType))
            {
                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var tenantIdProp = Expression.Property(parameter, nameof(ITenantScoped.TenantId));
                var currentTenantExpr = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
                var equals = Expression.Equal(tenantIdProp, currentTenantExpr);
                var lambda = Expression.Lambda(equals, parameter);

                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(lambda);
            }
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var tenantId = CurrentTenantId;
        foreach (var entry in ChangeTracker.Entries<ITenantScoped>())
        {
            if (entry.State == EntityState.Added && entry.Entity.TenantId == Guid.Empty)
            {
                entry.Entity.TenantId = tenantId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
