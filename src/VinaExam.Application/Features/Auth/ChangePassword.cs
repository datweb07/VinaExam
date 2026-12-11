using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : IRequest;

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.")
            .NotEqual(x => x.CurrentPassword).WithMessage("New password must be different from current password.");
    }
}

internal sealed class ChangePasswordCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ChangePasswordCommand>
{
    public async Task Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self password change")
            : null;

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedException("User not found.");

        if (user.PasswordHash is null)
        {
            throw new DomainException("This account has no password. Use Forgot Password to set one first.", "auth.password_not_set");
        }

        if (passwordHasher.Verify(user, user.PasswordHash, request.CurrentPassword) == PasswordVerifyResult.Failed)
        {
            throw new DomainException("Current password is incorrect.");
        }

        var now = timeProvider.GetUtcNow();
        user.SetPasswordHash(passwordHasher.Hash(user, request.NewPassword));

        // Revoke all active refresh tokens so every other session must re-authenticate.
        var activeTokens = await dbContext.RefreshTokens
            .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.Revoke(now, currentUser.IpAddress, "Password changed");
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            user.Id,
            user.Email,
            "PasswordChanged",
            nameof(User),
            user.Id.ToString(),
            oldValues: null,
            newValues: null,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
