using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record LogoutCommand(string RefreshToken) : IRequest;

internal sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(512);
}

internal sealed class LogoutCommandHandler(
    IAppDbContext dbContext,
    ITokenService tokenService,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = tokenService.HashToken(request.RefreshToken);

        RefreshToken? token;
        using (tenantContext.BeginBypassScope("Logout refresh token lookup by SHA-256 hash"))
        {
            token = await dbContext.RefreshTokens
                .Include(rt => rt.User)
                .SingleOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken);
        }

        if (token is null || token.IsRevoked)
        {
            return; // Idempotent logout.
        }

        if (token.TenantId.HasValue)
        {
            tenantContext.SetTenant(token.TenantId.Value);
        }
        else
        {
            tenantContext.ClearTenant();
        }

        List<RefreshToken> familyTokens;
        using (tenantContext.BeginBypassScope("Revoke refresh token family on logout"))
        {
            familyTokens = await dbContext.RefreshTokens
                .Where(rt => rt.FamilyId == token.FamilyId && rt.RevokedAt == null)
                .ToListAsync(cancellationToken);
        }

        foreach (var active in familyTokens)
        {
            active.Revoke(now, currentUser.IpAddress, "User logged out");
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            token.UserId,
            token.User.Email,
            "Logout",
            nameof(User),
            token.UserId.ToString(),
            oldValues: null,
            newValues: null,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
