using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Tenancy;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* DTOs (Metadata-only by design: never exposes exam/question/student PII)    */
/* ========================================================================== */

public sealed record PlatformTenantProfileDto(
    PlatformTenantOverviewDto Overview,
    PlatformTenantUsageDto Usage,
    PlatformTenantBillingSummaryDto Billing,
    TenantHealthScoreDto Health,
    IReadOnlyList<TenantInternalNoteDto> Notes,
    IReadOnlyList<AuditLogDto> RecentAuditLogs);

public sealed record PlatformTenantOverviewDto(
    Guid Id,
    string Name,
    string Slug,
    TenantStatus Status,
    string? OrganizationType,
    string? Province,
    string? Website,
    string? ContactEmail,
    string? ContactPhone,
    string Timezone,
    string DefaultLocale,
    TenantPlanType PlanType,
    string PlanCode,
    string PlanName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? TrialEndsAt,
    DateTimeOffset? PlanExpiresAt,
    DateTimeOffset? LockedAt,
    string? LockReason,
    DateTimeOffset? EstimatedPurgeAt,
    bool PreventAutoPurge,
    IReadOnlyList<string> Tags,
    string? CustomerSuccessOwner,
    IReadOnlyList<PlatformTenantAdminContactDto> PrimaryAdmins,
    bool AllowPlatformSupportAccess = false,
    bool LegalHold = false);

public sealed record PlatformTenantAdminContactDto(
    Guid UserId,
    string FullName,
    string Email,
    bool IsActive,
    DateTimeOffset? LastLoginAt);

public sealed record PlatformTenantMonthlyActivityDto(
    string Month,
    int ExamsCount,
    int AttemptsCount);

public sealed record PlatformTenantAiSummaryDto(
    string CurrentMonth,
    int RequestsUsed,
    int MonthlyLimit,
    long PromptTokens,
    long CompletionTokens);

public sealed record PlatformTenantUsageDto(
    int TotalUsers,
    int MaxUsers,
    int AdminCount,
    int TeacherCount,
    int StudentCount,
    int ParentCount,
    int ActiveUsers30Days,
    int TotalClasses,
    int TotalExams,
    int TotalAttempts,
    long StorageUsedBytes,
    long MaxStorageBytes,
    PlatformTenantAiSummaryDto AiUsage,
    IReadOnlyList<PlatformTenantMonthlyActivityDto> MonthlyActivity);

public sealed record PlatformTenantBillingSummaryDto(
    decimal TotalPaidVnd,
    decimal OutstandingBalanceVnd,
    int PendingInvoicesCount,
    IReadOnlyList<PlatformSubscriptionInvoiceDto> Invoices);

public sealed record TenantInternalNoteDto(
    Guid Id,
    Guid TenantId,
    string Content,
    string AuthorEmail,
    DateTimeOffset CreatedAt);

public sealed record PlatformUserLookupMatchDto(
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    TenantStatus TenantStatus,
    UserRole Role,
    bool IsActive);

public sealed record PlatformBulkOperationResultDto(
    int RequestedCount,
    int SucceededCount,
    IReadOnlyList<string> Warnings);

/* ========================================================================== */
/* 1. GET /platform/tenants/{id} - Tenant 360 Metadata Profile                */
/* ========================================================================== */

public sealed record GetPlatformTenantProfileQuery(Guid TenantId) : IRequest<PlatformTenantProfileDto>;

internal sealed class GetPlatformTenantProfileQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformTenantProfileQuery, PlatformTenantProfileDto>
{
    public async Task<PlatformTenantProfileDto> Handle(
        GetPlatformTenantProfileQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var thirtyDaysAgo = now.AddDays(-30);
        var currentMonth = now.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var sixMonthsStart = monthStart.AddMonths(-5);

        using (tenantContext.BeginBypassScope("SuperAdmin inspecting tenant 360 metadata profile (no business content)"))
        {
            var tenant = await dbContext.Tenants
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
                ?? throw NotFoundException.For<Tenant>(request.TenantId);

            Plan? plan = null;
            if (tenant.PlanId.HasValue)
            {
                plan = await dbContext.Plans
                    .AsNoTracking()
                    .SingleOrDefaultAsync(p => p.Id == tenant.PlanId.Value, cancellationToken);
            }

            plan ??= await dbContext.Plans
                .AsNoTracking()
                .Where(p => p.PlanType == tenant.PlanType && p.IsActive)
                .OrderBy(p => p.DisplayOrder)
                .FirstOrDefaultAsync(cancellationToken);

            var planCode = plan?.Code ?? (tenant.PlanType switch
            {
                TenantPlanType.Trial => "free",
                TenantPlanType.Enterprise => "max",
                _ => "pro",
            });
            var planName = plan?.Name ?? tenant.PlanType.ToString();

            var roleCounts = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenant.Id)
                .GroupBy(u => u.Role)
                .Select(g => new { Role = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Role, x => x.Count, cancellationToken);

            var totalUsers = roleCounts.Values.Sum();
            var activeUsers30d = await dbContext.Users
                .AsNoTracking()
                .CountAsync(u => u.TenantId == tenant.Id && u.LastLoginAt != null && u.LastLoginAt >= thirtyDaysAgo, cancellationToken);

            var primaryAdmins = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenant.Id && u.Role == UserRole.Admin)
                .OrderByDescending(u => u.IsActive)
                .ThenBy(u => u.CreatedAt)
                .Take(10)
                .Select(u => new PlatformTenantAdminContactDto(
                    u.Id,
                    u.FullName,
                    u.Email,
                    u.IsActive,
                    u.LastLoginAt))
                .ToListAsync(cancellationToken);

            var totalClasses = await dbContext.ClassGroups
                .AsNoTracking()
                .CountAsync(c => c.TenantId == tenant.Id, cancellationToken);

            var totalExams = await dbContext.Exams
                .AsNoTracking()
                .CountAsync(e => e.TenantId == tenant.Id, cancellationToken);

            var totalAttempts = await dbContext.ExamAttempts
                .AsNoTracking()
                .CountAsync(a => a.TenantId == tenant.Id, cancellationToken);

            var exams30d = await dbContext.Exams
                .AsNoTracking()
                .CountAsync(e => e.TenantId == tenant.Id && e.CreatedAt >= thirtyDaysAgo, cancellationToken);

            var attempts30d = await dbContext.ExamAttempts
                .AsNoTracking()
                .CountAsync(a => a.TenantId == tenant.Id && a.StartedAt >= thirtyDaysAgo, cancellationToken);

            var recentExamDates = await dbContext.Exams
                .AsNoTracking()
                .Where(e => e.TenantId == tenant.Id && e.CreatedAt >= sixMonthsStart)
                .Select(e => e.CreatedAt)
                .ToListAsync(cancellationToken);

            var recentAttemptDates = await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => a.TenantId == tenant.Id && a.StartedAt >= sixMonthsStart)
                .Select(a => a.StartedAt)
                .ToListAsync(cancellationToken);

            var monthlyActivity = new List<PlatformTenantMonthlyActivityDto>(6);
            for (var i = 0; i < 6; i++)
            {
                var mStart = sixMonthsStart.AddMonths(i);
                var mEnd = mStart.AddMonths(1);
                var label = mStart.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                monthlyActivity.Add(new PlatformTenantMonthlyActivityDto(
                    label,
                    recentExamDates.Count(d => d >= mStart && d < mEnd),
                    recentAttemptDates.Count(d => d >= mStart && d < mEnd)));
            }

            var aiRows = await dbContext.TenantAiUsages
                .AsNoTracking()
                .Where(x => x.TenantId == tenant.Id && x.YearMonth == currentMonth && x.Succeeded)
                .Select(x => new { x.PromptTokens, x.CompletionTokens })
                .ToListAsync(cancellationToken);

            var aiSummary = new PlatformTenantAiSummaryDto(
                CurrentMonth: currentMonth,
                RequestsUsed: aiRows.Count,
                MonthlyLimit: plan?.AiMonthlyRequests ?? 0,
                PromptTokens: aiRows.Sum(x => (long)x.PromptTokens),
                CompletionTokens: aiRows.Sum(x => (long)x.CompletionTokens));

            var invoiceEntities = await dbContext.PlatformSubscriptionInvoices
                .AsNoTracking()
                .Where(i => i.TenantId == tenant.Id)
                .OrderByDescending(i => i.CreatedAt)
                .Take(30)
                .ToListAsync(cancellationToken);

            var invoices = invoiceEntities
                .Select(i => PlatformBillingMapping.ToDto(i, tenant.Name, tenant.Slug))
                .ToList();

            var totalPaidVnd = invoiceEntities
                .Where(i => i.Status == PlatformInvoiceStatus.Paid)
                .Sum(i => i.PaidAmountVnd);
            var pendingInvoices = invoiceEntities
                .Where(i => i.Status is PlatformInvoiceStatus.Pending or PlatformInvoiceStatus.PartiallyPaid)
                .ToList();
            var outstandingVnd = pendingInvoices.Sum(i => i.RemainingAmountVnd);

            var health = PlatformMetricsCalculator.ComputeTenantHealthScore(
                tenant.Status,
                totalUsers,
                activeUsers30d,
                exams30d,
                attempts30d,
                hasPendingOverdueInvoice: pendingInvoices.Count > 0);

            var notes = await dbContext.TenantInternalNotes
                .AsNoTracking()
                .Where(n => n.TenantId == tenant.Id)
                .OrderByDescending(n => n.CreatedAt)
                .Take(30)
                .Select(n => new TenantInternalNoteDto(n.Id, n.TenantId, n.Content, n.AuthorEmail, n.CreatedAt))
                .ToListAsync(cancellationToken);

            var tenantIdStr = tenant.Id.ToString();
            var recentAuditLogs = await dbContext.AuditLogs
                .AsNoTracking()
                .Where(a => a.TenantId == tenant.Id || (a.EntityName == nameof(Tenant) && a.EntityId == tenantIdStr))
                .OrderByDescending(a => a.OccurredAt)
                .Take(25)
                .Select(a => new AuditLogDto(
                    a.Id,
                    a.UserId,
                    a.UserEmail,
                    a.Action,
                    a.EntityName,
                    a.EntityId,
                    a.OldValues,
                    a.NewValues,
                    a.IpAddress,
                    a.TraceId,
                    a.OccurredAt))
                .ToListAsync(cancellationToken);

            var estimatedPurgeAt = tenant.Status == TenantStatus.Locked && tenant.LockedAt.HasValue && !tenant.PreventAutoPurge
                ? tenant.LockedAt.Value.AddDays(30)
                : (DateTimeOffset?)null;

            return new PlatformTenantProfileDto(
                new PlatformTenantOverviewDto(
                    tenant.Id,
                    tenant.Name,
                    tenant.Slug,
                    tenant.Status,
                    tenant.OrganizationType,
                    tenant.Province,
                    tenant.Website,
                    tenant.ContactEmail,
                    tenant.ContactPhone,
                    tenant.Timezone,
                    tenant.DefaultLocale,
                    tenant.PlanType,
                    planCode,
                    planName,
                    tenant.CreatedAt,
                    tenant.TrialEndsAt,
                    tenant.PlanExpiresAt,
                    tenant.LockedAt,
                    tenant.LockReason,
                    estimatedPurgeAt,
                    tenant.PreventAutoPurge,
                    tenant.GetInternalTags(),
                    tenant.CustomerSuccessOwner,
                    primaryAdmins,
                    tenant.AllowPlatformSupportAccess,
                    tenant.LegalHold),
                new PlatformTenantUsageDto(
                    totalUsers,
                    tenant.MaxUsers,
                    roleCounts.GetValueOrDefault(UserRole.Admin),
                    roleCounts.GetValueOrDefault(UserRole.Teacher),
                    roleCounts.GetValueOrDefault(UserRole.Student),
                    roleCounts.GetValueOrDefault(UserRole.Parent),
                    activeUsers30d,
                    totalClasses,
                    totalExams,
                    totalAttempts,
                    tenant.StorageUsedBytes,
                    tenant.MaxStorageBytes,
                    aiSummary,
                    monthlyActivity),
                new PlatformTenantBillingSummaryDto(
                    totalPaidVnd,
                    outstandingVnd,
                    pendingInvoices.Count,
                    invoices),
                health,
                notes,
                recentAuditLogs);
        }
    }
}

/* ========================================================================== */
/* 2. CRM Metadata & Internal Notes                                           */
/* ========================================================================== */

public sealed record UpdateTenantCrmMetadataCommand(
    Guid TenantId,
    IReadOnlyList<string>? Tags,
    string? CustomerSuccessOwner) : IRequest;

internal sealed class UpdateTenantCrmMetadataCommandValidator : AbstractValidator<UpdateTenantCrmMetadataCommand>
{
    public UpdateTenantCrmMetadataCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.CustomerSuccessOwner).MaximumLength(200);
    }
}

internal sealed class UpdateTenantCrmMetadataCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateTenantCrmMetadataCommand>
{
    public async Task Handle(UpdateTenantCrmMetadataCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var oldValues = new { tenant.InternalTagsCsv, tenant.CustomerSuccessOwner };
        tenant.UpdateCrmMetadata(request.Tags, request.CustomerSuccessOwner);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantCrmMetadataUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(oldValues),
            newValues: JsonSerializer.Serialize(new { tenant.InternalTagsCsv, tenant.CustomerSuccessOwner }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AddTenantInternalNoteCommand(Guid TenantId, string Content) : IRequest<TenantInternalNoteDto>;

internal sealed class AddTenantInternalNoteCommandValidator : AbstractValidator<AddTenantInternalNoteCommand>
{
    public AddTenantInternalNoteCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

internal sealed class AddTenantInternalNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AddTenantInternalNoteCommand, TenantInternalNoteDto>
{
    public async Task<TenantInternalNoteDto> Handle(AddTenantInternalNoteCommand request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Tenants.AnyAsync(t => t.Id == request.TenantId, cancellationToken);
        if (!exists)
        {
            throw NotFoundException.For<Tenant>(request.TenantId);
        }

        var now = timeProvider.GetUtcNow();
        var note = TenantInternalNote.Create(
            request.TenantId,
            request.Content,
            currentUser.UserId,
            currentUser.Email ?? "superadmin",
            now);

        dbContext.TenantInternalNotes.Add(note);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantInternalNoteAdded",
            nameof(Tenant),
            request.TenantId.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { NoteId = note.Id }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new TenantInternalNoteDto(note.Id, note.TenantId, note.Content, note.AuthorEmail, note.CreatedAt);
    }
}

public sealed record DeleteTenantInternalNoteCommand(Guid TenantId, Guid NoteId) : IRequest;

internal sealed class DeleteTenantInternalNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<DeleteTenantInternalNoteCommand>
{
    public async Task Handle(DeleteTenantInternalNoteCommand request, CancellationToken cancellationToken)
    {
        var note = await dbContext.TenantInternalNotes
            .SingleOrDefaultAsync(n => n.Id == request.NoteId && n.TenantId == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<TenantInternalNote>(request.NoteId);

        dbContext.TenantInternalNotes.Remove(note);
        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantInternalNoteDeleted",
            nameof(Tenant),
            request.TenantId.ToString(),
            oldValues: JsonSerializer.Serialize(new { NoteId = note.Id }),
            newValues: null,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/* ========================================================================== */
/* 3. Notify Tenant Admins & Re-Invite Admin                                  */
/* ========================================================================== */

public sealed record NotifyTenantAdminsCommand(
    Guid TenantId,
    string Subject,
    string Message) : IRequest<int>;

internal sealed class NotifyTenantAdminsCommandValidator : AbstractValidator<NotifyTenantAdminsCommand>
{
    public NotifyTenantAdminsCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}

internal sealed class NotifyTenantAdminsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<NotifyTenantAdminsCommand, int>
{
    public async Task<int> Handle(NotifyTenantAdminsCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var safeSubject = request.Subject.Trim();
        var plainMessage = request.Message.Trim();
        var safeBody = System.Net.WebUtility.HtmlEncode(plainMessage).Replace("\n", "<br/>", StringComparison.Ordinal);

        int recipientCount;
        using (tenantContext.BeginBypassScope("SuperAdmin delivering in-app bell notification and email notice to Center Admins"))
        {
            var adminUsers = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenant.Id && u.Role == UserRole.Admin && u.IsActive)
                .Select(u => new { u.Id, u.Email })
                .ToListAsync(cancellationToken);

            foreach (var admin in adminUsers)
            {
                dbContext.Notifications.Add(Notification.CreateForTenant(
                    tenant.Id,
                    admin.Id,
                    NotificationType.System,
                    safeSubject,
                    plainMessage,
                    now,
                    linkUrl: "/admin"));
            }

            var recipients = adminUsers.Select(a => a.Email).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (recipients.Count == 0 && !string.IsNullOrWhiteSpace(tenant.ContactEmail))
            {
                recipients.Add(tenant.ContactEmail);
            }

            foreach (var email in recipients)
            {
                var payload = new EmailOutboxPayload(
                    email,
                    $"[{tenant.Name}] {safeSubject}",
                    $"<p>Xin chào Quản trị viên trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>,</p>" +
                    $"<p>{safeBody}</p>" +
                    "<p><em>Thông báo này được gửi từ bộ phận Vận hành Nền tảng VinaExam.</em></p>");

                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(payload),
                    now));
            }

            recipientCount = Math.Max(adminUsers.Count, recipients.Count);

            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email,
                "TenantAdminsNotified",
                nameof(Tenant),
                tenant.Id.ToString(),
                oldValues: null,
                newValues: JsonSerializer.Serialize(new
                {
                    Subject = safeSubject,
                    InAppCount = adminUsers.Count,
                    EmailCount = recipients.Count,
                }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return recipientCount;
    }
}

public sealed record ReinviteTenantAdminCommand(
    Guid TenantId,
    string Email,
    string? FullName = null,
    string? PublicBaseUrl = null) : IRequest<string>;

internal sealed class ReinviteTenantAdminCommandValidator : AbstractValidator<ReinviteTenantAdminCommand>
{
    public ReinviteTenantAdminCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).MaximumLength(150);
    }
}

internal sealed class ReinviteTenantAdminCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ReinviteTenantAdminCommand, string>
{
    public async Task<string> Handle(ReinviteTenantAdminCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
        var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
            ? "http://localhost:5173"
            : request.PublicBaseUrl.TrimEnd('/');
        var inviteLink = $"{baseUrl}/t/{tenant.Slug}/{tenant.DefaultLocale}/accept-invite?token={rawToken}";

        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        try
        {
            var invitation = TenantInvitation.Create(
                request.Email.Trim(),
                string.IsNullOrWhiteSpace(request.FullName) ? $"{tenant.Name} Admin" : request.FullName.Trim(),
                UserRole.Admin,
                tokenHash,
                now,
                now.AddDays(7),
                currentUser.UserId);

            dbContext.TenantInvitations.Add(invitation);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tenantContext.ClearTenant();
        }

        var emailPayload = new EmailOutboxPayload(
            request.Email.Trim(),
            $"[{tenant.Name}] Lời mời quản trị viên / Admin Invitation",
            $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(request.FullName ?? request.Email)},</p>" +
            $"<p>Bạn được mời làm Quản trị viên cho trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>.</p>" +
            $"<p>Nhấn vào liên kết sau để kích hoạt tài khoản (có hiệu lực 7 ngày):</p>" +
            $"<p><a href=\"{inviteLink}\">{inviteLink}</a></p>");

        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(emailPayload),
            now));

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantAdminReinvited",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { Email = request.Email.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return inviteLink;
    }
}

/* ========================================================================== */
/* 4. Bulk Tenant Operations (Extend Trial, Tag, Notify)                      */
/* ========================================================================== */

public sealed record BulkExtendTrialCommand(
    IReadOnlyList<Guid> TenantIds,
    int AdditionalDays,
    string? Reason = null) : IRequest<PlatformBulkOperationResultDto>;

internal sealed class BulkExtendTrialCommandValidator : AbstractValidator<BulkExtendTrialCommand>
{
    public BulkExtendTrialCommandValidator()
    {
        RuleFor(x => x.TenantIds).NotEmpty().Must(ids => ids.Count <= 50).WithMessage("Maximum 50 tenants per batch.");
        RuleFor(x => x.AdditionalDays).InclusiveBetween(1, 90);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class BulkExtendTrialCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<BulkExtendTrialCommand, PlatformBulkOperationResultDto>
{
    public async Task<PlatformBulkOperationResultDto> Handle(
        BulkExtendTrialCommand request,
        CancellationToken cancellationToken)
    {
        var ids = request.TenantIds.Distinct().ToList();
        var tenants = await dbContext.Tenants
            .Where(t => ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var warnings = new List<string>();
        var succeeded = 0;

        foreach (var tenant in tenants)
        {
            if (tenant.Status == TenantStatus.Suspended)
            {
                warnings.Add($"{tenant.Slug}: skipped (Suspended)");
                continue;
            }

            tenant.ExtendTrial(request.AdditionalDays, now);
            cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
            succeeded++;
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantsBulkTrialExtended",
            nameof(Tenant),
            "bulk",
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                RequestedCount = ids.Count,
                SucceededCount = succeeded,
                request.AdditionalDays,
                Reason = request.Reason?.Trim(),
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new PlatformBulkOperationResultDto(ids.Count, succeeded, warnings);
    }
}

public sealed record BulkTagTenantsCommand(
    IReadOnlyList<Guid> TenantIds,
    string Tag) : IRequest<PlatformBulkOperationResultDto>;

internal sealed class BulkTagTenantsCommandValidator : AbstractValidator<BulkTagTenantsCommand>
{
    public BulkTagTenantsCommandValidator()
    {
        RuleFor(x => x.TenantIds).NotEmpty().Must(ids => ids.Count <= 50).WithMessage("Maximum 50 tenants per batch.");
        RuleFor(x => x.Tag).NotEmpty().MaximumLength(40);
    }
}

internal sealed class BulkTagTenantsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BulkTagTenantsCommand, PlatformBulkOperationResultDto>
{
    public async Task<PlatformBulkOperationResultDto> Handle(
        BulkTagTenantsCommand request,
        CancellationToken cancellationToken)
    {
        var ids = request.TenantIds.Distinct().ToList();
        var tenants = await dbContext.Tenants
            .Where(t => ids.Contains(t.Id))
            .ToListAsync(cancellationToken);

        foreach (var tenant in tenants)
        {
            tenant.AddInternalTag(request.Tag);
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantsBulkTagged",
            nameof(Tenant),
            "bulk",
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { Count = tenants.Count, Tag = request.Tag.Trim().ToLowerInvariant() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new PlatformBulkOperationResultDto(ids.Count, tenants.Count, []);
    }
}

public sealed record BulkNotifyTenantsCommand(
    IReadOnlyList<Guid> TenantIds,
    string Subject,
    string Message) : IRequest<PlatformBulkOperationResultDto>;

internal sealed class BulkNotifyTenantsCommandValidator : AbstractValidator<BulkNotifyTenantsCommand>
{
    public BulkNotifyTenantsCommandValidator()
    {
        RuleFor(x => x.TenantIds).NotEmpty().Must(ids => ids.Count <= 50).WithMessage("Maximum 50 tenants per batch.");
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Message).NotEmpty().MaximumLength(4000);
    }
}

internal sealed class BulkNotifyTenantsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BulkNotifyTenantsCommand, PlatformBulkOperationResultDto>
{
    public async Task<PlatformBulkOperationResultDto> Handle(
        BulkNotifyTenantsCommand request,
        CancellationToken cancellationToken)
    {
        var ids = request.TenantIds.Distinct().ToList();
        var tenants = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => ids.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.Slug, t.ContactEmail })
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var safeSubject = request.Subject.Trim();
        var plainMessage = request.Message.Trim();
        var safeBody = System.Net.WebUtility.HtmlEncode(plainMessage).Replace("\n", "<br/>", StringComparison.Ordinal);
        var notifiedTenants = 0;
        var warnings = new List<string>();

        using (tenantContext.BeginBypassScope("SuperAdmin delivering bulk in-app bell notifications and emails to Center Admins"))
        {
            var adminRows = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId != null && ids.Contains(u.TenantId.Value) && u.Role == UserRole.Admin && u.IsActive)
                .Select(u => new { TenantId = u.TenantId!.Value, u.Id, u.Email })
                .ToListAsync(cancellationToken);

            var adminsByTenant = adminRows
                .GroupBy(x => x.TenantId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var tenant in tenants)
            {
                var admins = adminsByTenant.GetValueOrDefault(tenant.Id) ?? [];
                foreach (var admin in admins)
                {
                    dbContext.Notifications.Add(Notification.CreateForTenant(
                        tenant.Id,
                        admin.Id,
                        NotificationType.System,
                        safeSubject,
                        plainMessage,
                        now,
                        linkUrl: "/admin"));
                }

                var emails = admins.Select(a => a.Email).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (emails.Count == 0 && !string.IsNullOrWhiteSpace(tenant.ContactEmail))
                {
                    emails = [tenant.ContactEmail];
                }

                if (emails.Count == 0 && admins.Count == 0)
                {
                    warnings.Add($"{tenant.Slug}: no admin or contact email");
                    continue;
                }

                foreach (var email in emails)
                {
                    var payload = new EmailOutboxPayload(
                        email,
                        $"[{tenant.Name}] {safeSubject}",
                        $"<p>Xin chào Quản trị viên trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>,</p>" +
                        $"<p>{safeBody}</p>");
                    dbContext.OutboxMessages.Add(OutboxMessage.Create(
                        EmailOutboxPayload.OutboxType,
                        JsonSerializer.Serialize(payload),
                        now));
                }

                notifiedTenants++;
            }

            dbContext.AuditLogs.Add(AuditLog.Create(
                currentUser.UserId,
                currentUser.Email,
                "TenantsBulkNotified",
                nameof(Tenant),
                "bulk",
                oldValues: null,
                newValues: JsonSerializer.Serialize(new { RequestedCount = ids.Count, NotifiedTenants = notifiedTenants, Subject = safeSubject }),
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return new PlatformBulkOperationResultDto(ids.Count, notifiedTenants, warnings);
    }
}

/* ========================================================================== */
/* 5. Cross-Tenant Email Lookup (Privacy-by-design: Tenant + Role ONLY)       */
/* ========================================================================== */

public sealed record LookupPlatformUserByEmailQuery(string Email) : IRequest<IReadOnlyList<PlatformUserLookupMatchDto>>;

internal sealed class LookupPlatformUserByEmailQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<LookupPlatformUserByEmailQuery, IReadOnlyList<PlatformUserLookupMatchDto>>
{
    public async Task<IReadOnlyList<PlatformUserLookupMatchDto>> Handle(
        LookupPlatformUserByEmailQuery request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return [];
        }

        var normalized = request.Email.Trim().ToUpperInvariant();
        using (tenantContext.BeginBypassScope("SuperAdmin cross-tenant user email lookup (returns tenant name and role only; no user profile PII)"))
        {
            var matches = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.NormalizedEmail == normalized && u.TenantId != null)
                .Join(
                    dbContext.Tenants.AsNoTracking(),
                    u => u.TenantId!.Value,
                    t => t.Id,
                    (u, t) => new PlatformUserLookupMatchDto(
                        t.Id,
                        t.Name,
                        t.Slug,
                        t.Status,
                        u.Role,
                        u.IsActive))
                .ToListAsync(cancellationToken);

            return matches;
        }
    }
}
