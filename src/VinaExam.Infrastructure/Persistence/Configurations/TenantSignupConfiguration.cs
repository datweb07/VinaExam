using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantSignupRequestConfiguration : IEntityTypeConfiguration<TenantSignupRequest>
{
    public void Configure(EntityTypeBuilder<TenantSignupRequest> builder)
    {
        builder.ToTable("TenantSignupRequests");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.ReferenceCode).HasMaxLength(32).IsRequired();
        builder.Property(r => r.CenterName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.OrganizationType).HasMaxLength(64).IsRequired();
        builder.Property(r => r.Province).HasMaxLength(100).IsRequired();
        builder.Property(r => r.Website).HasMaxLength(300);
        builder.Property(r => r.DesiredSlug).HasMaxLength(64).IsRequired();
        builder.Property(r => r.RepresentativeName).HasMaxLength(200).IsRequired();
        builder.Property(r => r.RepresentativeEmail).HasMaxLength(256).IsRequired();
        builder.Property(r => r.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(r => r.RepresentativePhone).HasMaxLength(32).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.Property(r => r.PreferredLocale).HasMaxLength(8).IsRequired();
        builder.Property(r => r.TermsVersion).HasMaxLength(32).IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(r => r.VerificationTokenHash).HasMaxLength(128).IsRequired();
        builder.Property(r => r.ApprovedPlanType).HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.RejectionReason).HasMaxLength(500);
        builder.Property(r => r.Version).IsRowVersion();

        builder.HasIndex(r => r.ReferenceCode).IsUnique();
        builder.HasIndex(r => r.VerificationTokenHash).IsUnique();
        builder.HasIndex(r => new { r.Status, r.CreatedAt });
        builder.HasIndex(r => r.DesiredSlug);
        builder.HasIndex(r => r.NormalizedEmail);
    }
}

internal sealed class TenantSignupStatusHistoryConfiguration : IEntityTypeConfiguration<TenantSignupStatusHistory>
{
    public void Configure(EntityTypeBuilder<TenantSignupStatusHistory> builder)
    {
        builder.ToTable("TenantSignupStatusHistories");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(h => h.Reason).HasMaxLength(500);

        builder.HasIndex(h => new { h.SignupRequestId, h.OccurredAt });
    }
}
