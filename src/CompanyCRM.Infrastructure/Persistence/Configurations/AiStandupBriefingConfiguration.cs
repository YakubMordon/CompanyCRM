using CompanyCRM.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CompanyCRM.Infrastructure.Persistence.Configurations;

public class AiStandupBriefingConfiguration : IEntityTypeConfiguration<AiStandupBriefing>
{
    public void Configure(EntityTypeBuilder<AiStandupBriefing> builder)
    {
        builder.HasKey(b => b.Id);

        builder.Property(b => b.ExecutiveSummaryMarkdown)
            .IsRequired()
            .HasMaxLength(8000);

        builder.Property(b => b.HighlightsJson)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(b => b.BlockersJson)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(b => b.TotalPlannedHours)
            .HasPrecision(10, 2);

        builder.Property(b => b.ModelUsed)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasOne(b => b.Project)
            .WithMany()
            .HasForeignKey(b => b.ProjectId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(b => new { b.BriefingDate, b.ProjectId });
    }
}
