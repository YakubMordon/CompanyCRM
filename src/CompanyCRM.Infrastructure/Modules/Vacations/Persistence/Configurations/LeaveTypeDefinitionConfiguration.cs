using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Persistence.Configurations;

public class LeaveTypeDefinitionConfiguration : IEntityTypeConfiguration<LeaveTypeDefinition>
{
    public void Configure(EntityTypeBuilder<LeaveTypeDefinition> builder)
    {
        builder.ToTable("LeaveTypeDefinitions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Code).HasMaxLength(32).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(100).IsRequired();
        builder.Property(t => t.Color).HasMaxLength(16);
        builder.Property(t => t.DefaultAnnualDays).HasPrecision(6, 2);
        builder.Property(t => t.MaxDaysPerRequest).HasPrecision(6, 2);
        builder.HasIndex(t => new { t.TenantId, t.Code }).IsUnique();
    }
}
