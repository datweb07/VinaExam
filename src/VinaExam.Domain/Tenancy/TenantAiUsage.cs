using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/// <summary>
/// Tracks per-tenant monthly AI usage for Max-plan quota enforcement, billing visibility, and auditing.
/// Scoped to a tenant via <see cref="ITenantEntity"/> and global EF Core query filter.
/// </summary>
public sealed class TenantAiUsage : Entity, ITenantEntity, ISoftDeletable
{
    private TenantAiUsage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string FeatureKey { get; private set; } = string.Empty;

    /// <summary>UTC billing month bucket in <c>yyyy-MM</c> format (e.g. <c>2026-12</c>).</summary>
    public string YearMonth { get; private set; } = string.Empty;

    public string Provider { get; private set; } = string.Empty;

    public string Model { get; private set; } = string.Empty;

    public int PromptTokens { get; private set; }

    public int CompletionTokens { get; private set; }

    public int DurationMs { get; private set; }

    public bool Succeeded { get; private set; }

    public string? ErrorCode { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public Guid? DeletedBy { get; private set; }

    public static TenantAiUsage Record(
        Guid userId,
        string featureKey,
        string provider,
        string model,
        int promptTokens,
        int completionTokens,
        int durationMs,
        bool succeeded,
        DateTimeOffset now,
        string? errorCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(featureKey);
        return new TenantAiUsage
        {
            UserId = userId,
            FeatureKey = featureKey.Trim(),
            YearMonth = now.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
            Provider = string.IsNullOrWhiteSpace(provider) ? "OpenAiCompatible" : provider.Trim(),
            Model = string.IsNullOrWhiteSpace(model) ? "unknown" : model.Trim(),
            PromptTokens = Math.Max(0, promptTokens),
            CompletionTokens = Math.Max(0, completionTokens),
            DurationMs = Math.Max(0, durationMs),
            Succeeded = succeeded,
            ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim(),
            OccurredAt = now,
        };
    }
}
