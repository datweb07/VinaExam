using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

/// <summary>
/// Tenant-level holiday date automatically skipped when generating recurring class sessions.
/// </summary>
public sealed class TenantHoliday : Entity, ITenantEntity, IAuditableEntity
{
    private TenantHoliday()
    {
    }

    public Guid TenantId { get; private set; }

    public DateOnly Date { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsRecurringAnnual { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static TenantHoliday Create(DateOnly date, string name, bool isRecurringAnnual = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new TenantHoliday
        {
            Date = date,
            Name = name.Trim(),
            IsRecurringAnnual = isRecurringAnnual,
        };
    }

    public bool Matches(DateOnly candidate) =>
        Date == candidate || (IsRecurringAnnual && Date.Month == candidate.Month && Date.Day == candidate.Day);
}

/// <summary>
/// Teacher-to-parent/student contact book entry (sổ liên lạc) for a class with parent acknowledgment tracking.
/// </summary>
public sealed class ContactBookEntry : Entity, ITenantEntity, IAuditableEntity
{
    private ContactBookEntry()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public ContactBookCategory Category { get; private set; } = ContactBookCategory.General;

    public string Content { get; private set; } = string.Empty;

    public bool VisibleToParent { get; private set; } = true;

    public DateTimeOffset? ParentAcknowledgedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ContactBookEntry Create(
        Guid classGroupId,
        Guid studentId,
        Guid authorUserId,
        ContactBookCategory category,
        string content,
        bool visibleToParent = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        return new ContactBookEntry
        {
            ClassGroupId = classGroupId,
            StudentId = studentId,
            AuthorUserId = authorUserId,
            Category = category,
            Content = content.Trim(),
            VisibleToParent = visibleToParent,
        };
    }

    public void Acknowledge(DateTimeOffset now)
    {
        ParentAcknowledgedAt ??= now;
    }
}
