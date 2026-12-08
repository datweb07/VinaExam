namespace VinaExam.Application.Common.Interfaces;

public sealed record VietQrPayload(
    string QrImageUrl,
    string BankCode,
    string AccountNumber,
    string AccountName,
    decimal Amount,
    string TransferContent);

/// <summary>Generates VietQR payment payloads for tuition invoices and platform SaaS subscriptions.</summary>
public interface IVietQrService
{
    VietQrPayload GenerateQr(string invoiceCode, decimal amount, string? description = null);

    Task<VietQrPayload> GenerateQrAsync(
        string invoiceCode,
        decimal amount,
        string? description = null,
        CancellationToken cancellationToken = default);

    /// <summary>Generates a VietQR payload strictly targeting the Platform's own bank account (never a tenant's account).</summary>
    VietQrPayload GeneratePlatformQr(string referenceCode, decimal amount, string? description = null);
}
