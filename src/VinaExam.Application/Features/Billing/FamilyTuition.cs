using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.Billing;

public sealed record FamilyChildTuitionDto(
    Guid StudentId, string StudentName, decimal BalanceDue, decimal OverdueAmount, decimal Paid, DateOnly? NextDueDate);

public sealed record FamilyPaymentDto(
    Guid EntryId, Guid InvoiceId, string InvoiceCode, string StudentName, string Description, LedgerEntryType Type, decimal Amount, DateTimeOffset OccurredAt);

public sealed record FamilyTuitionDto(
    decimal BalanceDue, decimal OverdueAmount, decimal Paid, IReadOnlyList<FamilyChildTuitionDto> Children, IReadOnlyList<FamilyPaymentDto> Payments);

/// <summary>Tuition of all children of the signed-in parent. Each invoice keeps its own transfer code.</summary>
public sealed record GetFamilyTuitionQuery : IRequest<FamilyTuitionDto>;

internal sealed class GetFamilyTuitionQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetFamilyTuitionQuery, FamilyTuitionDto>
{
    public async Task<FamilyTuitionDto> Handle(GetFamilyTuitionQuery request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var children = await (
            from l in dbContext.ParentStudentLinks.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on l.StudentId equals u.Id
            where l.ParentId == parentId
            orderby u.FullName
            select new { u.Id, u.FullName })
            .ToListAsync(cancellationToken);
        var childIds = children.Select(c => c.Id).ToList();
        var invoices = await dbContext.Invoices.AsNoTracking()
            .Include(i => i.LedgerEntries)
            .Where(i => childIds.Contains(i.StudentId))
            .ToListAsync(cancellationToken);
        var today = TenantClock.Today(timeProvider.GetUtcNow(), await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken));

        var rows = children.Select(c =>
        {
            var own = invoices.Where(i => i.StudentId == c.Id).ToList();
            var open = own.Where(IsOpen).ToList();
            return new FamilyChildTuitionDto(
                c.Id,
                c.FullName,
                open.Sum(i => i.BalanceDue),
                open.Where(i => i.DueDate < today).Sum(i => i.BalanceDue),
                own.Sum(i => i.NetPaid),
                open.Count == 0 ? null : open.Min(i => i.DueDate));
        }).ToList();

        var names = children.ToDictionary(c => c.Id, c => c.FullName);
        var payments = invoices
            .SelectMany(i => i.LedgerEntries
                .Where(e => e.Type is LedgerEntryType.Payment or LedgerEntryType.Refund)
                .Select(e => new FamilyPaymentDto(e.Id, i.Id, i.InvoiceCode, names[i.StudentId], i.Description, e.Type, e.Amount, e.OccurredAt)))
            .OrderByDescending(p => p.OccurredAt)
            .Take(200)
            .ToList();
        return new FamilyTuitionDto(rows.Sum(r => r.BalanceDue), rows.Sum(r => r.OverdueAmount), rows.Sum(r => r.Paid), rows, payments);
    }

    internal static bool IsOpen(Invoice invoice) =>
        invoice.Status is not (InvoiceStatus.Cancelled or InvoiceStatus.Refunded) && invoice.BalanceDue > 0;
}

public sealed record TuitionReceiptFile(string FileName, byte[] Content);

/// <summary>PDF receipt for one recorded payment. Refunds and charges have no receipt.</summary>
public sealed record GetTuitionReceiptQuery(Guid InvoiceId, Guid EntryId) : IRequest<TuitionReceiptFile>;

internal sealed class GetTuitionReceiptQueryHandler(
    ISender sender,
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IPdfDocumentGenerator pdf) : IRequestHandler<GetTuitionReceiptQuery, TuitionReceiptFile>
{
    public async Task<TuitionReceiptFile> Handle(GetTuitionReceiptQuery request, CancellationToken cancellationToken)
    {
        // Same access rule as reading the invoice: own, linked child, or finance staff.
        var detail = await sender.Send(new GetInvoiceByIdQuery(request.InvoiceId), cancellationToken);
        var invoice = await dbContext.Invoices.AsNoTracking().Include(i => i.LedgerEntries)
            .SingleAsync(i => i.Id == request.InvoiceId, cancellationToken);
        if (currentUser.BranchScope is not null)
        {
            var branchId = await dbContext.ClassGroups.AsNoTracking()
                .Where(c => c.Id == invoice.ClassGroupId).Select(c => c.BranchId).SingleOrDefaultAsync(cancellationToken);
            currentUser.EnsureBranch(branchId);
        }

        var entry = invoice.LedgerEntries.SingleOrDefault(e => e.Id == request.EntryId && e.Type == LedgerEntryType.Payment)
            ?? throw NotFoundException.For<LedgerEntry>(request.EntryId);
        var className = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == invoice.ClassGroupId).Select(c => c.Name).SingleOrDefaultAsync(cancellationToken);
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId).Select(t => new { t.Name, t.AccentColor, t.Timezone }).SingleAsync(cancellationToken);
        var paidBefore = invoice.LedgerEntries
            .Where(e => e.Type == LedgerEntryType.Payment && (e.OccurredAt < entry.OccurredAt || (e.OccurredAt == entry.OccurredAt && e.Id.CompareTo(entry.Id) <= 0)))
            .Sum(e => e.Amount);
        var number = entry.ExternalTransactionId ?? entry.Id.ToString("N")[..10].ToUpperInvariant();
        var bytes = pdf.GenerateTuitionReceiptPdf(new TuitionReceiptDocumentModel(
            tenant.Name,
            tenant.AccentColor,
            number,
            invoice.InvoiceCode,
            detail.StudentName,
            className,
            invoice.Description,
            invoice.NetAmount,
            entry.Amount,
            Math.Max(0m, invoice.NetAmount - paidBefore),
            TimeZoneInfo.ConvertTime(entry.OccurredAt, TenantClock.Zone(tenant.Timezone))));
        return new TuitionReceiptFile($"receipt-{invoice.InvoiceCode}.pdf", bytes);
    }
}

public sealed record EnrollmentSettlementDto(
    Guid EnrollmentId,
    string StudentName,
    string ClassName,
    decimal TuitionAmount,
    decimal PaidAmount,
    int TotalSessions,
    int DeliveredSessions,
    int ExcusedSessions,
    int ChargedSessions,
    int RemainingSessions,
    decimal PricePerSession,
    decimal UsedAmount,
    decimal Balance);

/// <summary>
/// Value of the tuition not used yet, for a hold, transfer or refund decision. Read only: it never posts to the ledger.
/// </summary>
public sealed record GetEnrollmentSettlementQuery(Guid EnrollmentId, bool ChargeExcusedAbsences = true) : IRequest<EnrollmentSettlementDto>;

internal sealed class GetEnrollmentSettlementQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetEnrollmentSettlementQuery, EnrollmentSettlementDto>
{
    public async Task<EnrollmentSettlementDto> Handle(GetEnrollmentSettlementQuery request, CancellationToken cancellationToken)
    {
        var row = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.Id == request.EnrollmentId
            select new { e.StudentId, e.EnrolledAt, e.ClassGroupId, ClassName = c.Name, c.BranchId, CourseSessions = c.Course.TotalSessions, u.FullName })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Enrollment>(request.EnrollmentId);
        currentUser.EnsureBranch(row.BranchId);

        var now = timeProvider.GetUtcNow();
        var sessions = await dbContext.ClassSessions.AsNoTracking()
            .Where(s => s.ClassGroupId == row.ClassGroupId && s.Status != ClassSessionStatus.Cancelled && s.Status != ClassSessionStatus.Rescheduled)
            .Select(s => new
            {
                s.EndsAt,
                IsExcused = dbContext.AttendanceRecords.Any(a =>
                    a.ClassSessionId == s.Id && a.StudentId == row.StudentId && a.Status == AttendanceStatus.Excused),
            })
            .ToListAsync(cancellationToken);
        var invoices = await dbContext.Invoices.AsNoTracking()
            .Where(i => i.StudentId == row.StudentId && i.ClassGroupId == row.ClassGroupId && i.Status != InvoiceStatus.Cancelled)
            .ToListAsync(cancellationToken);

        var beforeEnrolling = sessions.Count(s => s.EndsAt <= row.EnrolledAt);
        var own = sessions.Where(s => s.EndsAt > row.EnrolledAt).ToList();
        var delivered = own.Where(s => s.EndsAt <= now).ToList();
        var result = TuitionSettlement.Calculate(
            invoices.Sum(i => i.NetAmount),
            invoices.Sum(i => i.NetPaid),
            Math.Max(own.Count, row.CourseSessions - beforeEnrolling),
            delivered.Count,
            delivered.Count(s => s.IsExcused),
            request.ChargeExcusedAbsences);
        return new EnrollmentSettlementDto(
            request.EnrollmentId, row.FullName, row.ClassName, result.Tuition, result.Paid, result.TotalSessions, result.DeliveredSessions,
            result.ExcusedSessions, result.ChargedSessions, result.TotalSessions - result.ChargedSessions, result.PricePerSession, result.UsedAmount, result.Balance);
    }
}
