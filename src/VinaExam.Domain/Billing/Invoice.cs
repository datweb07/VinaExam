using System.Text.RegularExpressions;
using VinaExam.Domain.Common;

namespace VinaExam.Domain.Billing;

/// <summary>
/// Append-only financial ledger entry. Once written, rows are NEVER updated or deleted;
/// corrections are recorded as compensating entries (e.g. Refund or Discount).
/// Receivable sign convention: Charge (+), Refund (+), Discount (-), Payment (-),
/// so <c>SUM(SignedAmount)</c> for an invoice always equals its receivable balance.
/// </summary>
public sealed class LedgerEntry : Entity, ITenantEntity
{
    private LedgerEntry()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid InvoiceId { get; private set; }

    public LedgerEntryType Type { get; private set; }

    public decimal Amount { get; private set; }

    public decimal SignedAmount { get; private set; }

    /// <summary>
    /// Provider-independent unique idempotency key (e.g. <c>SEPAY-12345</c> for webhooks,
    /// or a generated unique key for internal entries). Prevents duplicate payment posting.
    /// </summary>
    public string IdempotencyKey { get; private set; } = string.Empty;

    public string? ExternalTransactionId { get; private set; }

    public string? Note { get; private set; }

    public Guid? RecordedByUserId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    internal static LedgerEntry Create(
        Guid invoiceId,
        LedgerEntryType type,
        decimal amount,
        string? externalTransactionId,
        string? note,
        Guid? recordedByUserId,
        DateTimeOffset occurredAt,
        string? idempotencyKey = null)
    {
        if (amount <= 0)
        {
            throw new DomainException("Ledger entry amount must be greater than zero.");
        }

        var signed = type switch
        {
            LedgerEntryType.Charge or LedgerEntryType.Refund => amount,
            LedgerEntryType.Discount or LedgerEntryType.Payment => -amount,
            _ => throw new DomainException($"Unsupported ledger entry type '{type}'."),
        };

        var key = !string.IsNullOrWhiteSpace(idempotencyKey)
            ? idempotencyKey.Trim()
            : !string.IsNullOrWhiteSpace(externalTransactionId)
                ? externalTransactionId.Trim()
                : $"INT-{Guid.NewGuid():N}";

        return new LedgerEntry
        {
            InvoiceId = invoiceId,
            Type = type,
            Amount = amount,
            SignedAmount = signed,
            IdempotencyKey = key,
            ExternalTransactionId = string.IsNullOrWhiteSpace(externalTransactionId) ? null : externalTransactionId.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            RecordedByUserId = recordedByUserId,
            OccurredAt = occurredAt,
        };
    }
}

/// <summary>
/// Tuition invoice whose balance is backed by an immutable append-only <see cref="LedgerEntry"/> log.
/// Protected by optimistic concurrency (<see cref="Version"/> mapped to PostgreSQL <c>xmin</c>).
/// </summary>
public sealed class Invoice : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private readonly List<LedgerEntry> _ledgerEntries = [];

    private Invoice()
    {
    }

    public Guid TenantId { get; private set; }

    public string InvoiceCode { get; private set; } = string.Empty;

    public Guid StudentId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal OriginalAmount { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public decimal PaidAmount { get; private set; }

    public decimal RefundedAmount { get; private set; }

    public DateOnly DueDate { get; private set; }

    public InvoiceStatus Status { get; private set; }

    /// <summary>Optimistic concurrency token mapped to PostgreSQL system column <c>xmin</c>.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<LedgerEntry> LedgerEntries => _ledgerEntries.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public decimal NetAmount => OriginalAmount - DiscountAmount;

    public decimal BalanceDue => Math.Max(0m, NetAmount - PaidAmount);

    public decimal NetPaid => PaidAmount - RefundedAmount;

    public static string GenerateCode(DateTimeOffset now) =>
        $"VEX{now:yyMMdd}{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

    public static Invoice Create(
        string invoiceCode,
        Guid studentId,
        Guid? classGroupId,
        string description,
        decimal originalAmount,
        decimal initialDiscountAmount,
        DateOnly dueDate,
        Guid? createdByUserId,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (originalAmount <= 0)
        {
            throw new DomainException("Invoice original amount must be greater than zero.");
        }

        if (initialDiscountAmount < 0 || initialDiscountAmount > originalAmount)
        {
            throw new DomainException("Discount amount must be between 0 and the original amount.");
        }

        var invoice = new Invoice
        {
            InvoiceCode = invoiceCode.Trim().ToUpperInvariant(),
            StudentId = studentId,
            ClassGroupId = classGroupId,
            Description = description.Trim(),
            OriginalAmount = originalAmount,
            DiscountAmount = initialDiscountAmount,
            PaidAmount = 0m,
            RefundedAmount = 0m,
            DueDate = dueDate,
            Status = initialDiscountAmount == originalAmount ? InvoiceStatus.Paid : InvoiceStatus.Issued,
        };

        invoice._ledgerEntries.Add(LedgerEntry.Create(
            invoice.Id,
            LedgerEntryType.Charge,
            originalAmount,
            externalTransactionId: null,
            note: "Initial tuition charge",
            createdByUserId,
            now));

        if (initialDiscountAmount > 0m)
        {
            invoice._ledgerEntries.Add(LedgerEntry.Create(
                invoice.Id,
                LedgerEntryType.Discount,
                initialDiscountAmount,
                externalTransactionId: null,
                note: "Initial discount / scholarship",
                createdByUserId,
                now));
        }

        return invoice;
    }

    public LedgerEntry ApplyDiscount(decimal amount, string reason, Guid? actorId, DateTimeOffset now)
    {
        if (Status is InvoiceStatus.Cancelled or InvoiceStatus.Refunded)
        {
            throw new DomainException($"Cannot apply a discount to a {Status} invoice.");
        }

        if (amount <= 0)
        {
            throw new DomainException("Discount amount must be greater than zero.");
        }

        if (DiscountAmount + amount > OriginalAmount)
        {
            throw new DomainException("Total discount cannot exceed original invoice amount.");
        }

        DiscountAmount += amount;
        var entry = LedgerEntry.Create(Id, LedgerEntryType.Discount, amount, null, reason, actorId, now);
        _ledgerEntries.Add(entry);
        RecalculateStatus();
        return entry;
    }

    public LedgerEntry RecordPayment(
        decimal amount,
        string? externalTransactionId,
        string? note,
        Guid? actorId,
        DateTimeOffset now,
        string? idempotencyKey = null)
    {
        if (Status is InvoiceStatus.Cancelled or InvoiceStatus.Refunded)
        {
            throw new DomainException($"Cannot record payment on a {Status} invoice.");
        }

        if (amount <= 0)
        {
            throw new DomainException("Payment amount must be greater than zero.");
        }

        PaidAmount += amount;
        var entry = LedgerEntry.Create(
            Id,
            LedgerEntryType.Payment,
            amount,
            externalTransactionId,
            note,
            actorId,
            now,
            idempotencyKey);
        _ledgerEntries.Add(entry);
        RecalculateStatus();
        return entry;
    }

    public LedgerEntry RecordRefund(
        decimal amount,
        string? externalTransactionId,
        string reason,
        Guid? actorId,
        DateTimeOffset now)
    {
        if (Status == InvoiceStatus.Cancelled)
        {
            throw new DomainException("Cannot refund a cancelled invoice.");
        }

        if (amount <= 0)
        {
            throw new DomainException("Refund amount must be greater than zero.");
        }

        if (RefundedAmount + amount > PaidAmount)
        {
            throw new DomainException($"Refund amount ({amount}) exceeds refundable paid balance ({PaidAmount - RefundedAmount}).");
        }

        RefundedAmount += amount;
        var entry = LedgerEntry.Create(Id, LedgerEntryType.Refund, amount, externalTransactionId, reason, actorId, now);
        _ledgerEntries.Add(entry);

        if (RefundedAmount >= PaidAmount)
        {
            Status = InvoiceStatus.Refunded;
        }
        else
        {
            RecalculateStatus();
        }

        return entry;
    }

    public void Cancel()
    {
        if (PaidAmount > 0m)
        {
            throw new DomainException("Cannot cancel an invoice that already has payments; issue a refund instead.");
        }

        Status = InvoiceStatus.Cancelled;
    }

    public void MarkOverdue()
    {
        if (BalanceDue > 0m && Status is InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid)
        {
            Status = InvoiceStatus.Overdue;
        }
    }

    private void RecalculateStatus()
    {
        var netPaid = PaidAmount - RefundedAmount;
        if (netPaid >= NetAmount)
        {
            Status = InvoiceStatus.Paid;
        }
        else if (netPaid > 0m)
        {
            Status = InvoiceStatus.PartiallyPaid;
        }
        else
        {
            Status = InvoiceStatus.Issued;
        }
    }
}

/// <summary>Extracts a VinaExam invoice code (e.g. <c>VEX261205A1B2C3</c>) from a bank transfer memo.</summary>
public static partial class InvoiceCodeParser
{
    [GeneratedRegex(@"\bVEX[A-Z0-9]{6,16}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CodeRegex();

    public static string? Extract(string? transferContent)
    {
        if (string.IsNullOrWhiteSpace(transferContent))
        {
            return null;
        }

        var match = CodeRegex().Match(transferContent);
        return match.Success ? match.Value.ToUpperInvariant() : null;
    }
}
