using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
{
    public void Configure(EntityTypeBuilder<PlatformSetting> builder)
    {
        builder.ToTable("PlatformSettings");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Key).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Value).HasMaxLength(4000).IsRequired();
        builder.Property(s => s.ValueType).HasMaxLength(32).IsRequired();
        builder.Property(s => s.UpdatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasIndex(s => s.Key).IsUnique();
    }
}

internal sealed class PlatformAnnouncementConfiguration : IEntityTypeConfiguration<PlatformAnnouncement>
{
    public void Configure(EntityTypeBuilder<PlatformAnnouncement> builder)
    {
        builder.ToTable("PlatformAnnouncements");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Title).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Body).HasMaxLength(4000).IsRequired();
        builder.Property(a => a.Severity).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(a => a.TargetScope).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(a => a.TargetValue).HasMaxLength(120);
        builder.Property(a => a.CreatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasIndex(a => new { a.IsActive, a.StartsAt, a.ExpiresAt });
    }
}

internal sealed class PlatformMaintenanceWindowConfiguration : IEntityTypeConfiguration<PlatformMaintenanceWindow>
{
    public void Configure(EntityTypeBuilder<PlatformMaintenanceWindow> builder)
    {
        builder.ToTable("PlatformMaintenanceWindows");
        builder.HasKey(m => m.Id);

        builder.Property(m => m.Scope).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(m => m.Message).HasMaxLength(1000).IsRequired();
        builder.Property(m => m.CreatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasIndex(m => new { m.IsActive, m.Scope, m.TenantId });
    }
}
