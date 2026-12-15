using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenants");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.Slug).HasMaxLength(64).IsRequired();
        builder.Property(t => t.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(t => t.PlanType).HasConversion<string>().HasMaxLength(24).HasDefaultValue(TenantPlanType.Standard).IsRequired();
        builder.Property(t => t.LockReason).HasMaxLength(120);
        builder.Property(t => t.InternalTagsCsv).HasMaxLength(500);
        builder.Property(t => t.CustomerSuccessOwner).HasMaxLength(200);
        builder.Property(t => t.LegalHoldReason).HasMaxLength(500);
        builder.Property(t => t.LegalHoldApprovedBy).HasMaxLength(256);
        builder.Property(t => t.OrganizationType).HasMaxLength(64);
        builder.Property(t => t.Province).HasMaxLength(100);
        builder.Property(t => t.Website).HasMaxLength(300);
        builder.Property(t => t.LogoUrl).HasMaxLength(500);
        builder.Property(t => t.AccentColor).HasMaxLength(32);
        builder.Property(t => t.Timezone).HasMaxLength(64).IsRequired();
        builder.Property(t => t.DefaultLocale).HasMaxLength(8).IsRequired();
        builder.Property(t => t.ContactEmail).HasMaxLength(256);
        builder.Property(t => t.ContactPhone).HasMaxLength(32);
        builder.Property(t => t.FromName).HasMaxLength(120);
        builder.Property(t => t.AllowedSelfRegRoles).HasMaxLength(120).IsRequired();
        builder.Property(t => t.AllowGoogleLogin).HasDefaultValue(true).IsRequired();
        builder.Property(t => t.AllowedEmailDomains).HasMaxLength(500);
        builder.Property(t => t.AttendanceEditWindowDays).HasDefaultValue(7).IsRequired();
        builder.Property(t => t.NotifyParentsOnAbsence).HasDefaultValue(true).IsRequired();
        builder.Property(t => t.VietQrBankCode).HasMaxLength(32);
        builder.Property(t => t.VietQrAccountNumber).HasMaxLength(64);
        builder.Property(t => t.VietQrAccountName).HasMaxLength(200);
        builder.Property(t => t.VietQrTemplate).HasMaxLength(32);
        builder.Property(t => t.SePayApiKeyEncrypted).HasMaxLength(1024);

        builder.HasIndex(t => t.Slug).IsUnique();
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => new { t.Status, t.PlanType, t.TrialEndsAt });
        builder.HasIndex(t => new { t.Status, t.PlanExpiresAt });
        builder.HasIndex(t => new { t.Status, t.LockedAt });
    }
}
