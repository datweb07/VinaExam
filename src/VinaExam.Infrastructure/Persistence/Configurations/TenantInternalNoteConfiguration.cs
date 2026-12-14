using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantInternalNoteConfiguration : IEntityTypeConfiguration<TenantInternalNote>
{
    public void Configure(EntityTypeBuilder<TenantInternalNote> builder)
    {
        builder.ToTable("TenantInternalNotes");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Content).HasMaxLength(2000).IsRequired();
        builder.Property(n => n.AuthorEmail).HasMaxLength(256).IsRequired();
        builder.Property(n => n.CreatedAt).IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(n => n.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => new { n.TenantId, n.CreatedAt });
    }
}
