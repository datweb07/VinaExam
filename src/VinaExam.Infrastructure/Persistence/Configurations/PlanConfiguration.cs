using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> builder)
    {
        builder.ToTable("Plans");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).HasMaxLength(32).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(100).IsRequired();
        builder.Property(p => p.PlanType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(p => p.MonthlyPriceVnd).HasPrecision(18, 2);
        builder.Property(p => p.YearlyPriceVnd).HasPrecision(18, 2);
        builder.Property(p => p.MonthlyPriceUsd).HasPrecision(18, 2);
        builder.Property(p => p.YearlyPriceUsd).HasPrecision(18, 2);
        builder.Property(p => p.FeaturesCsv).HasMaxLength(1000).IsRequired();

        builder.HasIndex(p => p.Code).IsUnique();
        builder.HasIndex(p => p.DisplayOrder);
    }
}
