using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Persistence.Configurations;

public class VacationRequestConfiguration : IEntityTypeConfiguration<VacationRequest>
{
    public void Configure(EntityTypeBuilder<VacationRequest> builder)
    {
        builder.ToTable("VacationRequests");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.TotalDays).HasPrecision(6, 2);
        builder.Property(r => r.Reason).HasMaxLength(1000);
        builder.Property(r => r.ReviewerComment).HasMaxLength(1000);

        builder.HasIndex(r => new { r.TenantId, r.EmployeeId, r.Status })
            .HasDatabaseName("IX_VacationRequests_Tenant_Employee_Status");

        builder.HasIndex(r => new { r.TenantId, r.StartDate, r.EndDate })
            .HasDatabaseName("IX_VacationRequests_Tenant_Dates");

        builder.HasOne(r => r.Employee)
            .WithMany(e => e.VacationRequests)
            .HasForeignKey(r => r.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(r => r.LeaveType)
            .WithMany()
            .HasForeignKey(r => r.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ReviewedByEmployee)
            .WithMany()
            .HasForeignKey(r => r.ReviewedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
