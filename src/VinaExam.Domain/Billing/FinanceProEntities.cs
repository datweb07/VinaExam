using VinaExam.Domain.Common;

namespace VinaExam.Domain.Billing;

public enum DiscountType
{
    Percent = 1,
    FixedAmount = 2,
}

public enum CashPaymentMethod
{
    Cash = 1,
    BankTransfer = 2,
    Card = 3,
}

/// <summary>
/// Promotional coupon or scholarship rule that computes an immutable <c>Discount</c> ledger entry on an invoice.
/// </summary>
public sealed class DiscountCoupon : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private DiscountCoupon()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public DiscountType DiscountType { get; private set; } = DiscountType.Percent;

    public decimal Value { get; private set; }

    public decimal? MaxDiscountAmount { get; private set; }

    public decimal? MinOrderAmount { get; private set; }

    public int? MaxRedemptions { get; private set; }

    public int RedeemedCount { get; private set; }

    public DateTimeOffset? ValidFrom { get; private set; }

    public DateTimeOffset? ValidTo { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static string NormalizeCode(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return code.Trim().ToUpperInvariant();
    }

    public static DiscountCoupon Create(
        string code,
        string name,
        DiscountType discountType,
        decimal value,
        decimal? maxDiscountAmount = null,
        decimal? minOrderAmount = null,
        int? maxRedemptions = null,
        DateTimeOffset? validFrom = null,
        DateTimeOffset? validTo = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (value <= 0m)
        {
            throw new DomainException("Discount value must be greater than zero.");
        }

        if (discountType == DiscountType.Percent && value > 100m)
        {
            throw new DomainException("Percentage discount cannot exceed 100%.");
        }

        if (validFrom.HasValue && validTo.HasValue && validTo.Value <= validFrom.Value)
        {
            throw new DomainException("Coupon end date must be after start date.");
        }

        if (maxRedemptions.HasValue && maxRedemptions.Value <= 0)
        {
            throw new DomainException("Max redemptions must be greater than zero when specified.");
        }

        return new DiscountCoupon
        {
            Code = NormalizeCode(code),
            Name = name.Trim(),
            DiscountType = discountType,
            Value = value,
            MaxDiscountAmount = maxDiscountAmount,
            MinOrderAmount = minOrderAmount,
            MaxRedemptions = maxRedemptions,
            RedeemedCount = 0,
            ValidFrom = validFrom,
            ValidTo = validTo,
            IsActive = true,
        };
    }

    public decimal CalculateDiscount(decimal invoiceOriginalAmount, decimal remainingBalance, DateTimeOffset now)
    {
        if (!IsActive)
        {
            throw new DomainException($"Coupon '{Code}' is no longer active.");
        }

        if (ValidFrom.HasValue && now < ValidFrom.Value)
        {
            throw new DomainException($"Coupon '{Code}' is not valid yet.");
        }

        if (ValidTo.HasValue && now > ValidTo.Value)
        {
            throw new DomainException($"Coupon '{Code}' has expired.");
        }

        if (MaxRedemptions.HasValue && RedeemedCount >= MaxRedemptions.Value)
        {
            throw new DomainException($"Coupon '{Code}' has reached its maximum redemption limit.");
        }

        if (MinOrderAmount.HasValue && invoiceOriginalAmount < MinOrderAmount.Value)
        {
            throw new DomainException($"Invoice amount ({invoiceOriginalAmount:N0}) is below the minimum ({MinOrderAmount.Value:N0}) for coupon '{Code}'.");
        }

        if (remainingBalance <= 0m)
        {
            throw new DomainException("Invoice has no remaining balance to discount.");
        }

        var rawDiscount = DiscountType == DiscountType.Percent
            ? Math.Round(invoiceOriginalAmount * (Value / 100m), 0, MidpointRounding.AwayFromZero)
            : Value;

        if (MaxDiscountAmount.HasValue && rawDiscount > MaxDiscountAmount.Value)
        {
            rawDiscount = MaxDiscountAmount.Value;
        }

        return Math.Min(rawDiscount, remainingBalance);
    }

    public void RecordRedemption() => RedeemedCount++;

    public void Deactivate() => IsActive = false;
}

/// <summary>
/// Teacher compensation rate per taught session (and optional makeup bonus) for monthly payroll computation.
/// </summary>
public sealed class TeacherPayRate : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private TeacherPayRate()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid TeacherId { get; private set; }

    public decimal RatePerSession { get; private set; }

    public decimal MakeupBonusPerSession { get; private set; }

    public decimal RatePerHour { get; private set; }

    /// <summary>Paid for every student present in every session.</summary>
    public decimal RatePerStudent { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public decimal CalculatePay(int sessions, int makeupSessions, decimal hours, int attendedStudents) =>
        (sessions * RatePerSession)
        + (makeupSessions * MakeupBonusPerSession)
        + Math.Round(hours * RatePerHour, 0, MidpointRounding.AwayFromZero)
        + (attendedStudents * RatePerStudent);

    public static TeacherPayRate Create(
        Guid teacherId,
        decimal ratePerSession,
        decimal makeupBonusPerSession,
        DateOnly effectiveFrom,
        decimal ratePerHour = 0m,
        decimal ratePerStudent = 0m)
    {
        if (ratePerSession < 0m || makeupBonusPerSession < 0m || ratePerHour < 0m || ratePerStudent < 0m)
        {
            throw new DomainException("Pay rates cannot be negative.");
        }

        return new TeacherPayRate
        {
            TeacherId = teacherId,
            RatePerSession = ratePerSession,
            MakeupBonusPerSession = makeupBonusPerSession,
            EffectiveFrom = effectiveFrom,
            RatePerHour = ratePerHour,
            RatePerStudent = ratePerStudent,
        };
    }

    public void Update(
        decimal ratePerSession,
        decimal makeupBonusPerSession,
        DateOnly effectiveFrom,
        decimal ratePerHour = 0m,
        decimal ratePerStudent = 0m)
    {
        if (ratePerSession < 0m || makeupBonusPerSession < 0m || ratePerHour < 0m || ratePerStudent < 0m)
        {
            throw new DomainException("Pay rates cannot be negative.");
        }

        RatePerSession = ratePerSession;
        MakeupBonusPerSession = makeupBonusPerSession;
        EffectiveFrom = effectiveFrom;
        RatePerHour = ratePerHour;
        RatePerStudent = ratePerStudent;
    }
}
