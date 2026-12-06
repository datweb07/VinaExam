using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantAiUsageConfiguration : IEntityTypeConfiguration<TenantAiUsage>
{
    public void Configure(EntityTypeBuilder<TenantAiUsage> builder)
    {
        builder.ToTable("TenantAiUsages");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.FeatureKey).HasMaxLength(64).IsRequired();
        builder.Property(x => x.YearMonth).HasMaxLength(7).IsRequired();
        builder.Property(x => x.Provider).HasMaxLength(48).IsRequired();
        builder.Property(x => x.Model).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ErrorCode).HasMaxLength(80);

        builder.HasIndex(x => new { x.TenantId, x.YearMonth, x.Succeeded });
        builder.HasIndex(x => new { x.TenantId, x.OccurredAt });
    }
}
