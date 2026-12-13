using System.Net;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;

namespace VinaExam.Application.Features.Operations;

public sealed record RecurringBillingScheduleDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string Title,
    decimal AmountVnd,
    int BillingDayOfMonth,
    int DueDaysAfterIssue,
    DateOnly NextRunDate,
    DateTimeOffset? LastRunAt,
    bool AutoSendReminder,
    bool IsActive);

public sealed record GetRecurringBillingSchedulesQuery : IRequest<IReadOnlyList<RecurringBillingScheduleDto>>;

internal sealed class GetRecurringBillingSchedulesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetRecurringBillingSchedulesQuery, IReadOnlyList<RecurringBillingScheduleDto>>
{
    public async Task<IReadOnlyList<RecurringBillingScheduleDto>> Handle(
        GetRecurringBillingSchedulesQuery request,
        CancellationToken cancellationToken) =>
        await (
            from s in dbContext.RecurringBillingSchedules.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
            orderby s.NextRunDate
            select new RecurringBillingScheduleDto(
                s.Id,
                s.ClassGroupId,
                c.Code,
                c.Name,
                s.Title,
                s.AmountVnd,
                s.BillingDayOfMonth,
                s.DueDaysAfterIssue,
                s.NextRunDate,
                s.LastRunAt,
                s.AutoSendReminder,
                s.IsActive))
            .ToListAsync(cancellationToken);
}

public sealed record CreateRecurringBillingScheduleCommand(
    Guid ClassGroupId,
    string Title,
    decimal AmountVnd,
    int BillingDayOfMonth,
    int DueDaysAfterIssue,
    DateOnly NextRunDate,
    bool AutoSendReminder = true) : IRequest<Guid>;

internal sealed class CreateRecurringBillingScheduleCommandValidator : AbstractValidator<CreateRecurringBillingScheduleCommand>
{
    public CreateRecurringBillingScheduleCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.AmountVnd).GreaterThan(0);
        RuleFor(x => x.BillingDayOfMonth).InclusiveBetween(1, 28);
        RuleFor(x => x.DueDaysAfterIssue).InclusiveBetween(1, 60);
    }
}

internal sealed class CreateRecurringBillingScheduleCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateRecurringBillingScheduleCommand, Guid>
{
    public async Task<Guid> Handle(CreateRecurringBillingScheduleCommand request, CancellationToken cancellationToken)
    {
        var clsExists = await dbContext.ClassGroups.AsNoTracking().AnyAsync(c => c.Id == request.ClassGroupId, cancellationToken);
        if (!clsExists)
        {
            throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        }

        var schedule = RecurringBillingSchedule.Create(
            request.ClassGroupId,
            request.Title,
            request.AmountVnd,
            request.BillingDayOfMonth,
            request.DueDaysAfterIssue,
            request.NextRunDate,
            request.AutoSendReminder);

        dbContext.RecurringBillingSchedules.Add(schedule);
        await dbContext.SaveChangesAsync(cancellationToken);
        return schedule.Id;
    }
}

public sealed record UpdateRecurringBillingScheduleCommand(
    Guid ScheduleId,
    string Title,
    decimal AmountVnd,
    int BillingDayOfMonth,
    int DueDaysAfterIssue,
    DateOnly NextRunDate,
    bool AutoSendReminder,
    bool IsActive) : IRequest;

internal sealed class UpdateRecurringBillingScheduleCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateRecurringBillingScheduleCommand>
{
    public async Task Handle(UpdateRecurringBillingScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await dbContext.RecurringBillingSchedules
            .SingleOrDefaultAsync(s => s.Id == request.ScheduleId, cancellationToken)
            ?? throw NotFoundException.For<RecurringBillingSchedule>(request.ScheduleId);

        schedule.Update(
            request.Title,
            request.AmountVnd,
            request.BillingDayOfMonth,
            request.DueDaysAfterIssue,
            request.NextRunDate,
            request.AutoSendReminder,
            request.IsActive);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteRecurringBillingScheduleCommand(Guid ScheduleId) : IRequest;

internal sealed class DeleteRecurringBillingScheduleCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteRecurringBillingScheduleCommand>
{
    public async Task Handle(DeleteRecurringBillingScheduleCommand request, CancellationToken cancellationToken)
    {
        var schedule = await dbContext.RecurringBillingSchedules
            .SingleOrDefaultAsync(s => s.Id == request.ScheduleId, cancellationToken)
            ?? throw NotFoundException.For<RecurringBillingSchedule>(request.ScheduleId);

        dbContext.RecurringBillingSchedules.Remove(schedule);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record RecurringBillingRunResultDto(
    Guid ScheduleId,
    string BillingPeriod,
    int CreatedInvoicesCount,
    int SkippedCount,
    DateOnly NextRunDate);

public sealed record RunRecurringBillingScheduleCommand(Guid ScheduleId) : IRequest<RecurringBillingRunResultDto>;

internal sealed class RunRecurringBillingScheduleCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RunRecurringBillingScheduleCommand, RecurringBillingRunResultDto>
{
    public async Task<RecurringBillingRunResultDto> Handle(
        RunRecurringBillingScheduleCommand request,
        CancellationToken cancellationToken)
    {
        var schedule = await dbContext.RecurringBillingSchedules
            .SingleOrDefaultAsync(s => s.Id == request.ScheduleId, cancellationToken)
            ?? throw NotFoundException.For<RecurringBillingSchedule>(request.ScheduleId);

        var now = timeProvider.GetUtcNow();
        var period = $"{schedule.NextRunDate.Year:D4}-{schedule.NextRunDate.Month:D2}";
        var dueDate = DateOnly.FromDateTime(now.UtcDateTime).AddDays(schedule.DueDaysAfterIssue);
        var description = $"{schedule.Title} ({period})";
        var actorId = currentUser.UserId ?? Guid.Empty;

        var students = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on e.StudentId equals u.Id
            where e.ClassGroupId == schedule.ClassGroupId && e.Status == EnrollmentStatus.Active && u.IsActive
            select new { u.Id, u.Email, u.FullName })
            .ToListAsync(cancellationToken);

        var existingForPeriod = (await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.ClassGroupId == schedule.ClassGroupId &&
                        i.Description == description &&
                        i.Status != InvoiceStatus.Cancelled)
            .Select(i => i.StudentId)
            .ToListAsync(cancellationToken)).ToHashSet();

        var created = 0;
        var skipped = 0;

        foreach (var st in students)
        {
            if (existingForPeriod.Contains(st.Id))
            {
                skipped++;
                continue;
            }

            var inv = Invoice.Create(
                Invoice.GenerateCode(now),
                st.Id,
                schedule.ClassGroupId,
                description,
                schedule.AmountVnd,
                initialDiscountAmount: 0m,
                dueDate,
                actorId,
                now);
            dbContext.Invoices.Add(inv);
            created++;

            if (schedule.AutoSendReminder)
            {
                dbContext.Notifications.Add(Notification.Create(
                    st.Id,
                    NotificationType.InvoiceIssued,
                    $"Hóa đơn học phí định kỳ {period}",
                    $"Hóa đơn {inv.InvoiceCode} ({schedule.AmountVnd:N0} ₫) đến hạn ngày {dueDate:yyyy-MM-dd}.",
                    now));

                var html = $"<p>Xin chào <strong>{WebUtility.HtmlEncode(st.FullName)}</strong>,</p>" +
                           $"<p>Trung tâm đã phát hành hóa đơn học phí định kỳ <strong>{WebUtility.HtmlEncode(description)}</strong>: " +
                           $"<strong>{schedule.AmountVnd:N0} ₫</strong> (mã <code>{inv.InvoiceCode}</code>, hạn thanh toán {dueDate:yyyy-MM-dd}).</p>";
                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(new EmailOutboxPayload(st.Email, $"Thông báo học phí định kỳ {period}", html)),
                    now));
            }
        }

        schedule.AdvanceNextRun(now);

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email ?? "system:recurring-billing",
            "RecurringBillingExecuted",
            nameof(RecurringBillingSchedule),
            schedule.Id.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new { Period = period, Created = created, Skipped = skipped, NextRunDate = schedule.NextRunDate }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new RecurringBillingRunResultDto(schedule.Id, period, created, skipped, schedule.NextRunDate);
    }
}
