using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* Helper: Append-Only SHA-256 Audit Chain Writer (ADR-042)                   */
/* ========================================================================== */

internal static class PlatformAuditChainWriter
{
    public static async Task AppendAsync(
        IAppDbContext dbContext,
        string action,
        string? actorEmail,
        string entityName,
        string entityId,
        string payloadSummary,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var last = await dbContext.PlatformAuditChainEntries
            .AsNoTracking()
            .OrderByDescending(e => e.SequenceNumber)
            .Select(e => new { e.SequenceNumber, e.EntryHash })
            .FirstOrDefaultAsync(cancellationToken);

        var nextSeq = (last?.SequenceNumber ?? 0L) + 1L;
        var prevHash = last?.EntryHash ?? PlatformAuditChainEntry.GenesisHash;

        dbContext.PlatformAuditChainEntries.Add(PlatformAuditChainEntry.Append(
            nextSeq,
            action,
            actorEmail ?? "superadmin",
            entityName,
            entityId,
            payloadSummary,
            prevHash,
            now));
    }
}

/* ========================================================================== */
/* 5.1 Support Access / Impersonation (ADR-040)                               */
/* ========================================================================== */

public sealed record SupportAccessSessionDto(
    Guid Id,
    Guid ImpersonatorUserId,
    string ImpersonatorEmail,
    Guid TargetTenantId,
    string TargetTenantSlug,
    Guid TargetAdminUserId,
    string TargetAdminEmail,
    string Reason,
    string TicketCode,
    bool IsReadOnly,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt,
    string? RevokedReason,
    bool IsActive);

public sealed record StartSupportAccessResultDto(
    SupportAccessSessionDto Session,
    string AccessToken,
    DateTimeOffset ExpiresAt);

public sealed record SetTenantSupportAccessOptInCommand(bool AllowPlatformSupportAccess) : IRequest<bool>;

internal sealed class SetTenantSupportAccessOptInCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetTenantSupportAccessOptInCommand, bool>
{
    public async Task<bool> Handle(SetTenantSupportAccessOptInCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var oldVal = tenant.AllowPlatformSupportAccess;
        tenant.SetAllowPlatformSupportAccess(request.AllowPlatformSupportAccess);
        var now = timeProvider.GetUtcNow();

        // If the Center Admin turns support access OFF, immediately revoke any open support sessions for this tenant.
        if (!request.AllowPlatformSupportAccess)
        {
            var openSessions = await dbContext.SupportAccessSessions
                .Where(s => s.TargetTenantId == tenant.Id && s.RevokedAt == null && s.ExpiresAt > now)
                .ToListAsync(cancellationToken);
            foreach (var s in openSessions)
            {
                s.Revoke("Disabled by Center Admin", now);
            }
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "TenantSupportAccessConsentUpdated",
            nameof(Tenant),
            tenant.Id.ToString(),
            oldValues: JsonSerializer.Serialize(new { AllowPlatformSupportAccess = oldVal }),
            newValues: JsonSerializer.Serialize(new { tenant.AllowPlatformSupportAccess }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return tenant.AllowPlatformSupportAccess;
    }
}

public sealed record StartSupportAccessSessionCommand(
    Guid TenantId,
    string Reason,
    string TicketCode,
    int DurationMinutes = 30) : IRequest<StartSupportAccessResultDto>;

internal sealed class StartSupportAccessSessionCommandValidator : AbstractValidator<StartSupportAccessSessionCommand>
{
    public StartSupportAccessSessionCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MinimumLength(5).MaximumLength(500);
        RuleFor(x => x.TicketCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(5, SupportAccessSession.MaxSessionMinutes);
    }
}

internal sealed class StartSupportAccessSessionCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ITokenService tokenService,
    TimeProvider timeProvider) : IRequestHandler<StartSupportAccessSessionCommand, StartSupportAccessResultDto>
{
    public async Task<StartSupportAccessResultDto> Handle(
        StartSupportAccessSessionCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        if (!tenant.AllowPlatformSupportAccess)
        {
            throw new ForbiddenException(
                "This organization has not enabled 'Allow VinaExam Support Access'. Ask a Center Admin to enable it first.",
                ErrorCodes.SupportAccessNotEnabled);
        }

        if (tenant.Status != TenantStatus.Active)
        {
            throw new DomainException("Support impersonation is only permitted for Active organizations.");
        }

        User? targetAdmin;
        using (tenantContext.BeginBypassScope("SuperAdmin resolving target Center Admin for consented support access (ADR-040)"))
        {
            targetAdmin = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.TenantId == tenant.Id && u.Role == UserRole.Admin && u.IsActive)
                .OrderBy(u => u.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (targetAdmin is null)
        {
            throw new DomainException("No active Center Admin account exists in this organization.");
        }

        var now = timeProvider.GetUtcNow();
        var impersonatorId = currentUser.UserId ?? throw new UnauthorizedException("SuperAdmin identity required.");
        var impersonatorEmail = currentUser.Email ?? "superadmin";

        var session = SupportAccessSession.Start(
            impersonatorId,
            impersonatorEmail,
            tenant.Id,
            tenant.Slug,
            targetAdmin.Id,
            targetAdmin.Email,
            request.Reason,
            request.TicketCode,
            request.DurationMinutes,
            now);

        dbContext.SupportAccessSessions.Add(session);

        // 1) Platform-side audit log (TenantId = null)
        var auditPayload = JsonSerializer.Serialize(new
        {
            SessionId = session.Id,
            TargetTenant = tenant.Slug,
            session.TicketCode,
            session.Reason,
            session.IsReadOnly,
            session.ExpiresAt,
        });

        dbContext.AuditLogs.Add(AuditLog.Create(
            impersonatorId,
            impersonatorEmail,
            "SupportAccessStarted",
            nameof(SupportAccessSession),
            session.Id.ToString(),
            oldValues: null,
            newValues: auditPayload,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "SupportAccessStarted",
            impersonatorEmail,
            nameof(SupportAccessSession),
            session.Id.ToString(),
            auditPayload,
            now,
            cancellationToken);

        // Notify Center Admin via email
        var emailPayload = new EmailOutboxPayload(
            targetAdmin.Email,
            $"[{tenant.Name}] Nhân viên hỗ trợ VinaExam bắt đầu phiên hỗ trợ ({session.TicketCode})",
            $"<p>Nhân viên hỗ trợ <strong>{System.Net.WebUtility.HtmlEncode(impersonatorEmail)}</strong> vừa bắt đầu phiên hỗ trợ truy cập (mặc định chỉ đọc) cho trung tâm <strong>{System.Net.WebUtility.HtmlEncode(tenant.Name)}</strong>.</p>" +
            $"<p><strong>Mã ticket:</strong> {System.Net.WebUtility.HtmlEncode(session.TicketCode)}<br/>" +
            $"<strong>Lý do:</strong> {System.Net.WebUtility.HtmlEncode(session.Reason)}<br/>" +
            $"<strong>Tự hết hạn lúc (UTC):</strong> {session.ExpiresAt:yyyy-MM-dd HH:mm:ss}</p>");
        dbContext.OutboxMessages.Add(OutboxMessage.Create(
            EmailOutboxPayload.OutboxType,
            JsonSerializer.Serialize(emailPayload),
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        // 2) Tenant-side audit log so Center Admin can see who from VinaExam accessed, when, and why.
        tenantContext.SetTenant(tenant.Id, tenant.Slug);
        try
        {
            dbContext.AuditLogs.Add(AuditLog.Create(
                impersonatorId,
                impersonatorEmail,
                "PlatformSupportAccessStarted",
                nameof(SupportAccessSession),
                session.Id.ToString(),
                oldValues: null,
                newValues: auditPayload,
                currentUser.IpAddress,
                currentUser.UserAgent,
                currentUser.TraceId,
                now));
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            tenantContext.ClearTenant();
        }

        var token = tokenService.GenerateSupportAccessToken(
            targetAdmin,
            tenant.Slug,
            session.Id,
            impersonatorId,
            impersonatorEmail,
            session.ExpiresAt,
            isReadOnly: true);

        return new StartSupportAccessResultDto(ToDto(session, now), token.Token, token.ExpiresAt);
    }

    internal static SupportAccessSessionDto ToDto(SupportAccessSession s, DateTimeOffset now) =>
        new(
            s.Id,
            s.ImpersonatorUserId,
            s.ImpersonatorEmail,
            s.TargetTenantId,
            s.TargetTenantSlug,
            s.TargetAdminUserId,
            s.TargetAdminEmail,
            s.Reason,
            s.TicketCode,
            s.IsReadOnly,
            s.StartedAt,
            s.ExpiresAt,
            s.RevokedAt,
            s.RevokedReason,
            s.IsActiveAt(now));
}

public sealed record GetSupportAccessSessionsQuery(Guid? TenantId = null) : IRequest<IReadOnlyList<SupportAccessSessionDto>>;

internal sealed class GetSupportAccessSessionsQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetSupportAccessSessionsQuery, IReadOnlyList<SupportAccessSessionDto>>
{
    public async Task<IReadOnlyList<SupportAccessSessionDto>> Handle(
        GetSupportAccessSessionsQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var query = dbContext.SupportAccessSessions.AsNoTracking();
        if (request.TenantId.HasValue)
        {
            query = query.Where(s => s.TargetTenantId == request.TenantId.Value);
        }

        var list = await query
            .OrderByDescending(s => s.StartedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return list.Select(s => StartSupportAccessSessionCommandHandler.ToDto(s, now)).ToList();
    }
}

public sealed record ElevateSupportAccessSessionCommand(Guid SessionId, string Reason) : IRequest<SupportAccessSessionDto>;

internal sealed class ElevateSupportAccessSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ElevateSupportAccessSessionCommand, SupportAccessSessionDto>
{
    public async Task<SupportAccessSessionDto> Handle(ElevateSupportAccessSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await dbContext.SupportAccessSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<SupportAccessSession>(request.SessionId);

        var now = timeProvider.GetUtcNow();
        if (!session.IsActiveAt(now))
        {
            throw new DomainException("Support session is no longer active.");
        }

        session.ElevateToWrite();
        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "SupportAccessElevatedToWrite",
            currentUser.Email,
            nameof(SupportAccessSession),
            session.Id.ToString(),
            JsonSerializer.Serialize(new { session.TargetTenantSlug, session.TicketCode, Reason = request.Reason?.Trim() }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        return StartSupportAccessSessionCommandHandler.ToDto(session, now);
    }
}

public sealed record RevokeSupportAccessSessionCommand(Guid SessionId, string? Reason = null) : IRequest;

internal sealed class RevokeSupportAccessSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RevokeSupportAccessSessionCommand>
{
    public async Task Handle(RevokeSupportAccessSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await dbContext.SupportAccessSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<SupportAccessSession>(request.SessionId);

        var now = timeProvider.GetUtcNow();
        session.Revoke(request.Reason ?? "Ended by SuperAdmin", now);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "SupportAccessRevoked",
            currentUser.Email,
            nameof(SupportAccessSession),
            session.Id.ToString(),
            JsonSerializer.Serialize(new { session.TargetTenantSlug, session.RevokedReason }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record RevokeAllSupportAccessSessionsCommand(string? Reason = null) : IRequest<int>;

internal sealed class RevokeAllSupportAccessSessionsCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RevokeAllSupportAccessSessionsCommand, int>
{
    public async Task<int> Handle(RevokeAllSupportAccessSessionsCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var active = await dbContext.SupportAccessSessions
            .Where(s => s.RevokedAt == null && s.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        foreach (var s in active)
        {
            s.Revoke(request.Reason ?? "Emergency revoke-all by SuperAdmin", now);
        }

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "SupportAccessRevokedAll",
            currentUser.Email,
            nameof(SupportAccessSession),
            "all",
            JsonSerializer.Serialize(new { RevokedCount = active.Count, request.Reason }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        return active.Count;
    }
}

/* ========================================================================== */
/* 5.2 Platform Admin Accounts (Multi-SuperAdmin + 2FA Status + Last Guard)   */
/* ========================================================================== */

public sealed record PlatformAdminAccountDto(
    Guid Id,
    string Email,
    string FullName,
    bool IsActive,
    bool TwoFactorEnabled,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    int ActiveSessionsCount);

public sealed record GetPlatformAdminsQuery : IRequest<IReadOnlyList<PlatformAdminAccountDto>>;

internal sealed class GetPlatformAdminsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformAdminsQuery, IReadOnlyList<PlatformAdminAccountDto>>
{
    public async Task<IReadOnlyList<PlatformAdminAccountDto>> Handle(
        GetPlatformAdminsQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        using (tenantContext.BeginBypassScope("SuperAdmin listing platform SuperAdmin accounts"))
        {
            var admins = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRole.SuperAdmin && u.TenantId == null)
                .OrderBy(u => u.CreatedAt)
                .ToListAsync(cancellationToken);

            var adminIds = admins.Select(a => a.Id).ToList();
            var sessionCounts = await dbContext.RefreshTokens
                .AsNoTracking()
                .Where(rt => adminIds.Contains(rt.UserId) && rt.RevokedAt == null && rt.ExpiresAt > now)
                .GroupBy(rt => rt.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

            return admins.Select(a => new PlatformAdminAccountDto(
                a.Id,
                a.Email,
                a.FullName,
                a.IsActive,
                a.TwoFactorEnabled,
                a.LastLoginAt,
                a.CreatedAt,
                sessionCounts.GetValueOrDefault(a.Id))).ToList();
        }
    }
}

public sealed record CreatePlatformAdminCommand(
    string Email,
    string FullName,
    string TemporaryPassword) : IRequest<PlatformAdminAccountDto>;

internal sealed class CreatePlatformAdminCommandValidator : AbstractValidator<CreatePlatformAdminCommand>
{
    public CreatePlatformAdminCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.TemporaryPassword).NotEmpty().MinimumLength(10).MaximumLength(128);
    }
}

internal sealed class CreatePlatformAdminCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformAdminCommand, PlatformAdminAccountDto>
{
    public async Task<PlatformAdminAccountDto> Handle(CreatePlatformAdminCommand request, CancellationToken cancellationToken)
    {
        var normalized = request.Email.Trim().ToUpperInvariant();
        using (tenantContext.BeginBypassScope("SuperAdmin creating new platform SuperAdmin account"))
        {
            if (await dbContext.Users.AnyAsync(u => u.TenantId == null && u.NormalizedEmail == normalized, cancellationToken))
            {
                throw new ConflictException($"Platform admin with email '{request.Email}' already exists.");
            }

            var user = User.Create(request.Email, request.FullName, UserRole.SuperAdmin);
            user.SetPasswordHash(passwordHasher.Hash(user, request.TemporaryPassword));
            var now = timeProvider.GetUtcNow();

            dbContext.Users.Add(user);
            await PlatformAuditChainWriter.AppendAsync(
                dbContext,
                "PlatformAdminCreated",
                currentUser.Email,
                nameof(User),
                user.Id.ToString(),
                JsonSerializer.Serialize(new { user.Email, user.FullName }),
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);

            return new PlatformAdminAccountDto(user.Id, user.Email, user.FullName, user.IsActive, user.TwoFactorEnabled, user.LastLoginAt, now, 0);
        }
    }
}

public sealed record SetPlatformAdminStatusCommand(Guid AdminUserId, bool IsActive, string? Reason = null) : IRequest;

internal sealed class SetPlatformAdminStatusCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetPlatformAdminStatusCommand>
{
    public async Task Handle(SetPlatformAdminStatusCommand request, CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin updating SuperAdmin account status"))
        {
            var target = await dbContext.Users
                .SingleOrDefaultAsync(u => u.Id == request.AdminUserId && u.Role == UserRole.SuperAdmin && u.TenantId == null, cancellationToken)
                ?? throw NotFoundException.For<User>(request.AdminUserId);

            if (!request.IsActive)
            {
                var otherActiveCount = await dbContext.Users
                    .CountAsync(u => u.Role == UserRole.SuperAdmin && u.TenantId == null && u.IsActive && u.Id != target.Id, cancellationToken);
                if (otherActiveCount == 0)
                {
                    throw new DomainException(
                        "Cannot deactivate the last active SuperAdmin account.",
                        ErrorCodes.LastSuperAdminCannotBeModified);
                }
            }

            var now = timeProvider.GetUtcNow();
            if (request.IsActive)
            {
                target.Activate();
            }
            else
            {
                target.Deactivate();
                await dbContext.RefreshTokens
                    .Where(rt => rt.UserId == target.Id && rt.RevokedAt == null)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(rt => rt.RevokedAt, now)
                              .SetProperty(rt => rt.RevokedReason, $"SuperAdmin deactivated: {request.Reason ?? "Platform action"}"),
                        cancellationToken);
            }

            await PlatformAuditChainWriter.AppendAsync(
                dbContext,
                request.IsActive ? "PlatformAdminActivated" : "PlatformAdminDeactivated",
                currentUser.Email,
                nameof(User),
                target.Id.ToString(),
                JsonSerializer.Serialize(new { target.Email, request.IsActive, Reason = request.Reason?.Trim() }),
                now,
                cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

public sealed record RevokePlatformUserSessionsCommand(Guid UserId, string Reason) : IRequest<int>;

internal sealed class RevokePlatformUserSessionsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RevokePlatformUserSessionsCommand, int>
{
    public async Task<int> Handle(RevokePlatformUserSessionsCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        int revoked;
        using (tenantContext.BeginBypassScope("SuperAdmin security action: revoking user sessions"))
        {
            revoked = await dbContext.RefreshTokens
                .Where(rt => rt.UserId == request.UserId && rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(rt => rt.RevokedAt, now)
                          .SetProperty(rt => rt.RevokedByIp, currentUser.IpAddress)
                          .SetProperty(rt => rt.RevokedReason, $"Security revoke: {request.Reason.Trim()}"),
                    cancellationToken);
        }

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "SecurityUserSessionsRevoked",
            currentUser.Email,
            nameof(User),
            request.UserId.ToString(),
            JsonSerializer.Serialize(new { RevokedTokens = revoked, Reason = request.Reason.Trim() }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        return revoked;
    }
}

/* ========================================================================== */
/* 5.3 Security Center Events & Emergency Tenant Lock                         */
/* ========================================================================== */

public sealed record PlatformSecurityEventDto(
    Guid AuditLogId,
    DateTimeOffset OccurredAt,
    string Action,
    string? ActorEmail,
    string EntityName,
    string EntityId,
    Guid? TenantId,
    string? IpAddress,
    bool IsResolved,
    string? ResolutionNote,
    string? ResolvedByEmail,
    DateTimeOffset? ResolvedAt);

public sealed record GetPlatformSecurityEventsQuery(bool UnresolvedOnly = false)
    : IRequest<IReadOnlyList<PlatformSecurityEventDto>>;

internal sealed class GetPlatformSecurityEventsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetPlatformSecurityEventsQuery, IReadOnlyList<PlatformSecurityEventDto>>
{
    private static readonly string[] SecurityActions =
    [
        "LoginFailed",
        "AccountLocked",
        "TwoFactorDisabled",
        "UserRoleChanged",
        "TenantDataExported",
        "UserPrivacyAnonymized",
        "TenantSuspended",
        "SupportAccessStarted",
        "SupportAccessElevatedToWrite",
        "PlatformAdminCreated",
        "PlatformAdminDeactivated",
        "SecurityUserSessionsRevoked",
    ];

    public async Task<IReadOnlyList<PlatformSecurityEventDto>> Handle(
        GetPlatformSecurityEventsQuery request,
        CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin inspecting platform security center events"))
        {
            var logs = await dbContext.AuditLogs
                .AsNoTracking()
                .Where(a => SecurityActions.Contains(a.Action))
                .OrderByDescending(a => a.OccurredAt)
                .Take(150)
                .Select(a => new
                {
                    a.Id,
                    a.OccurredAt,
                    a.Action,
                    a.UserEmail,
                    a.EntityName,
                    a.EntityId,
                    a.TenantId,
                    a.IpAddress,
                })
                .ToListAsync(cancellationToken);

            var ids = logs.Select(l => l.Id).ToList();
            var resolutions = ids.Count == 0
                ? new Dictionary<Guid, PlatformSecurityResolution>()
                : await dbContext.PlatformSecurityResolutions
                    .AsNoTracking()
                    .Where(r => ids.Contains(r.AuditLogId))
                    .ToDictionaryAsync(r => r.AuditLogId, cancellationToken);

            var mapped = logs.Select(l =>
            {
                resolutions.TryGetValue(l.Id, out var res);
                return new PlatformSecurityEventDto(
                    l.Id,
                    l.OccurredAt,
                    l.Action,
                    l.UserEmail,
                    l.EntityName,
                    l.EntityId,
                    l.TenantId,
                    l.IpAddress,
                    IsResolved: res is not null,
                    res?.ResolutionNote,
                    res?.ResolvedByEmail,
                    res?.ResolvedAt);
            });

            if (request.UnresolvedOnly)
            {
                mapped = mapped.Where(e => !e.IsResolved);
            }

            return mapped.ToList();
        }
    }
}

public sealed record ResolvePlatformSecurityEventCommand(Guid AuditLogId, string ResolutionNote) : IRequest;

internal sealed class ResolvePlatformSecurityEventCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ResolvePlatformSecurityEventCommand>
{
    public async Task Handle(ResolvePlatformSecurityEventCommand request, CancellationToken cancellationToken)
    {
        if (await dbContext.PlatformSecurityResolutions.AnyAsync(r => r.AuditLogId == request.AuditLogId, cancellationToken))
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        dbContext.PlatformSecurityResolutions.Add(PlatformSecurityResolution.Create(
            request.AuditLogId,
            request.ResolutionNote,
            currentUser.Email ?? "superadmin",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record EmergencyLockTenantCommand(Guid TenantId, string Reason) : IRequest;

internal sealed class EmergencyLockTenantCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<EmergencyLockTenantCommand>
{
    public async Task Handle(EmergencyLockTenantCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        tenant.Suspend();

        using (tenantContext.BeginBypassScope("Emergency tenant lock: revoking all user sessions"))
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.TenantId == tenant.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(rt => rt.RevokedAt, now)
                          .SetProperty(rt => rt.RevokedReason, $"Emergency security lock: {request.Reason.Trim()}"),
                    cancellationToken);
        }

        var openSupport = await dbContext.SupportAccessSessions
            .Where(s => s.TargetTenantId == tenant.Id && s.RevokedAt == null && s.ExpiresAt > now)
            .ToListAsync(cancellationToken);
        foreach (var s in openSupport)
        {
            s.Revoke("Auto-revoked by emergency tenant lock", now);
        }

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "EmergencyTenantLocked",
            currentUser.Email,
            nameof(Tenant),
            tenant.Id.ToString(),
            JsonSerializer.Serialize(new { tenant.Slug, Reason = request.Reason.Trim(), RevokedSupportSessions = openSupport.Count }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
    }
}

/* ========================================================================== */
/* 5.4 Data Lifecycle Queue, Legal Hold, Offboarding & Decree 13/2023         */
/* ========================================================================== */

public sealed record PlatformDataQueueItemDto(
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    TenantStatus Status,
    DateTimeOffset? LockedAt,
    DateTimeOffset? EstimatedPurgeAt,
    bool PrePurgeWarningSent,
    bool PreventAutoPurge,
    bool LegalHold,
    string? LegalHoldReason,
    string? LegalHoldApprovedBy,
    DateTimeOffset? DataExportedBeforePurgeAt,
    int UserCount,
    long StorageUsedBytes);

public sealed record PlatformDataRightsStatusDto(
    Guid AuditLogId,
    Guid? TenantId,
    string Action,
    DateTimeOffset OccurredAt,
    string Status);

public sealed record PlatformDataQueueResponseDto(
    IReadOnlyList<PlatformDataQueueItemDto> PurgeQueue,
    IReadOnlyList<PlatformDataRightsStatusDto> DataRightsRequests);

public sealed record GetPlatformDataQueueQuery : IRequest<PlatformDataQueueResponseDto>;

internal sealed class GetPlatformDataQueueQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext) : IRequestHandler<GetPlatformDataQueueQuery, PlatformDataQueueResponseDto>
{
    public async Task<PlatformDataQueueResponseDto> Handle(
        GetPlatformDataQueueQuery request,
        CancellationToken cancellationToken)
    {
        using (tenantContext.BeginBypassScope("SuperAdmin inspecting data lifecycle purge queue and Decree 13/2023 status counts"))
        {
            var lockedTenants = await dbContext.Tenants
                .AsNoTracking()
                .Where(t => t.Status == TenantStatus.Locked || t.LegalHold || t.PreventAutoPurge)
                .OrderBy(t => t.LockedAt)
                .ToListAsync(cancellationToken);

            var ids = lockedTenants.Select(t => t.Id).ToList();
            var userCounts = ids.Count == 0
                ? new Dictionary<Guid, int>()
                : await dbContext.Users
                    .AsNoTracking()
                    .Where(u => u.TenantId != null && ids.Contains(u.TenantId.Value))
                    .GroupBy(u => u.TenantId!.Value)
                    .Select(g => new { TenantId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.TenantId, x => x.Count, cancellationToken);

            var queue = lockedTenants.Select(t => new PlatformDataQueueItemDto(
                t.Id,
                t.Name,
                t.Slug,
                t.Status,
                t.LockedAt,
                t.LockedAt?.AddDays(30),
                t.HasSentReminderBit(8),
                t.PreventAutoPurge,
                t.LegalHold,
                t.LegalHoldReason,
                t.LegalHoldApprovedBy,
                t.DataExportedBeforePurgeAt,
                userCounts.GetValueOrDefault(t.Id),
                t.StorageUsedBytes)).ToList();

            var dataRights = await dbContext.AuditLogs
                .AsNoTracking()
                .Where(a => a.Action == "UserPrivacyAnonymized" || a.Action == "TenantDataExported")
                .OrderByDescending(a => a.OccurredAt)
                .Take(50)
                .Select(a => new PlatformDataRightsStatusDto(a.Id, a.TenantId, a.Action, a.OccurredAt, "Completed"))
                .ToListAsync(cancellationToken);

            return new PlatformDataQueueResponseDto(queue, dataRights);
        }
    }
}

public sealed record SetTenantLegalHoldCommand(
    Guid TenantId,
    bool Enabled,
    string? Reason,
    string? ApprovedBy) : IRequest;

internal sealed class SetTenantLegalHoldCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SetTenantLegalHoldCommand>
{
    public async Task Handle(SetTenantLegalHoldCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        tenant.SetLegalHold(request.Enabled, request.Reason, request.ApprovedBy ?? currentUser.Email, now);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            request.Enabled ? "TenantLegalHoldEnabled" : "TenantLegalHoldReleased",
            currentUser.Email,
            nameof(Tenant),
            tenant.Id.ToString(),
            JsonSerializer.Serialize(new { tenant.Slug, request.Enabled, request.Reason, request.ApprovedBy }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record MarkTenantDataExportedCommand(Guid TenantId, string? Note = null) : IRequest;

internal sealed class MarkTenantDataExportedCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<MarkTenantDataExportedCommand>
{
    public async Task Handle(MarkTenantDataExportedCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        tenant.MarkDataExportedBeforePurge(now);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "TenantPrePurgeExportVerified",
            currentUser.Email,
            nameof(Tenant),
            tenant.Id.ToString(),
            JsonSerializer.Serialize(new { tenant.Slug, Note = request.Note?.Trim() }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ExecuteTenantOffboardingPurgeCommand(
    Guid TenantId,
    string ConfirmSlug,
    string Reason) : IRequest<string>;

internal sealed class ExecuteTenantOffboardingPurgeCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ExecuteTenantOffboardingPurgeCommand, string>
{
    public async Task<string> Handle(ExecuteTenantOffboardingPurgeCommand request, CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        if (!string.Equals(tenant.Slug, request.ConfirmSlug?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("Confirmation slug does not match target organization.");
        }

        if (tenant.LegalHold)
        {
            throw new DomainException("Cannot purge an organization under active Legal Hold.");
        }

        if (tenant.PreventAutoPurge)
        {
            throw new DomainException("Disable PreventAutoPurge before executing offboarding purge.");
        }

        if (!tenant.DataExportedBeforePurgeAt.HasValue)
        {
            throw new DomainException("Pre-purge data export must be confirmed before executing purge.");
        }

        var now = timeProvider.GetUtcNow();
        tenant.Suspend();

        int purgedUsers;
        using (tenantContext.BeginBypassScope("SuperAdmin executing two-step confirmed offboarding purge"))
        {
            await dbContext.RefreshTokens
                .Where(rt => rt.TenantId == tenant.Id && rt.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(rt => rt.RevokedAt, now).SetProperty(rt => rt.RevokedReason, "Offboarding purge"), cancellationToken);

            purgedUsers = await dbContext.Users
                .Where(u => u.TenantId == tenant.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false), cancellationToken);
        }

        var certificateCode = $"PURGE-{now:yyyyMMdd}-{tenant.Id.ToString("N")[..8].ToUpperInvariant()}";
        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "TenantOffboardingPurgeExecuted",
            currentUser.Email,
            nameof(Tenant),
            tenant.Id.ToString(),
            JsonSerializer.Serialize(new { tenant.Slug, certificateCode, purgedUsers, Reason = request.Reason.Trim() }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.InvalidateTenantMetadata(tenant.Id, tenant.Slug);
        return certificateCode;
    }
}

/* ========================================================================== */
/* 5.5 Legal Documents Versioning & Tenant Consent Compliance                 */
/* ========================================================================== */

public sealed record LegalDocumentVersionDto(
    Guid Id,
    LegalDocumentType DocType,
    string Version,
    string Summary,
    DateTimeOffset EffectiveAt,
    bool RequiresReconsent,
    bool IsActive,
    string CreatedByEmail,
    DateTimeOffset CreatedAt,
    int AcceptedTenantCount);

public sealed record TenantLegalComplianceRowDto(
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    LegalDocumentType DocType,
    string LatestVersion,
    bool HasAcceptedLatest,
    DateTimeOffset? AcceptedAt,
    string? AcceptedByEmail);

public sealed record GetLegalDocumentVersionsQuery : IRequest<IReadOnlyList<LegalDocumentVersionDto>>;

internal sealed class GetLegalDocumentVersionsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetLegalDocumentVersionsQuery, IReadOnlyList<LegalDocumentVersionDto>>
{
    public async Task<IReadOnlyList<LegalDocumentVersionDto>> Handle(
        GetLegalDocumentVersionsQuery request,
        CancellationToken cancellationToken)
    {
        var versions = await dbContext.LegalDocumentVersions
            .AsNoTracking()
            .OrderByDescending(v => v.EffectiveAt)
            .ToListAsync(cancellationToken);

        var counts = await dbContext.TenantLegalConsents
            .AsNoTracking()
            .GroupBy(c => c.DocumentVersionId)
            .Select(g => new { VersionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.VersionId, x => x.Count, cancellationToken);

        return versions.Select(v => new LegalDocumentVersionDto(
            v.Id,
            v.DocType,
            v.Version,
            v.Summary,
            v.EffectiveAt,
            v.RequiresReconsent,
            v.IsActive,
            v.CreatedByEmail,
            v.CreatedAt,
            counts.GetValueOrDefault(v.Id))).ToList();
    }
}

public sealed record PublishLegalDocumentVersionCommand(
    LegalDocumentType DocType,
    string Version,
    string Summary,
    DateTimeOffset EffectiveAt,
    bool RequiresReconsent) : IRequest<LegalDocumentVersionDto>;

internal sealed class PublishLegalDocumentVersionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<PublishLegalDocumentVersionCommand, LegalDocumentVersionDto>
{
    public async Task<LegalDocumentVersionDto> Handle(
        PublishLegalDocumentVersionCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedVersion = request.Version.Trim();
        if (await dbContext.LegalDocumentVersions.AnyAsync(v => v.DocType == request.DocType && v.Version == normalizedVersion, cancellationToken))
        {
            throw new ConflictException($"Document {request.DocType} version '{normalizedVersion}' already exists.");
        }

        var existingActive = await dbContext.LegalDocumentVersions
            .Where(v => v.DocType == request.DocType && v.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var prev in existingActive)
        {
            prev.Deactivate();
        }

        var now = timeProvider.GetUtcNow();
        var doc = LegalDocumentVersion.Create(
            request.DocType,
            normalizedVersion,
            request.Summary,
            request.EffectiveAt,
            request.RequiresReconsent,
            currentUser.Email ?? "superadmin",
            now);

        dbContext.LegalDocumentVersions.Add(doc);
        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "LegalDocumentVersionPublished",
            currentUser.Email,
            nameof(LegalDocumentVersion),
            doc.Id.ToString(),
            JsonSerializer.Serialize(new { doc.DocType, doc.Version, doc.RequiresReconsent }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new LegalDocumentVersionDto(
            doc.Id,
            doc.DocType,
            doc.Version,
            doc.Summary,
            doc.EffectiveAt,
            doc.RequiresReconsent,
            doc.IsActive,
            doc.CreatedByEmail,
            doc.CreatedAt,
            0);
    }
}

public sealed record GetLegalComplianceReportQuery : IRequest<IReadOnlyList<TenantLegalComplianceRowDto>>;

internal sealed class GetLegalComplianceReportQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetLegalComplianceReportQuery, IReadOnlyList<TenantLegalComplianceRowDto>>
{
    public async Task<IReadOnlyList<TenantLegalComplianceRowDto>> Handle(
        GetLegalComplianceReportQuery request,
        CancellationToken cancellationToken)
    {
        var activeDocs = await dbContext.LegalDocumentVersions
            .AsNoTracking()
            .Where(v => v.IsActive)
            .ToListAsync(cancellationToken);

        if (activeDocs.Count == 0)
        {
            return [];
        }

        var tenants = await dbContext.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.Name, t.Slug })
            .ToListAsync(cancellationToken);

        var activeIds = activeDocs.Select(d => d.Id).ToList();
        var consents = await dbContext.TenantLegalConsents
            .AsNoTracking()
            .Where(c => activeIds.Contains(c.DocumentVersionId))
            .ToListAsync(cancellationToken);

        var consentMap = consents.ToDictionary(c => (c.TenantId, c.DocumentVersionId));

        var rows = new List<TenantLegalComplianceRowDto>();
        foreach (var doc in activeDocs)
        {
            foreach (var tenant in tenants)
            {
                consentMap.TryGetValue((tenant.Id, doc.Id), out var c);
                rows.Add(new TenantLegalComplianceRowDto(
                    tenant.Id,
                    tenant.Name,
                    tenant.Slug,
                    doc.DocType,
                    doc.Version,
                    HasAcceptedLatest: c is not null,
                    c?.AcceptedAt,
                    c?.AcceptedByEmail));
            }
        }

        return rows;
    }
}

public sealed record AcceptLegalDocumentCommand(Guid DocumentVersionId) : IRequest;

internal sealed class AcceptLegalDocumentCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AcceptLegalDocumentCommand>
{
    public async Task Handle(AcceptLegalDocumentCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var doc = await dbContext.LegalDocumentVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == request.DocumentVersionId, cancellationToken)
            ?? throw NotFoundException.For<LegalDocumentVersion>(request.DocumentVersionId);

        if (await dbContext.TenantLegalConsents.AnyAsync(c => c.TenantId == tenantId && c.DocumentVersionId == doc.Id, cancellationToken))
        {
            return;
        }

        dbContext.TenantLegalConsents.Add(TenantLegalConsent.Record(
            tenantId,
            doc,
            currentUser.UserId,
            currentUser.Email ?? "admin",
            currentUser.IpAddress,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/* ========================================================================== */
/* 5.6 Tamper-Evident Audit Chain v2 Verification (ADR-042)                   */
/* ========================================================================== */

public sealed record PlatformAuditChainEntryDto(
    long SequenceNumber,
    string Action,
    string ActorEmail,
    string EntityName,
    string EntityId,
    string PayloadSummary,
    string PreviousHash,
    string EntryHash,
    DateTimeOffset OccurredAt);

public sealed record PlatformAuditChainVerificationDto(
    bool IsValid,
    int TotalEntriesChecked,
    long? BrokenAtSequence,
    DateTimeOffset VerifiedAtUtc);

public sealed record GetPlatformAuditChainQuery : IRequest<IReadOnlyList<PlatformAuditChainEntryDto>>;

internal sealed class GetPlatformAuditChainQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformAuditChainQuery, IReadOnlyList<PlatformAuditChainEntryDto>>
{
    public async Task<IReadOnlyList<PlatformAuditChainEntryDto>> Handle(
        GetPlatformAuditChainQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.PlatformAuditChainEntries
            .AsNoTracking()
            .OrderByDescending(e => e.SequenceNumber)
            .Take(100)
            .Select(e => new PlatformAuditChainEntryDto(
                e.SequenceNumber,
                e.Action,
                e.ActorEmail,
                e.EntityName,
                e.EntityId,
                e.PayloadSummary,
                e.PreviousHash,
                e.EntryHash,
                e.OccurredAt))
            .ToListAsync(cancellationToken);
}

public sealed record VerifyPlatformAuditChainQuery : IRequest<PlatformAuditChainVerificationDto>;

internal sealed class VerifyPlatformAuditChainQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<VerifyPlatformAuditChainQuery, PlatformAuditChainVerificationDto>
{
    public async Task<PlatformAuditChainVerificationDto> Handle(
        VerifyPlatformAuditChainQuery request,
        CancellationToken cancellationToken)
    {
        var ordered = await dbContext.PlatformAuditChainEntries
            .AsNoTracking()
            .OrderBy(e => e.SequenceNumber)
            .ToListAsync(cancellationToken);

        var valid = PlatformAuditChainEntry.VerifyChain(ordered, out var brokenAt);
        return new PlatformAuditChainVerificationDto(valid, ordered.Count, brokenAt, timeProvider.GetUtcNow());
    }
}
