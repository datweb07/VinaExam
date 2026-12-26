using System.Net;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

/* ========================================================================== */
/* 6.1 Partner / Referral & Commission (ADR-043)                              */
/* ========================================================================== */

public sealed record PlatformPartnerDto(
    Guid Id,
    string Code,
    string Name,
    string ContactEmail,
    decimal CommissionPercent,
    bool IsActive,
    string? Notes,
    DateTimeOffset CreatedAt,
    int ReferralCount,
    decimal PendingCommissionVnd,
    decimal ApprovedCommissionVnd,
    decimal PaidCommissionVnd);

public sealed record PartnerCommissionDto(
    Guid Id,
    Guid PartnerId,
    string PartnerCode,
    string PartnerName,
    Guid TenantId,
    string TenantSlug,
    Guid? InvoiceId,
    decimal InvoiceAmountVnd,
    decimal CommissionRatePercent,
    decimal CommissionAmountVnd,
    PartnerCommissionStatus Status,
    string? Note,
    DateTimeOffset CreatedAt,
    DateTimeOffset? PaidAt);

public sealed record GetPlatformPartnersQuery : IRequest<IReadOnlyList<PlatformPartnerDto>>;

internal sealed class GetPlatformPartnersQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformPartnersQuery, IReadOnlyList<PlatformPartnerDto>>
{
    public async Task<IReadOnlyList<PlatformPartnerDto>> Handle(
        GetPlatformPartnersQuery request,
        CancellationToken cancellationToken)
    {
        var partners = await dbContext.PlatformPartners
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

        var stats = await dbContext.PartnerReferralCommissions
            .AsNoTracking()
            .GroupBy(c => c.PartnerId)
            .Select(g => new
            {
                PartnerId = g.Key,
                Count = g.Count(),
                Pending = g.Where(x => x.Status == PartnerCommissionStatus.Pending).Sum(x => x.CommissionAmountVnd),
                Approved = g.Where(x => x.Status == PartnerCommissionStatus.Approved).Sum(x => x.CommissionAmountVnd),
                Paid = g.Where(x => x.Status == PartnerCommissionStatus.Paid).Sum(x => x.CommissionAmountVnd),
            })
            .ToDictionaryAsync(x => x.PartnerId, cancellationToken);

        return partners.Select(p =>
        {
            stats.TryGetValue(p.Id, out var s);
            return new PlatformPartnerDto(
                p.Id,
                p.Code,
                p.Name,
                p.ContactEmail,
                p.CommissionPercent,
                p.IsActive,
                p.Notes,
                p.CreatedAt,
                s?.Count ?? 0,
                s?.Pending ?? 0m,
                s?.Approved ?? 0m,
                s?.Paid ?? 0m);
        }).ToList();
    }
}

public sealed record CreatePlatformPartnerCommand(
    string Code,
    string Name,
    string ContactEmail,
    decimal CommissionPercent,
    string? Notes) : IRequest<PlatformPartnerDto>;

internal sealed class CreatePlatformPartnerCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformPartnerCommand, PlatformPartnerDto>
{
    public async Task<PlatformPartnerDto> Handle(CreatePlatformPartnerCommand request, CancellationToken cancellationToken)
    {
        var normalized = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.PlatformPartners.AnyAsync(p => p.Code == normalized, cancellationToken))
        {
            throw new ConflictException($"Partner code '{normalized}' already exists.");
        }

        var now = timeProvider.GetUtcNow();
        var partner = PlatformPartner.Create(normalized, request.Name, request.ContactEmail, request.CommissionPercent, request.Notes, now);
        dbContext.PlatformPartners.Add(partner);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "PlatformPartnerCreated",
            currentUser.Email,
            nameof(PlatformPartner),
            partner.Id.ToString(),
            JsonSerializer.Serialize(new { partner.Code, partner.Name, partner.CommissionPercent }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformPartnerDto(
            partner.Id, partner.Code, partner.Name, partner.ContactEmail,
            partner.CommissionPercent, partner.IsActive, partner.Notes, partner.CreatedAt,
            0, 0m, 0m, 0m);
    }
}

public sealed record UpdatePlatformPartnerCommand(
    Guid PartnerId,
    string Name,
    string ContactEmail,
    decimal CommissionPercent,
    bool IsActive,
    string? Notes) : IRequest;

internal sealed class UpdatePlatformPartnerCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdatePlatformPartnerCommand>
{
    public async Task Handle(UpdatePlatformPartnerCommand request, CancellationToken cancellationToken)
    {
        var partner = await dbContext.PlatformPartners
            .SingleOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw NotFoundException.For<PlatformPartner>(request.PartnerId);

        partner.Update(request.Name, request.ContactEmail, request.CommissionPercent, request.IsActive, request.Notes);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "PlatformPartnerUpdated",
            currentUser.Email,
            nameof(PlatformPartner),
            partner.Id.ToString(),
            JsonSerializer.Serialize(new { partner.Code, partner.CommissionPercent, partner.IsActive }),
            timeProvider.GetUtcNow(),
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetPartnerCommissionsQuery(Guid? PartnerId = null) : IRequest<IReadOnlyList<PartnerCommissionDto>>;

internal sealed class GetPartnerCommissionsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPartnerCommissionsQuery, IReadOnlyList<PartnerCommissionDto>>
{
    public async Task<IReadOnlyList<PartnerCommissionDto>> Handle(
        GetPartnerCommissionsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PartnerReferralCommissions.AsNoTracking();
        if (request.PartnerId.HasValue)
        {
            query = query.Where(c => c.PartnerId == request.PartnerId.Value);
        }

        var rows = await query.OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync(cancellationToken);
        var partners = await dbContext.PlatformPartners
            .AsNoTracking()
            .ToDictionaryAsync(p => p.Id, p => new { p.Code, p.Name }, cancellationToken);

        return rows.Select(r =>
        {
            partners.TryGetValue(r.PartnerId, out var p);
            return new PartnerCommissionDto(
                r.Id,
                r.PartnerId,
                p?.Code ?? "-",
                p?.Name ?? "-",
                r.TenantId,
                r.TenantSlug,
                r.InvoiceId,
                r.InvoiceAmountVnd,
                r.CommissionRatePercent,
                r.CommissionAmountVnd,
                r.Status,
                r.Note,
                r.CreatedAt,
                r.PaidAt);
        }).ToList();
    }
}

public sealed record RecordPartnerCommissionCommand(
    Guid PartnerId,
    Guid TenantId,
    Guid? InvoiceId,
    decimal InvoiceAmountVnd,
    string? Note) : IRequest<PartnerCommissionDto>;

internal sealed class RecordPartnerCommissionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecordPartnerCommissionCommand, PartnerCommissionDto>
{
    public async Task<PartnerCommissionDto> Handle(RecordPartnerCommissionCommand request, CancellationToken cancellationToken)
    {
        var partner = await dbContext.PlatformPartners
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == request.PartnerId, cancellationToken)
            ?? throw NotFoundException.For<PlatformPartner>(request.PartnerId);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var entry = PartnerReferralCommission.Record(
            partner.Id,
            tenant.Id,
            tenant.Slug,
            request.InvoiceId,
            request.InvoiceAmountVnd,
            partner.CommissionPercent,
            request.Note,
            now);

        dbContext.PartnerReferralCommissions.Add(entry);
        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "PartnerCommissionRecorded",
            currentUser.Email,
            nameof(PartnerReferralCommission),
            entry.Id.ToString(),
            JsonSerializer.Serialize(new { partner.Code, tenant.Slug, entry.InvoiceAmountVnd, entry.CommissionAmountVnd }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PartnerCommissionDto(
            entry.Id, partner.Id, partner.Code, partner.Name, tenant.Id, tenant.Slug,
            entry.InvoiceId, entry.InvoiceAmountVnd, entry.CommissionRatePercent, entry.CommissionAmountVnd,
            entry.Status, entry.Note, entry.CreatedAt, entry.PaidAt);
    }
}

public sealed record UpdatePartnerCommissionStatusCommand(
    Guid CommissionId,
    PartnerCommissionStatus Status,
    string? Note) : IRequest;

internal sealed class UpdatePartnerCommissionStatusCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdatePartnerCommissionStatusCommand>
{
    public async Task Handle(UpdatePartnerCommissionStatusCommand request, CancellationToken cancellationToken)
    {
        var entry = await dbContext.PartnerReferralCommissions
            .SingleOrDefaultAsync(c => c.Id == request.CommissionId, cancellationToken)
            ?? throw NotFoundException.For<PartnerReferralCommission>(request.CommissionId);

        var now = timeProvider.GetUtcNow();
        entry.SetStatus(request.Status, request.Note, now);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "PartnerCommissionStatusUpdated",
            currentUser.Email,
            nameof(PartnerReferralCommission),
            entry.Id.ToString(),
            JsonSerializer.Serialize(new { entry.Status, entry.CommissionAmountVnd, request.Note }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/* ========================================================================== */
/* 6.2 Lightweight Support Tickets (ADR-044)                                  */
/* ========================================================================== */

public sealed record PlatformSupportTicketDto(
    Guid Id,
    string TicketCode,
    Guid TenantId,
    string TenantSlug,
    string Subject,
    string Category,
    SupportTicketPriority Priority,
    SupportTicketStatus Status,
    string ReporterEmail,
    string? AssignedToEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ResolvedAt,
    int MessageCount,
    DateTimeOffset? FirstRepliedAt = null,
    DateTimeOffset? ReplyDueAt = null,
    bool IsReplyOverdue = false);

public sealed record PlatformSupportTicketMessageDto(
    Guid Id,
    string AuthorEmail,
    bool IsPlatformStaff,
    bool IsInternalNote,
    string Body,
    DateTimeOffset CreatedAt);

public sealed record PlatformSupportTicketDetailDto(
    PlatformSupportTicketDto Ticket,
    IReadOnlyList<PlatformSupportTicketMessageDto> Messages);

public sealed record GetPlatformSupportTicketsQuery(
    SupportTicketStatus? Status = null,
    Guid? TenantId = null) : IRequest<IReadOnlyList<PlatformSupportTicketDto>>;

/// <summary>How long a center may wait for an answer. The clock starts at its first message nobody has answered.</summary>
internal static class SupportReplyTarget
{
    public static TimeSpan For(SupportTicketPriority priority) => TimeSpan.FromHours(priority switch
    {
        SupportTicketPriority.Urgent => 4,
        SupportTicketPriority.High => 8,
        SupportTicketPriority.Normal => 24,
        _ => 72,
    });

    public static (DateTimeOffset? FirstRepliedAt, DateTimeOffset? ReplyDueAt, bool IsOverdue) Evaluate(
        PlatformSupportTicket ticket, IEnumerable<(bool IsStaff, DateTimeOffset At)> publicMessages, DateTimeOffset now)
    {
        DateTimeOffset? firstReply = null;
        DateTimeOffset? waitingSince = null;
        foreach (var (isStaff, at) in publicMessages.OrderBy(m => m.At))
        {
            if (isStaff)
            {
                firstReply ??= at;
                waitingSince = null;
            }
            else
            {
                waitingSince ??= at;
            }
        }

        var isWaiting = ticket.Status is SupportTicketStatus.Open or SupportTicketStatus.InProgress;
        var dueAt = isWaiting && waitingSince.HasValue ? waitingSince + For(ticket.Priority) : null;
        return (firstReply, dueAt, dueAt < now);
    }
}

internal sealed class GetPlatformSupportTicketsQueryHandler(IAppDbContext dbContext, TimeProvider timeProvider)
    : IRequestHandler<GetPlatformSupportTicketsQuery, IReadOnlyList<PlatformSupportTicketDto>>
{
    public async Task<IReadOnlyList<PlatformSupportTicketDto>> Handle(
        GetPlatformSupportTicketsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.PlatformSupportTickets.AsNoTracking();
        if (request.Status.HasValue) query = query.Where(t => t.Status == request.Status.Value);
        if (request.TenantId.HasValue) query = query.Where(t => t.TenantId == request.TenantId.Value);

        var tickets = await query.OrderByDescending(t => t.UpdatedAt).Take(150).ToListAsync(cancellationToken);
        var ids = tickets.Select(t => t.Id).ToList();
        var messages = (await dbContext.PlatformSupportTicketMessages
                .AsNoTracking()
                .Where(m => ids.Contains(m.TicketId))
                .Select(m => new { m.TicketId, m.IsPlatformStaff, m.IsInternalNote, m.CreatedAt })
                .ToListAsync(cancellationToken))
            .ToLookup(m => m.TicketId);
        var now = timeProvider.GetUtcNow();

        return tickets.Select(t =>
        {
            var (firstReply, dueAt, isOverdue) = SupportReplyTarget.Evaluate(
                t, messages[t.Id].Where(m => !m.IsInternalNote).Select(m => (m.IsPlatformStaff, m.CreatedAt)), now);
            return new PlatformSupportTicketDto(
                t.Id, t.TicketCode, t.TenantId, t.TenantSlug, t.Subject, t.Category,
                t.Priority, t.Status, t.ReporterEmail, t.AssignedToEmail,
                t.CreatedAt, t.UpdatedAt, t.ResolvedAt, messages[t.Id].Count(), firstReply, dueAt, isOverdue);
        }).ToList();
    }
}

public sealed record GetPlatformSupportTicketDetailQuery(Guid TicketId) : IRequest<PlatformSupportTicketDetailDto>;

internal sealed class GetPlatformSupportTicketDetailQueryHandler(IAppDbContext dbContext, TimeProvider timeProvider)
    : IRequestHandler<GetPlatformSupportTicketDetailQuery, PlatformSupportTicketDetailDto>
{
    public async Task<PlatformSupportTicketDetailDto> Handle(
        GetPlatformSupportTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var ticket = await dbContext.PlatformSupportTickets
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSupportTicket>(request.TicketId);

        var messages = await dbContext.PlatformSupportTicketMessages
            .AsNoTracking()
            .Where(m => m.TicketId == ticket.Id)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new PlatformSupportTicketMessageDto(
                m.Id, m.AuthorEmail, m.IsPlatformStaff, m.IsInternalNote, m.Body, m.CreatedAt))
            .ToListAsync(cancellationToken);

        var (firstReply, dueAt, isOverdue) = SupportReplyTarget.Evaluate(
            ticket, messages.Where(m => !m.IsInternalNote).Select(m => (m.IsPlatformStaff, m.CreatedAt)), timeProvider.GetUtcNow());
        return new PlatformSupportTicketDetailDto(
            new PlatformSupportTicketDto(
                ticket.Id, ticket.TicketCode, ticket.TenantId, ticket.TenantSlug, ticket.Subject, ticket.Category,
                ticket.Priority, ticket.Status, ticket.ReporterEmail, ticket.AssignedToEmail,
                ticket.CreatedAt, ticket.UpdatedAt, ticket.ResolvedAt, messages.Count, firstReply, dueAt, isOverdue),
            messages);
    }
}

public sealed record CreatePlatformSupportTicketCommand(
    Guid TenantId,
    string Subject,
    string Category,
    SupportTicketPriority Priority,
    string InitialMessage,
    string? ReporterEmail = null) : IRequest<PlatformSupportTicketDto>;

internal sealed class CreatePlatformSupportTicketCommandValidator : AbstractValidator<CreatePlatformSupportTicketCommand>
{
    public CreatePlatformSupportTicketCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.InitialMessage).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.ReporterEmail).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.ReporterEmail));
    }
}

internal sealed class CreatePlatformSupportTicketCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformSupportTicketCommand, PlatformSupportTicketDto>
{
    public async Task<PlatformSupportTicketDto> Handle(
        CreatePlatformSupportTicketCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var now = timeProvider.GetUtcNow();
        var reporter = string.IsNullOrWhiteSpace(request.ReporterEmail)
            ? (tenant.ContactEmail ?? currentUser.Email ?? "support@vinaexam.vn")
            : request.ReporterEmail.Trim();

        var ticket = PlatformSupportTicket.Create(
            tenant.Id, tenant.Slug, request.Subject, request.Category, request.Priority, reporter, now);

        dbContext.PlatformSupportTickets.Add(ticket);
        dbContext.PlatformSupportTicketMessages.Add(PlatformSupportTicketMessage.Create(
            ticket.Id,
            currentUser.Email ?? reporter,
            isPlatformStaff: true,
            isInternalNote: false,
            request.InitialMessage,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformSupportTicketDto(
            ticket.Id, ticket.TicketCode, ticket.TenantId, ticket.TenantSlug, ticket.Subject, ticket.Category,
            ticket.Priority, ticket.Status, ticket.ReporterEmail, ticket.AssignedToEmail,
            ticket.CreatedAt, ticket.UpdatedAt, ticket.ResolvedAt, 1);
    }
}

public sealed record CreateTenantSupportTicketCommand(
    string Subject,
    string Category,
    SupportTicketPriority Priority,
    string InitialMessage) : IRequest<PlatformSupportTicketDto>;

internal sealed class CreateTenantSupportTicketCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateTenantSupportTicketCommand, PlatformSupportTicketDto>
{
    public async Task<PlatformSupportTicketDto> Handle(
        CreateTenantSupportTicketCommand request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == tenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(tenantId);

        var now = timeProvider.GetUtcNow();
        var reporter = currentUser.Email ?? tenant.ContactEmail ?? "admin@tenant";
        var ticket = PlatformSupportTicket.Create(
            tenant.Id, tenant.Slug, request.Subject, request.Category, request.Priority, reporter, now);

        dbContext.PlatformSupportTickets.Add(ticket);
        dbContext.PlatformSupportTicketMessages.Add(PlatformSupportTicketMessage.Create(
            ticket.Id,
            reporter,
            isPlatformStaff: false,
            isInternalNote: false,
            request.InitialMessage,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformSupportTicketDto(
            ticket.Id, ticket.TicketCode, ticket.TenantId, ticket.TenantSlug, ticket.Subject, ticket.Category,
            ticket.Priority, ticket.Status, ticket.ReporterEmail, ticket.AssignedToEmail,
            ticket.CreatedAt, ticket.UpdatedAt, ticket.ResolvedAt, 1);
    }
}

public sealed record ReplyPlatformSupportTicketCommand(
    Guid TicketId,
    string Body,
    bool IsInternalNote = false) : IRequest<PlatformSupportTicketMessageDto>;

internal sealed class ReplyPlatformSupportTicketCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ReplyPlatformSupportTicketCommand, PlatformSupportTicketMessageDto>
{
    public async Task<PlatformSupportTicketMessageDto> Handle(
        ReplyPlatformSupportTicketCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await dbContext.PlatformSupportTickets
            .SingleOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSupportTicket>(request.TicketId);

        var now = timeProvider.GetUtcNow();
        var msg = PlatformSupportTicketMessage.Create(
            ticket.Id,
            currentUser.Email ?? "superadmin",
            isPlatformStaff: true,
            request.IsInternalNote,
            request.Body,
            now);

        ticket.Touch(now);
        dbContext.PlatformSupportTicketMessages.Add(msg);

        if (!request.IsInternalNote && !string.IsNullOrWhiteSpace(ticket.ReporterEmail) && ticket.ReporterEmail.Contains('@', StringComparison.Ordinal))
        {
            var payload = new EmailOutboxPayload(
                ticket.ReporterEmail,
                $"[VinaExam Support {ticket.TicketCode}] {ticket.Subject}",
                $"<p>Phản hồi mới từ đội ngũ hỗ trợ VinaExam cho yêu cầu <strong>{WebUtility.HtmlEncode(ticket.TicketCode)}</strong>:</p><p>{WebUtility.HtmlEncode(msg.Body)}</p>");
            dbContext.OutboxMessages.Add(OutboxMessage.Create(
                EmailOutboxPayload.OutboxType,
                JsonSerializer.Serialize(payload),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformSupportTicketMessageDto(
            msg.Id, msg.AuthorEmail, msg.IsPlatformStaff, msg.IsInternalNote, msg.Body, msg.CreatedAt);
    }
}

public sealed record UpdatePlatformSupportTicketCommand(
    Guid TicketId,
    SupportTicketStatus Status,
    SupportTicketPriority Priority,
    string? AssignedToEmail) : IRequest;

internal sealed class UpdatePlatformSupportTicketCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<UpdatePlatformSupportTicketCommand>
{
    public async Task Handle(UpdatePlatformSupportTicketCommand request, CancellationToken cancellationToken)
    {
        var ticket = await dbContext.PlatformSupportTickets
            .SingleOrDefaultAsync(t => t.Id == request.TicketId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSupportTicket>(request.TicketId);

        ticket.UpdateMeta(request.Status, request.Priority, request.AssignedToEmail, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/* ========================================================================== */
/* 6.3 Custom Domains & DNS Verification (ADR-045)                            */
/* ========================================================================== */

public sealed record TenantCustomDomainDto(
    Guid Id,
    Guid TenantId,
    string TenantName,
    string TenantSlug,
    string Hostname,
    string VerificationTxtHost,
    string VerificationToken,
    CustomDomainStatus Status,
    string TlsMode,
    DateTimeOffset? LastCheckedAt,
    DateTimeOffset? VerifiedAt,
    string? FailureReason,
    DateTimeOffset CreatedAt);

public sealed record GetTenantCustomDomainsQuery(Guid? TenantId = null) : IRequest<IReadOnlyList<TenantCustomDomainDto>>;

internal sealed class GetTenantCustomDomainsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetTenantCustomDomainsQuery, IReadOnlyList<TenantCustomDomainDto>>
{
    public async Task<IReadOnlyList<TenantCustomDomainDto>> Handle(
        GetTenantCustomDomainsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.TenantCustomDomains.AsNoTracking();
        if (request.TenantId.HasValue) query = query.Where(d => d.TenantId == request.TenantId.Value);

        var domains = await query.OrderByDescending(d => d.CreatedAt).ToListAsync(cancellationToken);
        var tenants = await dbContext.Tenants
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Id, t => new { t.Name, t.Slug }, cancellationToken);

        return domains.Select(d =>
        {
            tenants.TryGetValue(d.TenantId, out var t);
            return new TenantCustomDomainDto(
                d.Id,
                d.TenantId,
                t?.Name ?? "-",
                t?.Slug ?? "-",
                d.Hostname,
                $"_vinaexam-verify.{d.Hostname}",
                d.VerificationToken,
                d.Status,
                d.TlsMode,
                d.LastCheckedAt,
                d.VerifiedAt,
                d.FailureReason,
                d.CreatedAt);
        }).ToList();
    }
}

public sealed record RegisterTenantCustomDomainCommand(
    Guid TenantId,
    string Hostname,
    string? TlsMode = "CloudflareForSaaS") : IRequest<TenantCustomDomainDto>;

internal sealed class RegisterTenantCustomDomainCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RegisterTenantCustomDomainCommand, TenantCustomDomainDto>
{
    public async Task<TenantCustomDomainDto> Handle(
        RegisterTenantCustomDomainCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(request.TenantId);

        var normalized = TenantCustomDomain.NormalizeHostname(request.Hostname);
        if (await dbContext.TenantCustomDomains.AnyAsync(d => d.Hostname == normalized && d.Status != CustomDomainStatus.Revoked, cancellationToken))
        {
            throw new ConflictException($"Custom domain '{normalized}' is already registered.");
        }

        var now = timeProvider.GetUtcNow();
        var domain = TenantCustomDomain.Register(tenant.Id, normalized, request.TlsMode, now);
        dbContext.TenantCustomDomains.Add(domain);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "TenantCustomDomainRegistered",
            currentUser.Email,
            nameof(TenantCustomDomain),
            domain.Id.ToString(),
            JsonSerializer.Serialize(new { tenant.Slug, domain.Hostname, domain.TlsMode }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new TenantCustomDomainDto(
            domain.Id, tenant.Id, tenant.Name, tenant.Slug, domain.Hostname,
            $"_vinaexam-verify.{domain.Hostname}", domain.VerificationToken,
            domain.Status, domain.TlsMode, domain.LastCheckedAt, domain.VerifiedAt, domain.FailureReason, domain.CreatedAt);
    }
}

public sealed record VerifyTenantCustomDomainCommand(
    Guid DomainId,
    bool ForceManualVerify = false) : IRequest<TenantCustomDomainDto>;

internal sealed class VerifyTenantCustomDomainCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<VerifyTenantCustomDomainCommand, TenantCustomDomainDto>
{
    public async Task<TenantCustomDomainDto> Handle(
        VerifyTenantCustomDomainCommand request,
        CancellationToken cancellationToken)
    {
        var domain = await dbContext.TenantCustomDomains
            .SingleOrDefaultAsync(d => d.Id == request.DomainId, cancellationToken)
            ?? throw NotFoundException.For<TenantCustomDomain>(request.DomainId);

        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == domain.TenantId, cancellationToken)
            ?? throw NotFoundException.For<Tenant>(domain.TenantId);

        var now = timeProvider.GetUtcNow();
        if (request.ForceManualVerify)
        {
            domain.MarkVerified(now);
        }
        else
        {
            try
            {
                var addresses = await Dns.GetHostAddressesAsync(domain.Hostname, cancellationToken);
                if (addresses.Length > 0)
                {
                    domain.MarkVerified(now);
                }
                else
                {
                    domain.MarkVerificationFailed("DNS lookup returned no A/AAAA/CNAME records.", now);
                }
            }
            catch (Exception ex)
            {
                domain.MarkVerificationFailed($"DNS lookup failed: {ex.Message}", now);
            }
        }

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "TenantCustomDomainChecked",
            currentUser.Email,
            nameof(TenantCustomDomain),
            domain.Id.ToString(),
            JsonSerializer.Serialize(new { domain.Hostname, domain.Status, request.ForceManualVerify }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove($"g:custom-domain:{domain.Hostname}");

        return new TenantCustomDomainDto(
            domain.Id, tenant.Id, tenant.Name, tenant.Slug, domain.Hostname,
            $"_vinaexam-verify.{domain.Hostname}", domain.VerificationToken,
            domain.Status, domain.TlsMode, domain.LastCheckedAt, domain.VerifiedAt, domain.FailureReason, domain.CreatedAt);
    }
}

public sealed record RevokeTenantCustomDomainCommand(Guid DomainId, string Reason) : IRequest;

internal sealed class RevokeTenantCustomDomainCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<RevokeTenantCustomDomainCommand>
{
    public async Task Handle(RevokeTenantCustomDomainCommand request, CancellationToken cancellationToken)
    {
        var domain = await dbContext.TenantCustomDomains
            .SingleOrDefaultAsync(d => d.Id == request.DomainId, cancellationToken)
            ?? throw NotFoundException.For<TenantCustomDomain>(request.DomainId);

        var now = timeProvider.GetUtcNow();
        domain.Revoke(request.Reason, now);

        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "TenantCustomDomainRevoked",
            currentUser.Email,
            nameof(TenantCustomDomain),
            domain.Id.ToString(),
            JsonSerializer.Serialize(new { domain.Hostname, request.Reason }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove($"g:custom-domain:{domain.Hostname}");
    }
}

/* ========================================================================== */
/* 6.4 Retention Cohort Analysis (ADR-046)                                    */
/* ========================================================================== */

public sealed record RetentionCohortRowDto(
    string CohortMonth,
    int CohortSize,
    int ActiveNowCount,
    int PaidConvertedCount,
    decimal PaidConversionRatePercent,
    decimal TotalPaidRevenueVnd,
    IReadOnlyList<decimal?> MonthlyRetentionPercent);

public sealed record PlatformRetentionCohortsDto(
    int MonthsAnalyzed,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<RetentionCohortRowDto> Cohorts);

public sealed record GetPlatformRetentionCohortsQuery(int Months = 6) : IRequest<PlatformRetentionCohortsDto>;

internal sealed class GetPlatformRetentionCohortsQueryHandler(
    IAppDbContext dbContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformRetentionCohortsQuery, PlatformRetentionCohortsDto>
{
    public async Task<PlatformRetentionCohortsDto> Handle(
        GetPlatformRetentionCohortsQuery request,
        CancellationToken cancellationToken)
    {
        var months = Math.Clamp(request.Months, 3, 12);
        return await cache.GetOrCreateAsync(
            $"g:platform:cohorts:{months}",
            async ct =>
            {
                var now = timeProvider.GetUtcNow();
                var currentMonthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
                var startMonth = currentMonthStart.AddMonths(-(months - 1));

                var tenants = await dbContext.Tenants
                    .AsNoTracking()
                    .Where(t => t.CreatedAt >= startMonth)
                    .Select(t => new { t.Id, t.CreatedAt, t.Status, t.LockedAt })
                    .ToListAsync(ct);

                var paidInvoices = await dbContext.PlatformSubscriptionInvoices
                    .AsNoTracking()
                    .Where(i => i.Status == PlatformInvoiceStatus.Paid)
                    .GroupBy(i => i.TenantId)
                    .Select(g => new { TenantId = g.Key, TotalVnd = g.Sum(x => x.AmountVnd) })
                    .ToDictionaryAsync(x => x.TenantId, x => x.TotalVnd, ct);

                var rows = new List<RetentionCohortRowDto>(months);
                for (var i = 0; i < months; i++)
                {
                    var mStart = startMonth.AddMonths(i);
                    var mEnd = mStart.AddMonths(1);
                    var label = mStart.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);

                    var cohort = tenants.Where(t => t.CreatedAt >= mStart && t.CreatedAt < mEnd).ToList();
                    var size = cohort.Count;
                    var activeNow = cohort.Count(t => t.Status == TenantStatus.Active);
                    var paidConverted = cohort.Count(t => paidInvoices.ContainsKey(t.Id));
                    var totalPaidVnd = cohort.Sum(t => paidInvoices.GetValueOrDefault(t.Id));
                    var conversionPct = size == 0 ? 0m : Math.Round(paidConverted * 100m / size, 1);

                    var offsets = new List<decimal?>(months);
                    for (var offset = 0; offset < months; offset++)
                    {
                        var checkEnd = mStart.AddMonths(offset + 1);
                        if (mStart.AddMonths(offset) > currentMonthStart)
                        {
                            offsets.Add(null);
                            continue;
                        }

                        if (size == 0)
                        {
                            offsets.Add(0m);
                            continue;
                        }

                        var retained = cohort.Count(t =>
                            t.Status == TenantStatus.Active
                            || (t.LockedAt.HasValue && t.LockedAt.Value >= checkEnd));
                        offsets.Add(Math.Round(retained * 100m / size, 1));
                    }

                    rows.Add(new RetentionCohortRowDto(
                        label, size, activeNow, paidConverted, conversionPct, totalPaidVnd, offsets));
                }

                return new PlatformRetentionCohortsDto(months, now, rows);
            },
            TimeSpan.FromSeconds(120),
            cancellationToken);
    }
}

/* ========================================================================== */
/* 6.5 Backup Status & Restore Drill Logs (ADR-047)                           */
/* ========================================================================== */

public sealed record PlatformBackupRecordDto(
    Guid Id,
    string Provider,
    string Environment,
    BackupRunStatus Status,
    long SizeBytes,
    int DurationSeconds,
    string? StorageLocation,
    string? ChecksumSha256,
    string? ErrorMessage,
    DateTimeOffset RecordedAt);

public sealed record PlatformRestoreDrillLogDto(
    Guid Id,
    Guid? BackupRecordId,
    string PerformedByEmail,
    string TargetEnvironment,
    int ActualRtoSeconds,
    bool Passed,
    string Notes,
    DateTimeOffset PerformedAt);

public sealed record PlatformBackupsOverviewDto(
    DateTimeOffset? LastSuccessfulBackupAt,
    double? HoursSinceLastSuccess,
    decimal SuccessRate30DaysPercent,
    DateTimeOffset? LastRestoreDrillAt,
    bool? LastRestoreDrillPassed,
    IReadOnlyList<PlatformBackupRecordDto> Backups,
    IReadOnlyList<PlatformRestoreDrillLogDto> RestoreDrills);

public sealed record GetPlatformBackupsAndDrillsQuery : IRequest<PlatformBackupsOverviewDto>;

internal sealed class GetPlatformBackupsAndDrillsQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetPlatformBackupsAndDrillsQuery, PlatformBackupsOverviewDto>
{
    public async Task<PlatformBackupsOverviewDto> Handle(
        GetPlatformBackupsAndDrillsQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var backups = await dbContext.PlatformBackupRecords
            .AsNoTracking()
            .OrderByDescending(b => b.RecordedAt)
            .Take(30)
            .Select(b => new PlatformBackupRecordDto(
                b.Id, b.Provider, b.Environment, b.Status, b.SizeBytes, b.DurationSeconds,
                b.StorageLocation, b.ChecksumSha256, b.ErrorMessage, b.RecordedAt))
            .ToListAsync(cancellationToken);

        var drills = await dbContext.PlatformRestoreDrillLogs
            .AsNoTracking()
            .OrderByDescending(d => d.PerformedAt)
            .Take(20)
            .Select(d => new PlatformRestoreDrillLogDto(
                d.Id, d.BackupRecordId, d.PerformedByEmail, d.TargetEnvironment,
                d.ActualRtoSeconds, d.Passed, d.Notes, d.PerformedAt))
            .ToListAsync(cancellationToken);

        var lastSuccess = backups.FirstOrDefault(b => b.Status == BackupRunStatus.Success)?.RecordedAt;
        var hoursSince = lastSuccess.HasValue ? Math.Round((now - lastSuccess.Value).TotalHours, 1) : (double?)null;

        var cutoff = now.AddDays(-30);
        var recent30 = backups.Where(b => b.RecordedAt >= cutoff).ToList();
        var successRate = recent30.Count == 0
            ? 0m
            : Math.Round(recent30.Count(b => b.Status == BackupRunStatus.Success) * 100m / recent30.Count, 1);

        var lastDrill = drills.FirstOrDefault();

        return new PlatformBackupsOverviewDto(
            lastSuccess,
            hoursSince,
            successRate,
            lastDrill?.PerformedAt,
            lastDrill?.Passed,
            backups,
            drills);
    }
}

public sealed record ReportPlatformBackupCommand(
    string Provider,
    string Environment,
    BackupRunStatus Status,
    long SizeBytes,
    int DurationSeconds,
    string? StorageLocation,
    string? ChecksumSha256,
    string? ErrorMessage) : IRequest<PlatformBackupRecordDto>;

internal sealed class ReportPlatformBackupCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<ReportPlatformBackupCommand, PlatformBackupRecordDto>
{
    public async Task<PlatformBackupRecordDto> Handle(ReportPlatformBackupCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var rec = PlatformBackupRecord.Record(
            request.Provider, request.Environment, request.Status, request.SizeBytes,
            request.DurationSeconds, request.StorageLocation, request.ChecksumSha256, request.ErrorMessage, now);

        dbContext.PlatformBackupRecords.Add(rec);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformBackupRecordDto(
            rec.Id, rec.Provider, rec.Environment, rec.Status, rec.SizeBytes, rec.DurationSeconds,
            rec.StorageLocation, rec.ChecksumSha256, rec.ErrorMessage, rec.RecordedAt);
    }
}

public sealed record RecordRestoreDrillCommand(
    Guid? BackupRecordId,
    string TargetEnvironment,
    int ActualRtoSeconds,
    bool Passed,
    string Notes) : IRequest<PlatformRestoreDrillLogDto>;

internal sealed class RecordRestoreDrillCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecordRestoreDrillCommand, PlatformRestoreDrillLogDto>
{
    public async Task<PlatformRestoreDrillLogDto> Handle(RecordRestoreDrillCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var drill = PlatformRestoreDrillLog.Record(
            request.BackupRecordId,
            currentUser.Email ?? "superadmin",
            request.TargetEnvironment,
            request.ActualRtoSeconds,
            request.Passed,
            request.Notes,
            now);

        dbContext.PlatformRestoreDrillLogs.Add(drill);
        await PlatformAuditChainWriter.AppendAsync(
            dbContext,
            "PlatformRestoreDrillRecorded",
            currentUser.Email,
            nameof(PlatformRestoreDrillLog),
            drill.Id.ToString(),
            JsonSerializer.Serialize(new { drill.TargetEnvironment, drill.ActualRtoSeconds, drill.Passed }),
            now,
            cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PlatformRestoreDrillLogDto(
            drill.Id, drill.BackupRecordId, drill.PerformedByEmail, drill.TargetEnvironment,
            drill.ActualRtoSeconds, drill.Passed, drill.Notes, drill.PerformedAt);
    }
}

/* ========================================================================== */
/* 6.6 Public Status Page & Incident Management (ADR-048)                     */
/* ========================================================================== */

public sealed record PublicStatusComponentDto(
    string Name,
    string Status,
    string Summary);

public sealed record PublicStatusMaintenanceDto(
    Guid Id,
    string Message,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset? EstimatedEndsAtUtc);

public sealed record PlatformStatusIncidentDto(
    Guid Id,
    string Title,
    string Component,
    StatusIncidentSeverity Severity,
    StatusIncidentState State,
    string Message,
    bool IsPublic,
    string CreatedByEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record PublicStatusPageDto(
    string OverallStatus,
    DateTimeOffset CheckedAt,
    IReadOnlyList<PublicStatusComponentDto> Components,
    IReadOnlyList<PublicStatusMaintenanceDto> ActiveMaintenanceWindows,
    IReadOnlyList<PlatformStatusIncidentDto> ActiveIncidents,
    IReadOnlyList<PlatformStatusIncidentDto> RecentResolvedIncidents);

public sealed record GetPublicStatusPageQuery : IRequest<PublicStatusPageDto>;

internal sealed class GetPublicStatusPageQueryHandler(
    IAppDbContext dbContext,
    WorkerHeartbeatRegistry heartbeats,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GetPublicStatusPageQuery, PublicStatusPageDto>
{
    public async Task<PublicStatusPageDto> Handle(GetPublicStatusPageQuery request, CancellationToken cancellationToken)
    {
        return await cache.GetOrCreateAsync(
            "g:public:status",
            async ct =>
            {
                var now = timeProvider.GetUtcNow();
                var dbHealthy = true;
                try
                {
                    _ = await dbContext.Plans.AsNoTracking().AnyAsync(ct);
                }
                catch
                {
                    dbHealthy = false;
                }

                var workers = heartbeats.GetSnapshots(now, 3, 60);
                var staleWorkers = workers.Count(w => w.IsStale);

                var activeWindows = await dbContext.PlatformMaintenanceWindows
                    .AsNoTracking()
                    .Where(w => w.IsActive && w.TenantId == null && w.StartsAt <= now.AddHours(24)
                        && (w.EstimatedEndsAt == null || w.EstimatedEndsAt >= now))
                    .OrderBy(w => w.StartsAt)
                    .Select(w => new PublicStatusMaintenanceDto(w.Id, w.Message, w.StartsAt, w.EstimatedEndsAt))
                    .ToListAsync(ct);

                var publicIncidents = await dbContext.PlatformStatusIncidents
                    .AsNoTracking()
                    .Where(i => i.IsPublic)
                    .OrderByDescending(i => i.CreatedAt)
                    .Take(20)
                    .Select(i => new PlatformStatusIncidentDto(
                        i.Id, i.Title, i.Component, i.Severity, i.State, i.Message,
                        i.IsPublic, string.Empty, i.CreatedAt, i.UpdatedAt, i.ResolvedAt))
                    .ToListAsync(ct);

                var activeIncidents = publicIncidents.Where(i => i.State != StatusIncidentState.Resolved).ToList();
                var resolvedIncidents = publicIncidents.Where(i => i.State == StatusIncidentState.Resolved).Take(10).ToList();

                string ComponentStatus(string name, string defaultStatus)
                {
                    var inc = activeIncidents.FirstOrDefault(i => i.Component.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (inc is null) return defaultStatus;
                    return inc.Severity == StatusIncidentSeverity.Critical ? "Outage"
                        : inc.Severity == StatusIncidentSeverity.Maintenance ? "Maintenance"
                        : "Degraded";
                }

                var components = new List<PublicStatusComponentDto>
                {
                    new("Api", ComponentStatus("Api", "Operational"), "Core REST API & Authentication"),
                    new("Database", ComponentStatus("Database", dbHealthy ? "Operational" : "Outage"), "PostgreSQL Primary Database"),
                    new("BackgroundWorkers", ComponentStatus("BackgroundWorkers", staleWorkers > 0 ? "Degraded" : "Operational"), "Auto-submit, Billing & Email Workers"),
                    new("Email", ComponentStatus("Email", "Operational"), "Transactional Email Outbox"),
                    new("Storage", ComponentStatus("Storage", "Operational"), "Media & Document Storage"),
                    new("AiAssistant", ComponentStatus("AiAssistant", "Operational"), "AI Question & Study Assistant"),
                };

                var overall = components.Any(c => c.Status == "Outage") || !dbHealthy ? "Outage"
                    : activeWindows.Any(w => w.StartsAtUtc <= now) ? "Maintenance"
                    : components.Any(c => c.Status == "Degraded") || activeIncidents.Count > 0 ? "Degraded"
                    : "Operational";

                return new PublicStatusPageDto(overall, now, components, activeWindows, activeIncidents, resolvedIncidents);
            },
            TimeSpan.FromSeconds(30),
            cancellationToken);
    }
}

public sealed record GetPlatformStatusIncidentsQuery : IRequest<IReadOnlyList<PlatformStatusIncidentDto>>;

internal sealed class GetPlatformStatusIncidentsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetPlatformStatusIncidentsQuery, IReadOnlyList<PlatformStatusIncidentDto>>
{
    public async Task<IReadOnlyList<PlatformStatusIncidentDto>> Handle(
        GetPlatformStatusIncidentsQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.PlatformStatusIncidents
            .AsNoTracking()
            .OrderByDescending(i => i.CreatedAt)
            .Take(50)
            .Select(i => new PlatformStatusIncidentDto(
                i.Id, i.Title, i.Component, i.Severity, i.State, i.Message,
                i.IsPublic, i.CreatedByEmail, i.CreatedAt, i.UpdatedAt, i.ResolvedAt))
            .ToListAsync(cancellationToken);
}

public sealed record CreatePlatformStatusIncidentCommand(
    string Title,
    string Component,
    StatusIncidentSeverity Severity,
    string Message,
    bool IsPublic = true) : IRequest<PlatformStatusIncidentDto>;

internal sealed class CreatePlatformStatusIncidentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<CreatePlatformStatusIncidentCommand, PlatformStatusIncidentDto>
{
    public async Task<PlatformStatusIncidentDto> Handle(
        CreatePlatformStatusIncidentCommand request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var inc = PlatformStatusIncident.Create(
            request.Title, request.Component, request.Severity, request.Message,
            request.IsPublic, currentUser.Email ?? "superadmin", now);

        dbContext.PlatformStatusIncidents.Add(inc);
        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove("g:public:status");

        return new PlatformStatusIncidentDto(
            inc.Id, inc.Title, inc.Component, inc.Severity, inc.State, inc.Message,
            inc.IsPublic, inc.CreatedByEmail, inc.CreatedAt, inc.UpdatedAt, inc.ResolvedAt);
    }
}

public sealed record UpdatePlatformStatusIncidentCommand(
    Guid IncidentId,
    StatusIncidentState State,
    string Message,
    bool IsPublic) : IRequest;

internal sealed class UpdatePlatformStatusIncidentCommandHandler(
    IAppDbContext dbContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<UpdatePlatformStatusIncidentCommand>
{
    public async Task Handle(UpdatePlatformStatusIncidentCommand request, CancellationToken cancellationToken)
    {
        var inc = await dbContext.PlatformStatusIncidents
            .SingleOrDefaultAsync(i => i.Id == request.IncidentId, cancellationToken)
            ?? throw NotFoundException.For<PlatformStatusIncident>(request.IncidentId);

        inc.Update(request.State, request.Message, request.IsPublic, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        cache.Remove("g:public:status");
    }
}
