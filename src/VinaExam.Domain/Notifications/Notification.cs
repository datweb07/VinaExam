using VinaExam.Domain.Common;

namespace VinaExam.Domain.Notifications;

public enum NotificationType
{
    System = 0,
    ExamUpcoming = 1,
    GradePublished = 2,
    AssignmentDue = 3,
    InvoiceIssued = 4,
    InvoiceOverdue = 5,
    PaymentSucceeded = 6,
    AppealResolved = 7,
}

public sealed class Notification : Entity, ITenantEntity
{
    private Notification()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationType Type { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public string? LinkUrl { get; private set; }

    public bool IsRead { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Notification Create(
        Guid userId,
        NotificationType type,
        string title,
        string message,
        DateTimeOffset createdAt,
        string? linkUrl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new Notification
        {
            UserId = userId,
            Type = type,
            Title = title.Trim(),
            Message = message.Trim(),
            LinkUrl = string.IsNullOrWhiteSpace(linkUrl) ? null : linkUrl.Trim(),
            IsRead = false,
            CreatedAt = createdAt,
        };
    }

    public void MarkRead(DateTimeOffset now)
    {
        if (IsRead)
        {
            return;
        }

        IsRead = true;
        ReadAt = now;
    }
}

public sealed class NotificationPreference : Entity, ITenantEntity
{
    private NotificationPreference()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationType Type { get; private set; }

    public bool InAppEnabled { get; private set; } = true;

    public bool EmailEnabled { get; private set; } = true;

    public DateTimeOffset UpdatedAt { get; private set; }

    public static NotificationPreference Create(
        Guid userId,
        NotificationType type,
        bool inAppEnabled,
        bool emailEnabled,
        DateTimeOffset now) =>
        new()
        {
            UserId = userId,
            Type = type,
            InAppEnabled = inAppEnabled,
            EmailEnabled = emailEnabled,
            UpdatedAt = now,
        };

    public void Update(bool inAppEnabled, bool emailEnabled, DateTimeOffset now)
    {
        InAppEnabled = inAppEnabled;
        EmailEnabled = emailEnabled;
        UpdatedAt = now;
    }
}

/// <summary>
/// Transactional Outbox entry persisted atomically with domain changes and processed
/// asynchronously by a background worker (e.g., for reliable email delivery).
/// </summary>
public sealed class OutboxMessage : Entity, IOptionalTenantEntity
{
    private OutboxMessage()
    {
    }

    public Guid? TenantId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public string PayloadJson { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public static OutboxMessage Create(string type, string payloadJson, DateTimeOffset occurredAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadJson);

        return new OutboxMessage
        {
            Type = type.Trim(),
            PayloadJson = payloadJson,
            OccurredAt = occurredAt,
        };
    }

    public void MarkProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        LastError = null;
    }

    public void RecordFailure(string error)
    {
        Attempts++;
        LastError = string.IsNullOrWhiteSpace(error) ? "Unknown error" : error.Trim()[..Math.Min(error.Trim().Length, 1000)];
    }
}
