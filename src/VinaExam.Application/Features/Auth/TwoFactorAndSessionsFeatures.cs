using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

// --- DTOs ---

public sealed record SetupTwoFactorResponse(string SecretBase32, string OtpAuthUri);

public sealed record EnableTwoFactorResponse(bool TwoFactorEnabled, IReadOnlyList<string> RecoveryCodes);

public sealed record ActiveSessionDto(
    Guid FamilyId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    string? CreatedByIp);

// --- 2FA TOTP Commands ---

public sealed record SetupTwoFactorCommand : IRequest<SetupTwoFactorResponse>;

internal sealed class SetupTwoFactorCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ITenantSecretProtector secretProtector) : IRequestHandler<SetupTwoFactorCommand, SetupTwoFactorResponse>
{
    public async Task<SetupTwoFactorResponse> Handle(SetupTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self 2FA setup")
            : null;

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.For<User>(userId);

        var secret = TotpAuthenticator.GenerateBase32Secret();
        user.SetPendingTwoFactorSecret(secretProtector.Protect(secret));
        await dbContext.SaveChangesAsync(cancellationToken);

        var uri = TotpAuthenticator.BuildOtpAuthUri("VinaExam", user.Email, secret);
        return new SetupTwoFactorResponse(secret, uri);
    }
}

public sealed record EnableTwoFactorCommand(string Code) : IRequest<EnableTwoFactorResponse>;

internal sealed class EnableTwoFactorCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ITenantSecretProtector secretProtector,
    TimeProvider timeProvider) : IRequestHandler<EnableTwoFactorCommand, EnableTwoFactorResponse>
{
    public async Task<EnableTwoFactorResponse> Handle(EnableTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self 2FA enable")
            : null;

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.For<User>(userId);

        if (string.IsNullOrWhiteSpace(user.TwoFactorSecretEncrypted))
        {
            throw new DomainException("Please run 2FA setup first before enabling two-factor authentication.");
        }

        var secret = secretProtector.Unprotect(user.TwoFactorSecretEncrypted);
        if (string.IsNullOrWhiteSpace(secret) || !TotpAuthenticator.VerifyCode(secret, request.Code, timeProvider.GetUtcNow()))
        {
            throw new DomainException("Invalid 6-digit authenticator code.");
        }

        var recoveryCodes = TotpAuthenticator.GenerateRecoveryCodes(8);
        var hashes = recoveryCodes.Select(TotpAuthenticator.HashRecoveryCode).ToList();
        user.EnableTwoFactor(JsonSerializer.Serialize(hashes));
        await dbContext.SaveChangesAsync(cancellationToken);

        return new EnableTwoFactorResponse(true, recoveryCodes);
    }
}

public sealed record DisableTwoFactorCommand(string Password, string Code) : IRequest;

internal sealed class DisableTwoFactorCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IPasswordHasher passwordHasher,
    ITenantSecretProtector secretProtector,
    TimeProvider timeProvider) : IRequestHandler<DisableTwoFactorCommand>
{
    public async Task Handle(DisableTwoFactorCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self 2FA disable")
            : null;

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.For<User>(userId);

        if (user.PasswordHash is null || passwordHasher.Verify(user, user.PasswordHash, request.Password) == PasswordVerifyResult.Failed)
        {
            throw new DomainException("Password is incorrect.");
        }

        if (user.TwoFactorEnabled && !TwoFactorVerifier.VerifyAndConsume(user, request.Code, secretProtector, timeProvider.GetUtcNow()))
        {
            throw new DomainException("Invalid two-factor authentication code.");
        }

        user.DisableTwoFactor();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

internal static class TwoFactorVerifier
{
    public static bool VerifyAndConsume(
        User user,
        string? code,
        ITenantSecretProtector secretProtector,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(user.TwoFactorSecretEncrypted))
        {
            return false;
        }

        var secret = secretProtector.Unprotect(user.TwoFactorSecretEncrypted);
        if (!string.IsNullOrWhiteSpace(secret) && TotpAuthenticator.VerifyCode(secret, code, now))
        {
            return true;
        }

        // Fallback: check one-time hashed recovery codes.
        if (!string.IsNullOrWhiteSpace(user.TwoFactorRecoveryCodesHashJson))
        {
            var hashes = JsonSerializer.Deserialize<List<string>>(user.TwoFactorRecoveryCodesHashJson) ?? [];
            var candidateHash = TotpAuthenticator.HashRecoveryCode(code);
            var idx = hashes.FindIndex(h => string.Equals(h, candidateHash, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                hashes.RemoveAt(idx);
                user.UpdateRecoveryCodesHashJson(JsonSerializer.Serialize(hashes));
                return true;
            }
        }

        return false;
    }
}

// --- Active Session Management ---

public sealed record GetActiveSessionsQuery : IRequest<IReadOnlyList<ActiveSessionDto>>;

internal sealed class GetActiveSessionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetActiveSessionsQuery, IReadOnlyList<ActiveSessionDto>>
{
    public async Task<IReadOnlyList<ActiveSessionDto>> Handle(GetActiveSessionsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self active sessions lookup")
            : null;

        var tokens = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new { t.FamilyId, t.CreatedAt, t.ExpiresAt, t.CreatedByIp })
            .ToListAsync(cancellationToken);

        return tokens
            .GroupBy(t => t.FamilyId)
            .Select(g =>
            {
                var latest = g.First();
                return new ActiveSessionDto(latest.FamilyId, latest.CreatedAt, latest.ExpiresAt, latest.CreatedByIp);
            })
            .ToList();
    }
}

public sealed record RevokeSessionCommand(Guid FamilyId) : IRequest;

internal sealed class RevokeSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<RevokeSessionCommand>
{
    public async Task Handle(RevokeSessionCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self session revoke")
            : null;

        await dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.FamilyId == request.FamilyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, "Revoked by user from active sessions"),
                cancellationToken);
    }
}

public sealed record RevokeAllSessionsCommand : IRequest;

internal sealed class RevokeAllSessionsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<RevokeAllSessionsCommand>
{
    public async Task Handle(RevokeAllSessionsCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self revoke all sessions")
            : null;

        await dbContext.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, "Revoke all active sessions"),
                cancellationToken);
    }
}
