using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Persistence.Configurations;

public class VacationBalanceConfiguration : IEntityTypeConfiguration<VacationBalance>
{
    public void Configure(EntityTypeBuilder<VacationBalance> builder)
    {
        builder.ToTable("VacationBalances");
        builder.HasKey(b => b.Id);

        builder.Property(b => b.EntitledDays).HasPrecision(6, 2);
        builder.Property(b => b.CarriedOverDays).HasPrecision(6, 2);
        builder.Property(b => b.AdjustedDays).HasPrecision(6, 2);
        builder.Property(b => b.Notes).HasMaxLength(500);

        builder.HasIndex(b => new { b.TenantId, b.EmployeeId, b.LeaveTypeId, b.Year })
            .IsUnique()
            .HasDatabaseName("IX_VacationBalances_Tenant_Employee_Type_Year");

        builder.HasOne(b => b.Employee)
            .WithMany(e => e.VacationBalances)
            .HasForeignKey(b => b.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(b => b.LeaveType)
            .WithMany()
            .HasForeignKey(b => b.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Adjustments)
            .WithOne(a => a.VacationBalance)
            .HasForeignKey(a => a.VacationBalanceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
