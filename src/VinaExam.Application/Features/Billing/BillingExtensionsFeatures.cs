using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Billing;

// --- Installment Plans ---

public sealed record InvoiceInstallmentDto(
    Guid Id,
    Guid InvoiceId,
    int InstallmentNumber,
    decimal Amount,
    DateOnly DueDate,
    InstallmentStatus Status,
    DateTimeOffset? PaidAt);

public sealed record GetInvoiceInstallmentsQuery(Guid InvoiceId) : IRequest<IReadOnlyList<InvoiceInstallmentDto>>;

internal sealed class GetInvoiceInstallmentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetInvoiceInstallmentsQuery, IReadOnlyList<InvoiceInstallmentDto>>
{
    public async Task<IReadOnlyList<InvoiceInstallmentDto>> Handle(
        GetInvoiceInstallmentsQuery request,
        CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Id == request.InvoiceId)
            .Select(i => new { i.Id, i.StudentId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        if (currentUser.Role == UserRole.Teacher)
        {
            throw new ForbiddenException("Teachers cannot view invoice installments.");
        }

        if (currentUser.Role == UserRole.Student && currentUser.UserId != invoice.StudentId)
        {
            throw new ForbiddenException("You can only view installments for your own invoices.");
        }

        if (currentUser.Role == UserRole.Parent)
        {
            var isChild = currentUser.UserId.HasValue && await dbContext.ParentStudentLinks.AnyAsync(
                l => l.ParentId == currentUser.UserId.Value && l.StudentId == invoice.StudentId,
                cancellationToken);
            if (!isChild)
            {
                throw new ForbiddenException("You can only view installments for your linked children's invoices.");
            }
        }

        return await dbContext.InvoiceInstallments
            .AsNoTracking()
            .Where(i => i.InvoiceId == request.InvoiceId)
            .OrderBy(i => i.InstallmentNumber)
            .Select(i => new InvoiceInstallmentDto(
                i.Id,
                i.InvoiceId,
                i.InstallmentNumber,
                i.Amount,
                i.DueDate,
                i.Status,
                i.PaidAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateInstallmentPlanCommand(
    Guid InvoiceId,
    int InstallmentCount,
    DateOnly FirstDueDate,
    int IntervalDays = 30) : IRequest<IReadOnlyList<InvoiceInstallmentDto>>;

internal sealed class CreateInstallmentPlanCommandValidator : AbstractValidator<CreateInstallmentPlanCommand>
{
    public CreateInstallmentPlanCommandValidator()
    {
        RuleFor(x => x.InvoiceId).NotEmpty();
        RuleFor(x => x.InstallmentCount).InclusiveBetween(2, 24);
        RuleFor(x => x.IntervalDays).InclusiveBetween(1, 180);
    }
}

internal sealed class CreateInstallmentPlanCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateInstallmentPlanCommand, IReadOnlyList<InvoiceInstallmentDto>>
{
    public async Task<IReadOnlyList<InvoiceInstallmentDto>> Handle(
        CreateInstallmentPlanCommand request,
        CancellationToken cancellationToken)
    {
        var invoice = await dbContext.Invoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        if (invoice.BalanceDue <= 0m)
        {
            throw new DomainException("Cannot create an installment plan for a fully paid invoice.");
        }

        var existing = await dbContext.InvoiceInstallments
            .AnyAsync(i => i.InvoiceId == request.InvoiceId, cancellationToken);
        if (existing)
        {
            throw new ConflictException("An installment plan already exists for this invoice.");
        }

        var items = InvoiceInstallment.GeneratePlan(
            invoice.Id,
            invoice.BalanceDue,
            request.InstallmentCount,
            request.FirstDueDate,
            request.IntervalDays);

        dbContext.InvoiceInstallments.AddRange(items);
        await dbContext.SaveChangesAsync(cancellationToken);

        return items
            .Select(i => new InvoiceInstallmentDto(i.Id, i.InvoiceId, i.InstallmentNumber, i.Amount, i.DueDate, i.Status, i.PaidAt))
            .ToList();
    }
}

// --- Financial Summary & Revenue Reports ---

public sealed record MonthlyRevenuePointDto(string Month, decimal CollectedAmount, decimal RefundedAmount, decimal NetRevenue);

public sealed record ClassRevenuePointDto(Guid? ClassGroupId, string ClassName, decimal BilledAmount, decimal CollectedAmount, decimal OutstandingAmount);

public sealed record FinancialSummaryDto(
    decimal TotalBilled,
    decimal TotalCollected,
    decimal TotalRefunded,
    decimal NetRevenue,
    decimal TotalOutstanding,
    int TotalInvoices,
    int PaidInvoicesCount,
    int OverdueInvoicesCount,
    IReadOnlyList<MonthlyRevenuePointDto> MonthlyRevenue,
    IReadOnlyList<ClassRevenuePointDto> RevenueByClass);

public sealed record GetFinancialSummaryQuery : IRequest<FinancialSummaryDto>;

internal sealed class GetFinancialSummaryQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions)
    : IRequestHandler<GetFinancialSummaryQuery, FinancialSummaryDto>
{
    public Task<FinancialSummaryDto> Handle(GetFinancialSummaryQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        return cache.GetOrCreateAsync(
            CacheKeys.TenantFinancialSummary(tenantId),
            ComputeSummaryAsync,
            TimeSpan.FromSeconds(cacheOptions.Value.FinancialSummaryTtlSeconds),
            cancellationToken);
    }

    private async Task<FinancialSummaryDto> ComputeSummaryAsync(CancellationToken cancellationToken)
    {
        // Query 1: SQL GroupBy per ClassGroupId computes both overall totals and per-class breakdown without loading raw rows.
        var classAggs = await dbContext.Invoices
            .AsNoTracking()
            .GroupBy(i => i.ClassGroupId)
            .Select(g => new
            {
                ClassGroupId = g.Key,
                Billed = g.Sum(x => x.OriginalAmount - x.DiscountAmount),
                Collected = g.Sum(x => x.PaidAmount),
                Refunded = g.Sum(x => x.RefundedAmount),
                Outstanding = g.Sum(x => x.OriginalAmount - x.DiscountAmount > x.PaidAmount
                    ? x.OriginalAmount - x.DiscountAmount - x.PaidAmount
                    : 0m),
                TotalInvoices = g.Count(),
                PaidCount = g.Count(x => x.Status == InvoiceStatus.Paid),
                OverdueCount = g.Count(x => x.Status == InvoiceStatus.Overdue),
            })
            .ToListAsync(cancellationToken);

        var totalBilled = classAggs.Sum(x => x.Billed);
        var totalCollected = classAggs.Sum(x => x.Collected);
        var totalRefunded = classAggs.Sum(x => x.Refunded);
        var totalOutstanding = classAggs.Sum(x => x.Outstanding);
        var totalInvoices = classAggs.Sum(x => x.TotalInvoices);
        var paidCount = classAggs.Sum(x => x.PaidCount);
        var overdueCount = classAggs.Sum(x => x.OverdueCount);

        // Query 2: SQL GroupBy for monthly collected/refunded revenue (at most ~24 aggregated rows instead of full ledger history).
        var monthlyAggs = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(l => l.Type == LedgerEntryType.Payment || l.Type == LedgerEntryType.Refund)
            .GroupBy(l => new { l.OccurredAt.Year, l.OccurredAt.Month, l.Type })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                g.Key.Type,
                Total = g.Sum(x => x.Amount),
            })
            .ToListAsync(cancellationToken);

        var monthly = monthlyAggs
            .GroupBy(x => $"{x.Year:D4}-{x.Month:D2}")
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .TakeLast(12)
            .Select(g =>
            {
                var collected = g.Where(x => x.Type == LedgerEntryType.Payment).Sum(x => x.Total);
                var refunded = g.Where(x => x.Type == LedgerEntryType.Refund).Sum(x => x.Total);
                return new MonthlyRevenuePointDto(g.Key, collected, refunded, collected - refunded);
            })
            .ToList();

        // Query 3: Fetch names ONLY for ClassGroups referenced in the aggregated invoices.
        var referencedClassIds = classAggs
            .Where(x => x.ClassGroupId.HasValue)
            .Select(x => x.ClassGroupId!.Value)
            .Distinct()
            .ToList();

        var classNames = referencedClassIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(c => referencedClassIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var byClass = classAggs
            .Select(g =>
            {
                var name = g.ClassGroupId.HasValue && classNames.TryGetValue(g.ClassGroupId.Value, out var n) ? n : "General";
                return new ClassRevenuePointDto(g.ClassGroupId, name, g.Billed, g.Collected, g.Outstanding);
            })
            .OrderByDescending(c => c.CollectedAmount)
            .ToList();

        return new FinancialSummaryDto(
            totalBilled,
            totalCollected,
            totalRefunded,
            totalCollected - totalRefunded,
            totalOutstanding,
            totalInvoices,
            paidCount,
            overdueCount,
            monthly,
            byClass);
    }
}

// --- Refund Approval Workflow ---

public sealed record RefundApprovalRequestDto(
    Guid Id,
    Guid InvoiceId,
    string InvoiceCode,
    string StudentName,
    decimal Amount,
    string Reason,
    RefundRequestStatus Status,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record GetRefundApprovalRequestsQuery(RefundRequestStatus? Status = null)
    : IRequest<IReadOnlyList<RefundApprovalRequestDto>>;

internal sealed class GetRefundApprovalRequestsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<GetRefundApprovalRequestsQuery, IReadOnlyList<RefundApprovalRequestDto>>
{
    public async Task<IReadOnlyList<RefundApprovalRequestDto>> Handle(
        GetRefundApprovalRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query =
            from req in dbContext.RefundApprovalRequests.AsNoTracking()
            join inv in dbContext.Invoices.AsNoTracking() on req.InvoiceId equals inv.Id
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on inv.StudentId equals u.Id
            select new { Request = req, inv.InvoiceCode, StudentName = u.FullName };

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.Request.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(x => x.Request.CreatedAt)
            .Take(100)
            .Select(x => new RefundApprovalRequestDto(
                x.Request.Id,
                x.Request.InvoiceId,
                x.InvoiceCode,
                x.StudentName,
                x.Request.Amount,
                x.Request.Reason,
                x.Request.Status,
                x.Request.ReviewNote,
                x.Request.CreatedAt,
                x.Request.ReviewedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record SubmitRefundApprovalRequestCommand(Guid InvoiceId, decimal Amount, string Reason)
    : IRequest<RefundApprovalRequestDto>;

internal sealed class SubmitRefundApprovalRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<SubmitRefundApprovalRequestCommand, RefundApprovalRequestDto>
{
    public async Task<RefundApprovalRequestDto> Handle(
        SubmitRefundApprovalRequestCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role is UserRole.Parent or UserRole.Teacher)
        {
            throw new ForbiddenException("You are not authorized to submit refund requests.");
        }

        var invoice = await dbContext.Invoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        if (currentUser.Role == UserRole.Student && invoice.StudentId != userId)
        {
            throw new ForbiddenException("You can only submit refund requests for your own invoices.");
        }

        if (request.Amount > invoice.PaidAmount - invoice.RefundedAmount)
        {
            throw new DomainException("Requested refund exceeds refundable balance.");
        }

        var entity = RefundApprovalRequest.Create(invoice.Id, userId, request.Amount, request.Reason);
        dbContext.RefundApprovalRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == invoice.StudentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new RefundApprovalRequestDto(
            entity.Id,
            entity.InvoiceId,
            invoice.InvoiceCode,
            studentName,
            entity.Amount,
            entity.Reason,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}

public sealed record ResolveRefundApprovalRequestCommand(Guid RequestId, bool Approve, string? ReviewNote) : IRequest;

internal sealed class ResolveRefundApprovalRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ResolveRefundApprovalRequestCommand>
{
    public async Task Handle(ResolveRefundApprovalRequestCommand request, CancellationToken cancellationToken)
    {
        var adminId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var refundRequest = await dbContext.RefundApprovalRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<RefundApprovalRequest>(request.RequestId);

        refundRequest.Resolve(request.Approve, adminId, request.ReviewNote, now);

        if (request.Approve)
        {
            var invoice = await dbContext.Invoices
                .SingleOrDefaultAsync(i => i.Id == refundRequest.InvoiceId, cancellationToken)
                ?? throw NotFoundException.For<Invoice>(refundRequest.InvoiceId);

            // Append immutable compensating Refund ledger entry in the same transaction.
            var entry = invoice.RecordRefund(
                refundRequest.Amount,
                externalTransactionId: $"RFREQ-{refundRequest.Id:N}"[..20],
                reason: refundRequest.Reason,
                actorId: adminId,
                now: now);
            dbContext.LedgerEntries.Add(entry);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        if (request.Approve && tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }
    }
}

// --- Keyset-Paginated Append-Only Ledger Stream ---

public sealed record LedgerStreamItemDto(
    Guid Id,
    Guid InvoiceId,
    string InvoiceCode,
    LedgerEntryType Type,
    decimal Amount,
    decimal SignedAmount,
    string IdempotencyKey,
    string? ExternalTransactionId,
    string? Note,
    DateTimeOffset OccurredAt);

public sealed record GetLedgerEntriesQuery(
    Guid? InvoiceId = null,
    LedgerEntryType? Type = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    string? Cursor = null,
    int PageSize = PagedRequest.DefaultPageSize) : IRequest<KeysetPageResult<LedgerStreamItemDto>>;

internal sealed class GetLedgerEntriesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetLedgerEntriesQuery, KeysetPageResult<LedgerStreamItemDto>>
{
    public async Task<KeysetPageResult<LedgerStreamItemDto>> Handle(
        GetLedgerEntriesQuery request,
        CancellationToken cancellationToken)
    {
        var pageSize = Math.Clamp(request.PageSize, 1, PagedRequest.MaxPageSize);

        var query =
            from l in dbContext.LedgerEntries.AsNoTracking()
            join inv in dbContext.Invoices.AsNoTracking() on l.InvoiceId equals inv.Id
            select new { Entry = l, inv.InvoiceCode };

        if (request.InvoiceId.HasValue)
        {
            query = query.Where(x => x.Entry.InvoiceId == request.InvoiceId.Value);
        }

        if (request.Type.HasValue)
        {
            query = query.Where(x => x.Entry.Type == request.Type.Value);
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(x => x.Entry.OccurredAt >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(x => x.Entry.OccurredAt <= request.ToUtc.Value);
        }

        if (KeysetCursor.TryDecode(request.Cursor, out var cursorTs, out var cursorId))
        {
            query = query.Where(x => x.Entry.OccurredAt < cursorTs
                || (x.Entry.OccurredAt == cursorTs && x.Entry.Id.CompareTo(cursorId) < 0));
        }

        var batch = await query
            .OrderByDescending(x => x.Entry.OccurredAt)
            .ThenByDescending(x => x.Entry.Id)
            .Take(pageSize + 1)
            .Select(x => new LedgerStreamItemDto(
                x.Entry.Id,
                x.Entry.InvoiceId,
                x.InvoiceCode,
                x.Entry.Type,
                x.Entry.Amount,
                x.Entry.SignedAmount,
                x.Entry.IdempotencyKey,
                x.Entry.ExternalTransactionId,
                x.Entry.Note,
                x.Entry.OccurredAt))
            .ToListAsync(cancellationToken);

        var hasNext = batch.Count > pageSize;
        if (hasNext)
        {
            batch.RemoveAt(batch.Count - 1);
        }

        var nextCursor = hasNext && batch.Count > 0
            ? KeysetCursor.Encode(batch[^1].OccurredAt, batch[^1].Id)
            : null;

        return new KeysetPageResult<LedgerStreamItemDto>(batch, pageSize, hasNext, nextCursor);
    }
}
