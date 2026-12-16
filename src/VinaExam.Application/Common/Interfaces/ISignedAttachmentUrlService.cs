namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Generates and verifies short-lived HMAC-SHA256 signed download URLs scoped to a specific
/// attachment, tenant, and authenticated user. Prevents public exposure or link sharing across users.
/// </summary>
public interface ISignedAttachmentUrlService
{
    string CreateDownloadUrl(Guid attachmentId, Guid tenantId, Guid userId, TimeSpan? ttl = null);

    bool Validate(Guid attachmentId, Guid tenantId, Guid userId, long expiresUnixSeconds, string signature);
}
