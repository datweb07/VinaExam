using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

public enum PlatformInvoiceAdjustmentType
{
    Refund = 1,
    CreditNote = 2,
}

/// <summary>
/// Immutable append-only accounting adjustment (Refund or Credit Note) against a paid platform invoice.
/// Paid invoices are never edited or deleted.
/// </summary>
public sealed class PlatformInvoiceAdjustment : Entity
{
    private PlatformInvoiceAdjustment()
    {
    }

    public Guid InvoiceId { get; private set; }

    public Guid TenantId { get; private set; }

    public PlatformInvoiceAdjustmentType AdjustmentType { get; private set; }

    public decimal AmountVnd { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? ReferenceCode { get; private set; }

    public Guid? CreatedByUserId { get; private set; }

    public string CreatedByEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static PlatformInvoiceAdjustment Create(
        Guid invoiceId,
        Guid tenantId,
        PlatformInvoiceAdjustmentType adjustmentType,
        decimal amountVnd,
        string reason,
        string? referenceCode,
        Guid? createdByUserId,
        string createdByEmail,
        DateTimeOffset now)
    {
        if (amountVnd <= 0m)
        {
            throw new DomainException("Adjustment amount must be greater than zero.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new PlatformInvoiceAdjustment
        {
            InvoiceId = invoiceId,
            TenantId = tenantId,
            AdjustmentType = adjustmentType,
            AmountVnd = Math.Round(amountVnd, 0, MidpointRounding.AwayFromZero),
            Reason = reason.Trim(),
            ReferenceCode = string.IsNullOrWhiteSpace(referenceCode) ? null : referenceCode.Trim(),
            CreatedByUserId = createdByUserId,
            CreatedByEmail = string.IsNullOrWhiteSpace(createdByEmail) ? "superadmin" : createdByEmail.Trim(),
            CreatedAt = now,
        };
    }
}

public enum PlatformWebhookOutcome
{
    Matched = 1,
    Unmatched = 2,
    Duplicate = 3,
    AmountMismatch = 4,
    Invalid = 5,
    ManuallyReconciled = 6,
}

/// <summary>
/// Audit log of every inbound platform SePay webhook event (sensitive account numbers masked).
/// Supports manual reconciliation of unmatched transfers onto pending SaaS invoices.
/// </summary>
public sealed class PlatformWebhookEvent : Entity
{
    private PlatformWebhookEvent()
    {
    }

    public string Provider { get; private set; } = "SePay";

    public string ExternalTransactionId { get; private set; } = string.Empty;

    public decimal TransferAmount { get; private set; }

    public string? MaskedAccountNumber { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? Gateway { get; private set; }

    public DateTimeOffset? TransactionDate { get; private set; }

    public PlatformWebhookOutcome Outcome { get; private set; }

    public Guid? MatchedInvoiceId { get; private set; }

    public string? MatchedInvoiceCode { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; private set; }

    public string? ReconciledByEmail { get; private set; }

    public DateTimeOffset? ReconciledAt { get; private set; }

    public static PlatformWebhookEvent Record(
        string externalTransactionId,
        decimal transferAmount,
        string? rawAccountNumber,
        string content,
        string? gateway,
        DateTimeOffset? transactionDate,
        PlatformWebhookOutcome outcome,
        Guid? matchedInvoiceId,
        string? matchedInvoiceCode,
        string message,
        DateTimeOffset receivedAt) =>
        new()
        {
            Provider = "SePay",
            ExternalTransactionId = string.IsNullOrWhiteSpace(externalTransactionId) ? "UNKNOWN" : externalTransactionId.Trim(),
            TransferAmount = transferAmount,
            MaskedAccountNumber = MaskAccount(rawAccountNumber),
            Content = content.Length > 500 ? content[..500] : content,
            Gateway = string.IsNullOrWhiteSpace(gateway) ? null : gateway.Trim(),
            TransactionDate = transactionDate,
            Outcome = outcome,
            MatchedInvoiceId = matchedInvoiceId,
            MatchedInvoiceCode = matchedInvoiceCode,
            Message = message.Length > 500 ? message[..500] : message,
            ReceivedAt = receivedAt,
        };

    public void MarkManuallyReconciled(Guid invoiceId, string invoiceCode, string actorEmail, DateTimeOffset now)
    {
        Outcome = PlatformWebhookOutcome.ManuallyReconciled;
        MatchedInvoiceId = invoiceId;
        MatchedInvoiceCode = invoiceCode;
        ReconciledByEmail = actorEmail;
        ReconciledAt = now;
        Message = $"Manually reconciled to invoice {invoiceCode} by {actorEmail}.";
    }

    public static string? MaskAccount(string? accountNumber)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
        {
            return null;
        }

        var trimmed = accountNumber.Trim();
        if (trimmed.Length <= 4)
        {
            return "****";
        }

        return $"****{trimmed[^4..]}";
    }
}
