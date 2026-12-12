using System.ComponentModel.DataAnnotations;

namespace VinaExam.Api.Common;

/// <summary>
/// Validated rate-limiting configuration for all 11 HTTP policies (Phase 19 / B1).
/// Every limit can be tuned per environment or bypassed during k6 load benchmarks via <c>RateLimiting__Enabled=false</c>.
/// </summary>
internal sealed class RateLimitSettings
{
    public const string SectionName = "RateLimiting";

    public const string AuthPolicyName = "auth";
    public const string RegistrationPolicyName = "registration";
    public const string PublicFormPolicyName = "public-form";
    public const string ApiDefaultPolicyName = "api-default";
    public const string ExamAutosavePolicyName = "exam-autosave";
    public const string ExamStartSubmitPolicyName = "exam-start-submit";
    public const string HeavyExportPolicyName = "heavy-export";
    public const string AiPolicyName = "ai";
    public const string UploadPolicyName = "upload";
    public const string WebhookPolicyName = "webhook";
    public const string LiveMonitorPolicyName = "live-monitor";
    public const string PublicChatPolicyName = "public-chat";

    public static readonly IReadOnlySet<string> AllPolicyNames = new HashSet<string>(StringComparer.Ordinal)
    {
        AuthPolicyName,
        RegistrationPolicyName,
        PublicFormPolicyName,
        ApiDefaultPolicyName,
        ExamAutosavePolicyName,
        ExamStartSubmitPolicyName,
        HeavyExportPolicyName,
        AiPolicyName,
        UploadPolicyName,
        WebhookPolicyName,
        LiveMonitorPolicyName,
        PublicChatPolicyName,
    };

    /// <summary>Set to <c>false</c> via env var <c>RateLimiting__Enabled=false</c> when running k6 load tests.</summary>
    public bool Enabled { get; init; } = true;

    // 1. auth: Fixed Window partitioned by client IP
    [Range(1, 100000)]
    public int AuthPermitLimit { get; init; } = 15;

    [Range(1, 3600)]
    public int AuthWindowSeconds { get; init; } = 60;

    // 2. registration: Fixed Window partitioned by tenantSlug:IP
    [Range(1, 100000)]
    public int RegistrationPermitLimit { get; init; } = 10;

    [Range(1, 3600)]
    public int RegistrationWindowSeconds { get; init; } = 60;

    // 3. public-form: Sliding Window partitioned by IP:tenantSlug
    [Range(1, 100000)]
    public int PublicFormPermitLimit { get; init; } = 20;

    [Range(1, 3600)]
    public int PublicFormWindowSeconds { get; init; } = 60;

    [Range(1, 60)]
    public int PublicFormSegmentsPerWindow { get; init; } = 4;

    // 4. api-default: Token Bucket partitioned by userId (fallback IP)
    [Range(1, 100000)]
    public int ApiDefaultTokenLimit { get; init; } = 120;

    [Range(1, 100000)]
    public int ApiDefaultTokensPerPeriod { get; init; } = 60;

    [Range(1, 3600)]
    public int ApiDefaultReplenishmentSeconds { get; init; } = 30;

    // 5. exam-autosave: Generous Token Bucket partitioned by attemptId:userId (autosave every ~15s + bursts)
    [Range(1, 100000)]
    public int ExamAutosaveTokenLimit { get; init; } = 30;

    [Range(1, 100000)]
    public int ExamAutosaveTokensPerPeriod { get; init; } = 10;

    [Range(1, 3600)]
    public int ExamAutosaveReplenishmentSeconds { get; init; } = 30;

    // 6. exam-start-submit: Fixed Window partitioned by userId (prevents start/submit spam while allowing retries)
    [Range(1, 100000)]
    public int ExamStartSubmitPermitLimit { get; init; } = 10;

    [Range(1, 3600)]
    public int ExamStartSubmitWindowSeconds { get; init; } = 60;

    // 7. heavy-export: Concurrency Limiter partitioned by tenantId
    [Range(1, 1000)]
    public int HeavyExportConcurrencyLimit { get; init; } = 3;

    [Range(1, 300)]
    public int HeavyExportRetryAfterSeconds { get; init; } = 5;

    // 8. ai: Sliding Window partitioned by tenantId (in addition to monthly Max quota)
    [Range(1, 100000)]
    public int AiPermitLimit { get; init; } = 20;

    [Range(1, 3600)]
    public int AiWindowSeconds { get; init; } = 60;

    [Range(1, 60)]
    public int AiSegmentsPerWindow { get; init; } = 4;

    // 9. upload: Fixed Window partitioned by userId
    [Range(1, 100000)]
    public int UploadPermitLimit { get; init; } = 15;

    [Range(1, 3600)]
    public int UploadWindowSeconds { get; init; } = 60;

    // 10. webhook: Wide Fixed Window partitioned by source (slug/platform + IP) so real SePay bursts are never dropped
    [Range(1, 100000)]
    public int WebhookPermitLimit { get; init; } = 120;

    [Range(1, 3600)]
    public int WebhookWindowSeconds { get; init; } = 60;

    // 11. live-monitor: Token Bucket partitioned by userId (sized for 5-10s polling + manual refresh)
    [Range(1, 100000)]
    public int LiveMonitorTokenLimit { get; init; } = 20;

    [Range(1, 100000)]
    public int LiveMonitorTokensPerPeriod { get; init; } = 12;

    [Range(1, 3600)]
    public int LiveMonitorReplenishmentSeconds { get; init; } = 60;

    // 12. public-chat: Sliding Window partitioned by IP + per-IP daily budget (protects public landing AI key)
    [Range(1, 10000)]
    public int PublicChatPermitLimit { get; init; } = 8;

    [Range(1, 3600)]
    public int PublicChatWindowSeconds { get; init; } = 60;

    [Range(1, 60)]
    public int PublicChatSegmentsPerWindow { get; init; } = 4;

    [Range(1, 100000)]
    public int PublicChatDailyLimitPerIp { get; init; } = 60;
}
