using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

internal sealed class SessionIssuer(
    IAppDbContext db, ITokenService tokens, ICurrentUser currentUser, TimeProvider clock) : ISessionIssuer
{
    public async Task<AuthResponse> IssueAsync(User user, string? tenantSlug, string auditAction, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        user.RecordSuccessfulLogin(now);
        var access = tokens.GenerateAccessToken(user, tenantSlug);
        var refresh = tokens.GenerateRefreshToken();
        db.RefreshTokens.Add(RefreshToken.Create(user.Id, refresh.TokenHash, Guid.NewGuid(), now,
            refresh.ExpiresAt, currentUser.IpAddress));
        db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, auditAction, nameof(User), user.Id.ToString(),
            null, null, currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, now));
        await db.SaveChangesAsync(ct);
        return new AuthResponse(access.Token, access.ExpiresAt, refresh.RawToken, refresh.ExpiresAt,
            new AuthUserDto(user.Id, user.Email, user.FullName, user.Role, user.AvatarUrl, user.TenantId, tenantSlug, user.PasswordHash is not null));
    }
}
