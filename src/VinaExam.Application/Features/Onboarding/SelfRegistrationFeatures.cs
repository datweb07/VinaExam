using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Onboarding;

public sealed record SelfRegisterResultDto(
    string Message,
    string? VerificationLink = null);

public sealed record VerifyEmailResultDto(
    AccountStatus ResultingStatus,
    string Message);

public sealed record PendingApprovalUserDto(
    Guid UserId,
    string Email,
    string FullName,
    UserRole Role,
    DateTimeOffset RegisteredAt);

public sealed record PendingApprovalsResponseDto(
    int PendingCount,
    IReadOnlyList<PendingApprovalUserDto> Items);

public sealed record RegistrationSettingsDto(
    bool AllowSelfRegistration,
    bool RequireApproval,
    string AllowedSelfRegRoles,
    string? AllowedEmailDomains);

public sealed record FailedOutboxEmailDto(
    Guid Id,
    string ToEmail,
    string Subject,
    int Attempts,
    DateTimeOffset OccurredAt,
    DateTimeOffset? NextRetryAt,
    string? LastError);

public sealed record SelfRegisterCommand(
    string Email,
    string FullName,
    string Password,
    UserRole Role = UserRole.Student,
    string? TenantSlug = null,
    string? CaptchaToken = null,
    string? PublicBaseUrl = null) : IRequest<SelfRegisterResultDto>;

internal sealed class SelfRegisterCommandValidator : AbstractValidator<SelfRegisterCommand>
{
    public SelfRegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
        RuleFor(x => x.Role)
            .Must(r => r is UserRole.Student or UserRole.Parent or UserRole.Teacher)
            .WithMessage("Admin and SuperAdmin roles cannot self-register.");
    }
}

internal sealed class SelfRegisterCommandHandler(
    IAppDbContext dbContext,
    IPasswordHasher passwordHasher,
    ICaptchaVerifier captchaVerifier,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SelfRegisterCommand, SelfRegisterResultDto>
{
    private const string GenericSuccessMessage = "If eligible, a verification link has been sent to your email address.";

    public async Task<SelfRegisterResultDto> Handle(SelfRegisterCommand request, CancellationToken cancellationToken)
    {
        var captchaOk = await captchaVerifier.VerifyAsync(request.CaptchaToken, currentUser.IpAddress, cancellationToken);
        if (!captchaOk)
        {
            throw new DomainException("CAPTCHA verification failed. Please try again.");
        }

        var slug = !string.IsNullOrWhiteSpace(request.TenantSlug)
            ? request.TenantSlug.Trim().ToLowerInvariant()
            : tenantContext.CurrentTenantSlug ?? Tenant.DefaultTenantSlug;

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Slug == slug, cancellationToken);

        if (tenant is null || !tenant.IsActive || !tenant.AllowSelfRegistration)
        {
            throw new DomainException("Self-registration is not enabled for this organization.");
        }

        var allowedRoles = tenant.AllowedSelfRegRoles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!allowedRoles.Contains(request.Role.ToString()) || request.Role is UserRole.Admin or UserRole.SuperAdmin)
        {
            throw new DomainException($"Role '{request.Role}' is not allowed for self-registration in this organization.");
        }

        if (!string.IsNullOrWhiteSpace(tenant.AllowedEmailDomains))
        {
            var emailDomain = request.Email.Trim().Split('@').LastOrDefault()?.ToLowerInvariant() ?? string.Empty;
            var allowedDomains = tenant.AllowedEmailDomains
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(d => d.TrimStart('@').ToLowerInvariant())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (!allowedDomains.Contains(emailDomain))
            {
                throw new DomainException("Your email domain is not permitted for this organization.");
            }
        }

        tenantContext.SetTenant(tenant.Id, tenant.Slug);

        // Anti-enumeration: if email already exists in this tenant, silently return generic success.
        var normalizedEmail = User.NormalizeEmail(request.Email);
        var exists = await dbContext.Users
            .IncludeSoftDeletedForTenant(tenantContext)
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
        if (exists)
        {
            return new SelfRegisterResultDto(GenericSuccessMessage);
        }

        var currentUserCount = await dbContext.Users.CountAsync(cancellationToken);
        if (currentUserCount >= tenant.MaxUsers)
        {
            throw new DomainException("This organization has reached its maximum user capacity.");
        }

        var now = timeProvider.GetUtcNow();
        var user = User.CreateSelfRegistered(request.Email, request.FullName, request.Role);
        user.SetPasswordHash(passwordHasher.Hash(user, request.Password));
        dbContext.Users.Add(user);

        dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
            user.Id,
            AccountStatus.PendingEmailVerification,
            AccountStatus.PendingEmailVerification,
            "Self-registered",
            changedByUserId: null,
            now));

        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
        dbContext.EmailVerificationTokens.Add(EmailVerificationToken.Create(user.Id, tokenHash, now, now.AddHours(24)));

        var verifyLink = TenantEmailTemplates.BuildTenantUrl(request.PublicBaseUrl, tenant, $"verify-email?token={rawToken}");
        var (subject, htmlBody) = TenantEmailTemplates.EmailVerification(tenant, user.FullName, verifyLink);
        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, htmlBody)),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new SelfRegisterResultDto(GenericSuccessMessage, verifyLink);
    }
}

public sealed record VerifyEmailCommand(string Token, string? PublicBaseUrl = null) : IRequest<VerifyEmailResultDto>;

internal sealed class VerifyEmailCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<VerifyEmailCommand, VerifyEmailResultDto>
{
    public async Task<VerifyEmailResultDto> Handle(VerifyEmailCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(request.Token.Trim());

        EmailVerificationToken? token;
        using (tenantContext.BeginBypassScope("Email verification token lookup by SHA-256 hash"))
        {
            token = await dbContext.EmailVerificationTokens
                .SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        }

        if (token is null || !token.IsActive(now))
        {
            throw new DomainException("Verification token is invalid or has expired.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == token.TenantId, cancellationToken);
        if (tenant is null || !tenant.IsActive)
        {
            throw new DomainException("Organization is unavailable.");
        }

        tenantContext.SetTenant(tenant.Id, tenant.Slug);

        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == token.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(token.UserId);

        var fromStatus = user.Status;
        var nextStatus = user.VerifyEmail(tenant.RequireApproval);
        token.MarkUsed(now);

        dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
            user.Id,
            fromStatus,
            nextStatus,
            "Email verified",
            user.Id,
            now));

        if (nextStatus == AccountStatus.PendingApproval)
        {
            var (subject, html) = TenantEmailTemplates.PendingApproval(tenant, user.FullName);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));

            // Notify tenant admins in-app.
            var adminIds = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRole.Admin && u.Status == AccountStatus.Active && u.IsActive)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);

            var approvalPath = string.Equals(tenant.Slug, Tenant.DefaultTenantSlug, StringComparison.OrdinalIgnoreCase)
                ? $"/{tenant.DefaultLocale}/admin/approvals"
                : $"/t/{tenant.Slug}/{tenant.DefaultLocale}/admin/approvals";

            foreach (var adminId in adminIds)
            {
                dbContext.Notifications.Add(Notification.Create(
                    adminId,
                    NotificationType.PendingApprovalAlert,
                    $"Yêu cầu duyệt tài khoản mới: {user.FullName}",
                    $"{user.Email} ({user.Role}) đã xác thực email và đang chờ duyệt.",
                    now,
                    approvalPath));
            }
        }
        else
        {
            var loginLink = TenantEmailTemplates.BuildTenantUrl(request.PublicBaseUrl, tenant, "login");
            var (subject, html) = TenantEmailTemplates.AccountApproved(tenant, user.FullName, loginLink);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new VerifyEmailResultDto(
            nextStatus,
            nextStatus == AccountStatus.PendingApproval
                ? "Email verified. Your account is now awaiting administrator approval."
                : "Email verified. Your account is active and ready to sign in.");
    }
}

public sealed record GetPendingApprovalsQuery : IRequest<PendingApprovalsResponseDto>;

internal sealed class GetPendingApprovalsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPendingApprovalsQuery, PendingApprovalsResponseDto>
{
    public async Task<PendingApprovalsResponseDto> Handle(
        GetPendingApprovalsQuery request,
        CancellationToken cancellationToken)
    {
        var items = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Status == AccountStatus.PendingApproval)
            .OrderBy(u => u.CreatedAt)
            .Select(u => new PendingApprovalUserDto(u.Id, u.Email, u.FullName, u.Role, u.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PendingApprovalsResponseDto(items.Count, items);
    }
}

public sealed record ApproveRegistrationsCommand(IReadOnlyList<Guid> UserIds, string? PublicBaseUrl = null) : IRequest<int>;

internal sealed class ApproveRegistrationsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ApproveRegistrationsCommand, int>
{
    public async Task<int> Handle(ApproveRegistrationsCommand request, CancellationToken cancellationToken)
    {
        if (request.UserIds.Count == 0)
        {
            return 0;
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var users = await dbContext.Users
            .Where(u => request.UserIds.Contains(u.Id) && u.Status == AccountStatus.PendingApproval)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var loginLink = TenantEmailTemplates.BuildTenantUrl(request.PublicBaseUrl, tenant, "login");

        foreach (var user in users)
        {
            user.Approve();
            dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
                user.Id,
                AccountStatus.PendingApproval,
                AccountStatus.Active,
                "Approved by tenant admin",
                currentUser.UserId,
                now));

            var (subject, html) = TenantEmailTemplates.AccountApproved(tenant, user.FullName, loginLink);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("One or more registration requests were already processed by another administrator.");
        }

        return users.Count;
    }
}

public sealed record RejectRegistrationsCommand(IReadOnlyList<Guid> UserIds, string Reason) : IRequest<int>;

internal sealed class RejectRegistrationsCommandValidator : AbstractValidator<RejectRegistrationsCommand>
{
    public RejectRegistrationsCommandValidator()
    {
        RuleFor(x => x.UserIds).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class RejectRegistrationsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<RejectRegistrationsCommand, int>
{
    public async Task<int> Handle(RejectRegistrationsCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var users = await dbContext.Users
            .Where(u => request.UserIds.Contains(u.Id) && u.Status == AccountStatus.PendingApproval)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var user in users)
        {
            user.Reject(request.Reason);
            dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
                user.Id,
                AccountStatus.PendingApproval,
                AccountStatus.Rejected,
                request.Reason,
                currentUser.UserId,
                now));

            var (subject, html) = TenantEmailTemplates.AccountRejected(tenant, user.FullName, request.Reason);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("One or more registration requests were already processed by another administrator.");
        }

        return users.Count;
    }
}

public sealed record SuspendUserCommand(Guid UserId, string? Reason) : IRequest;

internal sealed class SuspendUserCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SuspendUserCommand>
{
    public async Task Handle(SuspendUserCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        if (user.Id == currentUser.UserId)
        {
            throw new DomainException("You cannot suspend your own account.");
        }

        var now = timeProvider.GetUtcNow();
        var fromStatus = user.Status;
        user.Suspend(request.Reason);

        var activeTokens = await dbContext.RefreshTokens
            .Where(rt => rt.UserId == user.Id && rt.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var rt in activeTokens)
        {
            rt.Revoke(now, currentUser.IpAddress, $"Account suspended: {request.Reason ?? "Admin action"}");
        }

        dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
            user.Id,
            fromStatus,
            AccountStatus.Suspended,
            request.Reason,
            currentUser.UserId,
            now));

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is not null)
        {
            var (subject, html) = TenantEmailTemplates.AccountStatusChanged(tenant, user.FullName, suspended: true, request.Reason);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UnsuspendUserCommand(Guid UserId) : IRequest;

internal sealed class UnsuspendUserCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<UnsuspendUserCommand>
{
    public async Task Handle(UnsuspendUserCommand request, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        var now = timeProvider.GetUtcNow();
        var fromStatus = user.Status;
        user.Unsuspend();

        dbContext.AccountStatusHistories.Add(AccountStatusHistory.Create(
            user.Id,
            fromStatus,
            AccountStatus.Active,
            "Unsuspended by admin",
            currentUser.UserId,
            now));

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken);
        if (tenant is not null)
        {
            var (subject, html) = TenantEmailTemplates.AccountStatusChanged(tenant, user.FullName, suspended: false, reason: null);
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(user.Email, subject, html)),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetRegistrationSettingsQuery : IRequest<RegistrationSettingsDto>;

internal sealed class GetRegistrationSettingsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetRegistrationSettingsQuery, RegistrationSettingsDto>
{
    public async Task<RegistrationSettingsDto> Handle(
        GetRegistrationSettingsQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        return new RegistrationSettingsDto(
            tenant.AllowSelfRegistration,
            tenant.RequireApproval,
            tenant.AllowedSelfRegRoles,
            tenant.AllowedEmailDomains);
    }
}

public sealed record UpdateRegistrationSettingsCommand(
    bool AllowSelfRegistration,
    bool RequireApproval,
    string AllowedSelfRegRoles,
    string? AllowedEmailDomains) : IRequest<RegistrationSettingsDto>;

internal sealed class UpdateRegistrationSettingsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache) : IRequestHandler<UpdateRegistrationSettingsCommand, RegistrationSettingsDto>
{
    public async Task<RegistrationSettingsDto> Handle(
        UpdateRegistrationSettingsCommand request,
        CancellationToken cancellationToken)
    {
        var sanitizedRoles = string.Join(
            ",",
            request.AllowedSelfRegRoles
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(r => !string.Equals(r, nameof(UserRole.Admin), StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(r, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase));

        if (string.IsNullOrWhiteSpace(sanitizedRoles))
        {
            sanitizedRoles = nameof(UserRole.Student);
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        tenant.UpdateRegistrationSettings(
            request.AllowSelfRegistration,
            request.RequireApproval,
            sanitizedRoles,
            request.AllowedEmailDomains);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        return new RegistrationSettingsDto(
            tenant.AllowSelfRegistration,
            tenant.RequireApproval,
            tenant.AllowedSelfRegRoles,
            tenant.AllowedEmailDomains);
    }
}

public sealed record GetFailedOutboxEmailsQuery : IRequest<IReadOnlyList<FailedOutboxEmailDto>>;

internal sealed class GetFailedOutboxEmailsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetFailedOutboxEmailsQuery, IReadOnlyList<FailedOutboxEmailDto>>
{
    public async Task<IReadOnlyList<FailedOutboxEmailDto>> Handle(
        GetFailedOutboxEmailsQuery request,
        CancellationToken cancellationToken)
    {
        var messages = await dbContext.OutboxMessages
            .AsNoTracking()
            .Where(m => m.ProcessedAt == null && m.Attempts > 0 && m.Type == EmailOutboxPayload.OutboxType)
            .OrderByDescending(m => m.OccurredAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return messages.Select(m =>
        {
            var payload = JsonSerializer.Deserialize<EmailOutboxPayload>(m.PayloadJson);
            return new FailedOutboxEmailDto(
                m.Id,
                payload?.ToEmail ?? string.Empty,
                payload?.Subject ?? string.Empty,
                m.Attempts,
                m.OccurredAt,
                m.NextRetryAt,
                m.LastError);
        }).ToList();
    }
}

public sealed record RetryFailedOutboxEmailCommand(Guid OutboxMessageId) : IRequest;

internal sealed class RetryFailedOutboxEmailCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<RetryFailedOutboxEmailCommand>
{
    public async Task Handle(RetryFailedOutboxEmailCommand request, CancellationToken cancellationToken)
    {
        var message = await dbContext.OutboxMessages
            .SingleOrDefaultAsync(m => m.Id == request.OutboxMessageId, cancellationToken)
            ?? throw NotFoundException.For<OutboxMessage>(request.OutboxMessageId);

        message.ResetForRetry();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
