using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Billing;

namespace VinaExam.Application.Features.Billing;

public sealed record SePayWebhookCommand(
    string ExternalTransactionId,
    decimal TransferAmount,
    string Content,
    string? Gateway,
    string? AccountNumber,
    DateTimeOffset? TransactionDate) : IRequest<SePayWebhookResult>;

public sealed record SePayWebhookResult(
    bool Processed,
    bool AlreadyProcessed,
    string? InvoiceCode,
    string Message);

internal sealed partial class SePayWebhookCommandHandler(
    IAppDbContext dbContext,
    IEmailSender emailSender,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider,
    ILogger<SePayWebhookCommandHandler> logger) : IRequestHandler<SePayWebhookCommand, SePayWebhookResult>
{
    public async Task<SePayWebhookResult> Handle(SePayWebhookCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalTransactionId) || request.TransferAmount <= 0m)
        {
            return new SePayWebhookResult(false, false, null, "Ignored: invalid transaction ID or non-positive amount.");
        }

        var idempotencyKey = $"SEPAY-{request.ExternalTransactionId.Trim()}";

        // Fast idempotency check: if we already posted this bank transaction, return 200 OK without re-applying.
        if (await dbContext.LedgerEntries.AnyAsync(l => l.IdempotencyKey == idempotencyKey, cancellationToken))
        {
            return new SePayWebhookResult(false, true, null, "Transaction already processed (idempotent).");
        }

        var invoiceCode = InvoiceCodeParser.Extract(request.Content);
        if (invoiceCode is null)
        {
            LogNoInvoiceCodeFound(logger, request.ExternalTransactionId);
            return new SePayWebhookResult(false, false, null, "No VinaExam invoice code found in transfer content.");
        }

        var invoice = await dbContext.Invoices
            .SingleOrDefaultAsync(i => i.InvoiceCode == invoiceCode, cancellationToken);

        if (invoice is null)
        {
            LogInvoiceNotFound(logger, invoiceCode, request.ExternalTransactionId);
            return new SePayWebhookResult(false, false, invoiceCode, $"Invoice '{invoiceCode}' not found.");
        }

        var now = request.TransactionDate ?? timeProvider.GetUtcNow();
        var entry = invoice.RecordPayment(
            request.TransferAmount,
            request.ExternalTransactionId.Trim(),
            $"SePay auto-reconciled ({request.Gateway ?? "Bank"}): {request.Content}",
            actorId: null,
            now,
            idempotencyKey);
        dbContext.LedgerEntries.Add(entry);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (tenantContext.CurrentTenantId.HasValue)
            {
                cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
            }
        }
        catch (DbUpdateException)
        {
            // Concurrent duplicate webhook hit the unique index on LedgerEntries.IdempotencyKey.
            dbContext.ClearChangeTracker();
            if (await dbContext.LedgerEntries.AnyAsync(l => l.IdempotencyKey == idempotencyKey, cancellationToken))
            {
                return new SePayWebhookResult(false, true, invoiceCode, "Transaction already processed (concurrent idempotent).");
            }

            throw;
        }

        // Best-effort payment receipt email (never roll back committed payment if SMTP is temporarily unavailable).
        var studentEmail = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => u.Email)
            .SingleOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(studentEmail))
        {
            try
            {
                var amountFormatted = request.TransferAmount.ToString("N0", CultureInfo.InvariantCulture);
                var balanceFormatted = invoice.BalanceDue.ToString("N0", CultureInfo.InvariantCulture);
                await emailSender.SendAsync(
                    studentEmail,
                    $"[VinaExam] Xác nhận thanh toán hóa đơn {invoice.InvoiceCode}",
                    $"<p>VinaExam đã nhận được khoản thanh toán <strong>{amountFormatted} VND</strong> cho hóa đơn <strong>{invoice.InvoiceCode}</strong>.</p>" +
                    $"<p>Trạng thái hiện tại: <strong>{invoice.Status}</strong>. Số tiền còn lại: <strong>{balanceFormatted} VND</strong>.</p>",
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogReceiptEmailFailed(logger, invoice.InvoiceCode, ex);
            }
        }

        return new SePayWebhookResult(true, false, invoiceCode, $"Payment of {request.TransferAmount} applied to {invoiceCode}.");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SePay webhook {TxId} ignored: no invoice code found")]
    private static partial void LogNoInvoiceCodeFound(ILogger logger, string txId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "SePay webhook {TxId}: invoice {InvoiceCode} not found")]
    private static partial void LogInvoiceNotFound(ILogger logger, string invoiceCode, string txId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to send payment receipt email for invoice {InvoiceCode}")]
    private static partial void LogReceiptEmailFailed(ILogger logger, string invoiceCode, Exception ex);
}
