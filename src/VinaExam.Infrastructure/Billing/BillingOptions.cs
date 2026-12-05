namespace VinaExam.Infrastructure.Billing;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary><c>VietQr</c> (generates img.vietqr.io URLs) or <c>Fake</c> (local placeholder URL).</summary>
    public string VietQrProvider { get; init; } = "VietQr";

    public string BankCode { get; init; } = "MB";

    public string AccountNumber { get; init; } = "0000123456789";

    public string AccountName { get; init; } = "VINAEXAM EDUCATION";

    public string QrTemplate { get; init; } = "compact2";

    /// <summary>Shared API key configured in SePay webhook settings (<c>Authorization: Apikey &lt;key&gt;</c>).</summary>
    public string SePayApiKey { get; init; } = string.Empty;
}
