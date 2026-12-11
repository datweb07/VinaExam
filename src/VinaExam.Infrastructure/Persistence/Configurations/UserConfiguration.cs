using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.Email)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(u => u.NormalizedEmail)
            .HasMaxLength(256)
            .IsRequired();

        builder.Property(u => u.FullName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(u => u.AvatarUrl)
            .HasMaxLength(500);

        builder.Property(u => u.PasswordHash)
            .HasMaxLength(512)
            .IsRequired(false);

        builder.Property(u => u.Role)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(u => u.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(AccountStatus.Active)
            .IsRequired();

        builder.Property(u => u.RejectionReason)
            .HasMaxLength(500);

        builder.Property(u => u.Version)
            .IsRowVersion();

        builder.HasIndex(u => new { u.TenantId, u.Status });
        builder.Property(u => u.TwoFactorEnabled).HasDefaultValue(false);
        builder.Property(u => u.TwoFactorSecretEncrypted).HasMaxLength(512);
        builder.Property(u => u.TwoFactorRecoveryCodesHashJson).HasMaxLength(2000);

        builder.HasIndex(u => new { u.TenantId, u.NormalizedEmail })
            .IsUnique()
            .HasFilter("\"TenantId\" IS NOT NULL");

        builder.HasIndex(u => u.NormalizedEmail)
            .IsUnique()
            .HasFilter("\"TenantId\" IS NULL");

        builder.HasIndex(u => new { u.TenantId, u.Role });
        builder.HasIndex(u => new { u.TenantId, u.Status, u.CreatedAt });
        builder.HasIndex(u => new { u.TenantId, u.Role, u.Status, u.IsActive });
        builder.HasIndex(u => new { u.TenantId, u.CreatedAt, u.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(u => new { u.TenantId, u.DeletedAt })
            .IsDescending(false, true)
            .HasFilter("\"IsDeleted\" = true")
            .HasDatabaseName("IX_Users_TenantId_DeletedAt_Trash_Partial");
    }
}

internal sealed class AccountStatusHistoryConfiguration : IEntityTypeConfiguration<AccountStatusHistory>
{
    public void Configure(EntityTypeBuilder<AccountStatusHistory> builder)
    {
        builder.ToTable("AccountStatusHistories");
        builder.HasKey(h => h.Id);

        builder.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(h => h.Reason).HasMaxLength(500);

        builder.HasIndex(h => new { h.TenantId, h.UserId, h.OccurredAt });
    }
}

internal sealed class EmailVerificationTokenConfiguration : IEntityTypeConfiguration<EmailVerificationToken>
{
    public void Configure(EntityTypeBuilder<EmailVerificationToken> builder)
    {
        builder.ToTable("EmailVerificationTokens");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.TokenHash).HasMaxLength(128).IsRequired();
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => new { t.TenantId, t.UserId, t.ExpiresAt });
    }
}
