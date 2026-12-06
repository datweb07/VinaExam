using System.ComponentModel.DataAnnotations;

namespace VinaExam.Api.Common;

internal sealed class RateLimitSettings
{
    public const string SectionName = "RateLimiting";
    public const string AuthPolicyName = "auth";
    public const string RegistrationPolicyName = "registration";

    [Range(1, 10000)]
    public int AuthPermitLimit { get; init; } = 15;

    [Range(1, 3600)]
    public int AuthWindowSeconds { get; init; } = 60;
}
