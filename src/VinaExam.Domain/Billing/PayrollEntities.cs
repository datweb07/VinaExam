using VinaExam.Domain.Common;

namespace VinaExam.Domain.Billing;

/// <summary>One allowance (positive) or deduction (negative) for a teacher in one payroll month.</summary>
public sealed class PayrollAdjustment : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    public const int MaxReasonLength = 200;

    private PayrollAdjustment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid TeacherId { get; private set; }

    public int Year { get; private set; }

    public int Month { get; private set; }

    public decimal Amount { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static PayrollAdjustment Create(Guid teacherId, int year, int month, decimal amount, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (amount == 0m)
        {
            throw new DomainException("An allowance or deduction cannot be zero.");
        }

        return new PayrollAdjustment { TeacherId = teacherId, Year = year, Month = month, Amount = amount, Reason = reason.Trim() };
    }
}

/// <summary>A closed payroll month. The figures are frozen, so later schedule or rate changes cannot alter what was paid.</summary>
public sealed class PayrollPeriod : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private PayrollPeriod()
    {
    }

    public Guid TenantId { get; private set; }

    public int Year { get; private set; }

    public int Month { get; private set; }

    public string SnapshotJson { get; private set; } = string.Empty;

    public DateTimeOffset ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static PayrollPeriod Close(int year, int month, string snapshotJson, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotJson);
        return new PayrollPeriod { Year = year, Month = month, SnapshotJson = snapshotJson, ClosedAt = now };
    }
}
