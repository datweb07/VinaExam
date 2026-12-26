using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Billing;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

// ---------------------------------------------------------------------------
// 1. Personal Dashboard
// ---------------------------------------------------------------------------

public sealed record StudentDashboardMetricsDto(
    decimal? RecentAverageScore10,
    int CompletedExamsCount,
    decimal? AttendanceRatePercent,
    int ActiveClassesCount);

public sealed record StudentTodoItemDto(
    string Kind,
    string Id,
    string Title,
    string? Subtitle,
    DateTimeOffset? DueAt,
    string LinkUrl,
    string Tone);

public sealed record StudentDashboardClassDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string TeacherName,
    int CompletedSessions,
    int PlannedTotalSessions);

public sealed record StudentDashboardResultDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    string SubjectName,
    AttemptStatus Status,
    bool ResultsVisible,
    decimal? Score,
    decimal MaxScore,
    bool? IsPassed,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ResultsPublishedAt);

public sealed record StudentDashboardNotificationDto(
    Guid Id,
    string Type,
    string Title,
    string Message,
    bool IsRead,
    DateTimeOffset CreatedAt,
    string? LinkUrl);

public sealed record StudentDashboardDto(
    StudentDashboardMetricsDto Metrics,
    IReadOnlyList<StudentTodoItemDto> Todos,
    IReadOnlyList<StudentDashboardClassDto> Classes,
    IReadOnlyList<StudentDashboardResultDto> RecentResults,
    IReadOnlyList<StudentDashboardNotificationDto> RecentNotifications);

public sealed record GetStudentDashboardQuery : IRequest<StudentDashboardDto>;

internal sealed class GetStudentDashboardQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetStudentDashboardQuery, StudentDashboardDto>
{
    public async Task<StudentDashboardDto> Handle(
        GetStudentDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var weekAhead = now.AddDays(7);

        // 1. Active classes + session progress
        var enrolledClasses = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
            where e.StudentId == studentId && e.Status == EnrollmentStatus.Active
            orderby c.StartDate descending
            select new
            {
                c.Id,
                c.Code,
                c.Name,
                TeacherName = t.FullName,
                PlannedTotalSessions = c.Course.TotalSessions,
            })
            .ToListAsync(cancellationToken);

        var classIds = enrolledClasses.Select(c => c.Id).ToList();

        var sessionCountsByClass = classIds.Count == 0
            ? new Dictionary<Guid, (int Completed, int Total)>()
            : (await dbContext.ClassSessions
                .AsNoTracking()
                .Where(s => classIds.Contains(s.ClassGroupId) && s.Status != ClassSessionStatus.Cancelled)
                .GroupBy(s => s.ClassGroupId)
                .Select(g => new
                {
                    ClassGroupId = g.Key,
                    Completed = g.Count(s => s.Status == ClassSessionStatus.Completed || s.EndsAt <= now),
                    Total = g.Count(),
                })
                .ToListAsync(cancellationToken))
                .ToDictionary(x => x.ClassGroupId, x => (x.Completed, x.Total));

        var dashboardClasses = enrolledClasses
            .Select(c =>
            {
                var (completed, total) = sessionCountsByClass.GetValueOrDefault(c.Id, (0, 0));
                var planned = c.PlannedTotalSessions > 0 ? c.PlannedTotalSessions : total;
                return new StudentDashboardClassDto(c.Id, c.Code, c.Name, c.TeacherName, completed, planned);
            })
            .ToList();

        // 2. Completed attempts & recent average (respecting ResultPolicy)
        var recentAttemptsRaw = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .ThenInclude(e => e.Subject)
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.SubmittedAt ?? a.CreatedAt)
            .Take(10)
            .ToListAsync(cancellationToken);

        var totalCompletedExams = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .CountAsync(cancellationToken);

        var visibleScores10 = recentAttemptsRaw
            .Where(a => a.MaxScore > 0m && a.Exam.AreResultsVisibleToStudent(now))
            .Select(a => Math.Round(((a.Score ?? 0m) / a.MaxScore) * 10m, 2, MidpointRounding.AwayFromZero))
            .ToList();

        decimal? recentAvg10 = visibleScores10.Count > 0
            ? Math.Round(visibleScores10.Average(), 2, MidpointRounding.AwayFromZero)
            : null;

        var recentResults = recentAttemptsRaw
            .Take(5)
            .Select(a =>
            {
                var visible = a.Exam.AreResultsVisibleToStudent(now);
                return new StudentDashboardResultDto(
                    a.Id,
                    a.ExamId,
                    a.Exam.Title,
                    a.Exam.Subject.Name,
                    a.Status,
                    visible,
                    visible ? a.Score : null,
                    a.MaxScore,
                    visible ? a.IsPassed : null,
                    a.SubmittedAt,
                    a.Exam.ResultsPublishedAt);
            })
            .ToList();

        // 3. Attendance rate
        var attendanceStats = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Attended = g.Count(x =>
                    x.Status == AttendanceStatus.Present
                    || x.Status == AttendanceStatus.Late
                    || x.Status == AttendanceStatus.Excused),
            })
            .SingleOrDefaultAsync(cancellationToken);

        decimal? attendanceRate = attendanceStats is { Total: > 0 }
            ? Math.Round((decimal)attendanceStats.Attended / attendanceStats.Total * 100m, 1, MidpointRounding.AwayFromZero)
            : null;

        // 4. To-do items (next 7 days: sessions, exams, assignments, unpaid invoices)
        var todos = new List<StudentTodoItemDto>();

        if (classIds.Count > 0)
        {
            var upcomingSessions = await dbContext.ClassSessions
                .AsNoTracking()
                .Where(s =>
                    classIds.Contains(s.ClassGroupId)
                    && s.Status != ClassSessionStatus.Cancelled
                    && s.EndsAt > now
                    && s.StartsAt <= weekAhead)
                .OrderBy(s => s.StartsAt)
                .Take(4)
                .Select(s => new { s.Id, ClassName = s.ClassGroup.Name, RoomName = s.Classroom.Name, s.StartsAt, s.TopicTitle })
                .ToListAsync(cancellationToken);

            foreach (var s in upcomingSessions)
            {
                todos.Add(new StudentTodoItemDto(
                    "Session",
                    s.Id.ToString(),
                    string.IsNullOrWhiteSpace(s.TopicTitle) ? s.ClassName : $"{s.ClassName} · {s.TopicTitle}",
                    s.RoomName,
                    s.StartsAt,
                    "/student/schedule",
                    "info"));
            }

            var dueAssignments = await dbContext.Assignments
                .AsNoTracking()
                .VisibleToStudent(dbContext, studentId, now)
                .Where(a =>
                    classIds.Contains(a.ClassGroupId)
                    && a.DueAt >= now
                    && a.DueAt <= weekAhead
                    && !dbContext.AssignmentSubmissions.Any(sub => sub.AssignmentId == a.Id && sub.StudentId == studentId))
                .OrderBy(a => a.DueAt)
                .Take(4)
                .Select(a => new { a.Id, a.Title, a.DueAt })
                .ToListAsync(cancellationToken);

            foreach (var a in dueAssignments)
            {
                todos.Add(new StudentTodoItemDto(
                    "Assignment",
                    a.Id.ToString(),
                    a.Title,
                    null,
                    a.DueAt,
                    "/student/assignments",
                    "warning"));
            }
        }

        var upcomingExams = await dbContext.Exams
            .AsNoTracking()
            .VisibleToStudent(dbContext, studentId, classIds, now)
            .Where(e => (e.EndsAt == null || e.EndsAt > now) && (e.StartsAt == null || e.StartsAt <= weekAhead))
            .OrderBy(e => e.EndsAt ?? e.StartsAt ?? now)
            .Take(4)
            .Select(e => new { e.Id, e.Title, SubjectName = e.Subject.Name, e.StartsAt, e.EndsAt })
            .ToListAsync(cancellationToken);

        foreach (var e in upcomingExams)
        {
            todos.Add(new StudentTodoItemDto(
                "Exam",
                e.Id.ToString(),
                e.Title,
                e.SubjectName,
                e.EndsAt ?? e.StartsAt,
                "/student/exams",
                "info"));
        }

        var unpaidInvoices = await dbContext.Invoices
            .AsNoTracking()
            .Where(i =>
                i.StudentId == studentId
                && (i.Status == InvoiceStatus.Issued
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue)
                && (i.OriginalAmount - i.DiscountAmount - i.PaidAmount) > 0m)
            .OrderBy(i => i.DueDate)
            .Take(3)
            .Select(i => new { i.Id, i.InvoiceCode, i.Description, i.DueDate, i.Status })
            .ToListAsync(cancellationToken);

        foreach (var inv in unpaidInvoices)
        {
            todos.Add(new StudentTodoItemDto(
                "Invoice",
                inv.Id.ToString(),
                inv.Description,
                inv.InvoiceCode,
                new DateTimeOffset(inv.DueDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero),
                "/student/invoices",
                inv.Status == InvoiceStatus.Overdue ? "danger" : "warning"));
        }

        var orderedTodos = todos
            .OrderBy(t => t.DueAt ?? DateTimeOffset.MaxValue)
            .Take(10)
            .ToList();

        // 5. Recent notifications
        var recentNotifications = await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == studentId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(5)
            .Select(n => new StudentDashboardNotificationDto(
                n.Id,
                n.Type.ToString(),
                n.Title,
                n.Message,
                n.IsRead,
                n.CreatedAt,
                n.LinkUrl))
            .ToListAsync(cancellationToken);

        return new StudentDashboardDto(
            new StudentDashboardMetricsDto(recentAvg10, totalCompletedExams, attendanceRate, enrolledClasses.Count),
            orderedTodos,
            dashboardClasses,
            recentResults,
            recentNotifications);
    }
}

// ---------------------------------------------------------------------------
// 2. Paginated Attempt History
// ---------------------------------------------------------------------------

public sealed record StudentAttemptHistoryItemDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    Guid SubjectId,
    string SubjectName,
    AttemptStatus Status,
    bool ResultsVisible,
    decimal? Score,
    decimal MaxScore,
    decimal? Percentage,
    bool? IsPassed,
    DateTimeOffset StartedAt,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? ResultsPublishedAt);

public sealed record GetStudentAttemptsQuery : PagedRequest, IRequest<PagedResult<StudentAttemptHistoryItemDto>>
{
    public Guid? SubjectId { get; init; }

    public Guid? ExamId { get; init; }

    public DateTimeOffset? FromUtc { get; init; }

    public DateTimeOffset? ToUtc { get; init; }
}

internal sealed class GetStudentAttemptsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentAttemptsQuery, PagedResult<StudentAttemptHistoryItemDto>>
{
    public async Task<PagedResult<StudentAttemptHistoryItemDto>> Handle(
        GetStudentAttemptsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var query = dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .ThenInclude(e => e.Subject)
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress);

        if (request.SubjectId.HasValue)
        {
            query = query.Where(a => a.Exam.SubjectId == request.SubjectId.Value);
        }

        if (request.ExamId.HasValue)
        {
            query = query.Where(a => a.ExamId == request.ExamId.Value);
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(a => (a.SubmittedAt ?? a.StartedAt) >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(a => (a.SubmittedAt ?? a.StartedAt) <= request.ToUtc.Value);
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 50);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(a => a.SubmittedAt ?? a.StartedAt)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(a =>
        {
            var visible = a.Exam.AreResultsVisibleToStudent(now);
            decimal? pct = visible && a.MaxScore > 0m
                ? Math.Round(((a.Score ?? 0m) / a.MaxScore) * 100m, 1, MidpointRounding.AwayFromZero)
                : null;
            return new StudentAttemptHistoryItemDto(
                a.Id,
                a.ExamId,
                a.Exam.Title,
                a.Exam.SubjectId,
                a.Exam.Subject.Name,
                a.Status,
                visible,
                visible ? a.Score : null,
                a.MaxScore,
                pct,
                visible ? a.IsPassed : null,
                a.StartedAt,
                a.SubmittedAt,
                a.Exam.ResultsPublishedAt);
        }).ToList();

        return new PagedResult<StudentAttemptHistoryItemDto>(items, page, pageSize, totalCount);
    }
}

// ---------------------------------------------------------------------------
// 3. Learning Progress (Score Trend, Subject Breakdown, Topic Strengths/Weaknesses)
// ---------------------------------------------------------------------------

public sealed record StudentScoreTrendPointDto(
    Guid AttemptId,
    string ExamTitle,
    string SubjectName,
    DateTimeOffset SubmittedAt,
    decimal Score,
    decimal MaxScore,
    decimal Percentage,
    decimal? AnonymousClassAveragePercent);

public sealed record StudentSubjectProgressDto(
    Guid SubjectId,
    string SubjectName,
    int AttemptCount,
    decimal AveragePercentage,
    decimal BestPercentage);

public sealed record StudentTopicMasteryDto(
    Guid TopicId,
    string TopicName,
    string SubjectName,
    int AnsweredCount,
    int CorrectCount,
    decimal AccuracyPercent);

public sealed record StudentProgressDto(
    IReadOnlyList<StudentScoreTrendPointDto> Trend,
    IReadOnlyList<StudentSubjectProgressDto> BySubject,
    IReadOnlyList<StudentTopicMasteryDto> ByTopic);

public sealed record GetStudentProgressQuery(Guid? SubjectId = null) : IRequest<StudentProgressDto>;

internal sealed class GetStudentProgressQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetStudentProgressQuery, StudentProgressDto>
{
    private const int MinimumCohortSizeForAnonymousAverage = 3;
    private const int MinimumQuestionsForTopicMastery = 3;

    public async Task<StudentProgressDto> Handle(
        GetStudentProgressQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        var attemptsQuery = dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .ThenInclude(e => e.Subject)
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress && a.MaxScore > 0m);

        if (request.SubjectId.HasValue)
        {
            attemptsQuery = attemptsQuery.Where(a => a.Exam.SubjectId == request.SubjectId.Value);
        }

        var allAttempts = await attemptsQuery
            .OrderByDescending(a => a.SubmittedAt ?? a.StartedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        // Strictly filter to attempts whose results are visible to the student.
        var visibleAttempts = allAttempts
            .Where(a => a.Exam.AreResultsVisibleToStudent(now))
            .ToList();

        // Anonymous aggregate average per exam (only when >= 3 distinct students submitted to prevent re-identification).
        var trendSource = visibleAttempts.Take(20).Reverse().ToList();
        var trendExamIds = trendSource.Select(a => a.ExamId).Distinct().ToList();

        var examAverages = trendExamIds.Count == 0
            ? new Dictionary<Guid, decimal>()
            : (await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => trendExamIds.Contains(a.ExamId) && a.Status != AttemptStatus.InProgress && a.MaxScore > 0m)
                .GroupBy(a => a.ExamId)
                .Select(g => new
                {
                    ExamId = g.Key,
                    DistinctStudents = g.Select(x => x.StudentId).Distinct().Count(),
                    AvgPct = g.Average(x => ((x.Score ?? 0m) / x.MaxScore) * 100m),
                })
                .Where(x => x.DistinctStudents >= MinimumCohortSizeForAnonymousAverage)
                .ToListAsync(cancellationToken))
                .ToDictionary(x => x.ExamId, x => Math.Round(x.AvgPct, 1, MidpointRounding.AwayFromZero));

        var trend = trendSource
            .Select(a => new StudentScoreTrendPointDto(
                a.Id,
                a.Exam.Title,
                a.Exam.Subject.Name,
                a.SubmittedAt ?? a.StartedAt,
                a.Score ?? 0m,
                a.MaxScore,
                Math.Round(((a.Score ?? 0m) / a.MaxScore) * 100m, 1, MidpointRounding.AwayFromZero),
                examAverages.TryGetValue(a.ExamId, out var avg) ? avg : null))
            .ToList();

        var bySubject = visibleAttempts
            .GroupBy(a => new { a.Exam.SubjectId, a.Exam.Subject.Name })
            .Select(g =>
            {
                var pcts = g.Select(a => ((a.Score ?? 0m) / a.MaxScore) * 100m).ToList();
                return new StudentSubjectProgressDto(
                    g.Key.SubjectId,
                    g.Key.Name,
                    g.Count(),
                    Math.Round(pcts.Average(), 1, MidpointRounding.AwayFromZero),
                    Math.Round(pcts.Max(), 1, MidpointRounding.AwayFromZero));
            })
            .OrderByDescending(x => x.AttemptCount)
            .ToList();

        // Topic mastery: only include attempts where answers/correctness are permitted to be shown.
        var reviewableAttemptIds = visibleAttempts
            .Where(a => a.Exam.ShowCorrectAnswers)
            .Select(a => a.Id)
            .ToList();

        var byTopic = reviewableAttemptIds.Count == 0
            ? new List<StudentTopicMasteryDto>()
            : (await (
                from ans in dbContext.AttemptAnswers.AsNoTracking()
                join q in dbContext.Questions.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on ans.QuestionId equals q.Id
                join tp in dbContext.Topics.AsNoTracking() on q.TopicId equals tp.Id
                join sub in dbContext.Subjects.AsNoTracking() on tp.SubjectId equals sub.Id
                where reviewableAttemptIds.Contains(ans.AttemptId)
                group ans by new { tp.Id, TopicName = tp.Name, SubjectName = sub.Name } into g
                where g.Count() >= MinimumQuestionsForTopicMastery
                select new
                {
                    g.Key.Id,
                    g.Key.TopicName,
                    g.Key.SubjectName,
                    Answered = g.Count(),
                    Correct = g.Count(x => x.IsCorrect == true),
                })
                .ToListAsync(cancellationToken))
                .Select(x => new StudentTopicMasteryDto(
                    x.Id,
                    x.TopicName,
                    x.SubjectName,
                    x.Answered,
                    x.Correct,
                    Math.Round((decimal)x.Correct / x.Answered * 100m, 1, MidpointRounding.AwayFromZero)))
                .OrderBy(x => x.AccuracyPercent)
                .ToList();

        return new StudentProgressDto(trend, bySubject, byTopic);
    }
}

// ---------------------------------------------------------------------------
// 4. Class Grades (Weighted Components, Published Only)
// ---------------------------------------------------------------------------

public sealed record StudentGradeComponentItemDto(
    string Kind,
    string Title,
    decimal Score,
    decimal MaxScore,
    DateTimeOffset? RecordedAt,
    bool IsExempt = false,
    string? GroupName = null);

public sealed record StudentGradeGroupDto(string Name, decimal Weight, decimal Score10);

public sealed record StudentClassGradesDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    GradebookWeightsDto Weights,
    decimal AttendanceScore10,
    decimal AssignmentScore10,
    decimal ExamScore10,
    decimal ProgressScore10,
    decimal FinalScore10,
    IReadOnlyList<StudentGradeComponentItemDto> Components,
    IReadOnlyList<StudentGradeGroupDto>? Groups = null);

public sealed record GetStudentGradesQuery : IRequest<IReadOnlyList<StudentClassGradesDto>>;

internal sealed class GetStudentGradesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentGradesQuery, IReadOnlyList<StudentClassGradesDto>>
{
    public async Task<IReadOnlyList<StudentClassGradesDto>> Handle(
        GetStudentGradesQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold || e.Status == EnrollmentStatus.Completed)
            orderby c.StartDate descending
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        if (classes.Count == 0)
        {
            return [];
        }

        var classIds = classes.Select(c => c.Id).ToList();

        var weightConfigs = (await dbContext.GradebookWeightConfigs
            .AsNoTracking()
            .Where(w => classIds.Contains(w.ClassGroupId))
            .ToListAsync(cancellationToken))
            .ToDictionary(w => w.ClassGroupId);

        var attendance = await (
            from a in dbContext.AttendanceRecords.AsNoTracking()
            join s in dbContext.ClassSessions.AsNoTracking() on a.ClassSessionId equals s.Id
            where classIds.Contains(s.ClassGroupId) && a.StudentId == studentId
            select new { s.ClassGroupId, a.Status })
            .ToListAsync(cancellationToken);

        var assignmentSubsRaw = await (
            from sub in dbContext.AssignmentSubmissions.AsNoTracking()
            join asg in dbContext.Assignments.AsNoTracking() on sub.AssignmentId equals asg.Id
            where classIds.Contains(asg.ClassGroupId)
                && sub.StudentId == studentId
                && sub.Score != null
                && sub.IsGradePublished
            select new
            {
                asg.ClassGroupId,
                asg.Title,
                Score = sub.Score!.Value,
                asg.MaxScore,
                RecordedAt = sub.GradedAt ?? sub.SubmittedAt,
                Assignment = asg,
            })
            .ToListAsync(cancellationToken);

        var assignmentSubs = assignmentSubsRaw
            .Where(x => x.Assignment.AreGradesVisibleToStudent(now))
            .Select(x => new
            {
                x.ClassGroupId,
                x.Title,
                x.Score,
                x.MaxScore,
                x.RecordedAt,
            })
            .ToList();

        var progressGrades = await dbContext.ProgressGrades
            .AsNoTracking()
            .Where(g => classIds.Contains(g.ClassGroupId) && g.StudentId == studentId && g.MaxScore > 0m)
            .Select(g => new
            {
                g.ClassGroupId,
                g.Title,
                g.Score,
                g.MaxScore,
                g.Weight,
                g.IsExempt,
                g.GradeCategoryId,
                RecordedAt = g.GradedAt,
            })
            .ToListAsync(cancellationToken);

        var categoriesByClass = await GradeCategories.ByClassAsync(dbContext, classIds, cancellationToken);

        // Class-assigned exams
        var legacyClassExams = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.AssignedClassGroupId != null && classIds.Contains(e.AssignedClassGroupId.Value))
            .Select(e => new { ExamId = e.Id, ClassGroupId = e.AssignedClassGroupId!.Value })
            .ToListAsync(cancellationToken);

        var assignedClassExams = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ClassGroupId != null && classIds.Contains(a.ClassGroupId.Value))
            .Select(a => new { a.ExamId, ClassGroupId = a.ClassGroupId!.Value })
            .ToListAsync(cancellationToken);

        var examIdsByClass = legacyClassExams
            .Concat(assignedClassExams)
            .GroupBy(x => x.ClassGroupId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ExamId).Distinct().ToHashSet());

        var allClassExamIds = examIdsByClass.Values.SelectMany(x => x).Distinct().ToList();

        var studentExamAttempts = allClassExamIds.Count == 0
            ? []
            : (await dbContext.ExamAttempts
                .AsNoTracking()
                .Include(a => a.Exam)
                .Where(a =>
                    a.StudentId == studentId
                    && allClassExamIds.Contains(a.ExamId)
                    && a.Status != AttemptStatus.InProgress
                    && a.MaxScore > 0m)
                .ToListAsync(cancellationToken))
                .Where(a => a.Exam.AreResultsVisibleToStudent(now))
                .ToList();

        var attByClass = attendance.ToLookup(x => x.ClassGroupId);
        var asgByClass = assignmentSubs.ToLookup(x => x.ClassGroupId);
        var progByClass = progressGrades.ToLookup(x => x.ClassGroupId);

        return classes.Select(cls =>
        {
            var weights = weightConfigs.TryGetValue(cls.Id, out var cfg)
                ? new GradebookWeightsDto(cfg.AttendanceWeight, cfg.AssignmentWeight, cfg.ExamWeight, cfg.ProgressWeight)
                : new GradebookWeightsDto(10m, 30m, 40m, 20m);
            var options = GradebookOptionsDto.From(cfg);

            var clsAtt = attByClass[cls.Id].ToList();
            var attScore10 = clsAtt.Count == 0
                ? 10m
                : Math.Round(
                    clsAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused)
                    / (decimal)clsAtt.Count * 10m,
                    2,
                    MidpointRounding.AwayFromZero);

            var clsAsg = asgByClass[cls.Id].ToList();
            var asgRatios = clsAsg.Where(x => x.MaxScore > 0m).Select(x => (x.Score / x.MaxScore) * 10m).ToList();
            var asgScore10 = GradebookCalculator.Average(asgRatios.Select(ratio => (ratio, 1m)), options.DropLowestAssignments);

            var clsExamIds = examIdsByClass.GetValueOrDefault(cls.Id) ?? [];
            var clsExams = studentExamAttempts.Where(a => clsExamIds.Contains(a.ExamId)).ToList();
            var examScore10 = clsExams.Count == 0
                ? 0m
                : Math.Round(clsExams.Average(a => ((a.Score ?? 0m) / a.MaxScore) * 10m), 2, MidpointRounding.AwayFromZero);

            var clsProg = progByClass[cls.Id].ToList();
            var progScore10 = GradebookCalculator.Average(
                clsProg.Where(p => !p.IsExempt && p.GradeCategoryId is null).Select(p => (p.Score / p.MaxScore * 10m, p.Weight)), options.DropLowestProgress);
            var categories = categoriesByClass.GetValueOrDefault(cls.Id) ?? [];
            var categoryScores = GradeCategories.Score(
                categories, clsProg.Where(p => !p.IsExempt).Select(p => (p.GradeCategoryId, p.Score / p.MaxScore * 10m, p.Weight)).ToList());

            var final10 = GradebookCalculator.ComputeFinalScore(
                attScore10,
                asgScore10,
                examScore10,
                progScore10,
                weights.AttendanceWeight,
                weights.AssignmentWeight,
                weights.ExamWeight,
                weights.ProgressWeight,
                GradeCategories.Weighted(categories, categoryScores));

            var components = new List<StudentGradeComponentItemDto>();
            components.AddRange(clsAsg.Select(x =>
                new StudentGradeComponentItemDto("Assignment", x.Title, x.Score, x.MaxScore, x.RecordedAt)));
            components.AddRange(clsExams.Select(a =>
                new StudentGradeComponentItemDto("Exam", a.Exam.Title, a.Score ?? 0m, a.MaxScore, a.SubmittedAt)));
            components.AddRange(clsProg.Select(p =>
                new StudentGradeComponentItemDto("Progress", p.Title, p.Score, p.MaxScore, p.RecordedAt, p.IsExempt,
                    categories.Find(c => c.Id == p.GradeCategoryId)?.Name)));

            return new StudentClassGradesDto(
                cls.Id,
                cls.Code,
                cls.Name,
                weights,
                attScore10,
                asgScore10,
                examScore10,
                progScore10,
                final10,
                components.OrderByDescending(c => c.RecordedAt).ToList(),
                categories.Zip(categoryScores, (c, s) => new StudentGradeGroupDto(c.Name, c.Weight, s.Score10)).ToList());
        }).ToList();
    }
}

// ---------------------------------------------------------------------------
// 5. Attendance History & Per-Class Rates
// ---------------------------------------------------------------------------

public sealed record StudentClassAttendanceSummaryDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    int PresentCount,
    int LateCount,
    int AbsentCount,
    int ExcusedCount,
    int TotalRecorded,
    decimal? AttendanceRatePercent,
    bool IsLowAttendance);

public sealed record StudentAttendanceRecordItemDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassName,
    DateTimeOffset StartsAt,
    string? TopicTitle,
    AttendanceStatus Status,
    string? Note);

public sealed record StudentAttendanceOverviewDto(
    decimal? OverallAttendanceRatePercent,
    int TotalRecorded,
    IReadOnlyList<StudentClassAttendanceSummaryDto> ByClass,
    IReadOnlyList<StudentAttendanceRecordItemDto> Records);

public sealed record GetStudentAttendanceQuery(Guid? ClassGroupId = null) : IRequest<StudentAttendanceOverviewDto>;

internal sealed class GetStudentAttendanceQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetStudentAttendanceQuery, StudentAttendanceOverviewDto>
{
    public async Task<StudentAttendanceOverviewDto> Handle(
        GetStudentAttendanceQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var query = from a in dbContext.AttendanceRecords.AsNoTracking()
                    join s in dbContext.ClassSessions.AsNoTracking() on a.ClassSessionId equals s.Id
                    join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
                    where a.StudentId == studentId
                    select new
                    {
                        SessionId = s.Id,
                        ClassGroupId = c.Id,
                        ClassCode = c.Code,
                        ClassName = c.Name,
                        s.StartsAt,
                        s.TopicTitle,
                        a.Status,
                        a.Note,
                    };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.ClassGroupId == request.ClassGroupId.Value);
        }

        var rows = await query
            .OrderByDescending(x => x.StartsAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var totalRecorded = rows.Count;
        var totalAttended = rows.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused);
        decimal? overallRate = totalRecorded > 0
            ? Math.Round((decimal)totalAttended / totalRecorded * 100m, 1, MidpointRounding.AwayFromZero)
            : null;

        var byClass = rows
            .GroupBy(x => new { x.ClassGroupId, x.ClassCode, x.ClassName })
            .Select(g =>
            {
                var present = g.Count(x => x.Status == AttendanceStatus.Present);
                var late = g.Count(x => x.Status == AttendanceStatus.Late);
                var absent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var excused = g.Count(x => x.Status == AttendanceStatus.Excused);
                var total = g.Count();
                decimal? rate = total > 0
                    ? Math.Round((decimal)(present + late + excused) / total * 100m, 1, MidpointRounding.AwayFromZero)
                    : null;
                var isLow = total >= 3 && rate.HasValue && rate.Value < 80m;

                return new StudentClassAttendanceSummaryDto(
                    g.Key.ClassGroupId,
                    g.Key.ClassCode,
                    g.Key.ClassName,
                    present,
                    late,
                    absent,
                    excused,
                    total,
                    rate,
                    isLow);
            })
            .OrderBy(x => x.ClassName)
            .ToList();

        var records = rows
            .Take(100)
            .Select(x => new StudentAttendanceRecordItemDto(
                x.SessionId,
                x.ClassGroupId,
                x.ClassName,
                x.StartsAt,
                x.TopicTitle,
                x.Status,
                x.Note))
            .ToList();

        return new StudentAttendanceOverviewDto(overallRate, totalRecorded, byClass, records);
    }
}

// ---------------------------------------------------------------------------
// 6. Earned Certificates
// ---------------------------------------------------------------------------

public sealed record StudentCertificateDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    string SubjectName,
    decimal Score,
    decimal MaxScore,
    decimal ScaledScore10,
    decimal Percentage,
    DateTimeOffset SubmittedAt,
    string? VerificationCode);

public sealed record GetStudentCertificatesQuery : IRequest<IReadOnlyList<StudentCertificateDto>>;

internal sealed class GetStudentCertificatesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentCertificatesQuery, IReadOnlyList<StudentCertificateDto>>
{
    public async Task<IReadOnlyList<StudentCertificateDto>> Handle(
        GetStudentCertificatesQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        var passedAttempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .ThenInclude(e => e.Subject)
            .Where(a =>
                a.StudentId == studentId
                && a.Status != AttemptStatus.InProgress
                && a.IsPassed == true
                && a.MaxScore > 0m)
            .OrderByDescending(a => a.SubmittedAt ?? a.StartedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return passedAttempts
            .Where(a => a.Exam.AreResultsVisibleToStudent(now))
            .Select(a =>
            {
                var score = a.Score ?? 0m;
                var pct = Math.Round((score / a.MaxScore) * 100m, 1, MidpointRounding.AwayFromZero);
                var scaled10 = Math.Round((score / a.MaxScore) * 10m, 2, MidpointRounding.AwayFromZero);
                return new StudentCertificateDto(
                    a.Id,
                    a.ExamId,
                    a.Exam.Title,
                    a.Exam.Subject.Name,
                    score,
                    a.MaxScore,
                    scaled10,
                    pct,
                    a.SubmittedAt ?? a.StartedAt,
                    a.VerificationCode);
            })
            .ToList();
    }
}
