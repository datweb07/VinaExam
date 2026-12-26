using System.Net;
using System.Text;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Operations;

namespace VinaExam.Application.Features.CenterCare;

public sealed record ChildAlertRuleDto(
    Guid StudentId, string StudentName, int? AbsencesInMonth, int? ScoreBelowPercent, bool OnMissingWork, int? FeeDueInDays, bool WeeklyEmail);

public sealed record GetChildAlertRulesQuery : IRequest<IReadOnlyList<ChildAlertRuleDto>>;

internal sealed class GetChildAlertRulesQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetChildAlertRulesQuery, IReadOnlyList<ChildAlertRuleDto>>
{
    public async Task<IReadOnlyList<ChildAlertRuleDto>> Handle(GetChildAlertRulesQuery request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var children = await (from l in dbContext.ParentStudentLinks.AsNoTracking()
                              join u in dbContext.Users.AsNoTracking() on l.StudentId equals u.Id
                              where l.ParentId == parentId
                              orderby u.FullName
                              select new { u.Id, u.FullName }).ToListAsync(cancellationToken);
        var rules = await dbContext.ChildAlertRules.AsNoTracking().Where(r => r.ParentUserId == parentId).ToDictionaryAsync(r => r.StudentId, cancellationToken);
        return children.Select(c =>
        {
            var r = rules.GetValueOrDefault(c.Id);
            return new ChildAlertRuleDto(
                c.Id, c.FullName, r?.AbsencesInMonth, r?.ScoreBelowPercent, r?.OnMissingWork ?? false, r?.FeeDueInDays, r?.WeeklyEmail ?? false);
        }).ToList();
    }
}

public sealed record UpdateChildAlertRuleCommand(
    Guid StudentId, int? AbsencesInMonth, int? ScoreBelowPercent, bool OnMissingWork, int? FeeDueInDays, bool WeeklyEmail) : IRequest;

public sealed class UpdateChildAlertRuleCommandValidator : AbstractValidator<UpdateChildAlertRuleCommand>
{
    public UpdateChildAlertRuleCommandValidator()
    {
        RuleFor(x => x.AbsencesInMonth).InclusiveBetween(1, 20);
        RuleFor(x => x.ScoreBelowPercent).InclusiveBetween(1, 100);
        RuleFor(x => x.FeeDueInDays).InclusiveBetween(1, 30);
    }
}

internal sealed class UpdateChildAlertRuleCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser) : IRequestHandler<UpdateChildAlertRuleCommand>
{
    public async Task Handle(UpdateChildAlertRuleCommand request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ParentScopeHelper.RequireLinkedChildAsync(dbContext, parentId, request.StudentId, cancellationToken);
        var rule = await dbContext.ChildAlertRules
            .SingleOrDefaultAsync(r => r.ParentUserId == parentId && r.StudentId == request.StudentId, cancellationToken);
        if (rule is null)
        {
            rule = ChildAlertRule.Create(parentId, request.StudentId);
            dbContext.ChildAlertRules.Add(rule);
        }

        rule.Update(request.AbsencesInMonth, request.ScoreBelowPercent, request.OnMissingWork, request.FeeDueInDays, request.WeeklyEmail);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Switches off the weekly email from the link inside it. Always succeeds, so tokens cannot be guessed at.</summary>
public sealed record StopWeeklyEmailCommand(Guid Token) : IRequest;

internal sealed class StopWeeklyEmailCommandHandler(IAppDbContext dbContext, ITenantContext tenantContext) : IRequestHandler<StopWeeklyEmailCommand>
{
    public async Task Handle(StopWeeklyEmailCommand request, CancellationToken cancellationToken)
    {
        using var bypass = tenantContext.BeginBypassScope("Weekly email unsubscribe by token");
        var rule = await dbContext.ChildAlertRules.SingleOrDefaultAsync(r => r.UnsubscribeToken == request.Token, cancellationToken);
        if (rule is not null)
        {
            rule.StopWeeklyEmail();
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

/// <summary>
/// Checks every rule of the current center. Sharing settings are read again each time, so an alert or email never holds
/// something the student stopped sharing. Returns how many alerts and emails were queued.
/// </summary>
public sealed record RunChildAlertsCommand : IRequest<int>;

internal sealed class RunChildAlertsCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    IOptions<TenantSignupOptions> options,
    TimeProvider timeProvider) : IRequestHandler<RunChildAlertsCommand, int>
{
    private const int WeeklyEmailHour = 18;

    public async Task<int> Handle(RunChildAlertsCommand request, CancellationToken cancellationToken)
    {
        var rows = await (from r in dbContext.ChildAlertRules
                          join l in dbContext.ParentStudentLinks on new { P = r.ParentUserId, S = r.StudentId } equals new { P = l.ParentId, S = l.StudentId }
                          join parent in dbContext.Users on r.ParentUserId equals parent.Id
                          join child in dbContext.Users on r.StudentId equals child.Id
                          where parent.IsActive
                          select new { Rule = r, Link = l, ParentEmail = parent.Email, ParentName = parent.FullName, ChildName = child.FullName })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking().SingleAsync(t => t.Id == tenantId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var zone = TenantClock.Zone(tenant.Timezone);
        var today = TenantClock.Today(now, zone);
        var localNow = TimeZoneInfo.ConvertTime(now, zone);
        var queued = 0;
        foreach (var row in rows)
        {
            var facts = await LoadFactsAsync(
                row.Rule.StudentId, row.Link.StudentShareAttendanceConsent, row.Link.StudentShareGradesConsent, row.Link.StudentShareScheduleConsent,
                today, now, cancellationToken);
            var alerts = Alerts(row.Rule, facts, today).ToList();
            var keys = alerts.Select(a => a.Key).ToList();
            var sent = await dbContext.ChildAlertLogs.AsNoTracking()
                .Where(x => x.RuleId == row.Rule.Id && keys.Contains(x.EventKey)).Select(x => x.EventKey).ToListAsync(cancellationToken);
            foreach (var (key, title, text, link) in alerts.Where(a => !sent.Contains(a.Key)))
            {
                dbContext.ChildAlertLogs.Add(ChildAlertLog.Create(row.Rule.Id, key, now));
                dbContext.Notifications.Add(Notification.Create(
                    row.Rule.ParentUserId, NotificationType.System, $"{row.ChildName}: {title}", text, now, link));
                queued++;
            }

            var dueWeekly = row.Rule.WeeklyEmail
                && localNow.DayOfWeek == DayOfWeek.Sunday && localNow.Hour >= WeeklyEmailHour
                && (row.Rule.LastWeeklyEmailAt is null || now - row.Rule.LastWeeklyEmailAt > TimeSpan.FromDays(5));
            if (dueWeekly)
            {
                var stop = $"{PublicLinks.Base(options.Value, tenant.Slug, tenant.DefaultLocale)}/unsubscribe?token={row.Rule.UnsubscribeToken}";
                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(new EmailOutboxPayload(
                        row.ParentEmail,
                        $"[{tenant.Name}] Tổng kết tuần của {row.ChildName}",
                        WeeklyHtml(row.ParentName, row.ChildName, facts, stop))),
                    now));
                row.Rule.MarkWeeklyEmailSent(now);
                queued++;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return queued;
    }

    private static IEnumerable<(string Key, string Title, string Text, string Link)> Alerts(ChildAlertRule rule, ChildFacts facts, DateOnly today)
    {
        if (rule.AbsencesInMonth is { } limit && facts.AbsencesLast30Days >= limit)
        {
            yield return ($"absence:{today:yyyy-MM}", "vắng học nhiều", $"Đã vắng {facts.AbsencesLast30Days} buổi trong 30 ngày qua.", "/parent/learning");
        }

        if (rule.ScoreBelowPercent is { } minimum)
        {
            foreach (var s in facts.Scores.Where(s => s.Percent < minimum))
            {
                yield return ($"score:{s.SubmissionId:N}", "điểm dưới mức đặt", $"{s.Title}: {s.Score:0.##}/{s.MaxScore:0.##}.", "/parent/learning");
            }
        }

        if (rule.OnMissingWork)
        {
            foreach (var m in facts.Missing)
            {
                yield return ($"missing:{m.AssignmentId:N}", "chưa nộp bài", $"{m.Title} đã quá hạn.", "/parent/learning");
            }
        }

        if (rule.FeeDueInDays is { } days)
        {
            foreach (var f in facts.Fees.Where(f => f.DueDate >= today && f.DueDate <= today.AddDays(days)))
            {
                yield return ($"fee:{f.InvoiceId:N}", "sắp đến hạn học phí", $"{f.Code}: còn {f.Balance:N0} đ, hạn {f.DueDate:dd/MM/yyyy}.", "/parent/billing");
            }
        }
    }

    private async Task<ChildFacts> LoadFactsAsync(
        Guid studentId, bool shareAttendance, bool shareGrades, bool shareSchedule, DateOnly today, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var monthAgo = now.AddDays(-30);
        var weekAgo = now.AddDays(-7);
        var absences = shareAttendance
            ? await dbContext.AttendanceRecords.AsNoTracking()
                .Where(a => a.StudentId == studentId && a.Status == AttendanceStatus.Absent && a.ClassSession.StartsAt >= monthAgo && a.ClassSession.StartsAt <= now)
                .Select(a => a.ClassSession.StartsAt).ToListAsync(cancellationToken)
            : [];

        List<ScoreFact> scores = [];
        if (shareGrades)
        {
            scores = (await (from s in dbContext.AssignmentSubmissions.AsNoTracking()
                             join a in dbContext.Assignments.AsNoTracking() on s.AssignmentId equals a.Id
                             where s.StudentId == studentId && s.Status == AssignmentSubmissionStatus.Graded && s.IsGradePublished
                                 && s.Score != null && s.GradedAt >= weekAgo
                             select new { s.Id, a.Title, Score = s.Score!.Value, a.MaxScore }).ToListAsync(cancellationToken))
                .Select(s => new ScoreFact(s.Id, s.Title, s.Score, s.MaxScore)).ToList();
        }

        List<MissingFact> missing = [];
        if (shareSchedule)
        {
            var classIds = await dbContext.Enrollments.AsNoTracking()
                .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active).Select(e => e.ClassGroupId).ToListAsync(cancellationToken);
            var assignments = await dbContext.Assignments.AsNoTracking()
                .Where(a => classIds.Contains(a.ClassGroupId) && !a.IsDraft && !a.IsArchived && !a.OnlyForOverrides
                    && (a.OpensAt == null || a.OpensAt <= now) && a.DueAt >= monthAgo && a.DueAt < now
                    && !dbContext.AssignmentSubmissions.Any(s => s.AssignmentId == a.Id && s.StudentId == studentId))
                .ToListAsync(cancellationToken);
            var schedules = await AssignmentRules.GetSchedulesAsync(dbContext, assignments, studentId, cancellationToken);
            var ids = assignments.Select(a => (Guid?)a.Id).ToList();
            var hidden = await dbContext.ClassContentItems.AsNoTracking()
                .Where(i => i.Type == ContentItemType.Assignment && ids.Contains(i.ReferenceId)
                    && (i.Visibility != ContentVisibility.Visible
                        || dbContext.ClassContentSections.Any(s => s.Id == i.SectionId && s.IsHidden)))
                .Select(i => i.ReferenceId!.Value).ToListAsync(cancellationToken);
            var locked = await LearnerContentLocks.GetLockedReferencesAsync(dbContext, studentId, classIds, now, cancellationToken);
            missing = assignments
                .Where(a => schedules[a.Id].DueAt < now && !hidden.Contains(a.Id) && !locked.Contains((ContentItemType.Assignment, a.Id)))
                .Select(a => new MissingFact(a.Id, a.Title)).ToList();
        }

        var horizon = today.AddDays(30);
        var fees = (await dbContext.Invoices.AsNoTracking()
            .Where(i => i.StudentId == studentId && i.DueDate <= horizon
                && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid || i.Status == InvoiceStatus.Overdue))
            .Select(i => new { i.Id, i.InvoiceCode, i.DueDate, Balance = i.OriginalAmount - i.DiscountAmount - i.PaidAmount }).ToListAsync(cancellationToken))
            .Where(i => i.Balance > 0).Select(i => new FeeFact(i.Id, i.InvoiceCode, i.DueDate, i.Balance)).ToList();
        return new ChildFacts(shareAttendance, shareGrades, shareSchedule, absences.Count, absences.Count(a => a >= weekAgo), scores, missing, fees);
    }

    private static string WeeklyHtml(string parentName, string childName, ChildFacts facts, string stopLink)
    {
        var html = new StringBuilder($"<p>Xin chào <strong>{WebUtility.HtmlEncode(parentName)}</strong>,</p>");
        html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<p>Tổng kết tuần của <strong>{WebUtility.HtmlEncode(childName)}</strong>:</p><ul>");
        if (facts.ShareAttendance)
        {
            html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<li>Số buổi vắng trong tuần: {facts.AbsencesLast7Days}</li>");
        }

        if (facts.ShareGrades)
        {
            foreach (var s in facts.Scores)
            {
                html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<li>{WebUtility.HtmlEncode(s.Title)}: {s.Score:0.##}/{s.MaxScore:0.##}</li>");
            }
        }

        if (facts.ShareSchedule)
        {
            html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<li>Bài quá hạn chưa nộp: {facts.Missing.Count}</li>");
        }

        html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<li>Học phí còn phải đóng: {facts.Fees.Sum(f => f.Balance):N0} đ</li></ul>");
        html.Append(System.Globalization.CultureInfo.InvariantCulture, $"<p style=\"font-size:12px\"><a href=\"{stopLink}\">Ngừng nhận email tổng kết tuần / Stop weekly emails</a></p>");
        return html.ToString();
    }

    private sealed record ScoreFact(Guid SubmissionId, string Title, decimal Score, decimal MaxScore)
    {
        public decimal Percent => MaxScore <= 0 ? 100 : Score * 100 / MaxScore;
    }

    private sealed record MissingFact(Guid AssignmentId, string Title);

    private sealed record FeeFact(Guid InvoiceId, string Code, DateOnly DueDate, decimal Balance);

    private sealed record ChildFacts(
        bool ShareAttendance, bool ShareGrades, bool ShareSchedule, int AbsencesLast30Days, int AbsencesLast7Days,
        IReadOnlyList<ScoreFact> Scores, IReadOnlyList<MissingFact> Missing, IReadOnlyList<FeeFact> Fees);
}
