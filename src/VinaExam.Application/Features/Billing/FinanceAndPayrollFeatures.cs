using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Billing;

// --- DTOs ---

public sealed record DiscountCouponDto(
    Guid Id,
    string Code,
    string Name,
    DiscountType DiscountType,
    decimal Value,
    decimal? MaxDiscountAmount,
    decimal? MinOrderAmount,
    int? MaxRedemptions,
    int RedeemedCount,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    bool IsActive);

public sealed record GenerateClassInvoicesResultDto(
    Guid ClassGroupId,
    int CreatedCount,
    int SkippedExistingCount,
    IReadOnlyList<Guid> CreatedInvoiceIds);

public sealed record CashPaymentReceiptDto(
    Guid InvoiceId,
    string InvoiceCode,
    string ReceiptNumber,
    CashPaymentMethod PaymentMethod,
    decimal AmountPaid,
    decimal RemainingBalance,
    InvoiceStatus InvoiceStatus,
    DateTimeOffset PaidAtUtc);

public sealed record AgingBucketDto(string Bucket, int InvoiceCount, decimal TotalBalance);

public sealed record AgingReceivablesReportDto(
    DateOnly AsOfDate,
    decimal TotalReceivable,
    IReadOnlyList<AgingBucketDto> Buckets);

public sealed record TeacherPayRateDto(
    Guid Id,
    Guid TeacherId,
    string TeacherName,
    decimal RatePerSession,
    decimal MakeupBonusPerSession,
    DateOnly EffectiveFrom);

public sealed record TeacherPayrollRowDto(
    Guid TeacherId,
    string TeacherName,
    int RegularSessionsCount,
    int SubstituteSessionsCount,
    int MakeupSessionsCount,
    int TotalTaughtSessions,
    decimal RatePerSession,
    decimal MakeupBonusPerSession,
    decimal TotalPayVnd);

public sealed record MonthlyPayrollSummaryDto(
    int Year,
    int Month,
    decimal GrandTotalPayVnd,
    IReadOnlyList<TeacherPayrollRowDto> Teachers);

// --- 1. Discount Coupons ---

public sealed record GetDiscountCouponsQuery : IRequest<IReadOnlyList<DiscountCouponDto>>;

internal sealed class GetDiscountCouponsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetDiscountCouponsQuery, IReadOnlyList<DiscountCouponDto>>
{
    public async Task<IReadOnlyList<DiscountCouponDto>> Handle(GetDiscountCouponsQuery request, CancellationToken cancellationToken) =>
        await dbContext.DiscountCoupons
            .AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new DiscountCouponDto(
                c.Id, c.Code, c.Name, c.DiscountType, c.Value,
                c.MaxDiscountAmount, c.MinOrderAmount, c.MaxRedemptions,
                c.RedeemedCount, c.ValidFrom, c.ValidTo, c.IsActive))
            .ToListAsync(cancellationToken);
}

public sealed record CreateDiscountCouponCommand(
    string Code,
    string Name,
    DiscountType DiscountType,
    decimal Value,
    decimal? MaxDiscountAmount = null,
    decimal? MinOrderAmount = null,
    int? MaxRedemptions = null,
    DateTimeOffset? ValidFrom = null,
    DateTimeOffset? ValidTo = null) : IRequest<DiscountCouponDto>;

internal sealed class CreateDiscountCouponCommandValidator : AbstractValidator<CreateDiscountCouponCommand>
{
    public CreateDiscountCouponCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.Value).GreaterThan(0);
    }
}

internal sealed class CreateDiscountCouponCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateDiscountCouponCommand, DiscountCouponDto>
{
    public async Task<DiscountCouponDto> Handle(CreateDiscountCouponCommand request, CancellationToken cancellationToken)
    {
        var normalized = DiscountCoupon.NormalizeCode(request.Code);
        if (await dbContext.DiscountCoupons.AnyAsync(c => c.Code == normalized, cancellationToken))
        {
            throw new ConflictException($"Coupon code '{normalized}' already exists.");
        }

        var coupon = DiscountCoupon.Create(
            request.Code, request.Name, request.DiscountType, request.Value,
            request.MaxDiscountAmount, request.MinOrderAmount, request.MaxRedemptions,
            request.ValidFrom, request.ValidTo);

        dbContext.DiscountCoupons.Add(coupon);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new DiscountCouponDto(
            coupon.Id, coupon.Code, coupon.Name, coupon.DiscountType, coupon.Value,
            coupon.MaxDiscountAmount, coupon.MinOrderAmount, coupon.MaxRedemptions,
            coupon.RedeemedCount, coupon.ValidFrom, coupon.ValidTo, coupon.IsActive);
    }
}

public sealed record DeleteDiscountCouponCommand(Guid CouponId) : IRequest;

internal sealed class DeleteDiscountCouponCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteDiscountCouponCommand>
{
    public async Task Handle(DeleteDiscountCouponCommand request, CancellationToken cancellationToken)
    {
        var coupon = await dbContext.DiscountCoupons
            .SingleOrDefaultAsync(c => c.Id == request.CouponId, cancellationToken)
            ?? throw NotFoundException.For<DiscountCoupon>(request.CouponId);
        coupon.Deactivate();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ApplyCouponToInvoiceCommand(Guid InvoiceId, string CouponCode) : IRequest<decimal>;

internal sealed class ApplyCouponToInvoiceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<ApplyCouponToInvoiceCommand, decimal>
{
    public async Task<decimal> Handle(ApplyCouponToInvoiceCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var normalized = DiscountCoupon.NormalizeCode(request.CouponCode);

        var coupon = await dbContext.DiscountCoupons
            .SingleOrDefaultAsync(c => c.Code == normalized, cancellationToken)
            ?? throw new NotFoundException($"Coupon '{normalized}' was not found.");

        var invoice = await dbContext.Invoices
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        var idempKey = $"COUPON-{invoice.Id:N}-{coupon.Code}";
        var existingEntry = invoice.LedgerEntries.FirstOrDefault(e => e.IdempotencyKey == idempKey);
        if (existingEntry is not null)
        {
            return existingEntry.Amount;
        }

        var now = timeProvider.GetUtcNow();
        var discountAmount = coupon.CalculateDiscount(invoice.OriginalAmount, invoice.BalanceDue, now);
        invoice.ApplyDiscount(discountAmount, $"Coupon {coupon.Code}: {coupon.Name}", actorId, now);
        coupon.RecordRedemption();

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        return discountAmount;
    }
}

// --- 2. Batch Generate Tuition Invoices for Class ---

public sealed record GenerateClassInvoicesCommand(
    Guid ClassGroupId,
    DateOnly DueDate,
    string? DescriptionOverride = null) : IRequest<GenerateClassInvoicesResultDto>;

internal sealed class GenerateClassInvoicesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GenerateClassInvoicesCommand, GenerateClassInvoicesResultDto>
{
    public async Task<GenerateClassInvoicesResultDto> Handle(GenerateClassInvoicesCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .Include(c => c.Course)
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (cls.Course.TuitionFee <= 0m)
        {
            throw new DomainException("Course tuition fee must be greater than zero to generate invoices.");
        }

        var activeStudentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == cls.Id && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var alreadyInvoicedStudents = (await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.ClassGroupId == cls.Id && i.Status != InvoiceStatus.Cancelled)
            .Select(i => i.StudentId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        var now = timeProvider.GetUtcNow();
        var createdIds = new List<Guid>();
        var skipped = 0;
        var description = string.IsNullOrWhiteSpace(request.DescriptionOverride)
            ? $"Học phí lớp {cls.Name} ({cls.Course.Name})"
            : request.DescriptionOverride.Trim();

        foreach (var sid in activeStudentIds)
        {
            if (alreadyInvoicedStudents.Contains(sid))
            {
                skipped++;
                continue;
            }

            var code = Invoice.GenerateCode(now);
            var inv = Invoice.Create(
                code,
                sid,
                cls.Id,
                description,
                cls.Course.TuitionFee,
                initialDiscountAmount: 0m,
                request.DueDate,
                actorId,
                now);

            dbContext.Invoices.Add(inv);
            createdIds.Add(inv.Id);

            dbContext.Notifications.Add(Notification.Create(
                sid,
                NotificationType.InvoiceIssued,
                $"Hóa đơn học phí mới: {code}",
                $"{description} — Số tiền: {cls.Course.TuitionFee:N0} VND. Hạn đóng: {request.DueDate:dd/MM/yyyy}.",
                now));
        }

        if (createdIds.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (tenantContext.CurrentTenantId.HasValue)
            {
                cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
            }
        }

        return new GenerateClassInvoicesResultDto(cls.Id, createdIds.Count, skipped, createdIds);
    }
}

// --- 3. Counter Cash / Bank Payment with Auto Receipt Number ---

public sealed record RecordCashPaymentCommand(
    Guid InvoiceId,
    decimal Amount,
    CashPaymentMethod PaymentMethod,
    string? Note = null,
    string? IdempotencyKey = null) : IRequest<CashPaymentReceiptDto>;

internal sealed class RecordCashPaymentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<RecordCashPaymentCommand, CashPaymentReceiptDto>
{
    public async Task<CashPaymentReceiptDto> Handle(RecordCashPaymentCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (request.Amount <= 0m)
        {
            throw new DomainException("Payment amount must be greater than zero.");
        }

        var invoice = await dbContext.Invoices
            .Include(i => i.LedgerEntries)
            .SingleOrDefaultAsync(i => i.Id == request.InvoiceId, cancellationToken)
            ?? throw NotFoundException.For<Invoice>(request.InvoiceId);

        var now = timeProvider.GetUtcNow();
        var receiptNo = $"PT-{now:yyyyMM}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var idempKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? receiptNo : request.IdempotencyKey.Trim();

        var existing = invoice.LedgerEntries.FirstOrDefault(e => e.IdempotencyKey == idempKey);
        if (existing is not null)
        {
            return new CashPaymentReceiptDto(
                invoice.Id,
                invoice.InvoiceCode,
                existing.ExternalTransactionId ?? existing.IdempotencyKey,
                request.PaymentMethod,
                existing.Amount,
                invoice.BalanceDue,
                invoice.Status,
                existing.OccurredAt);
        }

        var noteText = $"[{request.PaymentMethod}] Phiếu thu {receiptNo}" +
            (string.IsNullOrWhiteSpace(request.Note) ? string.Empty : $" - {request.Note.Trim()}");

        invoice.RecordPayment(request.Amount, receiptNo, noteText, actorId, now, idempKey);

        dbContext.Notifications.Add(Notification.Create(
            invoice.StudentId,
            NotificationType.PaymentSucceeded,
            $"Xác nhận thanh toán ({receiptNo})",
            $"Đã ghi nhận thanh toán {request.Amount:N0} VND cho hóa đơn {invoice.InvoiceCode}. Số dư còn lại: {invoice.BalanceDue:N0} VND.",
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateTenantFinancialSummary(tenantContext.CurrentTenantId.Value);
        }

        return new CashPaymentReceiptDto(
            invoice.Id,
            invoice.InvoiceCode,
            receiptNo,
            request.PaymentMethod,
            request.Amount,
            invoice.BalanceDue,
            invoice.Status,
            now);
    }
}

// --- 4. Aging Receivables Report ---

public sealed record GetAgingReceivablesReportQuery : IRequest<AgingReceivablesReportDto>;

internal sealed class GetAgingReceivablesReportQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetAgingReceivablesReportQuery, AgingReceivablesReportDto>
{
    public async Task<AgingReceivablesReportDto> Handle(GetAgingReceivablesReportQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var openInvoices = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Issued
                || i.Status == InvoiceStatus.PartiallyPaid
                || i.Status == InvoiceStatus.Overdue)
            .Select(i => new
            {
                i.DueDate,
                Balance = i.OriginalAmount - i.DiscountAmount - i.PaidAmount + i.RefundedAmount,
            })
            .ToListAsync(cancellationToken);

        var positive = openInvoices.Where(i => i.Balance > 0m).ToList();

        static string Classify(DateOnly due, DateOnly now)
        {
            var overdueDays = now.DayNumber - due.DayNumber;
            return overdueDays switch
            {
                <= 0 => "NotDue",
                <= 15 => "Overdue1To15Days",
                <= 30 => "Overdue16To30Days",
                _ => "OverdueOver30Days",
            };
        }

        string[] order = ["NotDue", "Overdue1To15Days", "Overdue16To30Days", "OverdueOver30Days"];
        var grouped = positive.GroupBy(i => Classify(i.DueDate, today))
            .ToDictionary(g => g.Key, g => new AgingBucketDto(g.Key, g.Count(), g.Sum(x => x.Balance)));

        var buckets = order
            .Select(k => grouped.TryGetValue(k, out var b) ? b : new AgingBucketDto(k, 0, 0m))
            .ToList();

        return new AgingReceivablesReportDto(today, positive.Sum(x => x.Balance), buckets);
    }
}

// --- 5. Teacher Pay Rates & Monthly Payroll Summary ---

public sealed record GetTeacherPayRatesQuery : IRequest<IReadOnlyList<TeacherPayRateDto>>;

internal sealed class GetTeacherPayRatesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetTeacherPayRatesQuery, IReadOnlyList<TeacherPayRateDto>>
{
    public async Task<IReadOnlyList<TeacherPayRateDto>> Handle(GetTeacherPayRatesQuery request, CancellationToken cancellationToken)
    {
        var rates = await dbContext.TeacherPayRates.AsNoTracking().ToListAsync(cancellationToken);
        var teacherIds = rates.Select(r => r.TeacherId).Distinct().ToList();
        var names = teacherIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => teacherIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return rates.Select(r => new TeacherPayRateDto(
            r.Id, r.TeacherId, names.GetValueOrDefault(r.TeacherId, string.Empty),
            r.RatePerSession, r.MakeupBonusPerSession, r.EffectiveFrom)).ToList();
    }
}

public sealed record UpsertTeacherPayRateCommand(
    Guid TeacherId,
    decimal RatePerSession,
    decimal MakeupBonusPerSession,
    DateOnly EffectiveFrom) : IRequest<TeacherPayRateDto>;

internal sealed class UpsertTeacherPayRateCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpsertTeacherPayRateCommand, TeacherPayRateDto>
{
    public async Task<TeacherPayRateDto> Handle(UpsertTeacherPayRateCommand request, CancellationToken cancellationToken)
    {
        var teacher = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.TeacherId && u.Role == UserRole.Teacher, cancellationToken)
            ?? throw new NotFoundException($"Teacher '{request.TeacherId}' was not found.");

        var rate = await dbContext.TeacherPayRates
            .SingleOrDefaultAsync(r => r.TeacherId == request.TeacherId, cancellationToken);
        if (rate is null)
        {
            rate = TeacherPayRate.Create(request.TeacherId, request.RatePerSession, request.MakeupBonusPerSession, request.EffectiveFrom);
            dbContext.TeacherPayRates.Add(rate);
        }
        else
        {
            rate.Update(request.RatePerSession, request.MakeupBonusPerSession, request.EffectiveFrom);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new TeacherPayRateDto(rate.Id, rate.TeacherId, teacher.FullName, rate.RatePerSession, rate.MakeupBonusPerSession, rate.EffectiveFrom);
    }
}

public sealed record GetMonthlyPayrollSummaryQuery(int Year, int Month) : IRequest<MonthlyPayrollSummaryDto>;

internal sealed class GetMonthlyPayrollSummaryQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetMonthlyPayrollSummaryQuery, MonthlyPayrollSummaryDto>
{
    public async Task<MonthlyPayrollSummaryDto> Handle(GetMonthlyPayrollSummaryQuery request, CancellationToken cancellationToken)
    {
        if (request.Month is < 1 or > 12 || request.Year is < 2020 or > 2100)
        {
            throw new DomainException("Invalid payroll year or month.");
        }

        var fromUtc = new DateTimeOffset(request.Year, request.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var toUtc = fromUtc.AddMonths(1);

        var sessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.Status != ClassSessionStatus.Cancelled
                && s.StartsAt >= fromUtc
                && s.StartsAt < toUtc)
            .Select(s => new { s.TeacherId, s.IsMakeup, HasSubstitute = s.SubstituteTeacherId != null })
            .ToListAsync(cancellationToken);

        var ratesByTeacher = await dbContext.TeacherPayRates
            .AsNoTracking()
            .ToDictionaryAsync(r => r.TeacherId, cancellationToken);

        var teacherIds = sessions.Select(s => s.TeacherId)
            .Concat(ratesByTeacher.Keys)
            .Distinct()
            .ToList();

        var teacherNames = teacherIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking()
                .Where(u => teacherIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var rows = new List<TeacherPayrollRowDto>();
        foreach (var tid in teacherIds)
        {
            var taught = sessions.Where(s => s.TeacherId == tid).ToList();
            var makeupCount = taught.Count(s => s.IsMakeup);
            var subCount = taught.Count(s => !s.IsMakeup && s.HasSubstitute);
            var regularCount = taught.Count - makeupCount - subCount;

            ratesByTeacher.TryGetValue(tid, out var rate);
            var perSession = rate?.RatePerSession ?? 0m;
            var makeupBonus = rate?.MakeupBonusPerSession ?? 0m;
            var totalPay = (taught.Count * perSession) + (makeupCount * makeupBonus);

            rows.Add(new TeacherPayrollRowDto(
                tid,
                teacherNames.GetValueOrDefault(tid, string.Empty),
                regularCount,
                subCount,
                makeupCount,
                taught.Count,
                perSession,
                makeupBonus,
                totalPay));
        }

        rows = rows.OrderByDescending(r => r.TotalPayVnd).ThenBy(r => r.TeacherName).ToList();
        return new MonthlyPayrollSummaryDto(request.Year, request.Month, rows.Sum(r => r.TotalPayVnd), rows);
    }
}
