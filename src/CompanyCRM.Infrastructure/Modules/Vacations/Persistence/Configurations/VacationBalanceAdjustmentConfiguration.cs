using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Persistence.Configurations;

public class VacationBalanceAdjustmentConfiguration : IEntityTypeConfiguration<VacationBalanceAdjustment>
{
    public void Configure(EntityTypeBuilder<VacationBalanceAdjustment> builder)
    {
        builder.ToTable("VacationBalanceAdjustments");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.DeltaDays).HasPrecision(6, 2);
        builder.Property(a => a.PreviousTotalDays).HasPrecision(6, 2);
        builder.Property(a => a.NewTotalDays).HasPrecision(6, 2);
        builder.Property(a => a.Reason).IsRequired().HasMaxLength(500);

        builder.HasIndex(a => new { a.TenantId, a.EmployeeId, a.Year })
            .HasDatabaseName("IX_VacationBalanceAdjustments_Tenant_Employee_Year");

        builder.HasOne(a => a.Employee)
            .WithMany()
            .HasForeignKey(a => a.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.ChangedByEmployee)
            .WithMany()
            .HasForeignKey(a => a.ChangedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
