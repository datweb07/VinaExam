using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

public enum PlatformDiscountType
{
    Percent = 1,
    FixedVnd = 2,
}

/// <summary>
/// Platform-level promotional discount code applied during SaaS subscription checkout.
/// Global entity: managed exclusively by SuperAdmin.
/// </summary>
public sealed class PlatformCoupon : Entity, IAuditableEntity
{
    private PlatformCoupon()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PlatformDiscountType DiscountType { get; private set; } = PlatformDiscountType.Percent;

    public decimal DiscountValue { get; private set; }

    public decimal? MaxDiscountVnd { get; private set; }

    /// <summary>Optional comma-separated plan codes (e.g. <c>pro,max</c>). Empty means all paid plans.</summary>
    public string? ApplicablePlanCodesCsv { get; private set; }

    public PlatformBillingCycle? ApplicableBillingCycle { get; private set; }

    public DateTimeOffset? ValidFrom { get; private set; }

    public DateTimeOffset? ValidUntil { get; private set; }

    public int? MaxRedemptions { get; private set; }

    public int MaxRedemptionsPerTenant { get; private set; } = 1;

    public int RedemptionCount { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static PlatformCoupon Create(
        string code,
        string name,
        PlatformDiscountType discountType,
        decimal discountValue,
        decimal? maxDiscountVnd,
        string? applicablePlanCodesCsv,
        PlatformBillingCycle? applicableBillingCycle,
        DateTimeOffset? validFrom,
        DateTimeOffset? validUntil,
        int? maxRedemptions,
        int maxRedemptionsPerTenant)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (discountValue <= 0m)
        {
            throw new DomainException("Discount value must be greater than zero.");
        }

        if (discountType == PlatformDiscountType.Percent && discountValue > 100m)
        {
            throw new DomainException("Percentage discount cannot exceed 100%.");
        }

        return new PlatformCoupon
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            DiscountType = discountType,
            DiscountValue = discountValue,
            MaxDiscountVnd = maxDiscountVnd,
            ApplicablePlanCodesCsv = string.IsNullOrWhiteSpace(applicablePlanCodesCsv)
                ? null
                : applicablePlanCodesCsv.Trim().ToLowerInvariant(),
            ApplicableBillingCycle = applicableBillingCycle,
            ValidFrom = validFrom,
            ValidUntil = validUntil,
            MaxRedemptions = maxRedemptions,
            MaxRedemptionsPerTenant = Math.Max(1, maxRedemptionsPerTenant),
            IsActive = true,
        };
    }

    public decimal CalculateDiscountVnd(decimal originalAmountVnd, string planCode, PlatformBillingCycle cycle, int tenantRedemptions, DateTimeOffset now)
    {
        if (!IsActive)
        {
            throw new DomainException("Promo code is no longer active.");
        }

        if (ValidFrom.HasValue && now < ValidFrom.Value)
        {
            throw new DomainException("Promo code is not yet valid.");
        }

        if (ValidUntil.HasValue && now > ValidUntil.Value)
        {
            throw new DomainException("Promo code has expired.");
        }

        if (MaxRedemptions.HasValue && RedemptionCount >= MaxRedemptions.Value)
        {
            throw new DomainException("Promo code redemption limit has been reached.");
        }

        if (tenantRedemptions >= MaxRedemptionsPerTenant)
        {
            throw new DomainException("Your organization has already reached the maximum uses for this promo code.");
        }

        if (ApplicableBillingCycle.HasValue && ApplicableBillingCycle.Value != cycle)
        {
            throw new DomainException($"Promo code applies only to {ApplicableBillingCycle.Value} billing cycles.");
        }

        if (!string.IsNullOrWhiteSpace(ApplicablePlanCodesCsv))
        {
            var allowed = ApplicablePlanCodesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!allowed.Contains(planCode.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                throw new DomainException($"Promo code does not apply to plan '{planCode}'.");
            }
        }

        var rawDiscount = DiscountType == PlatformDiscountType.Percent
            ? Math.Round(originalAmountVnd * DiscountValue / 100m, 0, MidpointRounding.AwayFromZero)
            : Math.Round(DiscountValue, 0, MidpointRounding.AwayFromZero);

        if (MaxDiscountVnd.HasValue && rawDiscount > MaxDiscountVnd.Value)
        {
            rawDiscount = MaxDiscountVnd.Value;
        }

        return Math.Clamp(rawDiscount, 0m, Math.Max(0m, originalAmountVnd - 1000m));
    }

    public void IncrementRedemption() => RedemptionCount++;

    public void SetActive(bool active) => IsActive = active;
}

public sealed class PlatformCouponRedemption : Entity
{
    private PlatformCouponRedemption()
    {
    }

    public Guid CouponId { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid InvoiceId { get; private set; }

    public decimal DiscountAmountVnd { get; private set; }

    public DateTimeOffset RedeemedAt { get; private set; }

    public static PlatformCouponRedemption Create(
        Guid couponId,
        Guid tenantId,
        Guid invoiceId,
        decimal discountAmountVnd,
        DateTimeOffset redeemedAt) =>
        new()
        {
            CouponId = couponId,
            TenantId = tenantId,
            InvoiceId = invoiceId,
            DiscountAmountVnd = discountAmountVnd,
            RedeemedAt = redeemedAt,
        };
}
