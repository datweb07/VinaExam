using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Notifications;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class UserNotificationSettingConfiguration : IEntityTypeConfiguration<UserNotificationSetting>
{
    public void Configure(EntityTypeBuilder<UserNotificationSetting> builder)
    {
        builder.ToTable("UserNotificationSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.QuietHoursEnabled).HasDefaultValue(false);
        builder.Property(s => s.QuietHoursStart).HasMaxLength(5).HasDefaultValue("22:00").IsRequired();
        builder.Property(s => s.QuietHoursEnd).HasMaxLength(5).HasDefaultValue("07:00").IsRequired();
        builder.HasIndex(s => new { s.TenantId, s.UserId }).IsUnique();
    }
}
