namespace VinaExam.Application.Common.Interfaces;

public sealed record VietQrPayload(
    string QrImageUrl,
    string BankCode,
    string AccountNumber,
    string AccountName,
    decimal Amount,
    string TransferContent);

/// <summary>Generates VietQR payment payloads for tuition invoices (real VietQR URL or local Fake).</summary>
public interface IVietQrService
{
    VietQrPayload GenerateQr(string invoiceCode, decimal amount, string? description = null);
}
