using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;

namespace VinaExam.Infrastructure.Billing;

internal sealed class VietQrService(
    IOptions<BillingOptions> options,
    IOptions<PlatformBillingOptions> platformOptions,
    IOptions<CacheOptions> cacheOptions,
    ITenantContext tenantContext,
    ICacheService cache,
    IAppDbContext dbContext) : IVietQrService
{
    private sealed record TenantVietQrConfig(
        string? VietQrBankCode,
        string? VietQrAccountNumber,
        string? VietQrAccountName,
        string? VietQrTemplate);

    private readonly BillingOptions _options = options.Value;
    private readonly PlatformBillingOptions _platformOptions = platformOptions.Value;

    public async Task<VietQrPayload> GenerateQrAsync(
        string invoiceCode,
        decimal amount,
        string? description = null,
        CancellationToken cancellationToken = default)
    {
        var bankCode = _options.BankCode;
        var accountNumber = _options.AccountNumber;
        var accountName = _options.AccountName;
        var qrTemplate = _options.QrTemplate;

        if (tenantContext.CurrentTenantId.HasValue)
        {
            var tenantId = tenantContext.CurrentTenantId.Value;
            var tenantBilling = await cache.GetOrCreateAsync(
                CacheKeys.TenantVietQr(tenantId),
                ct => dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => t.Id == tenantId)
                    .Select(t => new TenantVietQrConfig(
                        t.VietQrBankCode,
                        t.VietQrAccountNumber,
                        t.VietQrAccountName,
                        t.VietQrTemplate))
                    .SingleOrDefaultAsync(ct),
                TimeSpan.FromSeconds(cacheOptions.Value.TenantVietQrTtlSeconds),
                cancellationToken);

            ApplyTenantOverrides(tenantBilling, ref bankCode, ref accountNumber, ref accountName, ref qrTemplate);
        }

        return BuildPayload(bankCode, accountNumber, accountName, qrTemplate, invoiceCode, amount);
    }

    public VietQrPayload GenerateQr(string invoiceCode, decimal amount, string? description = null)
    {
        var bankCode = _options.BankCode;
        var accountNumber = _options.AccountNumber;
        var accountName = _options.AccountName;
        var qrTemplate = _options.QrTemplate;

        if (tenantContext.CurrentTenantId.HasValue)
        {
            var tenantId = tenantContext.CurrentTenantId.Value;
            if (!cache.TryGetValue<TenantVietQrConfig>(CacheKeys.TenantVietQr(tenantId), out var tenantBilling))
            {
                tenantBilling = dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => t.Id == tenantId)
                    .Select(t => new TenantVietQrConfig(
                        t.VietQrBankCode,
                        t.VietQrAccountNumber,
                        t.VietQrAccountName,
                        t.VietQrTemplate))
                    .SingleOrDefault();
            }

            ApplyTenantOverrides(tenantBilling, ref bankCode, ref accountNumber, ref accountName, ref qrTemplate);
        }

        return BuildPayload(bankCode, accountNumber, accountName, qrTemplate, invoiceCode, amount);
    }

    public VietQrPayload GeneratePlatformQr(string referenceCode, decimal amount, string? description = null)
    {
        var bankCode = string.IsNullOrWhiteSpace(_platformOptions.BankCode) ? _options.BankCode : _platformOptions.BankCode;
        var accountNumber = string.IsNullOrWhiteSpace(_platformOptions.AccountNumber) ? _options.AccountNumber : _platformOptions.AccountNumber;
        var accountName = string.IsNullOrWhiteSpace(_platformOptions.AccountName) ? _options.AccountName : _platformOptions.AccountName;
        var qrTemplate = string.IsNullOrWhiteSpace(_platformOptions.QrTemplate) ? _options.QrTemplate : _platformOptions.QrTemplate;

        return BuildPayload(bankCode, accountNumber, accountName, qrTemplate, referenceCode, amount);
    }

    private static void ApplyTenantOverrides(
        TenantVietQrConfig? tenantBilling,
        ref string bankCode,
        ref string accountNumber,
        ref string accountName,
        ref string qrTemplate)
    {
        if (tenantBilling is null)
        {
            return;
        }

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

    private VietQrPayload BuildPayload(
        string bankCode,
        string accountNumber,
        string accountName,
        string qrTemplate,
        string referenceCode,
        decimal amount)
    {
        var roundedAmount = Math.Round(amount, 0, MidpointRounding.AwayFromZero);
        var transferContent = referenceCode.Trim().ToUpperInvariant();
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
