using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class PlatformSubscriptionInvoiceConfiguration : IEntityTypeConfiguration<PlatformSubscriptionInvoice>
{
    public void Configure(EntityTypeBuilder<PlatformSubscriptionInvoice> builder)
    {
        builder.ToTable("PlatformSubscriptionInvoices");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.InvoiceCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlanCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.AmountVnd).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmountVnd).HasPrecision(18, 2);
        builder.Property(x => x.QrImageUrl).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.BankCode).HasMaxLength(24).IsRequired();
        builder.Property(x => x.AccountNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.AccountName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ExternalTransactionId).HasMaxLength(128);
        builder.Property(x => x.PaymentGateway).HasMaxLength(64);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160);
        builder.Property(x => x.Notes).HasMaxLength(1000);

        builder.HasIndex(x => x.InvoiceCode).IsUnique();
        builder.HasIndex(x => new { x.TenantId, x.CreatedAt });
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => new { x.Status, x.CreatedAt })
            .IsDescending(false, true);
        builder.HasIndex(x => x.IdempotencyKey)
            .IsUnique()
            .HasFilter("\"IdempotencyKey\" IS NOT NULL");
    }
}
