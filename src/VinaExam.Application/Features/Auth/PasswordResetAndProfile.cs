using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record EmailOutboxPayload(string ToEmail, string Subject, string HtmlBody)
{
    public const string OutboxType = "SendEmail";
}

public sealed record ForgotPasswordCommand(string Email, string? ResetBaseUrl = null) : IRequest;

internal sealed class ForgotPasswordCommandValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

internal sealed class ForgotPasswordCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ForgotPasswordCommand>
{
    public const string EmailOutboxType = "SendEmail";

    public async Task Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var normalized = User.NormalizeEmail(request.Email);
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.NormalizedEmail == normalized && u.IsActive, cancellationToken);

        var isSuperAdminFallback = false;
        if (user is null)
        {
            using (tenantContext.BeginBypassScope("Forgot password SuperAdmin lookup"))
            {
                user = await dbContext.Users
                    .SingleOrDefaultAsync(
                        u => u.NormalizedEmail == normalized && u.IsActive && u.TenantId == null && u.Role == UserRole.SuperAdmin,
                        cancellationToken);
            }

            isSuperAdminFallback = user is not null;
        }

        // Always succeed without leaking whether the email exists.
        if (user is null)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ComputeSha256(rawToken);

        if (isSuperAdminFallback)
        {
            tenantContext.ClearTenant();
        }

        var resetToken = PasswordResetToken.Create(user.Id, tokenHash, now, now.AddMinutes(30));
        dbContext.PasswordResetTokens.Add(resetToken);

        var baseUrl = string.IsNullOrWhiteSpace(request.ResetBaseUrl)
            ? "http://localhost:5173/vi/reset-password"
            : request.ResetBaseUrl.TrimEnd('/');
        var resetLink = $"{baseUrl}?token={rawToken}";

        var emailPayload = new EmailOutboxPayload(
            user.Email,
            "VinaExam - Password Reset Request",
            $"<p>Hello {System.Net.WebUtility.HtmlEncode(user.FullName)},</p>" +
            $"<p>We received a request to reset your password. Use the link below within 30 minutes:</p>" +
            $"<p><a href=\"{resetLink}\">{resetLink}</a></p>" +
            "<p>If you did not request this, you can safely ignore this email.</p>");

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxType,
            JsonSerializer.Serialize(emailPayload),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    internal static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

public sealed record ResetPasswordCommand(string Token, string NewPassword) : IRequest;

internal sealed class ResetPasswordCommandValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordCommandValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(256);
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
    }
}

internal sealed class ResetPasswordCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ResetPasswordCommand>
{
    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(request.Token.Trim());

        PasswordResetToken? token;
        using (tenantContext.BeginBypassScope("Password reset token lookup by SHA-256 hash"))
        {
            token = await dbContext.PasswordResetTokens
                .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        }

        if (token is null || !token.IsActive(now))
        {
            throw new DomainException("Password reset token is invalid or has expired.");
        }

        IDisposable? superAdminBypass = null;
        if (token.TenantId.HasValue)
        {
            var tenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == token.TenantId.Value, cancellationToken);

            if (tenant is null || !tenant.IsActive)
            {
                throw new DomainException("Organization is unavailable.");
            }

            tenantContext.SetTenant(tenant.Id, tenant.Slug);
        }
        else
        {
            tenantContext.ClearTenant();
            superAdminBypass = tenantContext.BeginBypassScope("SuperAdmin password reset");
        }

        using (superAdminBypass)
        {
            var user = await dbContext.Users
                .SingleOrDefaultAsync(u => u.Id == token.UserId && u.IsActive, cancellationToken)
                ?? throw new DomainException("Account is unavailable.");

            user.SetPasswordHash(passwordHasher.Hash(user, request.NewPassword));
            user.Activate();
            token.MarkUsed(now);

            // Revoke all active refresh tokens on password reset.
            var activeTokens = await dbContext.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var rt in activeTokens)
            {
                rt.Revoke(now, currentUser.IpAddress, "Password reset");
            }

            dbContext.AuditLogs.Add(AuditLog.Create(
                user.Id,
                user.Email,
                "PasswordReset",
                nameof(User),
                user.Id.ToString(),
                oldValues: null,
                newValues: "{\"reason\":\"Reset via email token\"}",
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

public sealed record UpdateProfileCommand(string FullName) : IRequest<AuthUserDto>;

internal sealed class UpdateProfileCommandValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
    }
}

internal sealed class UpdateProfileCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<UpdateProfileCommand, AuthUserDto>
{
    public async Task<AuthUserDto> Handle(UpdateProfileCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self profile update")
            : null;

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.For<User>(userId);

        user.UpdateProfile(request.FullName);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthUserDto(user.Id, user.Email, user.FullName, user.Role, user.AvatarUrl, user.TenantId, currentUser.TenantSlug);
    }
}

public sealed record UploadAvatarCommand(Stream Content, string FileName, string ContentType) : IRequest<AuthUserDto>;

internal sealed class UploadAvatarCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IFileStorageService fileStorageService) : IRequestHandler<UploadAvatarCommand, AuthUserDto>
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
    };

    public async Task<AuthUserDto> Handle(UploadAvatarCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (!AllowedTypes.Contains(request.ContentType))
        {
            throw new DomainException("Only JPEG, PNG, WebP, or GIF images are allowed for avatars.");
        }

        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !tenantContext.CurrentTenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin self avatar upload")
            : null;

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw NotFoundException.For<User>(userId);

        var stored = await fileStorageService.UploadAsync(
            request.Content,
            request.FileName,
            request.ContentType,
            "avatars",
            cancellationToken);

        user.SetAvatarUrl(stored.Url);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthUserDto(user.Id, user.Email, user.FullName, user.Role, user.AvatarUrl, user.TenantId, currentUser.TenantSlug);
    }
}
