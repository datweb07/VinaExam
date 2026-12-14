using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

public sealed record PlatformTenantSummaryDto(
    Guid Id,
    string Name,
    string Slug,
    TenantStatus Status,
    string? ContactEmail,
    string? ContactPhone,
    string Timezone,
    string DefaultLocale,
    int MaxUsers,
    long MaxStorageBytes,
    long StorageUsedBytes,
    int UserCount,
    int ExamCount,
    DateTimeOffset CreatedAt,
    TenantPlanType PlanType = TenantPlanType.Standard,
    DateTimeOffset? TrialEndsAt = null,
    string PlanCode = "pro",
    string PlanName = "Pro",
    DateTimeOffset? PlanExpiresAt = null,
    bool PreventAutoPurge = false,
    DateTimeOffset? LockedAt = null,
    string? LockReason = null,
    DateTimeOffset? LastActivityAt = null,
    IReadOnlyList<string>? Tags = null,
    string? CustomerSuccessOwner = null);

public sealed record CreateTenantResultDto(
    PlatformTenantSummaryDto Tenant,
    string? InitialAdminInviteLink);

public sealed record GetPlatformTenantsQuery(
    string? Search = null,
    TenantStatus? Status = null,
    string? PlanCode = null,
    bool ExpiringSoon = false,
    bool NearLimit = false,
    string? SortBy = null,
    bool SortDesc = false) : IRequest<IReadOnlyList<PlatformTenantSummaryDto>>;

internal sealed class GetPlatformTenantsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformTenantsQuery, IReadOnlyList<PlatformTenantSummaryDto>>
{
    public async Task<IReadOnlyList<PlatformTenantSummaryDto>> Handle(
        GetPlatformTenantsQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        using (tenantContext.BeginBypassScope("SuperAdmin listing all tenants with aggregate metadata counts"))
        {
            var tenants = await dbContext.Tenants
                .AsNoTracking()
                .OrderBy(t => t.CreatedAt)
                .ToListAsync(cancellationToken);

            var userStats = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId != null)
                .GroupBy(u => u.TenantId!.Value)
                .Select(g => new
                {
                    TenantId = g.Key,
                    Count = g.Count(),
                    LastLoginAt = g.Max(u => u.LastLoginAt),
                })
                .ToDictionaryAsync(x => x.TenantId, cancellationToken);

            var examCounts = await dbContext.Exams
                .AsNoTracking()
                .GroupBy(e => e.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

            var plansById = await dbContext.Plans
                .AsNoTracking()
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            IEnumerable<PlatformTenantSummaryDto> items = tenants.Select(t =>
            {
                Plan? matchedPlan = null;
                if (t.PlanId.HasValue)
                {
                    plansById.TryGetValue(t.PlanId.Value, out matchedPlan);
                }

                var planCode = matchedPlan?.Code ?? (t.PlanType switch
                {
                    TenantPlanType.Trial => "free",
                    TenantPlanType.Enterprise => "max",
                    _ => "pro",
                });
                var planName = matchedPlan?.Name ?? (t.PlanType switch
                {
                    TenantPlanType.Trial => "Free",
                    TenantPlanType.Enterprise => "Max",
                    _ => "Pro",
                });

                userStats.TryGetValue(t.Id, out var stat);

                return new PlatformTenantSummaryDto(
                    t.Id,
                    t.Name,
                    t.Slug,
                    t.Status,
                    t.ContactEmail,
                    t.ContactPhone,
                    t.Timezone,
                    t.DefaultLocale,
                    t.MaxUsers,
                    t.MaxStorageBytes,
                    t.StorageUsedBytes,
                    stat?.Count ?? 0,
                    examCounts.GetValueOrDefault(t.Id),
                    t.CreatedAt,
                    t.PlanType,
                    t.TrialEndsAt,
                    planCode,
                    planName,
                    t.PlanExpiresAt,
                    t.PreventAutoPurge,
                    t.LockedAt,
                    t.LockReason,
                    stat?.LastLoginAt,
                    t.GetInternalTags(),
                    t.CustomerSuccessOwner);
            });

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var needle = request.Search.Trim();
                items = items.Where(t =>
                    t.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || t.Slug.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (t.ContactEmail?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (request.Status.HasValue)
            {
                items = items.Where(t => t.Status == request.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(request.PlanCode))
            {
                var code = request.PlanCode.Trim();
                items = items.Where(t => string.Equals(t.PlanCode, code, StringComparison.OrdinalIgnoreCase));
            }

            if (request.ExpiringSoon)
            {
                var horizon = now.AddDays(7);
                items = items.Where(t =>
                {
                    var expiry = t.PlanType == TenantPlanType.Trial ? t.TrialEndsAt : t.PlanExpiresAt;
                    return expiry.HasValue && expiry.Value <= horizon;
                });
            }

            if (request.NearLimit)
            {
                items = items.Where(t =>
                    (t.MaxUsers > 0 && (double)t.UserCount / t.MaxUsers >= 0.8d)
                    || (t.MaxStorageBytes > 0 && (double)t.StorageUsedBytes / t.MaxStorageBytes >= 0.8d));
            }

            items = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
            {
                ("NAME", false) => items.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
                ("NAME", true) => items.OrderByDescending(t => t.Name, StringComparer.OrdinalIgnoreCase),
                ("STATUS", false) => items.OrderBy(t => t.Status).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
                ("STATUS", true) => items.OrderByDescending(t => t.Status).ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
                ("USERS", false) => items.OrderBy(t => t.UserCount),
                ("USERS", true) => items.OrderByDescending(t => t.UserCount),
                ("STORAGE", false) => items.OrderBy(t => t.StorageUsedBytes),
                ("STORAGE", true) => items.OrderByDescending(t => t.StorageUsedBytes),
                ("EXPIRESAT", false) => items.OrderBy(t => (t.PlanType == TenantPlanType.Trial ? t.TrialEndsAt : t.PlanExpiresAt) ?? DateTimeOffset.MaxValue),
                ("EXPIRESAT", true) => items.OrderByDescending(t => (t.PlanType == TenantPlanType.Trial ? t.TrialEndsAt : t.PlanExpiresAt) ?? DateTimeOffset.MinValue),
                ("LASTACTIVITYAT", false) => items.OrderBy(t => t.LastActivityAt ?? DateTimeOffset.MinValue),
                ("LASTACTIVITYAT", true) => items.OrderByDescending(t => t.LastActivityAt ?? DateTimeOffset.MinValue),
                ("CREATEDAT", true) => items.OrderByDescending(t => t.CreatedAt),
                _ => items.OrderBy(t => t.CreatedAt),
            };

            return items.ToList();
        }
    }
}

public sealed record CreateTenantCommand(
    string Name,
    string Slug,
    string? ContactEmail,
    string? ContactPhone,
    string Timezone = "Asia/Ho_Chi_Minh",
    string DefaultLocale = "vi",
    int MaxUsers = 500,
    long MaxStorageBytes = 1_073_741_824L,
    string? InitialAdminEmail = null,
    string? InitialAdminName = null,
    string? PublicBaseUrl = null) : IRequest<CreateTenantResultDto>;

internal sealed class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug).NotEmpty().MinimumLength(2).MaximumLength(64);
        RuleFor(x => x.MaxUsers).GreaterThan(0);
        RuleFor(x => x.MaxStorageBytes).GreaterThan(0);
        When(x => !string.IsNullOrWhiteSpace(x.InitialAdminEmail), () =>
            RuleFor(x => x.InitialAdminEmail!).EmailAddress().MaximumLength(256));
    }
}

internal sealed class CreateTenantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<CreateTenantCommand, CreateTenantResultDto>
{
    public async Task<CreateTenantResultDto> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        var normalizedSlug = Tenant.NormalizeSlug(request.Slug);
        if (normalizedSlug is "platform" or "api" or "www" or "admin")
        {
            throw new DomainException($"Slug '{normalizedSlug}' is reserved.");
        }

        if (await dbContext.Tenants.AnyAsync(t => t.Slug == normalizedSlug, cancellationToken))
        {
            throw new ConflictException($"Organization with slug '{normalizedSlug}' already exists.");
        }

        var now = timeProvider.GetUtcNow();
        var tenant = Tenant.Create(
            request.Name,
            normalizedSlug,
            request.ContactEmail,
            request.ContactPhone,
            request.Timezone,
            request.DefaultLocale,
            request.MaxUsers,
            request.MaxStorageBytes);

        dbContext.Tenants.Add(tenant);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantCreated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { tenant.Name, tenant.Slug, tenant.MaxUsers, tenant.MaxStorageBytes }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);

        string? inviteLink = null;
        if (!string.IsNullOrWhiteSpace(request.InitialAdminEmail))
        {
            tenantContext.SetTenant(tenant.Id, tenant.Slug);
            try
            {
                var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
                var tokenHash = ForgotPasswordCommandHandler.ComputeSha256(rawToken);
                var invitation = TenantInvitation.Create(
                    request.InitialAdminEmail,
                    request.InitialAdminName ?? $"{tenant.Name} Admin",
                    UserRole.Admin,
                    tokenHash,
                    now,
                    now.AddDays(7),
                    currentUser.UserId);

                dbContext.TenantInvitations.Add(invitation);

                var baseUrl = string.IsNullOrWhiteSpace(request.PublicBaseUrl)
                    ? "http://localhost:5173"
                    : request.PublicBaseUrl.TrimEnd('/');
                inviteLink = $"{baseUrl}/t/{tenant.Slug}/{tenant.DefaultLocale}/accept-invite?token={rawToken}";

                var emailPayload = new EmailOutboxPayload(
                    invitation.Email,
                    $"[{tenant.Name}] Lời mời quản trị viên / Admin Invitation",
                    $"<p>Xin chào {System.Net.WebUtility.HtmlEncode(invitation.FullName ?? invitation.Email)},</p>" +
                    $"<p>Bạn được mời làm Quản trị viên cho trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>.</p>" +
                    $"<p>Nhấn vào liên kết sau để đặt mật khẩu và kích hoạt tài khoản (có hiệu lực 7 ngày):</p>" +
                    $"<p><a href=\"{inviteLink}\">{inviteLink}</a></p>");

                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(emailPayload),
                    now));

                await dbContext.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                tenantContext.ClearTenant();
            }
        }

        return new CreateTenantResultDto(
            new PlatformTenantSummaryDto(
                tenant.Id,
                tenant.Name,
                tenant.Slug,
                tenant.Status,
                tenant.ContactEmail,
                tenant.ContactPhone,
                tenant.Timezone,
                tenant.DefaultLocale,
                tenant.MaxUsers,
                tenant.MaxStorageBytes,
                tenant.StorageUsedBytes,
                0,
                0,
                tenant.CreatedAt),
            inviteLink);
    }
}

public sealed record SuspendTenantCommand(
    Guid TenantId,
    string? Reason = null,
    bool NotifyAdmins = false) : IRequest;

internal sealed class SuspendTenantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<SuspendTenantCommand>
{
    public async Task Handle(SuspendTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        if (tenant.Status == TenantStatus.Suspended)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var oldStatus = tenant.Status.ToString();
        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Platform action"
            : request.Reason.Trim();
        tenant.Suspend();

        // Revoke all active refresh tokens belonging to this tenant immediately in a single SQL UPDATE.
        var revokeReason = $"Tenant suspended: {normalizedReason}";
        List<string> adminEmails = [];
        using (tenantContext.BeginBypassScope("Revoke all active refresh tokens and resolve admin contacts on tenant suspension"))
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.TenantId == tenant.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(rt => rt.RevokedAt, now)
                        .SetProperty(rt => rt.RevokedByIp, currentUser.IpAddress)
                        .SetProperty(rt => rt.RevokedReason, revokeReason),
                    cancellationToken);

            if (request.NotifyAdmins)
            {
                adminEmails = await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.TenantId == tenant.Id && u.Role == UserRole.Admin && u.IsActive)
                    .Select(u => u.Email)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            }
        }

        if (request.NotifyAdmins)
        {
            if (adminEmails.Count == 0 && !string.IsNullOrWhiteSpace(tenant.ContactEmail))
            {
                adminEmails.Add(tenant.ContactEmail);
            }

            foreach (var email in adminEmails)
            {
                var payload = new EmailOutboxPayload(
                    email,
                    $"[{tenant.Name}] Thông báo tạm khóa không gian trung tâm / Workspace Suspended",
                    $"<p>Xin chào Quản trị viên trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>,</p>" +
                    $"<p>Không gian trung tâm của bạn trên VinaExam đã bị tạm khóa bởi Quản trị nền tảng.</p>" +
                    $"<p><strong>Lý do:</strong> {System.Net.WebUtility.HtmlEncode(normalizedReason)}</p>" +
                    "<p>Vui lòng liên hệ bộ phận hỗ trợ VinaExam để biết thêm chi tiết hoặc khôi phục dịch vụ.</p>");

                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(payload),
                    now));
            }
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantSuspended",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { Status = oldStatus }),
            newValues: JsonSerializer.Serialize(new { Status = "Suspended", Reason = normalizedReason, request.NotifyAdmins, NotifiedAdminCount = adminEmails.Count }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

public sealed record ActivateTenantCommand(Guid TenantId) : IRequest;

internal sealed class ActivateTenantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ActivateTenantCommand>
{
    public async Task Handle(ActivateTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        if (tenant.Status == TenantStatus.Active)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        tenant.Activate();

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantActivated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: "{\"Status\":\"Suspended\"}",
            newValues: "{\"Status\":\"Active\"}",
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

public sealed record UpdateTenantLimitsCommand(
    Guid TenantId,
    int MaxUsers,
    long MaxStorageBytes,
    string? Reason = null) : IRequest;

internal sealed class UpdateTenantLimitsCommandValidator : AbstractValidator<UpdateTenantLimitsCommand>
{
    public UpdateTenantLimitsCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.MaxUsers).GreaterThan(0);
        RuleFor(x => x.MaxStorageBytes).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class UpdateTenantLimitsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UpdateTenantLimitsCommand>
{
    public async Task Handle(UpdateTenantLimitsCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var oldLimits = new { tenant.MaxUsers, tenant.MaxStorageBytes };
        tenant.UpdateLimits(request.MaxUsers, request.MaxStorageBytes);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantLimitsUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(oldLimits),
            newValues: JsonSerializer.Serialize(new { tenant.MaxUsers, tenant.MaxStorageBytes, Reason = request.Reason?.Trim() }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

public sealed record GetPlatformAuditLogsQuery : PagedRequest, IRequest<PagedResult<AuditLogDto>>
{
    public Guid? TenantId { get; init; }

    public string? Action { get; init; }

    public string? EntityName { get; init; }

    public string? ActorEmail { get; init; }

    public DateTimeOffset? FromUtc { get; init; }

    public DateTimeOffset? ToUtc { get; init; }
}

internal sealed class GetPlatformAuditLogsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetPlatformAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<PagedResult<AuditLogDto>> Handle(
        GetPlatformAuditLogsQuery request,
        CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin viewing platform audit logs"))
        {
            var query = dbContext.AuditLogs.AsNoTracking();

            if (request.TenantId.HasValue)
            {
                query = query.Where(a => a.TenantId == request.TenantId.Value);
            }

            if (!string.IsNullOrWhiteSpace(request.Action))
            {
                var action = request.Action.Trim();
                query = query.Where(a => a.Action == action);
            }

            if (!string.IsNullOrWhiteSpace(request.EntityName))
            {
                var entityName = request.EntityName.Trim();
                query = query.Where(a => a.EntityName == entityName);
            }

            if (!string.IsNullOrWhiteSpace(request.ActorEmail))
            {
                var actorEmail = request.ActorEmail.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
                query = query.Where(a => a.UserEmail != null && a.UserEmail.ToLower().Contains(actorEmail));
#pragma warning restore CA1304, CA1311, CA1862
            }

            if (request.FromUtc.HasValue)
            {
                query = query.Where(a => a.OccurredAt >= request.FromUtc.Value);
            }

            if (request.ToUtc.HasValue)
            {
                query = query.Where(a => a.OccurredAt <= request.ToUtc.Value);
            }

            if (string.IsNullOrWhiteSpace(request.SortBy)
                && KeysetCursor.TryDecode(request.Cursor, out var cursorTs, out var cursorId))
            {
                var pageSize = request.NormalizedPageSize;
                var batch = await query
                    .Where(a => a.OccurredAt < cursorTs
                        || (a.OccurredAt == cursorTs && a.Id.CompareTo(cursorId) < 0))
                    .OrderByDescending(a => a.OccurredAt)
                    .ThenByDescending(a => a.Id)
                    .Take(pageSize + 1)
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

                var hasNext = batch.Count > pageSize;
                if (hasNext)
                {
                    batch.RemoveAt(batch.Count - 1);
                }

                var nextCursor = hasNext && batch.Count > 0
                    ? KeysetCursor.Encode(batch[^1].OccurredAt, batch[^1].Id)
                    : null;

                return new PagedResult<AuditLogDto>(batch, request.NormalizedPage, pageSize, TotalCount: -1, nextCursor);
            }

            var isDefaultDesc = string.IsNullOrWhiteSpace(request.SortBy);
            var ordered = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
            {
                ("ACTION", false) => query.OrderBy(a => a.Action).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("ACTION", true) => query.OrderByDescending(a => a.Action).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("ENTITYNAME", false) => query.OrderBy(a => a.EntityName).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("ENTITYNAME", true) => query.OrderByDescending(a => a.EntityName).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("USEREMAIL", false) => query.OrderBy(a => a.UserEmail).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("USEREMAIL", true) => query.OrderByDescending(a => a.UserEmail).ThenByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
                ("OCCURREDAT", false) => query.OrderBy(a => a.OccurredAt).ThenBy(a => a.Id),
                _ => query.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id),
            };

            var projected = ordered.Select(a => new AuditLogDto(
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
                a.OccurredAt));

            return isDefaultDesc
                ? await projected.ToPagedResultWithCursorAsync(
                    request.NormalizedPage,
                    request.NormalizedPageSize,
                    item => (item.OccurredAt, item.Id),
                    cancellationToken)
                : await projected.ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
        }
    }
}
