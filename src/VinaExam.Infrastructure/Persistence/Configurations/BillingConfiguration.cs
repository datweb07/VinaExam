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
        builder.Property(i => i.Version).IsRowVersion();

        builder.HasIndex(i => new { i.TenantId, i.InvoiceCode }).IsUnique();
        builder.HasIndex(i => new { i.TenantId, i.StudentId, i.Status });
        builder.HasIndex(i => new { i.TenantId, i.Status, i.DueDate });
        builder.HasIndex(i => new { i.TenantId, i.CreatedAt, i.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(i => new { i.TenantId, i.ClassGroupId });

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
        builder.HasIndex(l => new { l.TenantId, l.IdempotencyKey }).IsUnique();
        builder.HasIndex(l => new { l.TenantId, l.InvoiceId, l.OccurredAt });
        builder.HasIndex(l => new { l.TenantId, l.Type, l.OccurredAt });
        builder.HasIndex(l => new { l.TenantId, l.OccurredAt, l.Id })
            .IsDescending(false, true, true);
    }
}

internal sealed class InvoiceInstallmentConfiguration : IEntityTypeConfiguration<InvoiceInstallment>
{
    public void Configure(EntityTypeBuilder<InvoiceInstallment> builder)
    {
        builder.ToTable("InvoiceInstallments");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Amount).HasPrecision(18, 2);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(i => new { i.TenantId, i.InvoiceId, i.InstallmentNumber }).IsUnique();
        builder.HasIndex(i => new { i.TenantId, i.Status, i.DueDate });
    }
}

internal sealed class RefundApprovalRequestConfiguration : IEntityTypeConfiguration<RefundApprovalRequest>
{
    public void Configure(EntityTypeBuilder<RefundApprovalRequest> builder)
    {
        builder.ToTable("RefundApprovalRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Amount).HasPrecision(18, 2);
        builder.Property(r => r.Reason).HasMaxLength(1000).IsRequired();
        builder.Property(r => r.ReviewNote).HasMaxLength(1000);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.HasIndex(r => new { r.TenantId, r.Status, r.CreatedAt });
        builder.HasIndex(r => new { r.TenantId, r.InvoiceId });
    }
}
