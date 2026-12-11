using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class UserExternalLoginConfiguration : IEntityTypeConfiguration<UserExternalLogin>
{
    public void Configure(EntityTypeBuilder<UserExternalLogin> builder)
    {
        builder.ToTable("UserExternalLogins");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.ProviderSubject).HasMaxLength(256).IsRequired();
        builder.Property(x => x.EmailAtLink).HasMaxLength(256).IsRequired();
        builder.HasIndex(x => new { x.TenantId, x.Provider, x.ProviderSubject }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.Provider }).IsUnique();
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
