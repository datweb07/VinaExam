using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/// <summary>
/// Platform subscription plan catalog (Free 7-day trial, Pro, Max).
/// Global entity: defines authoritative pricing (VND/USD), quotas, and feature entitlements.
/// </summary>
public sealed class Plan : Entity, IAuditableEntity
{
    public static readonly Guid FreePlanId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    public static readonly Guid ProPlanId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
    public static readonly Guid MaxPlanId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3");

    private Plan()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public TenantPlanType PlanType { get; private set; } = TenantPlanType.Trial;

    public decimal MonthlyPriceVnd { get; private set; }

    public decimal YearlyPriceVnd { get; private set; }

    public decimal MonthlyPriceUsd { get; private set; }

    public decimal YearlyPriceUsd { get; private set; }

    public int TrialDays { get; private set; }

    public int MaxUsers { get; private set; } = 500;

    public long MaxStorageBytes { get; private set; } = 1_073_741_824L;

    public int AiMonthlyRequests { get; private set; }

    /// <summary>Comma-separated feature keys granted by this plan (e.g. <c>ai.question-generation</c>).</summary>
    public string FeaturesCsv { get; private set; } = string.Empty;

    public bool IsPopular { get; private set; }

    public bool IsActive { get; private set; } = true;

    public int DisplayOrder { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public HashSet<string> GetFeatureSet() =>
        FeaturesCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool HasFeature(string featureKey) =>
        !string.IsNullOrWhiteSpace(featureKey) && GetFeatureSet().Contains(featureKey.Trim());

    public static Plan Create(
        string code,
        string name,
        TenantPlanType planType,
        decimal monthlyPriceVnd,
        decimal yearlyPriceVnd,
        decimal monthlyPriceUsd,
        decimal yearlyPriceUsd,
        int trialDays,
        int maxUsers,
        long maxStorageBytes,
        int aiMonthlyRequests,
        string featuresCsv,
        bool isPopular,
        int displayOrder,
        Guid? explicitId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var plan = new Plan
        {
            Code = code.Trim().ToLowerInvariant(),
            Name = name.Trim(),
            PlanType = planType,
            MonthlyPriceVnd = monthlyPriceVnd,
            YearlyPriceVnd = yearlyPriceVnd,
            MonthlyPriceUsd = monthlyPriceUsd,
            YearlyPriceUsd = yearlyPriceUsd,
            TrialDays = Math.Max(0, trialDays),
            MaxUsers = Math.Max(1, maxUsers),
            MaxStorageBytes = Math.Max(1, maxStorageBytes),
            AiMonthlyRequests = Math.Max(0, aiMonthlyRequests),
            FeaturesCsv = featuresCsv.Trim(),
            IsPopular = isPopular,
            IsActive = true,
            DisplayOrder = displayOrder,
        };

        if (explicitId.HasValue && explicitId.Value != Guid.Empty)
        {
            plan.Id = explicitId.Value;
        }

        return plan;
    }

    public void Update(
        string name,
        TenantPlanType planType,
        decimal monthlyPriceVnd,
        decimal yearlyPriceVnd,
        decimal monthlyPriceUsd,
        decimal yearlyPriceUsd,
        int trialDays,
        int maxUsers,
        long maxStorageBytes,
        int aiMonthlyRequests,
        string featuresCsv,
        bool isPopular,
        bool isActive,
        int displayOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (monthlyPriceVnd < 0m || yearlyPriceVnd < 0m || monthlyPriceUsd < 0m || yearlyPriceUsd < 0m)
        {
            throw new DomainException("Plan prices cannot be negative.");
        }

        Name = name.Trim();
        PlanType = planType;
        MonthlyPriceVnd = monthlyPriceVnd;
        YearlyPriceVnd = yearlyPriceVnd;
        MonthlyPriceUsd = monthlyPriceUsd;
        YearlyPriceUsd = yearlyPriceUsd;
        TrialDays = Math.Max(0, trialDays);
        MaxUsers = Math.Max(1, maxUsers);
        MaxStorageBytes = Math.Max(1, maxStorageBytes);
        AiMonthlyRequests = Math.Max(0, aiMonthlyRequests);
        FeaturesCsv = featuresCsv.Trim();
        IsPopular = isPopular;
        IsActive = isActive;
        DisplayOrder = displayOrder;
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
