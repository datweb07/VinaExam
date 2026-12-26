using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Billing;

public sealed record PayrollAdjustmentDto(Guid Id, decimal Amount, string Reason);

// AttendedStudents: students marked present or late, added up over the sessions taught.
// SessionsWithoutAttendance: sessions already held where nobody took attendance, so pay by head count is still missing.
public sealed record TeacherPayrollRowDto(
    Guid TeacherId,
    string TeacherName,
    int RegularSessionsCount,
    int SubstituteSessionsCount,
    int MakeupSessionsCount,
    int TotalTaughtSessions,
    decimal RatePerSession,
    decimal MakeupBonusPerSession,
    decimal TotalPayVnd,
    decimal RatePerHour,
    decimal RatePerStudent,
    decimal TaughtHours,
    int AttendedStudents,
    int SessionsWithoutAttendance,
    IReadOnlyList<PayrollAdjustmentDto> Adjustments);

public sealed record MonthlyPayrollSummaryDto(
    int Year,
    int Month,
    decimal GrandTotalPayVnd,
    IReadOnlyList<TeacherPayrollRowDto> Teachers,
    DateTimeOffset? ClosedAt = null);

internal static class PayrollMonth
{
    public static void Check(int year, int month)
    {
        if (month is < 1 or > 12 || year is < 2020 or > 2100)
        {
            throw new DomainException("Invalid payroll year or month.");
        }
    }

    /// <summary>Month boundaries in the center's own time zone, so a class at 06:00 on the 1st counts for the right month.</summary>
    public static async Task<(DateTimeOffset From, DateTimeOffset To)> GetRangeAsync(
        IAppDbContext dbContext, ITenantContext tenantContext, int year, int month, CancellationToken cancellationToken)
    {
        var zone = await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        var first = new DateOnly(year, month, 1);
        return (TenantClock.StartOfDay(first, zone), TenantClock.StartOfDay(first.AddMonths(1), zone));
    }

    public static async Task EnsureOpenAsync(IAppDbContext dbContext, int year, int month, CancellationToken cancellationToken)
    {
        if (await dbContext.PayrollPeriods.AnyAsync(p => p.Year == year && p.Month == month, cancellationToken))
        {
            throw new DomainException($"Payroll for {month}/{year} is closed. Reopen it before making changes.");
        }
    }
}

public sealed record GetMonthlyPayrollSummaryQuery(int Year, int Month) : IRequest<MonthlyPayrollSummaryDto>;

internal sealed class GetMonthlyPayrollSummaryQueryHandler(IAppDbContext dbContext, ITenantContext tenantContext, TimeProvider timeProvider)
    : IRequestHandler<GetMonthlyPayrollSummaryQuery, MonthlyPayrollSummaryDto>
{
    public async Task<MonthlyPayrollSummaryDto> Handle(GetMonthlyPayrollSummaryQuery request, CancellationToken cancellationToken)
    {
        PayrollMonth.Check(request.Year, request.Month);
        var closed = await dbContext.PayrollPeriods.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Year == request.Year && p.Month == request.Month, cancellationToken);
        if (closed is not null)
        {
            return JsonSerializer.Deserialize<MonthlyPayrollSummaryDto>(closed.SnapshotJson)! with { ClosedAt = closed.ClosedAt };
        }

        var (from, to) = await PayrollMonth.GetRangeAsync(dbContext, tenantContext, request.Year, request.Month, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var sessions = await dbContext.ClassSessions.AsNoTracking()
            .Where(s => s.Status != ClassSessionStatus.Cancelled && s.StartsAt >= from && s.StartsAt < to)
            .Select(s => new
            {
                s.TeacherId,
                s.IsMakeup,
                s.StartsAt,
                s.EndsAt,
                HasSubstitute = s.SubstituteTeacherId != null,
                Marked = dbContext.AttendanceRecords.Count(a => a.ClassSessionId == s.Id),
                Attended = dbContext.AttendanceRecords.Count(a =>
                    a.ClassSessionId == s.Id && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late)),
            })
            .ToListAsync(cancellationToken);
        var rates = await dbContext.TeacherPayRates.AsNoTracking().ToDictionaryAsync(r => r.TeacherId, cancellationToken);
        var adjustments = (await dbContext.PayrollAdjustments.AsNoTracking()
            .Where(a => a.Year == request.Year && a.Month == request.Month)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(cancellationToken)).ToLookup(a => a.TeacherId);

        var teacherIds = sessions.Select(s => s.TeacherId).Concat(rates.Keys).Concat(adjustments.Select(a => a.Key)).Distinct().ToList();
        var names = await dbContext.Users.AsNoTracking()
            .Where(u => teacherIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var rows = teacherIds.Select(id =>
        {
            var taught = sessions.Where(s => s.TeacherId == id).ToList();
            var makeup = taught.Count(s => s.IsMakeup);
            var substitute = taught.Count(s => !s.IsMakeup && s.HasSubstitute);
            var hours = Math.Round((decimal)taught.Sum(s => (s.EndsAt - s.StartsAt).TotalHours), 2, MidpointRounding.AwayFromZero);
            var attended = taught.Sum(s => s.Attended);
            var rate = rates.GetValueOrDefault(id);
            var extras = adjustments[id].Select(a => new PayrollAdjustmentDto(a.Id, a.Amount, a.Reason)).ToList();
            var total = (rate?.CalculatePay(taught.Count, makeup, hours, attended) ?? 0m) + extras.Sum(a => a.Amount);
            return new TeacherPayrollRowDto(
                id,
                names.GetValueOrDefault(id, string.Empty),
                taught.Count - makeup - substitute,
                substitute,
                makeup,
                taught.Count,
                rate?.RatePerSession ?? 0m,
                rate?.MakeupBonusPerSession ?? 0m,
                total,
                rate?.RatePerHour ?? 0m,
                rate?.RatePerStudent ?? 0m,
                hours,
                attended,
                taught.Count(s => s.Marked == 0 && s.EndsAt <= now),
                extras);
        }).OrderByDescending(r => r.TotalPayVnd).ThenBy(r => r.TeacherName).ToList();
        return new MonthlyPayrollSummaryDto(request.Year, request.Month, rows.Sum(r => r.TotalPayVnd), rows);
    }
}

public sealed record AddPayrollAdjustmentCommand(Guid TeacherId, int Year, int Month, decimal Amount, string Reason) : IRequest<PayrollAdjustmentDto>;

internal sealed class AddPayrollAdjustmentCommandValidator : AbstractValidator<AddPayrollAdjustmentCommand>
{
    public AddPayrollAdjustmentCommandValidator()
    {
        RuleFor(x => x.TeacherId).NotEmpty();
        RuleFor(x => x.Amount).NotEqual(0m).InclusiveBetween(-1_000_000_000m, 1_000_000_000m);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(PayrollAdjustment.MaxReasonLength);
    }
}

internal sealed class AddPayrollAdjustmentCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<AddPayrollAdjustmentCommand, PayrollAdjustmentDto>
{
    public async Task<PayrollAdjustmentDto> Handle(AddPayrollAdjustmentCommand request, CancellationToken cancellationToken)
    {
        PayrollMonth.Check(request.Year, request.Month);
        await PayrollMonth.EnsureOpenAsync(dbContext, request.Year, request.Month, cancellationToken);
        if (!await dbContext.Users.AnyAsync(u => u.Id == request.TeacherId && u.Role == UserRole.Teacher, cancellationToken))
        {
            throw NotFoundException.For<User>(request.TeacherId);
        }

        var adjustment = PayrollAdjustment.Create(request.TeacherId, request.Year, request.Month, request.Amount, request.Reason);
        dbContext.PayrollAdjustments.Add(adjustment);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new PayrollAdjustmentDto(adjustment.Id, adjustment.Amount, adjustment.Reason);
    }
}

public sealed record DeletePayrollAdjustmentCommand(Guid Id) : IRequest;

internal sealed class DeletePayrollAdjustmentCommandHandler(IAppDbContext dbContext) : IRequestHandler<DeletePayrollAdjustmentCommand>
{
    public async Task Handle(DeletePayrollAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.PayrollAdjustments.SingleOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<PayrollAdjustment>(request.Id);
        await PayrollMonth.EnsureOpenAsync(dbContext, adjustment.Year, adjustment.Month, cancellationToken);
        dbContext.PayrollAdjustments.Remove(adjustment);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ClosePayrollMonthCommand(int Year, int Month) : IRequest<MonthlyPayrollSummaryDto>;

internal sealed class ClosePayrollMonthCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ISender sender,
    TimeProvider timeProvider) : IRequestHandler<ClosePayrollMonthCommand, MonthlyPayrollSummaryDto>
{
    public async Task<MonthlyPayrollSummaryDto> Handle(ClosePayrollMonthCommand request, CancellationToken cancellationToken)
    {
        PayrollMonth.Check(request.Year, request.Month);
        await PayrollMonth.EnsureOpenAsync(dbContext, request.Year, request.Month, cancellationToken);
        var (_, to) = await PayrollMonth.GetRangeAsync(dbContext, tenantContext, request.Year, request.Month, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (now < to)
        {
            throw new DomainException("A payroll month can only be closed after it has ended.");
        }

        var summary = await sender.Send(new GetMonthlyPayrollSummaryQuery(request.Year, request.Month), cancellationToken);
        dbContext.PayrollPeriods.Add(PayrollPeriod.Close(request.Year, request.Month, JsonSerializer.Serialize(summary), now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return summary with { ClosedAt = now };
    }
}

public sealed record ReopenPayrollMonthCommand(int Year, int Month) : IRequest;

internal sealed class ReopenPayrollMonthCommandHandler(IAppDbContext dbContext) : IRequestHandler<ReopenPayrollMonthCommand>
{
    public async Task Handle(ReopenPayrollMonthCommand request, CancellationToken cancellationToken)
    {
        var period = await dbContext.PayrollPeriods.SingleOrDefaultAsync(p => p.Year == request.Year && p.Month == request.Month, cancellationToken)
            ?? throw new NotFoundException($"Payroll for {request.Month}/{request.Year} is not closed.");
        dbContext.PayrollPeriods.Remove(period); // The closed figures stay in the audit log.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PayslipFile(string FileName, byte[] Content);

/// <summary>Payslip for one teacher. Only for closed months, because open figures still move.</summary>
public sealed record GetPayslipQuery(Guid TeacherId, int Year, int Month) : IRequest<PayslipFile>;

internal sealed class GetPayslipQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ISender sender,
    IPdfDocumentGenerator pdf) : IRequestHandler<GetPayslipQuery, PayslipFile>
{
    public async Task<PayslipFile> Handle(GetPayslipQuery request, CancellationToken cancellationToken)
    {
        var summary = await sender.Send(new GetMonthlyPayrollSummaryQuery(request.Year, request.Month), cancellationToken);
        if (summary.ClosedAt is null)
        {
            throw new DomainException("Close the payroll month before issuing payslips.");
        }

        var row = summary.Teachers.SingleOrDefault(t => t.TeacherId == request.TeacherId)
            ?? throw NotFoundException.For<User>(request.TeacherId);
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId).Select(t => new { t.Name, t.AccentColor }).SingleAsync(cancellationToken);
        var lines = new List<PayslipLine>
        {
            new($"Theo buổi: {row.TotalTaughtSessions} buổi", row.TotalTaughtSessions * row.RatePerSession),
            new($"Theo giờ: {row.TaughtHours:0.##} giờ", row.TaughtHours * row.RatePerHour),
            new($"Theo sĩ số: {row.AttendedStudents} lượt học viên có mặt", row.AttendedStudents * row.RatePerStudent),
            new($"Thưởng dạy bù: {row.MakeupSessionsCount} buổi", row.MakeupSessionsCount * row.MakeupBonusPerSession),
        }.Where(l => l.Amount != 0m).Concat(row.Adjustments.Select(a => new PayslipLine(a.Reason, a.Amount))).ToList();
        var bytes = pdf.GeneratePayslipPdf(new PayslipDocumentModel(
            tenant.Name, tenant.AccentColor, row.TeacherName, request.Year, request.Month, lines, row.TotalPayVnd));
        return new PayslipFile($"payslip-{request.Year}-{request.Month:00}-{request.TeacherId.ToString("N")[..8]}.pdf", bytes);
    }
}
