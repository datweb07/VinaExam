using VinaExam.Domain.Common;

namespace VinaExam.Domain.Users;

/// <summary>One-time, short-lived nonce issued for a tenant's Google sign-in flow.</summary>
public sealed class GoogleLoginNonce : Entity, ITenantEntity
{
    private GoogleLoginNonce() { }

    public Guid TenantId { get; private set; }
    public string NonceHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }

    public static GoogleLoginNonce Create(Guid tenantId, string nonceHash, DateTimeOffset expiresAt) => new()
    {
        TenantId = tenantId,
        NonceHash = nonceHash,
        ExpiresAt = expiresAt,
    };

    public bool IsUsable(DateTimeOffset now) => UsedAt is null && ExpiresAt > now;
    public void Consume(DateTimeOffset now) => UsedAt = now;
}
