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

public sealed record LoginCommand(
    string Email,
    string Password,
    string? TenantSlug = null,
    string? TwoFactorCode = null) : IRequest<AuthResponse>;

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
    ISessionIssuer sessionIssuer,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ITenantSecretProtector secretProtector,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<LoginCommand, AuthResponse>
{
    private const int MaxAttempts = 4;

    /// <summary>
    /// Two sign-ins to one account at the same moment touch the same user row. The later one starts over with fresh
    /// data, so failed attempts are still counted and a recovery code still works only once.
    /// </summary>
    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await SignInAsync(request, cancellationToken);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                dbContext.ClearChangeTracker();
            }
        }
    }

    private async Task<AuthResponse> SignInAsync(LoginCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedEmail = User.NormalizeEmail(request.Email);
        var requestedSlug = string.IsNullOrWhiteSpace(request.TenantSlug)
            ? tenantContext.CurrentTenantSlug
            : request.TenantSlug.Trim().ToLowerInvariant();

        User? user = null;
        string? resolvedTenantSlug = null;
        var tenantIsLocked = false;

        if (string.Equals(requestedSlug, "platform", StringComparison.OrdinalIgnoreCase))
        {
            tenantContext.ClearTenant();
            using (tenantContext.BeginBypassScope("Platform SuperAdmin login lookup"))
            {
                user = await dbContext.Users
                    .SingleOrDefaultAsync(
                        u => u.TenantId == null && u.Role == UserRole.SuperAdmin && u.NormalizedEmail == normalizedEmail,
                        cancellationToken);
            }
        }
        else
        {
            var effectiveSlug = string.IsNullOrWhiteSpace(requestedSlug) ? Tenant.DefaultTenantSlug : requestedSlug;
            var tenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Slug == effectiveSlug, cancellationToken);

            if (tenant is null)
            {
                throw new UnauthorizedException("Invalid email or password.");
            }

            if (tenant.Status == TenantStatus.Suspended)
            {
                throw new UnauthorizedException("This organization has been suspended.");
            }

            tenantIsLocked = tenant.Status == TenantStatus.Locked;
            tenantContext.SetTenant(tenant.Id, tenant.Slug);
            resolvedTenantSlug = tenant.Slug;

            user = await dbContext.Users
                .SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);

            // Allow SuperAdmin to sign in from the default login portal without entering "platform".
            if (user is null && string.Equals(effectiveSlug, Tenant.DefaultTenantSlug, StringComparison.Ordinal))
            {
                tenantContext.ClearTenant();
                resolvedTenantSlug = null;
                using (tenantContext.BeginBypassScope("Fallback SuperAdmin login lookup on default portal"))
                {
                    user = await dbContext.Users
                        .SingleOrDefaultAsync(
                            u => u.TenantId == null && u.Role == UserRole.SuperAdmin && u.NormalizedEmail == normalizedEmail,
                            cancellationToken);
                }
            }
        }

        if (user is null)
        {
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (user.Status == AccountStatus.PendingEmailVerification)
        {
            throw new UnauthorizedException("Please verify your email address before signing in.");
        }

        if (user.Status == AccountStatus.PendingApproval)
        {
            throw new UnauthorizedException("Your account is awaiting administrator approval.");
        }

        if (user.Status == AccountStatus.Rejected)
        {
            throw new UnauthorizedException("Your registration request was declined.");
        }

        if (user.Status == AccountStatus.Suspended || !user.IsActive)
        {
            throw new UnauthorizedException("This account has been suspended or deactivated.");
        }

        if (user.IsLockedOut(now))
        {
            throw new UnauthorizedException("Account is temporarily locked due to too many failed login attempts.");
        }

        var storedPasswordHash = user.PasswordHash;
        PasswordVerifyResult verification;
        if (string.IsNullOrWhiteSpace(storedPasswordHash))
        {
            // Constant-time dummy PBKDF2 work so Google-only accounts do not leak password absence via timing,
            // while unconditionally rejecting password login regardless of the submitted password string.
            _ = passwordHasher.Verify(user, passwordHasher.Hash(user, Guid.NewGuid().ToString("N")), request.Password);
            verification = PasswordVerifyResult.Failed;
        }
        else
        {
            verification = passwordHasher.Verify(user, storedPasswordHash, request.Password);
        }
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

        // Locked tenants allow ONLY Center Admins into the narrow recovery/billing/export zone.
        if (tenantIsLocked && user.Role != UserRole.Admin)
        {
            throw new UnauthorizedException("Your organization workspace is temporarily locked. Please contact your center administrator.");
        }

        // Block non-SuperAdmin logins during active platform/tenant maintenance windows.
        await PlatformMaintenanceChecker.EnsureNotUnderMaintenanceAsync(
            dbContext,
            cache,
            user.Role,
            user.TenantId,
            cancellationToken);

        // Enforce 2FA TOTP (or single-use recovery code) when enabled on the user account.
        if (user.TwoFactorEnabled)
        {
            if (string.IsNullOrWhiteSpace(request.TwoFactorCode))
            {
                throw new UnauthorizedException(
                    "Two-factor authentication code is required.",
                    ErrorCodes.TwoFactorRequired);
            }

            if (!TwoFactorVerifier.VerifyAndConsume(user, request.TwoFactorCode, secretProtector, now))
            {
                user.RecordFailedLogin(now);
                await dbContext.SaveChangesAsync(cancellationToken);
                throw new UnauthorizedException("Invalid two-factor authentication code.");
            }
        }

        return await sessionIssuer.IssueAsync(user, resolvedTenantSlug, "Login", cancellationToken);
    }
}
