using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Billing;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceCode).HasMaxLength(32).IsRequired();
        builder.Property(i => i.Description).HasMaxLength(500).IsRequired();
        builder.Property(i => i.OriginalAmount).HasPrecision(18, 2);
        builder.Property(i => i.DiscountAmount).HasPrecision(18, 2);
        builder.Property(i => i.PaidAmount).HasPrecision(18, 2);
        builder.Property(i => i.RefundedAmount).HasPrecision(18, 2);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(i => i.RowVersion).IsRowVersion();

        builder.HasIndex(i => i.InvoiceCode).IsUnique();
        builder.HasIndex(i => new { i.StudentId, i.Status });

        builder.HasMany(i => i.LedgerEntries)
            .WithOne()
            .HasForeignKey(l => l.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(i => i.LedgerEntries).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries");
        builder.HasKey(l => l.Id);

        builder.Property(l => l.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(l => l.Amount).HasPrecision(18, 2);
        builder.Property(l => l.SignedAmount).HasPrecision(18, 2);
        builder.Property(l => l.IdempotencyKey).HasMaxLength(128).IsRequired();
        builder.Property(l => l.ExternalTransactionId).HasMaxLength(128);
        builder.Property(l => l.Note).HasMaxLength(500);

        // Provider-independent uniqueness preventing duplicate webhook/manual payment entries.
        builder.HasIndex(l => l.IdempotencyKey).IsUnique();
        builder.HasIndex(l => new { l.InvoiceId, l.OccurredAt });
    }
}
