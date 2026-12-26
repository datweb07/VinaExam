using System.Net;
using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Admin;

// --- Phase 2.3: Real Operational Admin Dashboard ---

public sealed record AdminDashboardTodaySessionDto(
    Guid Id,
    string ClassName,
    string ClassroomName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle);

public sealed record AdminDashboardUpcomingExamDto(
    Guid Id,
    string Title,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int DurationMinutes,
    bool IsPublished);

public sealed record AdminDashboardDto(
    int ActiveStudentsCount,
    int ActiveClassesCount,
    decimal RevenueThisMonthVnd,
    decimal OverdueBalanceVnd,
    int OverdueInvoicesCount,
    int TodaySessionsCount,
    int UpcomingExamsCount,
    int PendingApprovalsCount,
    int PendingRefundsCount,
    int OpenQuestionIssuesCount,
    int PendingQuestionsCount,
    int FlaggedAttemptsCount,
    int PendingGradeAppealsCount,
    int FailedEmailsCount,
    IReadOnlyList<AdminDashboardTodaySessionDto> TodaySessions,
    IReadOnlyList<AdminDashboardUpcomingExamDto> UpcomingExams);

public sealed record GetAdminDashboardQuery : IRequest<AdminDashboardDto>;

internal sealed class GetAdminDashboardQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetAdminDashboardQuery, AdminDashboardDto>
{
    public async Task<AdminDashboardDto> Handle(GetAdminDashboardQuery request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var monthEnd = monthStart.AddMonths(1);
        var todayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var todayEnd = todayStart.AddDays(1);

        var activeStudents = await dbContext.Users
            .AsNoTracking()
            .CountAsync(u => u.Role == UserRole.Student && u.IsActive, cancellationToken);

        var activeClasses = await dbContext.ClassGroups
            .AsNoTracking()
            .CountAsync(c => c.IsActive && c.Status == ClassGroupStatus.Active, cancellationToken);

        var revenueThisMonth = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(l => (l.Type == LedgerEntryType.Payment || l.Type == LedgerEntryType.Refund) &&
                        l.OccurredAt >= monthStart && l.OccurredAt < monthEnd)
            .SumAsync(l => (decimal?)l.SignedAmount, cancellationToken) ?? 0m;

        // Payments are negative signedAmount on liability/receivable ledger; net collected = abs(payments) - refunds.
        var collectedThisMonth = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(l => l.Type == LedgerEntryType.Payment && l.OccurredAt >= monthStart && l.OccurredAt < monthEnd)
            .SumAsync(l => (decimal?)l.Amount, cancellationToken) ?? 0m;
        var refundedThisMonth = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(l => l.Type == LedgerEntryType.Refund && l.OccurredAt >= monthStart && l.OccurredAt < monthEnd)
            .SumAsync(l => (decimal?)l.Amount, cancellationToken) ?? 0m;
        var netMonthRevenue = Math.Max(0m, collectedThisMonth - refundedThisMonth);
        _ = revenueThisMonth;

        var overdueInvoices = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Overdue)
            .Select(i => new { Balance = i.OriginalAmount - i.DiscountAmount - i.PaidAmount + i.RefundedAmount })
            .ToListAsync(cancellationToken);

        var todaySessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.StartsAt >= todayStart && s.StartsAt < todayEnd && s.Status != ClassSessionStatus.Cancelled)
            .OrderBy(s => s.StartsAt)
            .Take(10)
            .Select(s => new AdminDashboardTodaySessionDto(
                s.Id,
                s.ClassGroup.Name,
                s.Classroom.Name,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle))
            .ToListAsync(cancellationToken);

        var upcomingExams = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished && (!e.EndsAt.HasValue || e.EndsAt.Value >= now))
            .OrderBy(e => e.StartsAt ?? e.CreatedAt)
            .Take(6)
            .Select(e => new AdminDashboardUpcomingExamDto(
                e.Id,
                e.Title,
                e.StartsAt,
                e.EndsAt,
                e.DurationMinutes,
                e.IsPublished))
            .ToListAsync(cancellationToken);

        var pendingApprovals = await dbContext.Users
            .AsNoTracking()
            .CountAsync(u => u.Status == AccountStatus.PendingApproval, cancellationToken);

        var pendingRefunds = await dbContext.RefundApprovalRequests
            .AsNoTracking()
            .CountAsync(r => r.Status == RefundRequestStatus.Pending, cancellationToken);

        var openQuestionIssues = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .CountAsync(q => q.Status == QuestionIssueStatus.Open, cancellationToken);

        var pendingQuestions = await dbContext.Questions
            .AsNoTracking()
            .CountAsync(q => q.ApprovalStatus == QuestionApprovalStatus.Draft, cancellationToken);

        var flaggedAttempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .CountAsync(a => a.FlaggedForReview, cancellationToken);

        var pendingAppeals = await dbContext.GradeAppeals
            .AsNoTracking()
            .CountAsync(a => a.Status == AppealStatus.Pending, cancellationToken);

        var failedEmails = await dbContext.OutboxMessages
            .AsNoTracking()
            .CountAsync(m => m.ProcessedAt == null && m.Attempts > 0, cancellationToken);

        return new AdminDashboardDto(
            activeStudents,
            activeClasses,
            netMonthRevenue,
            overdueInvoices.Sum(x => Math.Max(0m, x.Balance)),
            overdueInvoices.Count,
            todaySessions.Count,
            upcomingExams.Count,
            pendingApprovals,
            pendingRefunds,
            openQuestionIssues,
            pendingQuestions,
            flaggedAttempts,
            pendingAppeals,
            failedEmails,
            todaySessions,
            upcomingExams);
    }
}

// --- Phase 2.3: Operational Reports ---

public sealed record ClassFillRateDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    int ActiveStudents,
    int MaxStudents,
    decimal FillRatePercent);

public sealed record ClassAttendanceReportDto(
    Guid ClassGroupId,
    string ClassName,
    int TotalRecords,
    int PresentCount,
    int LateCount,
    int AbsentCount,
    decimal AttendanceRatePercent);

public sealed record HighAbsenceStudentDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    int AbsentCount,
    int TotalRecords,
    decimal AbsenceRatePercent);

public sealed record ExamPerformanceReportDto(
    Guid ExamId,
    string ExamTitle,
    int SubmittedAttempts,
    int PassedCount,
    decimal PassRatePercent,
    decimal MeanScore,
    decimal MaxScore,
    int FlaggedCount);

public sealed record MonthlyEnrollmentTrendDto(string YearMonth, int NewEnrollments, int DroppedEnrollments);

public sealed record AdminOperationsReportDto(
    IReadOnlyList<ClassFillRateDto> ClassFillRates,
    IReadOnlyList<ClassAttendanceReportDto> AttendanceByClass,
    IReadOnlyList<HighAbsenceStudentDto> HighAbsenceStudents,
    IReadOnlyList<ExamPerformanceReportDto> ExamPerformance,
    IReadOnlyList<MonthlyEnrollmentTrendDto> EnrollmentTrend);

public sealed record GetAdminOperationsReportQuery(
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    Guid? ClassGroupId = null,
    Guid? AcademicTermId = null) : IRequest<AdminOperationsReportDto>;

internal sealed class GetAdminOperationsReportQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetAdminOperationsReportQuery, AdminOperationsReportDto>
{
    public async Task<AdminOperationsReportDto> Handle(
        GetAdminOperationsReportQuery request,
        CancellationToken cancellationToken)
    {
        var fromUtc = request.FromDate.HasValue
            ? new DateTimeOffset(request.FromDate.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero)
            : (DateTimeOffset?)null;
        var toUtc = request.ToDate.HasValue
            ? new DateTimeOffset(request.ToDate.Value.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero)
            : (DateTimeOffset?)null;

        // 1. Class fill rates
        var clsQuery = dbContext.ClassGroups.AsNoTracking().Where(c => c.IsActive && c.Status == ClassGroupStatus.Active);
        if (request.ClassGroupId.HasValue)
        {
            clsQuery = clsQuery.Where(c => c.Id == request.ClassGroupId.Value);
        }

        if (request.AcademicTermId.HasValue)
        {
            clsQuery = clsQuery.Where(c => c.AcademicTermId == request.AcademicTermId.Value);
        }

        var rawFill = await clsQuery
            .OrderBy(c => c.Code)
            .Select(c => new
            {
                c.Id,
                c.Code,
                c.Name,
                Active = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                c.MaxStudents,
            })
            .ToListAsync(cancellationToken);

        var fillRates = rawFill.Select(c => new ClassFillRateDto(
            c.Id,
            c.Code,
            c.Name,
            c.Active,
            c.MaxStudents,
            c.MaxStudents == 0 ? 0m : Math.Round(c.Active / (decimal)c.MaxStudents * 100m, 1, MidpointRounding.AwayFromZero))).ToList();

        // 2. Attendance by class & high-absence students
        var attQuery = from a in dbContext.AttendanceRecords.AsNoTracking()
                       join s in dbContext.ClassSessions.AsNoTracking() on a.ClassSessionId equals s.Id
                       join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
                       join u in dbContext.Users.AsNoTracking() on a.StudentId equals u.Id
                       select new
                       {
                           c.Id,
                           c.AcademicTermId,
                           ClassName = c.Name,
                           a.StudentId,
                           u.FullName,
                           u.Email,
                           a.Status,
                           s.StartsAt,
                       };

        if (request.ClassGroupId.HasValue)
        {
            attQuery = attQuery.Where(x => x.Id == request.ClassGroupId.Value);
        }

        if (fromUtc.HasValue)
        {
            attQuery = attQuery.Where(x => x.StartsAt >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            attQuery = attQuery.Where(x => x.StartsAt <= toUtc.Value);
        }

        if (request.AcademicTermId.HasValue)
        {
            attQuery = attQuery.Where(x => x.AcademicTermId == request.AcademicTermId.Value);
        }

        var attRows = await attQuery.ToListAsync(cancellationToken);

        var attByClass = attRows
            .GroupBy(x => new { x.Id, x.ClassName })
            .Select(g =>
            {
                var total = g.Count();
                var present = g.Count(x => x.Status == AttendanceStatus.Present);
                var late = g.Count(x => x.Status == AttendanceStatus.Late);
                var absent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var rate = total == 0 ? 100m : Math.Round((present + late) / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero);
                return new ClassAttendanceReportDto(g.Key.Id, g.Key.ClassName, total, present, late, absent, rate);
            })
            .OrderBy(x => x.AttendanceRatePercent)
            .ToList();

        var highAbsence = attRows
            .GroupBy(x => new { x.StudentId, x.FullName, x.Email })
            .Select(g =>
            {
                var total = g.Count();
                var absent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var absRate = total == 0 ? 0m : Math.Round(absent / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero);
                return new HighAbsenceStudentDto(g.Key.StudentId, g.Key.FullName, g.Key.Email, absent, total, absRate);
            })
            .Where(x => x.AbsentCount > 0)
            .OrderByDescending(x => x.AbsentCount)
            .ThenByDescending(x => x.AbsenceRatePercent)
            .Take(20)
            .ToList();

        // 3. Exam performance
        var attemptQuery = dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.Status != AttemptStatus.InProgress);

        if (fromUtc.HasValue)
        {
            attemptQuery = attemptQuery.Where(a => (a.SubmittedAt ?? a.CreatedAt) >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            attemptQuery = attemptQuery.Where(a => (a.SubmittedAt ?? a.CreatedAt) <= toUtc.Value);
        }

        if (request.AcademicTermId is { } termId)
        {
            attemptQuery = attemptQuery.Where(a => dbContext.ClassGroups.Any(c => c.AcademicTermId == termId
                && (a.Exam.AssignedClassGroupId == c.Id
                    || dbContext.ExamAssignments.Any(x => x.ExamId == a.ExamId && x.ClassGroupId == c.Id))));
        }

        var attemptRows = await attemptQuery
            .Select(a => new
            {
                a.ExamId,
                ExamTitle = a.Exam.Title,
                Score = a.Score ?? 0m,
                a.MaxScore,
                IsPassed = a.IsPassed ?? false,
                a.FlaggedForReview,
            })
            .ToListAsync(cancellationToken);

        var examPerformance = attemptRows
            .GroupBy(x => new { x.ExamId, x.ExamTitle })
            .Select(g =>
            {
                var count = g.Count();
                var passed = g.Count(x => x.IsPassed);
                var passRate = count == 0 ? 0m : Math.Round(passed / (decimal)count * 100m, 1, MidpointRounding.AwayFromZero);
                var mean = count == 0 ? 0m : Math.Round(g.Average(x => x.Score), 2, MidpointRounding.AwayFromZero);
                var maxScore = g.Max(x => x.MaxScore);
                var flagged = g.Count(x => x.FlaggedForReview);
                return new ExamPerformanceReportDto(g.Key.ExamId, g.Key.ExamTitle, count, passed, passRate, mean, maxScore, flagged);
            })
            .OrderByDescending(x => x.SubmittedAttempts)
            .Take(25)
            .ToList();

        // 4. Enrollment trend (monthly)
        var enrQuery = dbContext.Enrollments.AsNoTracking();
        if (request.ClassGroupId.HasValue)
        {
            enrQuery = enrQuery.Where(e => e.ClassGroupId == request.ClassGroupId.Value);
        }

        if (request.AcademicTermId.HasValue)
        {
            enrQuery = enrQuery.Where(e => e.ClassGroup.AcademicTermId == request.AcademicTermId.Value);
        }

        var enrRows = await enrQuery
            .Select(e => new { e.EnrolledAt, e.Status })
            .ToListAsync(cancellationToken);

        var trend = enrRows
            .GroupBy(e => $"{e.EnrolledAt.Year:D4}-{e.EnrolledAt.Month:D2}")
            .OrderBy(g => g.Key)
            .TakeLast(12)
            .Select(g => new MonthlyEnrollmentTrendDto(
                g.Key,
                g.Count(),
                g.Count(x => x.Status == EnrollmentStatus.Dropped)))
            .ToList();

        return new AdminOperationsReportDto(fillRates, attByClass, highAbsence, examPerformance, trend);
    }
}

// --- Phase 2.4: Center-wide Broadcast Announcements & Email Outbox Log ---

public enum BroadcastAudience
{
    All = 1,
    ByRole = 2,
    ByClass = 3,
    OverdueDebtors = 4,
}

public sealed record BroadcastAnnouncementCommand(
    BroadcastAudience Audience,
    UserRole? TargetRole,
    Guid? ClassGroupId,
    string Title,
    string Body,
    bool SendEmail = false) : IRequest<int>;

internal sealed class BroadcastAnnouncementCommandValidator : AbstractValidator<BroadcastAnnouncementCommand>
{
    public BroadcastAnnouncementCommandValidator()
    {
        RuleFor(x => x.Audience).IsInEnum();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

internal sealed class BroadcastAnnouncementCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<BroadcastAnnouncementCommand, int>
{
    public async Task<int> Handle(BroadcastAnnouncementCommand request, CancellationToken cancellationToken)
    {
        IQueryable<User> usersQuery = dbContext.Users.AsNoTracking().Where(u => u.IsActive);

        if (request.Audience == BroadcastAudience.ByRole)
        {
            if (!request.TargetRole.HasValue)
            {
                throw new DomainException("TargetRole is required when Audience is ByRole.");
            }

            usersQuery = usersQuery.Where(u => u.Role == request.TargetRole.Value);
        }
        else if (request.Audience == BroadcastAudience.ByClass)
        {
            if (!request.ClassGroupId.HasValue)
            {
                throw new DomainException("ClassGroupId is required when Audience is ByClass.");
            }

            var cid = request.ClassGroupId.Value;
            usersQuery = usersQuery.Where(u =>
                dbContext.Enrollments.Any(e => e.ClassGroupId == cid && e.StudentId == u.Id && e.Status == EnrollmentStatus.Active));
        }
        else if (request.Audience == BroadcastAudience.OverdueDebtors)
        {
            usersQuery = usersQuery.Where(u =>
                dbContext.Invoices.Any(i => i.StudentId == u.Id && i.Status == InvoiceStatus.Overdue));
        }

        var recipients = await usersQuery
            .Select(u => new { u.Id, u.Email, u.FullName })
            .Take(2000)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var r in recipients)
        {
            var personalizedBody = request.Body.Replace("{name}", r.FullName, StringComparison.OrdinalIgnoreCase);
            dbContext.Notifications.Add(Notification.Create(
                r.Id,
                NotificationType.System,
                request.Title.Trim(),
                personalizedBody,
                now));

            if (request.SendEmail)
            {
                var html = $"<p>{WebUtility.HtmlEncode(personalizedBody).Replace("\n", "<br/>", StringComparison.Ordinal)}</p>";
                dbContext.OutboxMessages.Add(OutboxMessage.Create(
                    EmailOutboxPayload.OutboxType,
                    JsonSerializer.Serialize(new EmailOutboxPayload(r.Email, request.Title.Trim(), html)),
                    now));
            }
        }

        dbContext.AuditLogs.Add(AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            "AdminAnnouncementBroadcast",
            nameof(Notification),
            request.Audience.ToString(),
            oldValues: null,
            newValues: JsonSerializer.Serialize(new
            {
                request.Audience,
                request.TargetRole,
                request.ClassGroupId,
                request.Title,
                request.SendEmail,
                RecipientCount = recipients.Count,
            }),
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return recipients.Count;
    }
}

public sealed record OutboxEmailItemDto(
    Guid Id,
    string ToEmail,
    string Subject,
    string Status,
    int Attempts,
    DateTimeOffset OccurredAt,
    DateTimeOffset? ProcessedAt,
    string? LastError);

public sealed record GetEmailOutboxQuery(string? Status = null, int Limit = 50) : IRequest<IReadOnlyList<OutboxEmailItemDto>>;

internal sealed class GetEmailOutboxQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetEmailOutboxQuery, IReadOnlyList<OutboxEmailItemDto>>
{
    public async Task<IReadOnlyList<OutboxEmailItemDto>> Handle(
        GetEmailOutboxQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.OutboxMessages
            .AsNoTracking()
            .Where(m => m.Type == EmailOutboxPayload.OutboxType);

        if (string.Equals(request.Status, "Failed", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => m.ProcessedAt == null && m.Attempts > 0);
        }
        else if (string.Equals(request.Status, "Pending", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => m.ProcessedAt == null && m.Attempts == 0);
        }
        else if (string.Equals(request.Status, "Sent", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => m.ProcessedAt != null);
        }

        var rows = await query
            .OrderByDescending(m => m.OccurredAt)
            .Take(Math.Clamp(request.Limit, 1, 100))
            .ToListAsync(cancellationToken);

        return rows.Select(m =>
        {
            var to = string.Empty;
            var subject = string.Empty;
            try
            {
                var p = JsonSerializer.Deserialize<EmailOutboxPayload>(m.PayloadJson);
                if (p is not null)
                {
                    to = p.ToEmail;
                    subject = p.Subject;
                }
            }
            catch
            {
                // Ignore malformed payload.
            }

            var status = m.ProcessedAt.HasValue ? "Sent" : m.Attempts > 0 ? "Failed" : "Pending";
            return new OutboxEmailItemDto(m.Id, to, subject, status, m.Attempts, m.OccurredAt, m.ProcessedAt, m.LastError);
        }).ToList();
    }
}

public sealed record RetryOutboxEmailCommand(Guid OutboxMessageId) : IRequest;

internal sealed class RetryOutboxEmailCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<RetryOutboxEmailCommand>
{
    public async Task Handle(RetryOutboxEmailCommand request, CancellationToken cancellationToken)
    {
        var msg = await dbContext.OutboxMessages
            .SingleOrDefaultAsync(m => m.Id == request.OutboxMessageId, cancellationToken)
            ?? throw NotFoundException.For<OutboxMessage>(request.OutboxMessageId);

        if (msg.ProcessedAt.HasValue)
        {
            throw new DomainException("This email has already been sent.");
        }

        // Re-enqueue by cloning a fresh OutboxMessage with 0 attempts so worker picks it up immediately.
        var fresh = OutboxMessage.Create(msg.Type, msg.PayloadJson, timeProvider.GetUtcNow());
        dbContext.OutboxMessages.Add(fresh);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Phase 2.5: Admin Exam Monitoring & Moderation Queues ---

public sealed record AdminExamOverviewItemDto(
    Guid Id,
    string Title,
    string SubjectName,
    bool IsPublished,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int DurationMinutes,
    int TotalAttempts,
    int InProgressAttempts,
    int FlaggedAttempts);

public sealed record AdminExamsOverviewDto(
    int PendingQuestionsCount,
    int OpenQuestionIssuesCount,
    int PendingGradeAppealsCount,
    int FlaggedAttemptsCount,
    IReadOnlyList<AdminExamOverviewItemDto> Exams);

public sealed record GetAdminExamsOverviewQuery : IRequest<AdminExamsOverviewDto>;

internal sealed class GetAdminExamsOverviewQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetAdminExamsOverviewQuery, AdminExamsOverviewDto>
{
    public async Task<AdminExamsOverviewDto> Handle(GetAdminExamsOverviewQuery request, CancellationToken cancellationToken)
    {
        var pendingQuestions = await dbContext.Questions
            .AsNoTracking()
            .CountAsync(q => q.ApprovalStatus == QuestionApprovalStatus.Draft, cancellationToken);

        var openIssues = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .CountAsync(i => i.Status == QuestionIssueStatus.Open, cancellationToken);

        var pendingAppeals = await dbContext.GradeAppeals
            .AsNoTracking()
            .CountAsync(a => a.Status == AppealStatus.Pending, cancellationToken);

        var flaggedTotal = await dbContext.ExamAttempts
            .AsNoTracking()
            .CountAsync(a => a.FlaggedForReview, cancellationToken);

        var exams = await dbContext.Exams
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAt)
            .Take(50)
            .Select(e => new AdminExamOverviewItemDto(
                e.Id,
                e.Title,
                e.Subject.Name,
                e.IsPublished,
                e.StartsAt,
                e.EndsAt,
                e.DurationMinutes,
                dbContext.ExamAttempts.Count(a => a.ExamId == e.Id),
                dbContext.ExamAttempts.Count(a => a.ExamId == e.Id && a.Status == AttemptStatus.InProgress),
                dbContext.ExamAttempts.Count(a => a.ExamId == e.Id && a.FlaggedForReview)))
            .ToListAsync(cancellationToken);

        return new AdminExamsOverviewDto(pendingQuestions, openIssues, pendingAppeals, flaggedTotal, exams);
    }
}
