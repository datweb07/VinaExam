using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Application.Features.Platform;

// The platform tables are not tenant-filtered, so every query here narrows to the caller's own tenant itself.

public sealed record TenantLegalDocumentDto(
    Guid Id,
    LegalDocumentType DocType,
    string Version,
    string Summary,
    DateTimeOffset EffectiveAt,
    DateTimeOffset? AcceptedAt,
    string? AcceptedByEmail);

public sealed record TenantGovernanceDto(
    bool AllowPlatformSupportAccess,
    IReadOnlyList<TenantLegalDocumentDto> LegalDocuments);

public sealed record GetTenantGovernanceQuery : IRequest<TenantGovernanceDto>;

internal sealed class GetTenantGovernanceQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext)
    : IRequestHandler<GetTenantGovernanceQuery, TenantGovernanceDto>
{
    public async Task<TenantGovernanceDto> Handle(GetTenantGovernanceQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var allowsSupport = await dbContext.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId)
            .Select(t => t.AllowPlatformSupportAccess)
            .SingleAsync(cancellationToken);
        var documents = await dbContext.LegalDocumentVersions.AsNoTracking()
            .Where(v => v.IsActive)
            .OrderBy(v => v.DocType)
            .ThenByDescending(v => v.EffectiveAt)
            .ToListAsync(cancellationToken);
        var consents = await dbContext.TenantLegalConsents.AsNoTracking()
            .Where(c => c.TenantId == tenantId)
            .ToDictionaryAsync(c => c.DocumentVersionId, cancellationToken);

        return new TenantGovernanceDto(allowsSupport, documents.Select(v =>
        {
            var consent = consents.GetValueOrDefault(v.Id);
            return new TenantLegalDocumentDto(
                v.Id, v.DocType, v.Version, v.Summary, v.EffectiveAt, consent?.AcceptedAt, consent?.AcceptedByEmail);
        }).ToList());
    }
}

public sealed record GetTenantSupportTicketsQuery : IRequest<IReadOnlyList<PlatformSupportTicketDto>>;

internal sealed class GetTenantSupportTicketsQueryHandler(ISender sender, ITenantContext tenantContext)
    : IRequestHandler<GetTenantSupportTicketsQuery, IReadOnlyList<PlatformSupportTicketDto>>
{
    // MessageCount and AssignedToEmail would reveal internal notes and staff, so they are blanked for the center.
    public async Task<IReadOnlyList<PlatformSupportTicketDto>> Handle(
        GetTenantSupportTicketsQuery request, CancellationToken cancellationToken) =>
        (await sender.Send(new GetPlatformSupportTicketsQuery(TenantId: tenantContext.GetRequiredTenantId()), cancellationToken))
        .Select(t => t with { MessageCount = 0, AssignedToEmail = null })
        .ToList();
}

public sealed record GetTenantSupportTicketQuery(Guid TicketId) : IRequest<PlatformSupportTicketDetailDto>;

internal sealed class GetTenantSupportTicketQueryHandler(ISender sender, ITenantContext tenantContext)
    : IRequestHandler<GetTenantSupportTicketQuery, PlatformSupportTicketDetailDto>
{
    public async Task<PlatformSupportTicketDetailDto> Handle(
        GetTenantSupportTicketQuery request, CancellationToken cancellationToken)
    {
        var detail = await sender.Send(new GetPlatformSupportTicketDetailQuery(request.TicketId), cancellationToken);
        if (detail.Ticket.TenantId != tenantContext.GetRequiredTenantId())
        {
            throw NotFoundException.For<PlatformSupportTicket>(request.TicketId);
        }

        var visible = detail.Messages.Where(m => !m.IsInternalNote).ToList();
        return new PlatformSupportTicketDetailDto(
            detail.Ticket with { MessageCount = visible.Count, AssignedToEmail = null }, visible);
    }
}

public sealed record ReplyTenantSupportTicketCommand(Guid TicketId, string Body) : IRequest<PlatformSupportTicketMessageDto>;

public sealed class ReplyTenantSupportTicketCommandValidator : AbstractValidator<ReplyTenantSupportTicketCommand>
{
    public ReplyTenantSupportTicketCommandValidator()
    {
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

internal sealed class ReplyTenantSupportTicketCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ReplyTenantSupportTicketCommand, PlatformSupportTicketMessageDto>
{
    public async Task<PlatformSupportTicketMessageDto> Handle(
        ReplyTenantSupportTicketCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var ticket = await dbContext.PlatformSupportTickets
            .SingleOrDefaultAsync(t => t.Id == request.TicketId && t.TenantId == tenantId, cancellationToken)
            ?? throw NotFoundException.For<PlatformSupportTicket>(request.TicketId);

        var now = timeProvider.GetUtcNow();
        ticket.RecordCustomerReply(now);
        var message = PlatformSupportTicketMessage.Create(
            ticket.Id, currentUser.Email ?? ticket.ReporterEmail, isPlatformStaff: false, isInternalNote: false, request.Body, now);
        dbContext.PlatformSupportTicketMessages.Add(message);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new PlatformSupportTicketMessageDto(
            message.Id, message.AuthorEmail, message.IsPlatformStaff, message.IsInternalNote, message.Body, message.CreatedAt);
    }
}

public sealed class CreateTenantSupportTicketCommandValidator : AbstractValidator<CreateTenantSupportTicketCommand>
{
    public CreateTenantSupportTicketCommandValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).MaximumLength(50);
        RuleFor(x => x.Priority).IsInEnum();
        RuleFor(x => x.InitialMessage).NotEmpty().MaximumLength(4000);
    }
}
