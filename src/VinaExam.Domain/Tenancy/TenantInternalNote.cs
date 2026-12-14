using VinaExam.Domain.Common;

namespace VinaExam.Domain.Tenancy;

/// <summary>
/// Platform-internal CRM note authored by SuperAdmin / Customer Success staff about a tenant.
/// Global entity (does NOT implement <see cref="ITenantEntity"/>) so tenant users can never read internal notes.
/// </summary>
public sealed class TenantInternalNote : Entity
{
    private TenantInternalNote()
    {
    }

    public Guid TenantId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public Guid? AuthorUserId { get; private set; }

    public string AuthorEmail { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static TenantInternalNote Create(
        Guid tenantId,
        string content,
        Guid? authorUserId,
        string authorEmail,
        DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("TenantId is required.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var trimmed = content.Trim();
        if (trimmed.Length > 2000)
        {
            throw new DomainException("Internal note cannot exceed 2000 characters.");
        }

        return new TenantInternalNote
        {
            TenantId = tenantId,
            Content = trimmed,
            AuthorUserId = authorUserId,
            AuthorEmail = string.IsNullOrWhiteSpace(authorEmail) ? "superadmin" : authorEmail.Trim(),
            CreatedAt = createdAt,
        };
    }
}
