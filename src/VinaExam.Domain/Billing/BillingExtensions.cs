using VinaExam.Domain.Common;

namespace VinaExam.Domain.Billing;

public sealed class InvoiceInstallment : Entity, ITenantEntity, IAuditableEntity
{
    private InvoiceInstallment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid InvoiceId { get; private set; }

    public int InstallmentNumber { get; private set; }

    public decimal Amount { get; private set; }

    public DateOnly DueDate { get; private set; }

    public InstallmentStatus Status { get; private set; } = InstallmentStatus.Pending;

    public DateTimeOffset? PaidAt { get; private set; }

    public DateTimeOffset? ReminderSentAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    /// <summary>
    /// Generates an exact N-installment schedule whose sum equals <paramref name="totalAmount"/>
    /// (any rounding remainder is added to the final installment).
    /// </summary>
    public static IReadOnlyList<InvoiceInstallment> GeneratePlan(
        Guid invoiceId,
        decimal totalAmount,
        int installmentCount,
        DateOnly firstDueDate,
        int intervalDays = 30)
    {
        if (totalAmount <= 0m)
        {
            throw new DomainException("Installment plan total amount must be greater than zero.");
        }

        if (installmentCount is < 2 or > 24)
        {
            throw new DomainException("Installment count must be between 2 and 24.");
        }

        if (intervalDays <= 0)
        {
            throw new DomainException("Installment interval days must be positive.");
        }

        var baseAmount = Math.Floor(totalAmount / installmentCount);
        var remainder = totalAmount - (baseAmount * installmentCount);

        var items = new List<InvoiceInstallment>(installmentCount);
        for (var i = 0; i < installmentCount; i++)
        {
            var amount = i == installmentCount - 1 ? baseAmount + remainder : baseAmount;
            items.Add(new InvoiceInstallment
            {
                InvoiceId = invoiceId,
                InstallmentNumber = i + 1,
                Amount = amount,
                DueDate = firstDueDate.AddDays(i * intervalDays),
                Status = InstallmentStatus.Pending,
            });
        }

        return items;
    }

    public void MarkPaid(DateTimeOffset now)
    {
        Status = InstallmentStatus.Paid;
        PaidAt = now;
    }

    public void MarkOverdue()
    {
        if (Status == InstallmentStatus.Pending)
        {
            Status = InstallmentStatus.Overdue;
        }
    }

    public void MarkReminderSent(DateTimeOffset now) => ReminderSentAt = now;
}

/// <summary>
/// Two-step refund approval workflow: request -> admin approval -> compensating Refund ledger entry.
/// </summary>
public sealed class RefundApprovalRequest : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private RefundApprovalRequest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid InvoiceId { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public decimal Amount { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public RefundRequestStatus Status { get; private set; } = RefundRequestStatus.Pending;

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static RefundApprovalRequest Create(Guid invoiceId, Guid requestedByUserId, decimal amount, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (amount <= 0m)
        {
            throw new DomainException("Refund request amount must be greater than zero.");
        }

        return new RefundApprovalRequest
        {
            InvoiceId = invoiceId,
            RequestedByUserId = requestedByUserId,
            Amount = amount,
            Reason = reason.Trim(),
            Status = RefundRequestStatus.Pending,
        };
    }

    public void Resolve(bool approve, Guid reviewerId, string? note, DateTimeOffset now)
    {
        if (Status != RefundRequestStatus.Pending)
        {
            throw new DomainException("This refund request has already been resolved.");
        }

        Status = approve ? RefundRequestStatus.Approved : RefundRequestStatus.Rejected;
        ReviewedByUserId = reviewerId;
        ReviewedAt = now;
        ReviewNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
