using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Email;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Tenancy;

public sealed record SubmitTenantSignupResultDto(
    string ReferenceCode,
    string Message,
    string? VerificationLink = null);

public sealed record VerifyTenantSignupResultDto(
    TenantSignupStatus ResultingStatus,
    string ReferenceCode,
    string Message,
    string? AdminInviteLink = null,
    string? TenantSlug = null);

public sealed record TenantSignupRequestDto(
    Guid Id,
    string ReferenceCode,
    string CenterName,
    string OrganizationType,
    int ExpectedStudents,
    string Province,
    string? Website,
    string DesiredSlug,
    string RepresentativeName,
    string RepresentativeEmail,
    string RepresentativePhone,
    string? Notes,
    string PreferredLocale,
    string TermsVersion,
    DateTimeOffset TermsAcceptedAt,
    TenantSignupStatus Status,
    Guid? ApprovedTenantId,
    TenantPlanType? ApprovedPlanType,
    string? RejectionReason,
    DateTimeOffset? ReviewedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<string> DuplicateWarnings);

public sealed record TenantSignupListResponseDto(
    int PendingCount,
    IReadOnlyList<TenantSignupRequestDto> Items);

public sealed record ApproveTenantSignupResultDto(
    Guid TenantId,
    string TenantSlug,
    TenantPlanType PlanType,
    DateTimeOffset? TrialEndsAt,
    string AdminInviteLink);

public sealed record SubmitTenantSignupCommand(
    string CenterName,
    string OrganizationType,
    int ExpectedStudents,
    string Province,
    string? Website,
    string DesiredSlug,
    string RepresentativeName,
    string RepresentativeEmail,
    string RepresentativePhone,
    string? Notes,
    bool AcceptedTerms,
    string TermsVersion = "v1.0",
    string PreferredLocale = "vi",
    string? CaptchaToken = null,
    string? Honeypot = null,
    string? PublicBaseUrl = null) : IRequest<SubmitTenantSignupResultDto>;

internal sealed class SubmitTenantSignupCommandValidator : AbstractValidator<SubmitTenantSignupCommand>
{
    public SubmitTenantSignupCommandValidator()
    {
        RuleFor(x => x.CenterName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.OrganizationType).NotEmpty().MaximumLength(64);
        RuleFor(x => x.ExpectedStudents).InclusiveBetween(1, 100000);
        RuleFor(x => x.Province).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Website).MaximumLength(300);
        RuleFor(x => x.DesiredSlug).NotEmpty().MinimumLength(2).MaximumLength(64);
        RuleFor(x => x.RepresentativeName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.RepresentativeEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.RepresentativePhone).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.AcceptedTerms).Equal(true).WithMessage("You must accept the Terms of Service and Privacy Policy.");
    }
}

internal sealed class SubmitTenantSignupCommandHandler(
    IAppDbContext dbContext,
    ICaptchaVerifier captchaVerifier,
    ICurrentUser currentUser,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<SubmitTenantSignupCommand, SubmitTenantSignupResultDto>
{
    private static readonly HashSet<string> DisposableDomains = new(StringComparer.OrdinalIgnoreCase)
    {
        "mailinator.com",
        "tempmail.com",
        "10minutemail.com",
        "guerrillamail.com",
        "yopmail.com",
        "throwawaymail.com",
        "trashmail.com",
    };

    public async Task<SubmitTenantSignupResultDto> Handle(
        SubmitTenantSignupCommand request,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            throw new DomainException("Public organization signup is currently disabled.");
        }

        // Silent honeypot trap for automated bots.
        if (!string.IsNullOrWhiteSpace(request.Honeypot))
        {
            return new SubmitTenantSignupResultDto(
                "TSR-RECEIVED",
                "If eligible, a verification link has been sent to your email address.");
        }

        var captchaOk = await captchaVerifier.VerifyAsync(request.CaptchaToken, currentUser.IpAddress, cancellationToken);
        if (!captchaOk)
        {
            throw new DomainException("CAPTCHA verification failed. Please try again.");
        }

        if (settings.BlockDisposableEmails)
        {
            var domain = request.RepresentativeEmail.Trim().Split('@').LastOrDefault() ?? string.Empty;
            if (DisposableDomains.Contains(domain))
            {
                throw new DomainException("Disposable email addresses are not permitted.");
            }
        }

        var normalizedSlug = Tenant.NormalizeSlug(request.DesiredSlug);
        if (settings.GetReservedSlugSet().Contains(normalizedSlug))
        {
            throw new DomainException($"The slug '{normalizedSlug}' is reserved and cannot be used.");
        }

        // Check slug collision without revealing who owns it (anti-enumeration).
        var slugTaken = await dbContext.Tenants.AnyAsync(t => t.Slug == normalizedSlug, cancellationToken)
            || await dbContext.TenantSignupRequests.AnyAsync(
                r => r.DesiredSlug == normalizedSlug
                    && (r.Status == TenantSignupStatus.PendingEmailVerification
                        || r.Status == TenantSignupStatus.PendingApproval
                        || r.Status == TenantSignupStatus.Approved),
                cancellationToken);

        if (slugTaken)
        {
            throw new ConflictException($"The slug '{normalizedSlug}' is unavailable. Please choose another slug.");
        }

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);

        var signup = TenantSignupRequest.Create(
            request.CenterName,
            request.OrganizationType,
            request.ExpectedStudents,
            request.Province,
            request.Website,
            normalizedSlug,
            request.RepresentativeName,
            request.RepresentativeEmail,
            request.RepresentativePhone,
            request.Notes,
            string.IsNullOrWhiteSpace(request.TermsVersion) ? "v1.0" : request.TermsVersion,
            tokenHash,
            now,
            request.PreferredLocale);

        dbContext.TenantSignupRequests.Add(signup);
        dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
            signup.Id,
            TenantSignupStatus.PendingEmailVerification,
            TenantSignupStatus.PendingEmailVerification,
            "Signup submitted",
            changedByUserId: null,
            now));

        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? settings.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');
        var verifyLink = $"{baseUrl}/{signup.PreferredLocale}/signup/verify-email?token={rawToken}";

        var (subject, html) = TenantEmailTemplates.SignupEmailVerification(
            signup.CenterName,
            signup.RepresentativeName,
            verifyLink,
            signup.PreferredLocale);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, subject, html)),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SubmitTenantSignupResultDto(
            signup.ReferenceCode,
            "Please check your email to verify your address within 24 hours.",
            verifyLink);
    }
}

public sealed record ResendSignupVerificationCommand(
    string ReferenceCode,
    string Email,
    string? PublicBaseUrl = null) : IRequest<string>;

internal sealed class ResendSignupVerificationCommandHandler(
    IAppDbContext dbContext,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<ResendSignupVerificationCommand, string>
{
    public async Task<string> Handle(ResendSignupVerificationCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = User.NormalizeEmail(request.Email);
        var normalizedRef = request.ReferenceCode.Trim().ToUpperInvariant();
        var signup = await dbContext.TenantSignupRequests
            .SingleOrDefaultAsync(
                r => r.ReferenceCode == normalizedRef
                    && r.NormalizedEmail == normalizedEmail,
                cancellationToken);

        if (signup is null || signup.Status != TenantSignupStatus.PendingEmailVerification)
        {
            return "If a matching unverified request exists, a new verification email has been sent.";
        }

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
        signup.RefreshVerificationToken(tokenHash, now);

        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? options.Value.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');
        var verifyLink = $"{baseUrl}/{signup.PreferredLocale}/signup/verify-email?token={rawToken}";
        var (subject, html) = TenantEmailTemplates.SignupEmailVerification(
            signup.CenterName,
            signup.RepresentativeName,
            verifyLink,
            signup.PreferredLocale);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, subject, html)),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return "Verification email has been resent.";
    }
}

public sealed record VerifyTenantSignupEmailCommand(
    string Token,
    string? PublicBaseUrl = null) : IRequest<VerifyTenantSignupResultDto>;

internal sealed class VerifyTenantSignupEmailCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICacheService cache,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<VerifyTenantSignupEmailCommand, VerifyTenantSignupResultDto>
{
    public async Task<VerifyTenantSignupResultDto> Handle(
        VerifyTenantSignupEmailCommand request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(request.Token.Trim());

        var signup = await dbContext.TenantSignupRequests
            .SingleOrDefaultAsync(r => r.VerificationTokenHash == tokenHash, cancellationToken);

        if (signup is null)
        {
            throw new DomainException("Verification token is invalid.");
        }

        var fromStatus = signup.Status;
        try
        {
            signup.VerifyEmail(now);
        }
        catch (DomainException)
        {
            if (signup.Status == TenantSignupStatus.Expired)
            {
                dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
                    signup.Id, fromStatus, TenantSignupStatus.Expired, "Verification token expired", null, now));
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            throw;
        }

        dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
            signup.Id,
            fromStatus,
            TenantSignupStatus.PendingApproval,
            "Representative email verified",
            changedByUserId: null,
            now));

        var settings = options.Value;
        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? settings.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');

        if (settings.AutoApprove)
        {
            var provisioned = await ApproveTenantSignupCommandHandler.ProvisionApprovedTenantAsync(
                dbContext,
                tenantContext,
                currentUser,
                cache,
                signup,
                TenantPlanType.Trial,
                settings.TrialDays,
                maxUsers: Math.Max(50, signup.ExpectedStudents),
                maxStorageBytes: 1_073_741_824L,
                baseUrl,
                now,
                cancellationToken);

            return new VerifyTenantSignupResultDto(
                TenantSignupStatus.Approved,
                signup.ReferenceCode,
                "Email verified and your organization has been automatically approved on a Trial plan!",
                provisioned.AdminInviteLink,
                provisioned.TenantSlug);
        }

        // Notify applicant: received & awaiting review.
        var (ackSubject, ackHtml) = TenantEmailTemplates.SignupPendingApproval(
            signup.CenterName,
            signup.RepresentativeName,
            signup.ReferenceCode,
            signup.PreferredLocale);
        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, ackSubject, ackHtml)),
            now));

        // Notify SuperAdmins via Outbox email.
        List<string> superAdminEmails;
        using (tenantContext.BeginBypassScope("Lookup SuperAdmin emails for new tenant signup alert"))
        {
            superAdminEmails = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == null && u.Role == UserRole.SuperAdmin && u.IsActive)
                .Select(u => u.Email)
                .ToListAsync(cancellationToken);
        }

        var notifyTargets = superAdminEmails
            .Concat(settings.GetNotifyEmailList())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var reviewUrl = $"{baseUrl}/vi/platform/tenants";
        var (alertSubject, alertHtml) = TenantEmailTemplates.SuperAdminNewSignupAlert(
            signup.CenterName,
            signup.DesiredSlug,
            signup.RepresentativeEmail,
            signup.ReferenceCode,
            reviewUrl);

        foreach (var targetEmail in notifyTargets)
        {
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(targetEmail, alertSubject, alertHtml)),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new VerifyTenantSignupResultDto(
            TenantSignupStatus.PendingApproval,
            signup.ReferenceCode,
            $"Email verified. Your request ({signup.ReferenceCode}) is now awaiting SuperAdmin review.");
    }
}

public sealed record GetTenantSignupRequestsQuery(
    TenantSignupStatus? Status = null,
    string? Search = null) : IRequest<TenantSignupListResponseDto>;

internal sealed class GetTenantSignupRequestsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetTenantSignupRequestsQuery, TenantSignupListResponseDto>
{
    public async Task<TenantSignupListResponseDto> Handle(
        GetTenantSignupRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var pendingCount = await dbContext.TenantSignupRequests
            .CountAsync(r => r.Status == TenantSignupStatus.PendingApproval, cancellationToken);

        var query = dbContext.TenantSignupRequests.AsNoTracking();
        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER().
            query = query.Where(r =>
                r.CenterName.ToLower().Contains(term)
                || r.DesiredSlug.ToLower().Contains(term)
                || r.NormalizedEmail.Contains(term)
                || r.ReferenceCode.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var list = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Take(200)
            .ToListAsync(cancellationToken);

        // Compute duplicate warnings using targeted SQL filter + O(1) dictionary lookups (never loads entire Tenants table).
        var candidateSlugs = list.Select(r => r.DesiredSlug.ToLowerInvariant()).Distinct().ToList();
        var candidateEmails = list.Select(r => r.RepresentativeEmail.ToLowerInvariant()).Distinct().ToList();
        var candidatePhones = list.Select(r => r.RepresentativePhone.ToLowerInvariant()).Distinct().ToList();
        var candidateNames = list.Select(r => r.CenterName.ToLowerInvariant()).Distinct().ToList();

#pragma warning disable CA1304, CA1311 // EF Core translates ToLower() to SQL LOWER().
        var existingTenants = list.Count == 0
            ? []
            : await dbContext.Tenants
                .AsNoTracking()
                .Where(t => candidateSlugs.Contains(t.Slug.ToLower())
                    || (t.ContactEmail != null && candidateEmails.Contains(t.ContactEmail.ToLower()))
                    || (t.ContactPhone != null && candidatePhones.Contains(t.ContactPhone.ToLower()))
                    || candidateNames.Contains(t.Name.ToLower()))
                .Select(t => new { t.Id, t.Name, t.Slug, t.ContactEmail, t.ContactPhone })
                .ToListAsync(cancellationToken);
#pragma warning restore CA1304, CA1311

        var slugLookup = existingTenants.ToLookup(t => t.Slug, t => t.Id, StringComparer.OrdinalIgnoreCase);
        var emailLookup = existingTenants
            .Where(t => !string.IsNullOrWhiteSpace(t.ContactEmail))
            .ToLookup(t => t.ContactEmail!, t => t.Id, StringComparer.OrdinalIgnoreCase);
        var phoneLookup = existingTenants
            .Where(t => !string.IsNullOrWhiteSpace(t.ContactPhone))
            .ToLookup(t => t.ContactPhone!, t => t.Id, StringComparer.OrdinalIgnoreCase);
        var nameLookup = existingTenants.ToLookup(t => t.Name, t => t.Id, StringComparer.OrdinalIgnoreCase);

        var items = list.Select(r =>
        {
            var warnings = new List<string>();
            if (slugLookup[r.DesiredSlug].Any(id => id != r.ApprovedTenantId))
            {
                warnings.Add($"Slug '{r.DesiredSlug}' already exists on an active tenant.");
            }

            if (emailLookup[r.RepresentativeEmail].Any(id => id != r.ApprovedTenantId))
            {
                warnings.Add("Contact email matches an existing tenant.");
            }

            if (phoneLookup[r.RepresentativePhone].Any(id => id != r.ApprovedTenantId))
            {
                warnings.Add("Phone number matches an existing tenant.");
            }

            if (nameLookup[r.CenterName].Any(id => id != r.ApprovedTenantId))
            {
                warnings.Add("Similar organization name already exists.");
            }

            return new TenantSignupRequestDto(
                r.Id,
                r.ReferenceCode,
                r.CenterName,
                r.OrganizationType,
                r.ExpectedStudents,
                r.Province,
                r.Website,
                r.DesiredSlug,
                r.RepresentativeName,
                r.RepresentativeEmail,
                r.RepresentativePhone,
                r.Notes,
                r.PreferredLocale,
                r.TermsVersion,
                r.TermsAcceptedAt,
                r.Status,
                r.ApprovedTenantId,
                r.ApprovedPlanType,
                r.RejectionReason,
                r.ReviewedAt,
                r.CreatedAt,
                warnings);
        }).ToList();

        return new TenantSignupListResponseDto(pendingCount, items);
    }
}

public sealed record ApproveTenantSignupCommand(
    Guid SignupRequestId,
    TenantPlanType PlanType = TenantPlanType.Trial,
    int? TrialDays = null,
    int MaxUsers = 200,
    long MaxStorageBytes = 1_073_741_824L,
    string? PublicBaseUrl = null) : IRequest<ApproveTenantSignupResultDto>;

internal sealed class ApproveTenantSignupCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICacheService cache,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<ApproveTenantSignupCommand, ApproveTenantSignupResultDto>
{
    public async Task<ApproveTenantSignupResultDto> Handle(
        ApproveTenantSignupCommand request,
        CancellationToken cancellationToken)
    {
        var signup = await dbContext.TenantSignupRequests
            .SingleOrDefaultAsync(r => r.Id == request.SignupRequestId, cancellationToken)
            ?? throw NotFoundException.For<TenantSignupRequest>(request.SignupRequestId);

        // Idempotent: if already approved, return existing tenant info without duplicating.
        if (signup.Status == TenantSignupStatus.Approved && signup.ApprovedTenantId.HasValue)
        {
            var existingTenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleAsync(t => t.Id == signup.ApprovedTenantId.Value, cancellationToken);
            return new ApproveTenantSignupResultDto(
                existingTenant.Id,
                existingTenant.Slug,
                existingTenant.PlanType,
                existingTenant.TrialEndsAt,
                string.Empty);
        }

        var settings = options.Value;
        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? settings.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');

        return await ProvisionApprovedTenantAsync(
            dbContext,
            tenantContext,
            currentUser,
            cache,
            signup,
            request.PlanType,
            request.TrialDays ?? settings.TrialDays,
            request.MaxUsers,
            request.MaxStorageBytes,
            baseUrl,
            timeProvider.GetUtcNow(),
            cancellationToken);
    }

    internal static async Task<ApproveTenantSignupResultDto> ProvisionApprovedTenantAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ICacheService cache,
        TenantSignupRequest signup,
        TenantPlanType planType,
        int trialDays,
        int maxUsers,
        long maxStorageBytes,
        string publicBaseUrl,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (await dbContext.Tenants.AnyAsync(t => t.Slug == signup.DesiredSlug, cancellationToken))
        {
            throw new ConflictException($"Tenant slug '{signup.DesiredSlug}' has already been provisioned.");
        }

        var tenant = Tenant.Create(
            signup.CenterName,
            signup.DesiredSlug,
            signup.RepresentativeEmail,
            signup.RepresentativePhone,
            defaultLocale: signup.PreferredLocale,
            maxUsers: maxUsers,
            maxStorageBytes: maxStorageBytes);

        DateTimeOffset? trialEndsAt = planType == TenantPlanType.Trial
            ? now.AddDays(Math.Max(1, trialDays))
            : null;
        tenant.ApplyPlan(planType, trialEndsAt, maxUsers, maxStorageBytes);
        tenant.SetOrganizationMetadata(signup.OrganizationType, signup.Province, signup.Website);

        dbContext.Tenants.Add(tenant);
        signup.Approve(tenant.Id, planType, currentUser.UserId, now);

        dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
            signup.Id,
            TenantSignupStatus.PendingApproval,
            TenantSignupStatus.Approved,
            $"Approved with plan {planType}",
            currentUser.UserId,
            now));

        // Provision inside the new tenant's context in ONE atomic SaveChangesAsync transaction.
        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        try
        {
            var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
            var invitation = TenantInvitation.Create(
                signup.RepresentativeEmail,
                signup.RepresentativeName,
                UserRole.Admin,
                tokenHash,
                now,
                now.AddDays(7),
                currentUser.UserId);
            dbContext.TenantInvitations.Add(invitation);

            // Seed default starter Subject + Course for the new center.
            dbContext.Subjects.Add(Subject.Create("GEN-01", "Môn học mẫu / Starter Subject", "Ngân hàng câu hỏi khởi tạo mặc định."));
            dbContext.Courses.Add(Course.Create("START-01", "Khóa học khởi tạo / Starter Course", 0m, 12, "Khóa học mẫu khởi tạo tự động."));

            var inviteLink = TenantEmailTemplates.BuildTenantUrl(publicBaseUrl, tenant, $"accept-invite?token={rawToken}");
            var loginUrl = TenantEmailTemplates.BuildTenantUrl(publicBaseUrl, tenant, "login");
            var (subject, html) = TenantEmailTemplates.SignupApproved(tenant, signup.RepresentativeName, inviteLink, loginUrl);

            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, subject, html)),
                now));

            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email,
                "TenantSignupApproved",
                nameof(TenantSignupRequest),
                signup.Id.ToString(),
                oldValues: "{\"Status\":\"PendingApproval\"}",
                newValues: JsonSerializer.Serialize(new { TenantId = tenant.Id, tenant.Slug, PlanType = planType.ToString(), TrialEndsAt = trialEndsAt }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("This signup request was already processed concurrently by another SuperAdmin.");
            }
            catch (DbUpdateException)
            {
                throw new ConflictException($"Tenant slug '{signup.DesiredSlug}' was already created concurrently.");
            }

            return new ApproveTenantSignupResultDto(tenant.Id, tenant.Slug, tenant.PlanType, tenant.TrialEndsAt, inviteLink);
        }
        finally
        {
            tenantContext.ClearTenant();
        }
    }
}

public sealed record RejectTenantSignupCommand(
    Guid SignupRequestId,
    string Reason,
    string? PublicBaseUrl = null) : IRequest;

internal sealed class RejectTenantSignupCommandValidator : AbstractValidator<RejectTenantSignupCommand>
{
    public RejectTenantSignupCommandValidator()
    {
        RuleFor(x => x.SignupRequestId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

internal sealed class RejectTenantSignupCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<RejectTenantSignupCommand>
{
    public async Task Handle(RejectTenantSignupCommand request, CancellationToken cancellationToken)
    {
        var signup = await dbContext.TenantSignupRequests
            .SingleOrDefaultAsync(r => r.Id == request.SignupRequestId, cancellationToken)
            ?? throw NotFoundException.For<TenantSignupRequest>(request.SignupRequestId);

        var now = timeProvider.GetUtcNow();
        signup.Reject(request.Reason, currentUser.UserId, now);

        dbContext.TenantSignupStatusHistories.Add(TenantSignupStatusHistory.Create(
            signup.Id,
            TenantSignupStatus.PendingApproval,
            TenantSignupStatus.Rejected,
            request.Reason,
            currentUser.UserId,
            now));

        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? options.Value.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');
        var signupUrl = $"{baseUrl}/{signup.PreferredLocale}/signup";
        var (subject, html) = TenantEmailTemplates.SignupRejected(
            signup.CenterName,
            signup.RepresentativeName,
            request.Reason,
            signupUrl,
            signup.PreferredLocale);

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, subject, html)),
            now));

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantSignupRejected",
            nameof(TenantSignupRequest),
            signup.Id.ToString(),
            oldValues: "{\"Status\":\"PendingApproval\"}",
            newValues: JsonSerializer.Serialize(new { Status = "Rejected", request.Reason }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This signup request was already processed concurrently.");
        }
    }
}

public sealed record ResendSignupAdminInviteCommand(
    Guid SignupRequestId,
    string? PublicBaseUrl = null) : IRequest<string>;

internal sealed class ResendSignupAdminInviteCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<ResendSignupAdminInviteCommand, string>
{
    public async Task<string> Handle(ResendSignupAdminInviteCommand request, CancellationToken cancellationToken)
    {
        var signup = await dbContext.TenantSignupRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == request.SignupRequestId, cancellationToken)
            ?? throw NotFoundException.For<TenantSignupRequest>(request.SignupRequestId);

        if (signup.Status != TenantSignupStatus.Approved || !signup.ApprovedTenantId.HasValue)
        {
            throw new DomainException("Can only resend admin invitation for an approved signup request.");
        }

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == signup.ApprovedTenantId.Value, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(signup.ApprovedTenantId.Value);

        var now = timeProvider.GetUtcNow();
        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? options.Value.PublicBaseUrl.TrimEnd('/')
            : request.PublicBaseUrl.TrimEnd('/');

        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        try
        {
            var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
            dbContext.TenantInvitations.Add(TenantInvitation.Create(
                signup.RepresentativeEmail,
                signup.RepresentativeName,
                UserRole.Admin,
                tokenHash,
                now,
                now.AddDays(7),
                currentUser.UserId));

            var inviteLink = TenantEmailTemplates.BuildTenantUrl(baseUrl, tenant, $"accept-invite?token={rawToken}");
            var loginUrl = TenantEmailTemplates.BuildTenantUrl(baseUrl, tenant, "login");
            var (subject, html) = TenantEmailTemplates.SignupApproved(tenant, signup.RepresentativeName, inviteLink, loginUrl);

            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(new EmailOutboxPayload(signup.RepresentativeEmail, subject, html)),
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
            return inviteLink;
        }
        finally
        {
            tenantContext.ClearTenant();
        }
    }
}

public sealed record UpdateTenantPlanCommand(
    Guid TenantId,
    TenantPlanType PlanType,
    DateTimeOffset? TrialEndsAt,
    int MaxUsers,
    long MaxStorageBytes,
    DateTimeOffset? PlanExpiresAt = null,
    string? Reason = null) : IRequest;

internal sealed class UpdateTenantPlanCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UpdateTenantPlanCommand>
{
    public async Task Handle(UpdateTenantPlanCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var oldPlan = new
        {
            tenant.PlanType,
            tenant.TrialEndsAt,
            tenant.PlanExpiresAt,
            tenant.MaxUsers,
            tenant.MaxStorageBytes,
        };
        tenant.ApplyPlan(
            request.PlanType,
            request.TrialEndsAt,
            request.MaxUsers,
            request.MaxStorageBytes,
            request.PlanExpiresAt);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantPlanUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(oldPlan),
            newValues: JsonSerializer.Serialize(new
            {
                tenant.PlanType,
                tenant.TrialEndsAt,
                tenant.PlanExpiresAt,
                tenant.MaxUsers,
                tenant.MaxStorageBytes,
                Reason = request.Reason?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}
