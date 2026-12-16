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
    PendingApprovalAlert = 8,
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

    /// <summary>
    /// Creates an in-app notification explicitly scoped to a target tenant (used by SuperAdmin cross-tenant notices).
    /// </summary>
    public static Notification CreateForTenant(
        Guid tenantId,
        Guid userId,
        NotificationType type,
        string title,
        string message,
        DateTimeOffset createdAt,
        string? linkUrl = null)
    {
        var n = Create(userId, type, title, message, createdAt, linkUrl);
        n.TenantId = tenantId;
        return n;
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
/// Per-user account-level notification quiet hours (Phase 7.4).
/// </summary>
public sealed class UserNotificationSetting : Entity, ITenantEntity
{
    private UserNotificationSetting()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public bool QuietHoursEnabled { get; private set; }

    public string QuietHoursStart { get; private set; } = "22:00";

    public string QuietHoursEnd { get; private set; } = "07:00";

    public DateTimeOffset UpdatedAt { get; private set; }

    public static UserNotificationSetting Create(
        Guid userId,
        bool quietHoursEnabled,
        string quietHoursStart,
        string quietHoursEnd,
        DateTimeOffset now)
    {
        var setting = new UserNotificationSetting { UserId = userId };
        setting.Update(quietHoursEnabled, quietHoursStart, quietHoursEnd, now);
        return setting;
    }

    public void Update(
        bool quietHoursEnabled,
        string quietHoursStart,
        string quietHoursEnd,
        DateTimeOffset now)
    {
        var start = ValidateTimeString(quietHoursStart, nameof(quietHoursStart));
        var end = ValidateTimeString(quietHoursEnd, nameof(quietHoursEnd));

        QuietHoursEnabled = quietHoursEnabled;
        QuietHoursStart = start;
        QuietHoursEnd = end;
        UpdatedAt = now;
    }

    public bool IsQuietAt(TimeOnly localTime)
    {
        if (!QuietHoursEnabled)
        {
            return false;
        }

        if (!TimeOnly.TryParseExact(QuietHoursStart, "HH:mm", out var start)
            || !TimeOnly.TryParseExact(QuietHoursEnd, "HH:mm", out var end))
        {
            return false;
        }

        if (start == end)
        {
            return false;
        }

        return start < end
            ? localTime >= start && localTime < end
            : localTime >= start || localTime < end;
    }

    private static string ValidateTimeString(string? raw, string paramName)
    {
        var trimmed = (raw ?? string.Empty).Trim();
        if (!TimeOnly.TryParseExact(trimmed, "HH:mm", out var parsed))
        {
            throw new DomainException($"Invalid time format for {paramName}. Expected HH:mm (24-hour).");
        }

        return parsed.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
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

    public DateTimeOffset? NextRetryAt { get; private set; }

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
        NextRetryAt = null;
        LastError = null;
    }

    public void RecordFailure(string error, DateTimeOffset? now = null)
    {
        Attempts++;
        LastError = string.IsNullOrWhiteSpace(error) ? "Unknown error" : error.Trim()[..Math.Min(error.Trim().Length, 1000)];
        if (now.HasValue)
        {
            // Exponential backoff: 30s, 2m, 8m, 32m, 2h
            var delaySeconds = 30 * Math.Pow(4, Math.Min(Attempts - 1, 4));
            NextRetryAt = now.Value.AddSeconds(delaySeconds);
        }
    }

    public void ResetForRetry()
    {
        if (ProcessedAt.HasValue)
        {
            return;
        }

        Attempts = 0;
        NextRetryAt = null;
        LastError = null;
    }
}
