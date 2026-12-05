using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record LoginCommand(string Email, string Password) : IRequest<AuthResponse>;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

internal sealed class LoginCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<LoginCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedEmail = User.NormalizeEmail(request.Email);

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedException("This account has been deactivated.");
        }

        if (user.IsLockedOut(now))
        {
            throw new UnauthorizedException("Account is temporarily locked due to too many failed login attempts.");
        }

        var verification = passwordHasher.Verify(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerifyResult.Failed)
        {
            user.RecordFailedLogin(now);
            dbContext.AuditLogs.Add(AuditLog.Create(
                user.Id,
                user.Email,
                "LoginFailed",
                nameof(User),
                user.Id.ToString(),
                oldValues: null,
                newValues: null,
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));
            await dbContext.SaveChangesAsync(cancellationToken);

            throw new UnauthorizedException("Invalid email or password.");
        }

        if (verification == PasswordVerifyResult.SuccessRehashNeeded)
        {
            user.SetPasswordHash(passwordHasher.Hash(user, request.Password));
        }

        user.RecordSuccessfulLogin(now);

        var accessToken = tokenService.GenerateAccessToken(user);
        var refreshToken = tokenService.GenerateRefreshToken();
        var familyId = Guid.NewGuid();

        dbContext.RefreshTokens.Add(RefreshToken.Create(
            user.Id,
            refreshToken.TokenHash,
            familyId,
            now,
            refreshToken.ExpiresAt,
            currentUser.IpAddress));

        dbContext.AuditLogs.Add(AuditLog.Create(
            user.Id,
            user.Email,
            "Login",
            nameof(User),
            user.Id.ToString(),
            oldValues: null,
            newValues: null,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken.Token,
            accessToken.ExpiresAt,
            refreshToken.RawToken,
            refreshToken.ExpiresAt,
            new AuthUserDto(user.Id, user.Email, user.FullName, user.Role, user.AvatarUrl));
    }
}
