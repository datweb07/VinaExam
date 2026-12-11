using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class GoogleLoginNonceConfiguration : IEntityTypeConfiguration<GoogleLoginNonce>
{
    public void Configure(EntityTypeBuilder<GoogleLoginNonce> builder)
    {
        builder.ToTable("GoogleLoginNonces");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.NonceHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.NonceHash }).IsUnique();
        builder.HasIndex(x => x.ExpiresAt);
    }
}
