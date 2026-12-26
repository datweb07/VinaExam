using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

public sealed record TeacherDashboardSummaryDto(
    int TodaySessionsCount,
    int UnmarkedSessionsCount,
    int PendingEssayGradingCount,
    DateTimeOffset? OldestPendingEssayAt,
    int PendingAssignmentGradingCount,
    DateTimeOffset? OldestPendingAssignmentAt,
    int PendingAppealsCount,
    int FlaggedAttemptsCount,
    int PendingLeaveRequestsCount,
    int OpenQuestionIssuesCount,
    int ActiveExamsCount,
    int UpcomingExamsCount);

public sealed record TeacherTodaySessionDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassName,
    string ClassroomName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle,
    ClassSessionStatus Status,
    bool IsMakeup,
    bool HasSubstituteTeacher,
    int EnrolledCount,
    int MarkedAttendanceCount,
    bool AttendanceCompleted);

public sealed record TeacherUnmarkedSessionDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle,
    int EnrolledCount);

public sealed record TeacherDashboardExamDto(
    Guid ExamId,
    string Title,
    string SubjectName,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    int DurationMinutes,
    int ActiveAttemptsCount,
    int SubmittedAttemptsCount,
    bool IsLive);

public sealed record TeacherClassSnapshotDto(
    Guid ClassGroupId,
    string Code,
    string Name,
    string CourseName,
    int ActiveStudentCount,
    decimal? RecentAverageScore10,
    decimal? AttendanceRatePercent,
    decimal? AssignmentSubmissionRatePercent,
    int StudentsNeedingAttentionCount);

public sealed record TeacherDashboardDto(
    DateTimeOffset GeneratedAtUtc,
    TeacherDashboardSummaryDto Summary,
    IReadOnlyList<TeacherTodaySessionDto> TodaySessions,
    IReadOnlyList<TeacherUnmarkedSessionDto> UnmarkedSessions,
    IReadOnlyList<TeacherDashboardExamDto> LiveExams,
    IReadOnlyList<TeacherDashboardExamDto> UpcomingExams,
    IReadOnlyList<TeacherClassSnapshotDto> ClassSnapshots);

public sealed record GetTeacherDashboardQuery : IRequest<TeacherDashboardDto>;

internal sealed class GetTeacherDashboardQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GetTeacherDashboardQuery, TeacherDashboardDto>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    public async Task<TeacherDashboardDto> Handle(
        GetTeacherDashboardQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated teacher identity is required.");

        var tenantId = tenantContext.CurrentTenantId;
        if (tenantId.HasValue)
        {
            var key = CacheKeys.TeacherDashboard(tenantId.Value, userId);
            return await cache.GetOrCreateAsync(
                key,
                ct => BuildDashboardAsync(userId, ct),
                CacheTtl,
                cancellationToken);
        }

        return await BuildDashboardAsync(userId, cancellationToken);
    }

    private async Task<TeacherDashboardDto> BuildDashboardAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        // Use UTC+7 (Asia/Ho_Chi_Minh) day boundaries for "Today" operational view.
        var vnOffset = TimeSpan.FromHours(7);
        var localNow = now.ToOffset(vnOffset);
        var todayStartUtc = new DateTimeOffset(localNow.Date, vnOffset).ToUniversalTime();
        var todayEndUtc = todayStartUtc.AddDays(1);
        var past30DaysUtc = now.AddDays(-30);
        var next7DaysUtc = now.AddDays(7);

        var isTeacherOnly = currentUser.Role == UserRole.Teacher;
        List<Guid> accessibleClassIds = [];
        List<Guid> accessibleExamIds = [];

        if (isTeacherOnly)
        {
            accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, userId, cancellationToken);
            accessibleExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, userId, accessibleClassIds, cancellationToken);
        }

        // 1. Classes owned/accessible (active)
        var classesQuery = dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.IsActive);
        if (isTeacherOnly)
        {
            classesQuery = classesQuery.Where(c => accessibleClassIds.Contains(c.Id));
        }

        var classes = await classesQuery
            .OrderByDescending(c => c.StartDate)
            .Select(c => new
            {
                c.Id,
                c.Code,
                c.Name,
                CourseName = c.Course.Name,
            })
            .ToListAsync(cancellationToken);

        var classIds = classes.Select(c => c.Id).ToList();

        // Active enrollments per class (bulk query)
        var activeEnrollments = classIds.Count == 0
            ? []
            : await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => classIds.Contains(e.ClassGroupId) && e.Status == EnrollmentStatus.Active)
                .Select(e => new { e.ClassGroupId, e.StudentId })
                .ToListAsync(cancellationToken);

        var enrolledCountByClass = activeEnrollments
            .GroupBy(e => e.ClassGroupId)
            .ToDictionary(g => g.Key, g => g.Count());

        // 2. Today's sessions
        var todaySessionsQuery = dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.StartsAt >= todayStartUtc && s.StartsAt < todayEndUtc);
        if (isTeacherOnly)
        {
            todaySessionsQuery = todaySessionsQuery.Where(s => s.TeacherId == userId || s.SubstituteTeacherId == userId);
        }

        var todaySessionRows = await todaySessionsQuery
            .OrderBy(s => s.StartsAt)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                ClassName = s.ClassGroup.Name,
                ClassroomName = s.Classroom.Name,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
                s.Status,
                s.IsMakeup,
                HasSub = s.SubstituteTeacherId != null,
            })
            .ToListAsync(cancellationToken);

        var todaySessionIds = todaySessionRows.Select(s => s.Id).ToList();
        var todayAttendanceCounts = todaySessionIds.Count == 0
            ? new Dictionary<Guid, int>()
            : await dbContext.AttendanceRecords
                .AsNoTracking()
                .Where(a => todaySessionIds.Contains(a.ClassSessionId))
                .GroupBy(a => a.ClassSessionId)
                .Select(g => new { SessionId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SessionId, x => x.Count, cancellationToken);

        var todaySessions = todaySessionRows.Select(s =>
        {
            var enrolled = enrolledCountByClass.GetValueOrDefault(s.ClassGroupId, 0);
            var marked = todayAttendanceCounts.GetValueOrDefault(s.Id, 0);
            var completed = marked > 0 && (enrolled == 0 || marked >= enrolled);
            return new TeacherTodaySessionDto(
                s.Id,
                s.ClassGroupId,
                s.ClassName,
                s.ClassroomName,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
                s.Status,
                s.IsMakeup,
                s.HasSub,
                enrolled,
                marked,
                completed);
        }).ToList();

        // 3. Past non-cancelled sessions in last 30 days with 0 attendance records
        var unmarkedQuery = dbContext.ClassSessions
            .AsNoTracking()
            .Where(s =>
                s.Status != ClassSessionStatus.Cancelled
                && s.EndsAt >= past30DaysUtc
                && s.EndsAt < now
                && !dbContext.AttendanceRecords.Any(a => a.ClassSessionId == s.Id));
        if (isTeacherOnly)
        {
            unmarkedQuery = unmarkedQuery.Where(s => s.TeacherId == userId || s.SubstituteTeacherId == userId);
        }

        var unmarkedTotalCount = await unmarkedQuery.CountAsync(cancellationToken);
        var unmarkedRows = await unmarkedQuery
            .OrderByDescending(s => s.StartsAt)
            .Take(10)
            .Select(s => new
            {
                s.Id,
                s.ClassGroupId,
                ClassName = s.ClassGroup.Name,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
            })
            .ToListAsync(cancellationToken);

        var unmarkedSessions = unmarkedRows.Select(s => new TeacherUnmarkedSessionDto(
            s.Id,
            s.ClassGroupId,
            s.ClassName,
            s.StartsAt,
            s.EndsAt,
            s.TopicTitle,
            enrolledCountByClass.GetValueOrDefault(s.ClassGroupId, 0))).ToList();

        // 4. Operational queues (essays, assignments, appeals, flagged, leaves, question issues)
        int pendingEssayCount = 0;
        DateTimeOffset? oldestPendingEssayAt = null;
        if (!isTeacherOnly || accessibleExamIds.Count > 0)
        {
            var essayQuery =
                from ans in dbContext.AttemptAnswers.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
                where att.Status != AttemptStatus.InProgress
                    && ans.RequiresManualGrading
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId))
                select att.SubmittedAt ?? att.CreatedAt;

            pendingEssayCount = await essayQuery.CountAsync(cancellationToken);
            if (pendingEssayCount > 0)
            {
                oldestPendingEssayAt = await essayQuery.MinAsync(cancellationToken);
            }
        }

        int pendingAssignmentCount = 0;
        DateTimeOffset? oldestPendingAssignmentAt = null;
        if (!isTeacherOnly || accessibleClassIds.Count > 0)
        {
            var assignSubQuery =
                from sub in dbContext.AssignmentSubmissions.AsNoTracking()
                join a in dbContext.Assignments.AsNoTracking() on sub.AssignmentId equals a.Id
                where sub.GradedAt == null
                    && (!isTeacherOnly || accessibleClassIds.Contains(a.ClassGroupId))
                select sub.SubmittedAt;

            pendingAssignmentCount = await assignSubQuery.CountAsync(cancellationToken);
            if (pendingAssignmentCount > 0)
            {
                oldestPendingAssignmentAt = await assignSubQuery.MinAsync(cancellationToken);
            }
        }

        var pendingAppealsCount = isTeacherOnly && accessibleExamIds.Count == 0
            ? 0
            : await (
                from ap in dbContext.GradeAppeals.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ap.AttemptId equals att.Id
                where ap.Status == AppealStatus.Pending
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId))
                select ap.Id).CountAsync(cancellationToken);

        var flaggedAttemptsCount = isTeacherOnly && accessibleExamIds.Count == 0
            ? 0
            : await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(att =>
                    (att.FlaggedForReview || att.SuspiciousEventCount > 0)
                    && att.ReviewedAt == null
                    && (!isTeacherOnly || accessibleExamIds.Contains(att.ExamId)))
                .CountAsync(cancellationToken);

        var pendingLeaveRequestsCount = isTeacherOnly && accessibleClassIds.Count == 0
            ? 0
            : await dbContext.StudentLeaveRequests
                .AsNoTracking()
                .Where(r =>
                    r.Status == StudentRequestStatus.Pending
                    && (!isTeacherOnly || accessibleClassIds.Contains(r.ClassGroupId)))
                .CountAsync(cancellationToken);

        var openQuestionIssuesCount = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .Where(r =>
                r.Status == QuestionIssueStatus.Open
                && (!isTeacherOnly
                    || accessibleExamIds.Contains(r.ExamId)
                    || dbContext.Questions.Any(q => q.Id == r.QuestionId && q.CreatedBy == userId)))
            .CountAsync(cancellationToken);

        // 5. Live & Upcoming exams
        var examsQuery = dbContext.Exams
            .AsNoTracking()
            .Where(e => e.IsPublished && !e.IsArchived && !e.IsTemplate);
        if (isTeacherOnly)
        {
            examsQuery = examsQuery.Where(e => accessibleExamIds.Contains(e.Id));
        }

        var candidateExams = await examsQuery
            .Where(e =>
                (e.EndsAt == null || e.EndsAt > now)
                && (e.StartsAt == null || e.StartsAt <= next7DaysUtc))
            .OrderBy(e => e.StartsAt ?? e.CreatedAt)
            .Take(20)
            .Select(e => new
            {
                e.Id,
                e.Title,
                SubjectName = e.Subject.Name,
                e.StartsAt,
                e.EndsAt,
                e.DurationMinutes,
            })
            .ToListAsync(cancellationToken);

        var candidateExamIds = candidateExams.Select(e => e.Id).ToList();
        var attemptStats = candidateExamIds.Count == 0
            ? []
            : await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => candidateExamIds.Contains(a.ExamId))
                .GroupBy(a => new { a.ExamId, IsInProgress = a.Status == AttemptStatus.InProgress })
                .Select(g => new { g.Key.ExamId, g.Key.IsInProgress, Count = g.Count() })
                .ToListAsync(cancellationToken);

        var liveExams = new List<TeacherDashboardExamDto>();
        var upcomingExams = new List<TeacherDashboardExamDto>();
        foreach (var ex in candidateExams)
        {
            var isLive = (!ex.StartsAt.HasValue || ex.StartsAt.Value <= now)
                && (!ex.EndsAt.HasValue || ex.EndsAt.Value > now);
            var activeCount = attemptStats.FirstOrDefault(x => x.ExamId == ex.Id && x.IsInProgress)?.Count ?? 0;
            var submittedCount = attemptStats.FirstOrDefault(x => x.ExamId == ex.Id && !x.IsInProgress)?.Count ?? 0;

            var dto = new TeacherDashboardExamDto(
                ex.Id,
                ex.Title,
                ex.SubjectName,
                ex.StartsAt,
                ex.EndsAt,
                ex.DurationMinutes,
                activeCount,
                submittedCount,
                isLive);

            if (isLive)
            {
                liveExams.Add(dto);
            }
            else if (ex.StartsAt.HasValue && ex.StartsAt.Value > now)
            {
                upcomingExams.Add(dto);
            }
        }

        // 6. Class snapshots (bulk queries, zero N+1)
        var classSnapshots = await BuildClassSnapshotsAsync(
            classes.Select(c => (c.Id, c.Code, c.Name, c.CourseName)).ToList(),
            activeEnrollments.Select(e => (e.ClassGroupId, e.StudentId)).ToList(),
            past30DaysUtc,
            cancellationToken);

        var summary = new TeacherDashboardSummaryDto(
            todaySessions.Count,
            unmarkedTotalCount,
            pendingEssayCount,
            oldestPendingEssayAt,
            pendingAssignmentCount,
            oldestPendingAssignmentAt,
            pendingAppealsCount,
            flaggedAttemptsCount,
            pendingLeaveRequestsCount,
            openQuestionIssuesCount,
            liveExams.Count,
            upcomingExams.Count);

        return new TeacherDashboardDto(
            now,
            summary,
            todaySessions,
            unmarkedSessions,
            liveExams,
            upcomingExams,
            classSnapshots);
    }

    private async Task<IReadOnlyList<TeacherClassSnapshotDto>> BuildClassSnapshotsAsync(
        IReadOnlyList<(Guid Id, string Code, string Name, string CourseName)> classes,
        IReadOnlyList<(Guid ClassGroupId, Guid StudentId)> activeEnrollments,
        DateTimeOffset past30DaysUtc,
        CancellationToken cancellationToken)
    {
        if (classes.Count == 0)
        {
            return [];
        }

        var classIds = classes.Select(c => c.Id).ToList();

        // Attendance records for these classes
        var attRows = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassSession.ClassGroupId))
            .Select(a => new
            {
                a.ClassSession.ClassGroupId,
                a.StudentId,
                a.Status,
                a.ClassSession.StartsAt,
            })
            .ToListAsync(cancellationToken);

        // Recent progress grades (last 30 days)
        var gradeRows = await dbContext.ProgressGrades
            .AsNoTracking()
            .Where(g => classIds.Contains(g.ClassGroupId) && g.GradedAt >= past30DaysUtc && g.MaxScore > 0 && !g.IsExempt)
            .Select(g => new { g.ClassGroupId, g.StudentId, Score10 = g.Score / g.MaxScore * 10m })
            .ToListAsync(cancellationToken);

        // Assignments and submissions
        var assignments = await dbContext.Assignments
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId))
            .Select(a => new { a.Id, a.ClassGroupId })
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId))
                .Select(s => new { s.AssignmentId, s.StudentId })
                .ToListAsync(cancellationToken);

        var assignClassMap = assignments.ToDictionary(a => a.Id, a => a.ClassGroupId);
        var enrolledByClass = activeEnrollments
            .GroupBy(e => e.ClassGroupId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.StudentId).Distinct().ToList());

        var result = new List<TeacherClassSnapshotDto>(classes.Count);
        foreach (var cls in classes)
        {
            var students = enrolledByClass.GetValueOrDefault(cls.Id, []);
            var studentCount = students.Count;

            // Attendance rate
            var clsAtt = attRows.Where(a => a.ClassGroupId == cls.Id).ToList();
            decimal? attRate = null;
            if (clsAtt.Count > 0)
            {
                var attended = clsAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused);
                attRate = Math.Round(attended / (decimal)clsAtt.Count * 100m, 1, MidpointRounding.AwayFromZero);
            }

            // Recent avg score on 10-point scale
            var clsGrades = gradeRows.Where(g => g.ClassGroupId == cls.Id).ToList();
            decimal? avgScore10 = clsGrades.Count > 0
                ? Math.Round(clsGrades.Average(g => g.Score10), 2, MidpointRounding.AwayFromZero)
                : null;

            // Assignment submission rate
            var clsAssignCount = assignments.Count(a => a.ClassGroupId == cls.Id);
            decimal? subRate = null;
            if (clsAssignCount > 0 && studentCount > 0)
            {
                var clsSubs = submissions.Count(s => assignClassMap.GetValueOrDefault(s.AssignmentId) == cls.Id);
                var expected = clsAssignCount * studentCount;
                subRate = Math.Min(100m, Math.Round(clsSubs / (decimal)expected * 100m, 1, MidpointRounding.AwayFromZero));
            }

            // Students needing attention: >= 2 absences in last 30d OR recent avg < 5.0
            var attentionSet = new HashSet<Guid>();
            foreach (var grp in clsAtt.Where(a => a.StartsAt >= past30DaysUtc && a.Status == AttendanceStatus.Absent).GroupBy(a => a.StudentId))
            {
                if (grp.Count() >= 2)
                {
                    attentionSet.Add(grp.Key);
                }
            }

            foreach (var grp in clsGrades.GroupBy(g => g.StudentId))
            {
                if (grp.Average(x => x.Score10) < 5.0m)
                {
                    attentionSet.Add(grp.Key);
                }
            }

            result.Add(new TeacherClassSnapshotDto(
                cls.Id,
                cls.Code,
                cls.Name,
                cls.CourseName,
                studentCount,
                avgScore10,
                attRate,
                subRate,
                attentionSet.Count));
        }

        return result;
    }
}
