using VinaExam.Domain.Common;

namespace VinaExam.Domain.Auditing;

/// <summary>
/// Append-only record of sensitive domain mutations and security events (login, password change, token reuse).
/// </summary>
public sealed class AuditLog : Entity, IOptionalTenantEntity
{
    private AuditLog()
    {
    }

    public Guid? TenantId { get; private set; }

    public Guid? UserId { get; private set; }

    public string? UserEmail { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string EntityName { get; private set; } = string.Empty;

    public string EntityId { get; private set; } = string.Empty;

    public string? OldValues { get; private set; }

    public string? NewValues { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string? TraceId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static AuditLog Create(
        Guid? userId,
        string? userEmail,
        string action,
        string entityName,
        string entityId,
        string? oldValues,
        string? newValues,
        string? ipAddress,
        string? userAgent,
        string? traceId,
        DateTimeOffset occurredAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityName);

        return new AuditLog
        {
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            TraceId = traceId,
            OccurredAt = occurredAt,
        };
    }
}
