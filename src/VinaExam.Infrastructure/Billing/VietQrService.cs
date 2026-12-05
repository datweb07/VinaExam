using System.Globalization;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Billing;

internal sealed class VietQrService(IOptions<BillingOptions> options) : IVietQrService
{
    private readonly BillingOptions _options = options.Value;

    public VietQrPayload GenerateQr(string invoiceCode, decimal amount, string? description = null)
    {
        var roundedAmount = Math.Round(amount, 0, MidpointRounding.AwayFromZero);
        var transferContent = invoiceCode.Trim().ToUpperInvariant();
        var encodedInfo = Uri.EscapeDataString(transferContent);
        var encodedName = Uri.EscapeDataString(_options.AccountName);
        var amountStr = roundedAmount.ToString("0", CultureInfo.InvariantCulture);

        var url = string.Equals(_options.VietQrProvider, "Fake", StringComparison.OrdinalIgnoreCase)
            ? $"https://localhost/fake-vietqr/{_options.BankCode}/{_options.AccountNumber}?amount={amountStr}&addInfo={encodedInfo}"
            : $"https://img.vietqr.io/image/{_options.BankCode}-{_options.AccountNumber}-{_options.QrTemplate}.png?amount={amountStr}&addInfo={encodedInfo}&accountName={encodedName}";

        return new VietQrPayload(
            url,
            _options.BankCode,
            _options.AccountNumber,
            _options.AccountName,
            roundedAmount,
            transferContent);
    }
}
