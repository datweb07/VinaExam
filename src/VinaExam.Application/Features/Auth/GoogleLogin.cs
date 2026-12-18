using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Auth;

public sealed record GoogleLoginNonceDto(string Nonce);
public sealed record IssueGoogleLoginNonceCommand(string TenantSlug) : IRequest<GoogleLoginNonceDto>;
public sealed record LoginWithGoogleCommand(string IdToken, string TenantSlug, UserRole? DesiredRole = null,
    bool? AcceptedTerms = null) : IRequest<AuthResponse>;
public sealed record GoogleLinkStatusDto(bool IsLinked, string? EmailAtLink);
public sealed record GetGoogleLinkStatusQuery : IRequest<GoogleLinkStatusDto>;
public sealed record LinkGoogleAccountCommand(string IdToken, string Nonce) : IRequest<GoogleLinkStatusDto>;
public sealed record UnlinkGoogleAccountCommand : IRequest;

internal static class GoogleLoginHelpers
{
    internal static string HashNonce(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal static bool IsAdmin(UserRole? role) => role is UserRole.Admin or UserRole.SuperAdmin;

    internal static void EnsureUsable(User user)
    {
        if (user.Status == AccountStatus.PendingEmailVerification)
            throw new UnauthorizedException("Please verify your email address before signing in.");
        if (user.Status == AccountStatus.PendingApproval)
            throw new UnauthorizedException("Your account is awaiting administrator approval.");
        if (user.Status == AccountStatus.Rejected)
            throw new UnauthorizedException("Your registration request was declined.");
        if (user.Status == AccountStatus.Suspended || !user.IsActive || user.IsDeleted)
            throw new UnauthorizedException("This account has been suspended or deactivated.");
    }
}

internal sealed class IssueGoogleLoginNonceCommandValidator : AbstractValidator<IssueGoogleLoginNonceCommand>
{
    public IssueGoogleLoginNonceCommandValidator() => RuleFor(x => x.TenantSlug).NotEmpty().MaximumLength(64);
}

internal sealed class IssueGoogleLoginNonceCommandHandler(
    IAppDbContext db, IOptions<GoogleOptions> options, ITenantContext tenantContext, TimeProvider clock)
    : IRequestHandler<IssueGoogleLoginNonceCommand, GoogleLoginNonceDto>
{
    public async Task<GoogleLoginNonceDto> Handle(IssueGoogleLoginNonceCommand request, CancellationToken ct)
    {
        if (!options.Value.IsConfigured) throw new DomainException("Google sign-in is not configured.", "auth.google_disabled");
        var normalizedSlug = request.TenantSlug.Trim();
        var slugChars = normalizedSlug.ToCharArray();
        for (var i = 0; i < slugChars.Length; i++)
            if (slugChars[i] is >= 'A' and <= 'Z') slugChars[i] = (char)(slugChars[i] + ('a' - 'A'));
        normalizedSlug = new string(slugChars);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Slug == normalizedSlug, ct)
            ?? throw new NotFoundException("Organization was not found.");
        if (tenant.Status == TenantStatus.Suspended)
            throw new UnauthorizedException("This organization has been suspended.");
        if (string.Equals(tenant.Slug, "platform", StringComparison.OrdinalIgnoreCase) || !tenant.AllowGoogleLogin)
            throw new DomainException("Google sign-in is disabled for this organization.", "auth.google_disabled");
        if (tenant.Status == TenantStatus.Locked)
            throw new UnauthorizedException("Your organization workspace is temporarily locked. Please contact your center administrator.");

        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        db.GoogleLoginNonces.Add(GoogleLoginNonce.Create(tenant.Id, GoogleLoginHelpers.HashNonce(nonce), clock.GetUtcNow().AddMinutes(5)));
        await db.SaveChangesAsync(ct);
        return new GoogleLoginNonceDto(nonce);
    }
}

internal sealed class LoginWithGoogleCommandValidator : AbstractValidator<LoginWithGoogleCommand>
{
    public LoginWithGoogleCommandValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty().MaximumLength(8192);
        RuleFor(x => x.TenantSlug).NotEmpty().MaximumLength(64);
        RuleFor(x => x.DesiredRole).Must(r => r is null or UserRole.Student or UserRole.Parent or UserRole.Teacher);
    }
}

internal sealed class LinkGoogleAccountCommandValidator : AbstractValidator<LinkGoogleAccountCommand>
{
    public LinkGoogleAccountCommandValidator()
    {
        RuleFor(x => x.IdToken).NotEmpty().MaximumLength(8192);
        RuleFor(x => x.Nonce).NotEmpty().MaximumLength(128);
    }
}

internal sealed class LoginWithGoogleCommandHandler(
    IAppDbContext db, IGoogleTokenVerifier verifier, ISessionIssuer sessions, ITenantContext tenantContext,
    ICurrentUser currentUser, IOptions<GoogleOptions> options, ICacheService cache, TimeProvider clock)
    : IRequestHandler<LoginWithGoogleCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(LoginWithGoogleCommand request, CancellationToken ct)
    {
        try { return await HandleCore(request, ct); }
        catch (DomainException ex)
        {
            try
            {
                db.ClearChangeTracker();
                db.AuditLogs.Add(AuditLog.Create(null, null, "Auth.LoginGoogleFailed", "Authentication",
                    "Google", null, JsonSerializer.Serialize(new { errorCode = ex.ErrorCode ?? "AUTH_UNAUTHORIZED" }),
                    currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, clock.GetUtcNow()));
                await db.SaveChangesAsync(ct);
            }
            catch { /* Never replace the authentication response with an audit persistence failure. */ }
            throw;
        }
    }

    private async Task<AuthResponse> HandleCore(LoginWithGoogleCommand request, CancellationToken ct)
    {
        if (!options.Value.IsConfigured) throw new UnauthorizedException("Google sign-in is not configured.", "auth.google_disabled");
        var slug = request.TenantSlug.Trim().ToLowerInvariant();
        if (slug == "platform") throw new UnauthorizedException("Google sign-in is disabled for platform accounts.", "auth.google_disabled");
        var tenant = await db.Tenants.SingleOrDefaultAsync(t => t.Slug == slug, ct)
            ?? throw new UnauthorizedException("Invalid organization.", "auth.google_disabled");
        if (tenant.Status == TenantStatus.Suspended)
            throw new UnauthorizedException("This organization has been suspended.");
        if (!tenant.AllowGoogleLogin)
            throw new UnauthorizedException("Google sign-in is disabled for this organization.", "auth.google_disabled");
        if (tenant.Status == TenantStatus.Locked)
            throw new UnauthorizedException("Your organization workspace is temporarily locked. Please contact your center administrator.");

        await VinaExam.Application.Features.Platform.PlatformMaintenanceChecker.EnsureNotUnderMaintenanceAsync(
            db, cache, UserRole.Student, tenant.Id, ct);

        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        GoogleIdentity identity;
        try { identity = await verifier.VerifyAsync(request.IdToken, ct); }
        catch (UnauthorizedAccessException) { throw new UnauthorizedException("Google ID token is invalid.", "auth.google_invalid_token"); }
        if (string.IsNullOrWhiteSpace(identity.Nonce)) throw new UnauthorizedException("Google sign-in nonce is missing or expired.", "auth.google_invalid_token");

        var now = clock.GetUtcNow();
        var nonceHash = GoogleLoginHelpers.HashNonce(identity.Nonce);
        var consumed = await db.GoogleLoginNonces.Where(n => n.NonceHash == nonceHash && n.ExpiresAt > now && n.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.UsedAt, now), ct);
        if (consumed != 1) throw new UnauthorizedException("Google sign-in nonce is missing, expired, or already used.", "auth.google_invalid_token");
        if (!identity.EmailVerified) throw new UnauthorizedException("Google must verify your email before sign-in.", "auth.google_email_unverified");

        var external = await db.UserExternalLogins.SingleOrDefaultAsync(x =>
            x.TenantId == tenant.Id && x.Provider == ExternalLoginProvider.Google && x.ProviderSubject == identity.Subject, ct);
        using (tenantContext.BeginBypassScope("Check platform SuperAdmin is not eligible for Google sign-in"))
        {
            var isSuperAdmin = await db.Users.AnyAsync(u => u.TenantId == null && u.Role == UserRole.SuperAdmin
                && u.NormalizedEmail == User.NormalizeEmail(identity.Email), ct);
            if (isSuperAdmin)
                throw new UnauthorizedException("Tài khoản quản trị vui lòng đăng nhập bằng email và mật khẩu", "auth.google_admin_not_allowed");
        }

        User? user;
        if (external is not null)
        {
            user = await db.Users.SingleOrDefaultAsync(u => u.Id == external.UserId, ct);
            if (user is null)
                throw new UnauthorizedException("This account has been suspended or deactivated.");
        }
        else
        {
            user = await db.Users.IncludeSoftDeletedForTenant(tenantContext)
                .SingleOrDefaultAsync(u => u.NormalizedEmail == User.NormalizeEmail(identity.Email), ct);
        }

        if (user is not null && GoogleLoginHelpers.IsAdmin(user.Role))
            throw new UnauthorizedException("Tài khoản quản trị vui lòng đăng nhập bằng email và mật khẩu", "auth.google_admin_not_allowed");

        if (user is null)
        {
            var role = request.DesiredRole ?? UserRole.Student;
            var allowedRoles = tenant.AllowedSelfRegRoles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!tenant.AllowSelfRegistration || !allowedRoles.Any(r => string.Equals(r, role.ToString(), StringComparison.OrdinalIgnoreCase))
                || role is UserRole.Admin or UserRole.SuperAdmin || request.AcceptedTerms != true)
                throw new UnauthorizedException("Tài khoản chưa được trung tâm cấp quyền, vui lòng liên hệ quản trị viên", "auth.google_not_provisioned");

            var emailDomain = identity.Email.Split('@').LastOrDefault()?.ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(tenant.AllowedEmailDomains)
                && !tenant.AllowedEmailDomains.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(d => d.TrimStart('@')).Contains(emailDomain, StringComparer.OrdinalIgnoreCase))
                throw new UnauthorizedException("Tài khoản chưa được trung tâm cấp quyền, vui lòng liên hệ quản trị viên", "auth.google_not_provisioned");
            if (await db.Users.CountAsync(ct) >= tenant.MaxUsers)
                throw new UnauthorizedException("Tài khoản chưa được trung tâm cấp quyền, vui lòng liên hệ quản trị viên", "auth.google_not_provisioned");

            user = User.CreateSelfRegistered(identity.Email, string.IsNullOrWhiteSpace(identity.Name) ? identity.Email : identity.Name, role);
            var nextStatus = user.VerifyEmail(tenant.RequireApproval);
            db.Users.Add(user);
            db.AccountStatusHistories.Add(AccountStatusHistory.Create(user.Id, AccountStatus.PendingEmailVerification,
                nextStatus, "Google email verified", user.Id, now));
            db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleProvisioned", nameof(User), user.Id.ToString(),
                null, null, currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, now));
            if (nextStatus == AccountStatus.PendingApproval)
            {
                var (subject, html) = TenantEmailTemplates.PendingApproval(tenant, user.FullName);
                db.OutboxMessages.Add(OutboxMessage.Create(EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)), now));
                var adminIds = await db.Users.Where(u => u.Role == UserRole.Admin && u.Status == AccountStatus.Active && u.IsActive)
                    .Select(u => u.Id).ToListAsync(ct);
                var approvalPath = string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
                    ? $"/{tenant.DefaultLocale}/admin/approvals" : $"/t/{tenant.Slug}/{tenant.DefaultLocale}/admin/approvals";
                foreach (var adminId in adminIds)
                    db.Notifications.Add(Notification.Create(adminId, NotificationType.PendingApprovalAlert,
                        $"Yêu cầu duyệt tài khoản mới: {user.FullName}", $"{user.Email} ({user.Role}) đã xác thực email và đang chờ duyệt.", now, approvalPath));
            }
        }
        else if (external is null)
        {
            if (user.IsDeleted || (!user.IsActive && user.Status != AccountStatus.PendingEmailVerification)
                || user.Status is AccountStatus.Rejected or AccountStatus.Suspended)
                GoogleLoginHelpers.EnsureUsable(user);
            if (user.Status == AccountStatus.PendingEmailVerification)
            {
                var fromStatus = user.Status;
                var nextStatus = user.VerifyEmail(tenant.RequireApproval);
                db.AccountStatusHistories.Add(AccountStatusHistory.Create(user.Id, fromStatus, nextStatus, "Google email verified", user.Id, now));
                if (nextStatus == AccountStatus.PendingApproval)
                {
                    var (subject, html) = TenantEmailTemplates.PendingApproval(tenant, user.FullName);
                    db.OutboxMessages.Add(OutboxMessage.Create(EmailOutboxPayload.OutboxType,
                        JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)), now));
                    var adminIds = await db.Users.Where(u => u.Role == UserRole.Admin && u.Status == AccountStatus.Active && u.IsActive)
                        .Select(u => u.Id).ToListAsync(ct);
                    var approvalPath = string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
                        ? $"/{tenant.DefaultLocale}/admin/approvals" : $"/t/{tenant.Slug}/{tenant.DefaultLocale}/admin/approvals";
                    foreach (var adminId in adminIds)
                        db.Notifications.Add(Notification.Create(adminId, NotificationType.PendingApprovalAlert,
                            $"Yêu cầu duyệt tài khoản mới: {user.FullName}", $"{user.Email} ({user.Role}) đã xác thực email và đang chờ duyệt.", now, approvalPath));
                }
            }
            if (await db.UserExternalLogins.AnyAsync(x => x.TenantId == tenant.Id && x.UserId == user.Id
                && x.Provider == ExternalLoginProvider.Google, ct))
                throw new ConflictException("A Google account is already linked.", "auth.google_already_linked");
            external = UserExternalLogin.Create(tenant.Id, user.Id, ExternalLoginProvider.Google, identity.Subject, identity.Email, now);
            db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleLinked", nameof(UserExternalLogin), external.Id.ToString(),
                null, null, currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, now));
            db.UserExternalLogins.Add(external);
        }

        if (external is null)
        {
            external = UserExternalLogin.Create(tenant.Id, user.Id, ExternalLoginProvider.Google, identity.Subject, identity.Email, now);
            db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleLinked", nameof(UserExternalLogin), external.Id.ToString(),
                null, null, currentUser.IpAddress, currentUser.UserAgent, currentUser.TraceId, now));
            db.UserExternalLogins.Add(external);
        }
        await db.SaveChangesAsync(ct);
        GoogleLoginHelpers.EnsureUsable(user);
        if (user.TwoFactorEnabled)
            throw new UnauthorizedException("This account requires email/password and its two-factor code.", "TWO_FACTOR_REQUIRED");
        external.RecordLogin(now);
        await db.SaveChangesAsync(ct);
        return await sessions.IssueAsync(user, tenant.Slug, "Auth.LoginGoogle", ct);
    }
}

internal sealed class GetGoogleLinkStatusQueryHandler(IAppDbContext db, ICurrentUser current, ITenantContext tenant)
    : IRequestHandler<GetGoogleLinkStatusQuery, GoogleLinkStatusDto>
{
    public async Task<GoogleLinkStatusDto> Handle(GetGoogleLinkStatusQuery request, CancellationToken ct)
    {
        var userId = current.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (GoogleLoginHelpers.IsAdmin(current.Role)) throw new ForbiddenException("Administrator accounts cannot link Google.", "auth.google_admin_not_allowed");
        var tenantId = tenant.GetRequiredTenantId();
        var link = await db.UserExternalLogins.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId, ct);
        return new GoogleLinkStatusDto(link is not null, link?.EmailAtLink);
    }
}

internal sealed class LinkGoogleAccountCommandHandler(
    IAppDbContext db, IGoogleTokenVerifier verifier, ICurrentUser current, ITenantContext tenant,
    IOptions<GoogleOptions> options, TimeProvider clock)
    : IRequestHandler<LinkGoogleAccountCommand, GoogleLinkStatusDto>
{
    public async Task<GoogleLinkStatusDto> Handle(LinkGoogleAccountCommand request, CancellationToken ct)
    {
        var userId = current.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (GoogleLoginHelpers.IsAdmin(current.Role)) throw new ForbiddenException("Administrator accounts cannot link Google.", "auth.google_admin_not_allowed");
        if (!options.Value.IsConfigured) throw new DomainException("Google sign-in is not configured.", "auth.google_disabled");
        GoogleIdentity identity;
        try { identity = await verifier.VerifyAsync(request.IdToken, ct); }
        catch (UnauthorizedAccessException) { throw new UnauthorizedException("Google ID token is invalid.", "auth.google_invalid_token"); }
        if (!identity.EmailVerified) throw new UnauthorizedException("Google must verify your email before linking.", "auth.google_email_unverified");
        var tenantId = tenant.GetRequiredTenantId();
        var tenantSettings = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenantId, ct);
        if (tenantSettings is null || tenantSettings.Status != TenantStatus.Active || !tenantSettings.AllowGoogleLogin)
            throw new DomainException("Google sign-in is disabled for this organization.", "auth.google_disabled");
        if (string.IsNullOrWhiteSpace(identity.Nonce)
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(identity.Nonce), Encoding.UTF8.GetBytes(request.Nonce)))
            throw new UnauthorizedException("Google link nonce does not match.", "auth.google_invalid_token");
        var now = clock.GetUtcNow();
        var nonceHash = GoogleLoginHelpers.HashNonce(request.Nonce);
        if (await db.GoogleLoginNonces.Where(n => n.NonceHash == nonceHash && n.ExpiresAt > now && n.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.UsedAt, now), ct) != 1)
            throw new UnauthorizedException("Google link nonce is missing, expired, or already used.", "auth.google_invalid_token");
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct) ?? throw new UnauthorizedException("User not found.");
        if (GoogleLoginHelpers.IsAdmin(user.Role)) throw new ForbiddenException("Administrator accounts cannot link Google.", "auth.google_admin_not_allowed");
        var duplicate = await db.UserExternalLogins.AnyAsync(x => x.TenantId == tenantId && x.ProviderSubject == identity.Subject && x.UserId != userId, ct);
        if (duplicate) throw new ConflictException("This Google account is already linked to another user.", "auth.google_already_linked");
        if (await db.UserExternalLogins.AnyAsync(x => x.UserId == userId && x.Provider == ExternalLoginProvider.Google, ct))
            throw new ConflictException("A Google account is already linked.", "auth.google_already_linked");
        var link = UserExternalLogin.Create(tenantId, userId, ExternalLoginProvider.Google, identity.Subject, identity.Email, now);
        db.UserExternalLogins.Add(link);
        db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleLinked", nameof(UserExternalLogin), link.Id.ToString(),
            null, null, current.IpAddress, current.UserAgent, current.TraceId, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
        return new GoogleLinkStatusDto(true, identity.Email);
    }
}

internal sealed class UnlinkGoogleAccountCommandHandler(
    IAppDbContext db, ICurrentUser current, ITenantContext tenant, TimeProvider clock)
    : IRequestHandler<UnlinkGoogleAccountCommand>
{
    public async Task Handle(UnlinkGoogleAccountCommand request, CancellationToken ct)
    {
        var userId = current.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (GoogleLoginHelpers.IsAdmin(current.Role)) throw new ForbiddenException("Administrator accounts cannot link Google.", "auth.google_admin_not_allowed");
        var tenantId = tenant.GetRequiredTenantId();
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, ct) ?? throw new UnauthorizedException("User not found.");
        if (GoogleLoginHelpers.IsAdmin(user.Role)) throw new ForbiddenException("Administrator accounts cannot unlink Google.", "auth.google_admin_not_allowed");
        if (user.PasswordHash is null) throw new DomainException("Set a password through Forgot Password before unlinking Google.", "auth.password_not_set");
        var link = await db.UserExternalLogins.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId, ct);
        if (link is null) return;
        db.UserExternalLogins.Remove(link);
        db.AuditLogs.Add(AuditLog.Create(user.Id, user.Email, "Auth.GoogleUnlinked", nameof(UserExternalLogin), link.Id.ToString(),
            null, null, current.IpAddress, current.UserAgent, current.TraceId, clock.GetUtcNow()));
        await db.SaveChangesAsync(ct);
    }
}
