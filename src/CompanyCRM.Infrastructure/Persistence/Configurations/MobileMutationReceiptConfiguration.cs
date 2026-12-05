using CompanyCRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Persistence.Configurations;

public class MobileMutationReceiptConfiguration : IEntityTypeConfiguration<MobileMutationReceipt>
{
    public void Configure(EntityTypeBuilder<MobileMutationReceipt> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EntityType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Action).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ResultStatus).HasMaxLength(32).IsRequired();

        builder.HasIndex(x => x.MutationId).IsUnique();
        builder.HasIndex(x => new { x.EmployeeId, x.ProcessedAt });
    }
}
