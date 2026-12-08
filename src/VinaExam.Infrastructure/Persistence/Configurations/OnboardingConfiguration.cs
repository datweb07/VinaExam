using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Onboarding;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantInvitationConfiguration : IEntityTypeConfiguration<TenantInvitation>
{
    public void Configure(EntityTypeBuilder<TenantInvitation> builder)
    {
        builder.ToTable("TenantInvitations");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.Email).HasMaxLength(256).IsRequired();
        builder.Property(i => i.NormalizedEmail).HasMaxLength(256).IsRequired();
        builder.Property(i => i.FullName).HasMaxLength(200);
        builder.Property(i => i.Role).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.TokenHash).HasMaxLength(128).IsRequired();

        builder.HasIndex(i => i.TokenHash).IsUnique();
        builder.HasIndex(i => new { i.TenantId, i.NormalizedEmail });
        builder.HasIndex(i => new { i.TenantId, i.ExpiresAt });
        builder.HasIndex(i => new { i.TenantId, i.CreatedAt })
            .IsDescending(false, true);
    }
}

internal sealed class ClassJoinCodeConfiguration : IEntityTypeConfiguration<ClassJoinCode>
{
    public void Configure(EntityTypeBuilder<ClassJoinCode> builder)
    {
        builder.ToTable("ClassJoinCodes");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();

        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.HasIndex(c => new { c.TenantId, c.ClassGroupId });
        builder.HasIndex(c => new { c.TenantId, c.ClassGroupId, c.CreatedAt })
            .IsDescending(false, false, true);
    }
}

internal sealed class ParentLinkCodeConfiguration : IEntityTypeConfiguration<ParentLinkCode>
{
    public void Configure(EntityTypeBuilder<ParentLinkCode> builder)
    {
        builder.ToTable("ParentLinkCodes");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(32).IsRequired();

        builder.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
        builder.HasIndex(c => new { c.TenantId, c.StudentId });
    }
}
