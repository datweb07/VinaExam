using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Configurations;

internal sealed class TenantEntitlementOverrideConfiguration : IEntityTypeConfiguration<TenantEntitlementOverride>
{
    public void Configure(EntityTypeBuilder<TenantEntitlementOverride> builder)
    {
        builder.ToTable("TenantEntitlementOverrides");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.OverrideType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(o => o.FeatureKey).HasMaxLength(64);
        builder.Property(o => o.Reason).HasMaxLength(500).IsRequired();
        builder.Property(o => o.CreatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(o => o.TenantId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(o => new { o.TenantId, o.IsActive, o.ExpiresAt });
    }
}

internal sealed class PlatformCouponConfiguration : IEntityTypeConfiguration<PlatformCoupon>
{
    public void Configure(EntityTypeBuilder<PlatformCoupon> builder)
    {
        builder.ToTable("PlatformCoupons");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(40).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.DiscountType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(c => c.DiscountValue).HasPrecision(14, 2);
        builder.Property(c => c.MaxDiscountVnd).HasPrecision(14, 0);
        builder.Property(c => c.ApplicablePlanCodesCsv).HasMaxLength(200);
        builder.Property(c => c.ApplicableBillingCycle).HasConversion<string>().HasMaxLength(24);

        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => new { c.IsActive, c.ValidUntil });
    }
}

internal sealed class PlatformCouponRedemptionConfiguration : IEntityTypeConfiguration<PlatformCouponRedemption>
{
    public void Configure(EntityTypeBuilder<PlatformCouponRedemption> builder)
    {
        builder.ToTable("PlatformCouponRedemptions");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.DiscountAmountVnd).HasPrecision(14, 0);

        builder.HasOne<PlatformCoupon>()
            .WithMany()
            .HasForeignKey(r => r.CouponId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.CouponId, r.TenantId });
        builder.HasIndex(r => r.InvoiceId);
    }
}

internal sealed class PlatformInvoiceAdjustmentConfiguration : IEntityTypeConfiguration<PlatformInvoiceAdjustment>
{
    public void Configure(EntityTypeBuilder<PlatformInvoiceAdjustment> builder)
    {
        builder.ToTable("PlatformInvoiceAdjustments");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.AdjustmentType).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(a => a.AmountVnd).HasPrecision(14, 0);
        builder.Property(a => a.Reason).HasMaxLength(500).IsRequired();
        builder.Property(a => a.ReferenceCode).HasMaxLength(100);
        builder.Property(a => a.CreatedByEmail).HasMaxLength(256).IsRequired();

        builder.HasOne<PlatformSubscriptionInvoice>()
            .WithMany()
            .HasForeignKey(a => a.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.InvoiceId, a.CreatedAt });
        builder.HasIndex(a => a.TenantId);
    }
}

internal sealed class PlatformWebhookEventConfiguration : IEntityTypeConfiguration<PlatformWebhookEvent>
{
    public void Configure(EntityTypeBuilder<PlatformWebhookEvent> builder)
    {
        builder.ToTable("PlatformWebhookEvents");
        builder.HasKey(w => w.Id);

        builder.Property(w => w.Provider).HasMaxLength(32).IsRequired();
        builder.Property(w => w.ExternalTransactionId).HasMaxLength(128).IsRequired();
        builder.Property(w => w.TransferAmount).HasPrecision(14, 0);
        builder.Property(w => w.MaskedAccountNumber).HasMaxLength(32);
        builder.Property(w => w.Content).HasMaxLength(500).IsRequired();
        builder.Property(w => w.Gateway).HasMaxLength(64);
        builder.Property(w => w.Outcome).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(w => w.MatchedInvoiceCode).HasMaxLength(40);
        builder.Property(w => w.Message).HasMaxLength(500).IsRequired();
        builder.Property(w => w.ReconciledByEmail).HasMaxLength(256);

        builder.HasIndex(w => new { w.Outcome, w.ReceivedAt });
        builder.HasIndex(w => w.ExternalTransactionId);
    }
}
