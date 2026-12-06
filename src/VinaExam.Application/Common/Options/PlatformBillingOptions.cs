namespace VinaExam.Application.Common.Options;

/// <summary>
/// Platform-level bank &amp; SePay webhook settings for SaaS subscription payments (Pro / Max plans).
/// Any blank value falls back to <c>Billing</c> options so local dev works out of the box.
/// </summary>
public sealed class PlatformBillingOptions
{
    public const string SectionName = "PlatformBilling";

    public string BankCode { get; init; } = string.Empty;

    public string AccountNumber { get; init; } = string.Empty;

    public string AccountName { get; init; } = string.Empty;

    public string QrTemplate { get; init; } = string.Empty;

    public string SePayApiKey { get; init; } = string.Empty;
}
