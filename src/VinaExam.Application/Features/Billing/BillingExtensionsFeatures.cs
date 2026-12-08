using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;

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

internal sealed class GetInvoiceInstallmentsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetInvoiceInstallmentsQuery, IReadOnlyList<InvoiceInstallmentDto>>
{
    public async Task<IReadOnlyList<InvoiceInstallmentDto>> Handle(
        GetInvoiceInstallmentsQuery request,
        CancellationToken cancellationToken) =>
        await dbContext.InvoiceInstallments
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
        var invoices = await dbContext.Invoices
            .AsNoTracking()
            .Select(i => new
            {
                i.ClassGroupId,
                Net = i.OriginalAmount - i.DiscountAmount,
                i.PaidAmount,
                i.RefundedAmount,
                i.Status,
            })
            .ToListAsync(cancellationToken);

        var totalBilled = invoices.Sum(i => i.Net);
        var totalCollected = invoices.Sum(i => i.PaidAmount);
        var totalRefunded = invoices.Sum(i => i.RefundedAmount);
        var totalOutstanding = invoices.Sum(i => Math.Max(0m, i.Net - i.PaidAmount));
        var paidCount = invoices.Count(i => i.Status == InvoiceStatus.Paid);
        var overdueCount = invoices.Count(i => i.Status == InvoiceStatus.Overdue);

        var ledger = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(l => l.Type == LedgerEntryType.Payment || l.Type == LedgerEntryType.Refund)
            .Select(l => new { l.Type, l.Amount, l.OccurredAt })
            .ToListAsync(cancellationToken);

        var monthly = ledger
            .GroupBy(l => l.OccurredAt.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .OrderBy(g => g.Key)
            .TakeLast(12)
            .Select(g =>
            {
                var collected = g.Where(x => x.Type == LedgerEntryType.Payment).Sum(x => x.Amount);
                var refunded = g.Where(x => x.Type == LedgerEntryType.Refund).Sum(x => x.Amount);
                return new MonthlyRevenuePointDto(g.Key, collected, refunded, collected - refunded);
            })
            .ToList();

        var classNames = await dbContext.ClassGroups.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var byClass = invoices
            .GroupBy(i => i.ClassGroupId)
            .Select(g =>
            {
                var name = g.Key.HasValue && classNames.TryGetValue(g.Key.Value, out var n) ? n : "General";
                var billed = g.Sum(x => x.Net);
                var collected = g.Sum(x => x.PaidAmount);
                var outstanding = g.Sum(x => Math.Max(0m, x.Net - x.PaidAmount));
                return new ClassRevenuePointDto(g.Key, name, billed, collected, outstanding);
            })
            .OrderByDescending(c => c.CollectedAmount)
            .ToList();

        return new FinancialSummaryDto(
            totalBilled,
            totalCollected,
            totalRefunded,
            totalCollected - totalRefunded,
            totalOutstanding,
            invoices.Count,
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
        var invoice = await dbContext.Invoices
            .AsNoTracking()
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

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
                .Include(i => i.LedgerEntries)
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
