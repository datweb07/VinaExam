using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Common.Pagination;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Billing;

public sealed record GetInvoicesQuery : PagedRequest, IRequest<PagedResult<InvoiceSummaryDto>>
{
    public Guid? StudentId { get; init; }

    public InvoiceStatus? Status { get; init; }
}

internal sealed class GetInvoicesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetInvoicesQuery, PagedResult<InvoiceSummaryDto>>
{
    public async Task<PagedResult<InvoiceSummaryDto>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = from inv in dbContext.Invoices.AsNoTracking()
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on inv.StudentId equals u.Id
                    select new { Invoice = inv, StudentName = u.FullName };

        if (currentUser.Role == UserRole.Teacher)
        {
            throw new ForbiddenException("Teachers cannot access student invoices.");
        }

        if (currentUser.Role == UserRole.Student && currentUser.UserId.HasValue)
        {
            query = query.Where(x => x.Invoice.StudentId == currentUser.UserId.Value);
        }
        else if (currentUser.Role == UserRole.Parent && currentUser.UserId.HasValue)
        {
            var childIds = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => l.ParentId == currentUser.UserId.Value)
                .Select(l => l.StudentId)
                .ToListAsync(cancellationToken);
            if (request.StudentId.HasValue)
            {
                childIds = childIds.Where(id => id == request.StudentId.Value).ToList();
            }

            query = query.Where(x => childIds.Contains(x.Invoice.StudentId));
        }
        else if (request.StudentId.HasValue)
        {
            query = query.Where(x => x.Invoice.StudentId == request.StudentId.Value);
        }

        if (currentUser.BranchScope is { } branches)
        {
            query = query.Where(x => dbContext.ClassGroups.Any(c => c.Id == x.Invoice.ClassGroupId && branches.Contains(c.BranchId!.Value)));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.Invoice.Status == request.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862 // EF Core translates ToLower() to SQL LOWER().
            query = query.Where(x => x.Invoice.InvoiceCode.ToLower().Contains(term) || x.StudentName.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        if (string.IsNullOrWhiteSpace(request.SortBy)
            && KeysetCursor.TryDecode(request.Cursor, out var cursorTs, out var cursorId))
        {
            var pageSize = request.NormalizedPageSize;
            var batch = await query
                .Where(x => x.Invoice.CreatedAt < cursorTs
                    || (x.Invoice.CreatedAt == cursorTs && x.Invoice.Id.CompareTo(cursorId) < 0))
                .OrderByDescending(x => x.Invoice.CreatedAt)
                .ThenByDescending(x => x.Invoice.Id)
                .Take(pageSize + 1)
                .Select(x => new InvoiceSummaryDto(
                    x.Invoice.Id,
                    x.Invoice.InvoiceCode,
                    x.Invoice.StudentId,
                    x.StudentName,
                    x.Invoice.ClassGroupId,
                    x.Invoice.Description,
                    x.Invoice.OriginalAmount,
                    x.Invoice.DiscountAmount,
                    x.Invoice.OriginalAmount - x.Invoice.DiscountAmount,
                    x.Invoice.PaidAmount,
                    x.Invoice.RefundedAmount,
                    x.Invoice.OriginalAmount - x.Invoice.DiscountAmount - x.Invoice.PaidAmount < 0
                        ? 0
                        : x.Invoice.OriginalAmount - x.Invoice.DiscountAmount - x.Invoice.PaidAmount,
                    x.Invoice.DueDate,
                    x.Invoice.Status,
                    x.Invoice.CreatedAt))
                .ToListAsync(cancellationToken);

            var hasNext = batch.Count > pageSize;
            if (hasNext)
            {
                batch.RemoveAt(batch.Count - 1);
            }

            var nextCursor = hasNext && batch.Count > 0
                ? KeysetCursor.Encode(batch[^1].CreatedAt, batch[^1].Id)
                : null;

            return new PagedResult<InvoiceSummaryDto>(batch, request.NormalizedPage, pageSize, TotalCount: -1, nextCursor);
        }

        var isDefaultDesc = string.IsNullOrWhiteSpace(request.SortBy);
        var ordered = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("DUEDATE", false) => query.OrderBy(x => x.Invoice.DueDate).ThenByDescending(x => x.Invoice.Id),
            ("DUEDATE", true) => query.OrderByDescending(x => x.Invoice.DueDate).ThenByDescending(x => x.Invoice.Id),
            ("INVOICECODE", false) => query.OrderBy(x => x.Invoice.InvoiceCode).ThenBy(x => x.Invoice.Id),
            ("INVOICECODE", true) => query.OrderByDescending(x => x.Invoice.InvoiceCode).ThenByDescending(x => x.Invoice.Id),
            ("STATUS", false) => query.OrderBy(x => x.Invoice.Status).ThenByDescending(x => x.Invoice.CreatedAt).ThenByDescending(x => x.Invoice.Id),
            ("STATUS", true) => query.OrderByDescending(x => x.Invoice.Status).ThenByDescending(x => x.Invoice.CreatedAt).ThenByDescending(x => x.Invoice.Id),
            ("PAIDAMOUNT", false) => query.OrderBy(x => x.Invoice.PaidAmount).ThenByDescending(x => x.Invoice.Id),
            ("PAIDAMOUNT", true) => query.OrderByDescending(x => x.Invoice.PaidAmount).ThenByDescending(x => x.Invoice.Id),
            ("CREATEDAT", false) => query.OrderBy(x => x.Invoice.CreatedAt).ThenBy(x => x.Invoice.Id),
            _ => query.OrderByDescending(x => x.Invoice.CreatedAt).ThenByDescending(x => x.Invoice.Id),
        };

        var projected = ordered.Select(x => new InvoiceSummaryDto(
            x.Invoice.Id,
            x.Invoice.InvoiceCode,
            x.Invoice.StudentId,
            x.StudentName,
            x.Invoice.ClassGroupId,
            x.Invoice.Description,
            x.Invoice.OriginalAmount,
            x.Invoice.DiscountAmount,
            x.Invoice.OriginalAmount - x.Invoice.DiscountAmount,
            x.Invoice.PaidAmount,
            x.Invoice.RefundedAmount,
            x.Invoice.OriginalAmount - x.Invoice.DiscountAmount - x.Invoice.PaidAmount < 0
                ? 0
                : x.Invoice.OriginalAmount - x.Invoice.DiscountAmount - x.Invoice.PaidAmount,
            x.Invoice.DueDate,
            x.Invoice.Status,
            x.Invoice.CreatedAt));

        return isDefaultDesc
            ? await projected.ToPagedResultWithCursorAsync(
                request.NormalizedPage,
                request.NormalizedPageSize,
                item => (item.CreatedAt, item.Id),
                cancellationToken)
            : await projected.ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);
    }
}

public sealed record GetInvoiceByIdQuery(Guid Id) : IRequest<InvoiceDetailDto>;

internal sealed class GetInvoiceByIdQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IVietQrService vietQrService) : IRequestHandler<GetInvoiceByIdQuery, InvoiceDetailDto>
{
    public async Task<InvoiceDetailDto> Handle(GetInvoiceByIdQuery request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .AsNoTracking()
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.Id);

        if (currentUser.Role == UserRole.Teacher)
        {
            throw new ForbiddenException("Teachers cannot view student invoices.");
        }

        if (currentUser.Role == UserRole.Student && currentUser.UserId != invoice.StudentId)
        {
            throw new ForbiddenException("You can only view your own invoices.");
        }

        if (currentUser.Role == UserRole.Parent)
        {
            var isChild = currentUser.UserId.HasValue && await dbContext.ParentStudentLinks.AnyAsync(
                l => l.ParentId == currentUser.UserId.Value && l.StudentId == invoice.StudentId,
                cancellationToken);
            if (!isChild)
            {
                throw new ForbiddenException("You can only view invoices for your linked children.");
            }
        }

        var student = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(cancellationToken);

        return await MapDetailAsync(invoice, student.FullName, student.Email, vietQrService, cancellationToken);
    }

    internal static async Task<InvoiceDetailDto> MapDetailAsync(
        Invoice invoice,
        string studentName,
        string studentEmail,
        IVietQrService vietQrService,
        CancellationToken cancellationToken)
    {
        var qr = invoice.BalanceDue > 0m && invoice.Status is InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid
            ? await vietQrService.GenerateQrAsync(invoice.InvoiceCode, invoice.BalanceDue, invoice.Description, cancellationToken)
            : null;

        return new InvoiceDetailDto(
            invoice.Id,
            invoice.InvoiceCode,
            invoice.StudentId,
            studentName,
            studentEmail,
            invoice.ClassGroupId,
            invoice.Description,
            invoice.OriginalAmount,
            invoice.DiscountAmount,
            invoice.NetAmount,
            invoice.PaidAmount,
            invoice.RefundedAmount,
            invoice.BalanceDue,
            invoice.DueDate,
            invoice.Status,
            invoice.CreatedAt,
            qr,
            invoice.LedgerEntries
                .OrderBy(e => e.OccurredAt)
                .Select(e => new LedgerEntryDto(
                    e.Id,
                    e.Type,
                    e.Amount,
                    e.SignedAmount,
                    e.IdempotencyKey,
                    e.ExternalTransactionId,
                    e.Note,
                    e.OccurredAt))
                .ToList());
    }
}

public sealed record CreateInvoiceCommand(
    Guid StudentId,
    Guid? ClassGroupId,
    string Description,
    decimal OriginalAmount,
    decimal DiscountAmount,
    DateOnly DueDate) : IRequest<InvoiceDetailDto>;

internal sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(500);
        RuleFor(x => x.OriginalAmount).GreaterThan(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
    }
}

internal sealed class CreateInvoiceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<CreateInvoiceCommand, InvoiceDetailDto>
{
    public async Task<InvoiceDetailDto> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        var student = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken)
            ?? throw new NotFoundException($"Student '{request.StudentId}' was not found.");

        var now = timeProvider.GetUtcNow();
        var invoice = Invoice.Create(
            Invoice.GenerateCode(now),
            request.StudentId,
            request.ClassGroupId,
            request.Description,
            request.OriginalAmount,
            request.DiscountAmount,
            request.DueDate,
            currentUser.UserId,
            now);

        dbContext.Invoices.Add(invoice);
        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        return await GetInvoiceByIdQueryHandler.MapDetailAsync(invoice, student.FullName, student.Email, vietQrService, cancellationToken);
    }
}

public sealed record ApplyInvoiceDiscountCommand(Guid InvoiceId, decimal Amount, string Reason) : IRequest<InvoiceDetailDto>;

internal sealed class ApplyInvoiceDiscountCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<ApplyInvoiceDiscountCommand, InvoiceDetailDto>
{
    public async Task<InvoiceDetailDto> Handle(ApplyInvoiceDiscountCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        invoice.ApplyDiscount(request.Amount, request.Reason, currentUser.UserId, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        var student = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(cancellationToken);

        return await GetInvoiceByIdQueryHandler.MapDetailAsync(invoice, student.FullName, student.Email, vietQrService, cancellationToken);
    }
}

public sealed record RecordManualPaymentCommand(
    Guid InvoiceId,
    decimal Amount,
    string? ReferenceCode,
    string? Note) : IRequest<InvoiceDetailDto>;

internal sealed class RecordManualPaymentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<RecordManualPaymentCommand, InvoiceDetailDto>
{
    public async Task<InvoiceDetailDto> Handle(RecordManualPaymentCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        var idempotencyKey = string.IsNullOrWhiteSpace(request.ReferenceCode)
            ? null
            : $"MANUAL-{request.ReferenceCode.Trim()}";

        if (idempotencyKey is not null
            && await dbContext.LedgerEntries.AnyAsync(l => l.IdempotencyKey == idempotencyKey, cancellationToken))
        {
            throw new ConflictException($"Payment reference '{request.ReferenceCode}' has already been recorded.");
        }

        invoice.RecordPayment(
            request.Amount,
            request.ReferenceCode,
            request.Note ?? "Manual payment recorded by staff",
            currentUser.UserId,
            timeProvider.GetUtcNow(),
            idempotencyKey);

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        var student = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(cancellationToken);

        return await GetInvoiceByIdQueryHandler.MapDetailAsync(invoice, student.FullName, student.Email, vietQrService, cancellationToken);
    }
}

public sealed record RecordRefundCommand(
    Guid InvoiceId,
    decimal Amount,
    string Reason,
    string? ReferenceCode) : IRequest<InvoiceDetailDto>;

internal sealed class RecordRefundCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    IVietQrService vietQrService,
    TimeProvider timeProvider) : IRequestHandler<RecordRefundCommand, InvoiceDetailDto>
{
    public async Task<InvoiceDetailDto> Handle(RecordRefundCommand request, CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        invoice.RecordRefund(request.Amount, request.ReferenceCode, request.Reason, currentUser.UserId, timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        var student = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(cancellationToken);

        return await GetInvoiceByIdQueryHandler.MapDetailAsync(invoice, student.FullName, student.Email, vietQrService, cancellationToken);
    }
}
