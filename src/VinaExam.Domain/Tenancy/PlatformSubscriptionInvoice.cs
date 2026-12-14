using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

public enum PlatformBillingCycle
{
    Monthly = 1,
    Yearly = 2,
}

public enum PlatformInvoiceStatus
{
    Pending = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Expired = 4,
    Cancelled = 5,
}

/// <summary>
/// Platform-level SaaS subscription invoice paid by a tenant (center) to the platform via VietQR/SePay.
/// Global entity so SuperAdmin and the platform SePay webhook can reconcile across tenants;
/// tenant-facing endpoints filter strictly by <c>ITenantContext.CurrentTenantId</c>.
/// </summary>
public sealed class PlatformSubscriptionInvoice : Entity, IAuditableEntity
{
    private PlatformSubscriptionInvoice()
    {
    }

    public Guid TenantId { get; private set; }

    public string InvoiceCode { get; private set; } = string.Empty;

    public Guid PlanId { get; private set; }

    public string PlanCode { get; private set; } = string.Empty;

    public string PlanName { get; private set; } = string.Empty;

    public PlatformBillingCycle BillingCycle { get; private set; } = PlatformBillingCycle.Monthly;

    public decimal AmountVnd { get; private set; }

    public decimal PaidAmountVnd { get; private set; }

    public PlatformInvoiceStatus Status { get; private set; } = PlatformInvoiceStatus.Pending;

    public string QrImageUrl { get; private set; } = string.Empty;

    public string BankCode { get; private set; } = string.Empty;

    public string AccountNumber { get; private set; } = string.Empty;

    public string AccountName { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? PaidAt { get; private set; }

    public string? ExternalTransactionId { get; private set; }

    public string? PaymentGateway { get; private set; }

    public string? IdempotencyKey { get; private set; }

    public Guid? RequestedByUserId { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public decimal RemainingAmountVnd => Math.Max(0m, AmountVnd - PaidAmountVnd);

    public int DurationDays => BillingCycle == PlatformBillingCycle.Yearly ? 365 : 30;

    public static PlatformSubscriptionInvoice Create(
        Guid tenantId,
        string invoiceCode,
        Plan plan,
        PlatformBillingCycle billingCycle,
        decimal amountVnd,
        string qrImageUrl,
        string bankCode,
        string accountNumber,
        string accountName,
        DateTimeOffset expiresAt,
        Guid? requestedByUserId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("TenantId is required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceCode);
        ArgumentNullException.ThrowIfNull(plan);

        if (amountVnd <= 0m)
        {
            throw new DomainException("Subscription invoice amount must be greater than zero.");
        }

        return new PlatformSubscriptionInvoice
        {
            TenantId = tenantId,
            InvoiceCode = invoiceCode.Trim().ToUpperInvariant(),
            PlanId = plan.Id,
            PlanCode = plan.Code,
            PlanName = plan.Name,
            BillingCycle = billingCycle,
            AmountVnd = Math.Round(amountVnd, 0, MidpointRounding.AwayFromZero),
            PaidAmountVnd = 0m,
            Status = PlatformInvoiceStatus.Pending,
            QrImageUrl = qrImageUrl,
            BankCode = bankCode,
            AccountNumber = accountNumber,
            AccountName = accountName,
            ExpiresAt = expiresAt,
            RequestedByUserId = requestedByUserId,
        };
    }

    /// <summary>
    /// Applies an incoming bank transfer payment. Returns <c>true</c> if this payment transitioned
    /// the invoice into <see cref="PlatformInvoiceStatus.Paid"/> (so the caller should activate/extend the plan).
    /// </summary>
    public bool RecordPayment(
        decimal transferAmountVnd,
        string externalTransactionId,
        string? paymentGateway,
        string idempotencyKey,
        DateTimeOffset now,
        string? note = null)
    {
        if (transferAmountVnd <= 0m)
        {
            throw new DomainException("Payment amount must be greater than zero.");
        }

        if (Status == PlatformInvoiceStatus.Paid)
        {
            return false;
        }

        PaidAmountVnd += Math.Round(transferAmountVnd, 0, MidpointRounding.AwayFromZero);
        ExternalTransactionId = externalTransactionId.Trim();
        PaymentGateway = string.IsNullOrWhiteSpace(paymentGateway) ? "SePay" : paymentGateway.Trim();
        IdempotencyKey = idempotencyKey.Trim();

        if (!string.IsNullOrWhiteSpace(note))
        {
            Notes = string.IsNullOrWhiteSpace(Notes) ? note.Trim() : $"{Notes} | {note.Trim()}";
        }

        if (PaidAmountVnd >= AmountVnd)
        {
            Status = PlatformInvoiceStatus.Paid;
            PaidAt = now;
            return true;
        }

        Status = PlatformInvoiceStatus.PartiallyPaid;
        return false;
    }

    public bool MarkManualPaid(
        Guid superAdminUserId,
        string? note,
        DateTimeOffset now,
        string? bankTransactionRef = null,
        string? idempotencyKey = null)
    {
        if (Status == PlatformInvoiceStatus.Paid)
        {
            return false;
        }

        PaidAmountVnd = AmountVnd;
        Status = PlatformInvoiceStatus.Paid;
        PaidAt = now;
        ExternalTransactionId = !string.IsNullOrWhiteSpace(bankTransactionRef)
            ? bankTransactionRef.Trim()
            : ExternalTransactionId ?? $"MANUAL-{superAdminUserId.ToString("N")[..8].ToUpperInvariant()}";
        PaymentGateway = "ManualReconciliation";
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            IdempotencyKey = idempotencyKey.Trim();
        }

        Notes = string.IsNullOrWhiteSpace(note) ? "Confirmed manually by SuperAdmin." : note.Trim();
        return true;
    }

    public void Cancel(string? reason = null)
    {
        if (Status == PlatformInvoiceStatus.Paid)
        {
            throw new DomainException("Cannot cancel a paid subscription invoice.");
        }

        Status = PlatformInvoiceStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Notes = reason.Trim();
        }
    }
}
