using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Billing;

internal sealed class VietQrService(
    IOptions<BillingOptions> options,
    ITenantContext tenantContext,
    IAppDbContext dbContext) : IVietQrService
{
    private readonly BillingOptions _options = options.Value;

    public VietQrPayload GenerateQr(string invoiceCode, decimal amount, string? description = null)
    {
        var bankCode = _options.BankCode;
        var accountNumber = _options.AccountNumber;
        var accountName = _options.AccountName;
        var qrTemplate = _options.QrTemplate;

        if (tenantContext.CurrentTenantId.HasValue)
        {
            var tenantId = tenantContext.CurrentTenantId.Value;
            var tenantBilling = dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Id == tenantId)
                .Select(t => new
                {
                    t.VietQrBankCode,
                    t.VietQrAccountNumber,
                    t.VietQrAccountName,
                    t.VietQrTemplate,
                })
                .SingleOrDefault();

            if (tenantBilling is not null)
            {
                if (!string.IsNullOrWhiteSpace(tenantBilling.VietQrBankCode))
                {
                    bankCode = tenantBilling.VietQrBankCode;
                }

                if (!string.IsNullOrWhiteSpace(tenantBilling.VietQrAccountNumber))
                {
                    accountNumber = tenantBilling.VietQrAccountNumber;
                }

                if (!string.IsNullOrWhiteSpace(tenantBilling.VietQrAccountName))
                {
                    accountName = tenantBilling.VietQrAccountName;
                }

                if (!string.IsNullOrWhiteSpace(tenantBilling.VietQrTemplate))
                {
                    qrTemplate = tenantBilling.VietQrTemplate;
                }
            }
        }

        var roundedAmount = Math.Round(amount, 0, MidpointRounding.AwayFromZero);
        var transferContent = invoiceCode.Trim().ToUpperInvariant();
        var encodedInfo = Uri.EscapeDataString(transferContent);
        var encodedName = Uri.EscapeDataString(accountName);
        var amountStr = roundedAmount.ToString("0", CultureInfo.InvariantCulture);

        var url = string.Equals(_options.VietQrProvider, "Fake", StringComparison.OrdinalIgnoreCase)
            ? $"https://localhost/fake-vietqr/{bankCode}/{accountNumber}?amount={amountStr}&addInfo={encodedInfo}"
            : $"https://img.vietqr.io/image/{bankCode}-{accountNumber}-{qrTemplate}.png?amount={amountStr}&addInfo={encodedInfo}&accountName={encodedName}";

        return new VietQrPayload(
            url,
            bankCode,
            accountNumber,
            accountName,
            roundedAmount,
            transferContent);
    }
}
