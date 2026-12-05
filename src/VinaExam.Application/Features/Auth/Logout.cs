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
    TimeProvider timeProvider) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var hash = tokenService.HashToken(request.RefreshToken);

        var token = await dbContext.RefreshTokens
            .Include(rt => rt.User)
            .SingleOrDefaultAsync(rt => rt.TokenHash == hash, cancellationToken);

        if (token is null || token.IsRevoked)
        {
            return; // Idempotent logout.
        }

        var familyTokens = await dbContext.RefreshTokens
            .Where(rt => rt.FamilyId == token.FamilyId && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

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
