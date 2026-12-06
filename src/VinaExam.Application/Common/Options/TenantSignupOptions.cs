namespace VinaExam.Application.Common.Options;

public sealed class TenantSignupOptions
{
    public const string SectionName = "TenantSignup";

    public bool Enabled { get; init; } = true;

    public bool AutoApprove { get; init; }

    public int TrialDays { get; init; } = 7;

    public int GracePeriodDays { get; init; } = 7;

    public int DataRetentionDays { get; init; } = 30;

    public int PendingExpiryDays { get; init; } = 7;

    public bool BlockDisposableEmails { get; init; } = true;

    public bool SuspendOnTrialExpired { get; init; } = true;

    public string PublicBaseUrl { get; init; } = "http://localhost:5173";

    public string NotifyEmails { get; init; } = string.Empty;

    public string ReservedSlugs { get; init; } =
        "admin,api,www,app,support,platform,auth,login,signup,register,billing,webhooks,health,swagger,default,static,cdn,mail,help,status,docs,system";

    public HashSet<string> GetReservedSlugSet() =>
        ReservedSlugs
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> GetNotifyEmailList() =>
        NotifyEmails
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
}
