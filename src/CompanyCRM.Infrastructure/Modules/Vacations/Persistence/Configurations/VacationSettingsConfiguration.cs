using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Modules.Vacations.Persistence.Configurations;

public class VacationSettingsConfiguration : IEntityTypeConfiguration<VacationSettings>
{
    public void Configure(EntityTypeBuilder<VacationSettings> builder)
    {
        builder.ToTable("VacationSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.HoursPerDay).HasPrecision(4, 2);
        builder.Property(s => s.MaxCarryOverDays).HasPrecision(6, 2);
        builder.HasIndex(s => s.TenantId).IsUnique();
    }
}
