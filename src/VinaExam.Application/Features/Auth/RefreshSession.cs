using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResponse>;

internal sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
}

internal sealed class RefreshTokenCommandHandler(
    IAppDbContext dbContext,
    ITokenService tokenService,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<RefreshTokenCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var incomingHash = tokenService.HashToken(request.RefreshToken);

        RefreshToken? existingToken;
        using (tenantContext.BeginBypassScope("Refresh token lookup by opaque SHA-256 hash"))
        {
            existingToken = await dbContext.RefreshTokens
                .Include(rt => rt.User)
                .SingleOrDefaultAsync(rt => rt.TokenHash == incomingHash, cancellationToken);
        }

        if (existingToken is null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        string? tenantSlug = null;
        if (existingToken.TenantId.HasValue)
        {
            var tenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == existingToken.TenantId.Value, cancellationToken);

            if (tenant is null || tenant.Status == TenantStatus.Suspended)
            {
                existingToken.Revoke(now, currentUser.IpAddress, "Tenant suspended");
                await dbContext.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedException("This organization has been suspended.");
            }

            if (tenant.Status == TenantStatus.Locked && existingToken.User.Role != UserRole.Admin)
            {
                existingToken.Revoke(now, currentUser.IpAddress, "Tenant locked");
                await dbContext.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedException("Your organization workspace is temporarily locked. Please contact your center administrator.");
            }

            tenantSlug = tenant.Slug;
            tenantContext.SetTenant(tenant.Id, tenant.Slug);
        }
        else
        {
            tenantContext.ClearTenant();
        }

        // Reuse detection: a previously rotated/revoked token was presented again.
        // Assume token theft and revoke the entire rotation family immediately.
        if (existingToken.IsRevoked)
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.FamilyId == existingToken.FamilyId && rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(rt => rt.RevokedAt, now)
                        .SetProperty(rt => rt.RevokedByIp, currentUser.IpAddress)
                        .SetProperty(rt => rt.RevokedReason, "Refresh token reuse detected"),
                    cancellationToken);

            dbContext.AuditLogs.Add(AuditLog.Create(
                existingToken.UserId,
                existingToken.User.Email,
                "TokenReuseDetected",
                nameof(RefreshToken),
                existingToken.FamilyId.ToString(),
                oldValues: null,
                newValues: null,
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token reuse detected. Please log in again.");
        }

        if (existingToken.IsExpired(now) || !existingToken.User.IsActive || existingToken.User.Status != AccountStatus.Active)
        {
            existingToken.Revoke(now, currentUser.IpAddress, "Expired or inactive user");
            await dbContext.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token has expired.");
        }

        await PlatformMaintenanceChecker.EnsureNotUnderMaintenanceAsync(
            dbContext,
            cache,
            existingToken.User.Role,
            existingToken.TenantId,
            cancellationToken);

        // Rotate: revoke current token and issue a fresh pair in the same family.
        var newRefresh = tokenService.GenerateRefreshToken();
        existingToken.Revoke(now, currentUser.IpAddress, "Rotated", newRefresh.TokenHash);

        dbContext.RefreshTokens.Add(RefreshToken.Create(
            existingToken.UserId,
            newRefresh.TokenHash,
            existingToken.FamilyId,
            now,
            newRefresh.ExpiresAt,
            currentUser.IpAddress));

        await dbContext.SaveChangesAsync(cancellationToken);

        var accessToken = tokenService.GenerateAccessToken(existingToken.User, tenantSlug);
        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAt,
            newRefresh.RawToken,
            newRefresh.ExpiresAt,
            new AuthUserDto(
                existingToken.User.Id,
                existingToken.User.Email,
                existingToken.User.FullName,
                existingToken.User.Role,
                existingToken.User.AvatarUrl,
                existingToken.User.TenantId,
                tenantSlug,
                existingToken.User.PasswordHash is not null));
    }
}
