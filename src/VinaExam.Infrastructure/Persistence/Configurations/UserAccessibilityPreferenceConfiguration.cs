using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class UserAccessibilityPreferenceConfiguration : IEntityTypeConfiguration<UserAccessibilityPreference>
{
    public void Configure(EntityTypeBuilder<UserAccessibilityPreference> builder)
    {
        builder.ToTable("UserAccessibilityPreferences");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.FontScale).HasMaxLength(16).HasDefaultValue("md").IsRequired();
        builder.Property(p => p.LineHeight).HasMaxLength(16).HasDefaultValue("normal").IsRequired();
        builder.Property(p => p.HighContrast).HasDefaultValue(false);
        builder.Property(p => p.ReducedMotion).HasDefaultValue(false);
        builder.Property(p => p.KeyboardShortcutsEnabled).HasDefaultValue(true);
        builder.HasIndex(p => new { p.TenantId, p.UserId }).IsUnique();
    }
}
