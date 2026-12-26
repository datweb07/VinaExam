using System.Globalization;
using System.Text;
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

public sealed record ScoreDistributionBucketDto(string Label, int Count, decimal Percent);

public sealed record ScoreTrendPointDto(string PeriodLabel, decimal AverageScore10, int SampleCount);

public sealed record AttendanceTrendPointDto(Guid SessionId, DateTimeOffset StartsAt, string? TopicTitle, int PresentCount, int TotalMarked, decimal AttendanceRatePercent);

public sealed record AssignmentCompletionItemDto(Guid AssignmentId, string Title, DateTimeOffset DueAt, int SubmittedCount, int ActiveStudentsCount, decimal CompletionRatePercent, decimal? AverageScore10);

public sealed record TopicMasteryItemDto(Guid TopicId, string TopicName, string SubjectName, int TotalAnswers, int CorrectAnswers, decimal MasteryPercent, string Level);

public sealed record ClassComparisonAnalyticsDto(Guid ClassGroupId, string ClassCode, string ClassName, int ActiveStudents, decimal? AverageScore10, decimal? AttendanceRatePercent, decimal? AssignmentCompletionPercent);

public sealed record AnalyticsRecommendationDto(string Kind, string Severity, string Title, string Detail, string ActionRoute);

public sealed record TeacherTeachingAnalyticsDto(
    DateTimeOffset GeneratedAtUtc,
    Guid? SelectedClassGroupId,
    string ScopeLabel,
    bool HasProAnalytics,
    int TotalActiveStudents,
    decimal? OverallAverageScore10,
    decimal? OverallAttendanceRatePercent,
    decimal? OverallAssignmentCompletionPercent,
    IReadOnlyList<ScoreDistributionBucketDto> ScoreDistribution,
    IReadOnlyList<ScoreTrendPointDto> ScoreTrends,
    IReadOnlyList<AttendanceTrendPointDto> AttendanceTrends,
    IReadOnlyList<AssignmentCompletionItemDto> AssignmentCompletions,
    IReadOnlyList<TopicMasteryItemDto> TopicMastery,
    IReadOnlyList<ClassComparisonAnalyticsDto> ClassComparisons,
    IReadOnlyList<AnalyticsRecommendationDto> Recommendations);

public sealed record GetTeacherAnalyticsQuery(Guid? ClassGroupId = null) : IRequest<TeacherTeachingAnalyticsDto>;

internal sealed class GetTeacherAnalyticsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IEntitlementService entitlements,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<GetTeacherAnalyticsQuery, TeacherTeachingAnalyticsDto>
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    public async Task<TeacherTeachingAnalyticsDto> Handle(
        GetTeacherAnalyticsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var hasPro = currentUser.Role == UserRole.SuperAdmin
            || await entitlements.HasFeatureAsync("analytics.item_analysis", cancellationToken);

        var tenantId = tenantContext.CurrentTenantId;
        if (tenantId.HasValue)
        {
            var key = CacheKeys.TeacherAnalytics(tenantId.Value, userId, request.ClassGroupId, hasPro);
            return await cache.GetOrCreateAsync(
                key,
                ct => BuildAnalyticsAsync(userId, request.ClassGroupId, hasPro, ct),
                CacheTtl,
                cancellationToken);
        }

        return await BuildAnalyticsAsync(userId, request.ClassGroupId, hasPro, cancellationToken);
    }

    private async Task<TeacherTeachingAnalyticsDto> BuildAnalyticsAsync(
        Guid userId,
        Guid? selectedClassId,
        bool hasPro,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var isTeacherOnly = currentUser.Role == UserRole.Teacher;

        List<Guid> accessibleClassIds = [];
        List<Guid> accessibleExamIds = [];
        if (isTeacherOnly)
        {
            accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, userId, cancellationToken);
            accessibleExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, userId, accessibleClassIds, cancellationToken);

            if (selectedClassId.HasValue && !accessibleClassIds.Contains(selectedClassId.Value))
            {
                throw new ForbiddenException("You can only view analytics for your own classes.");
            }
        }

        var classesQuery = dbContext.ClassGroups.AsNoTracking().Where(c => c.IsActive);
        if (isTeacherOnly)
        {
            classesQuery = classesQuery.Where(c => accessibleClassIds.Contains(c.Id));
        }

        var allClasses = await classesQuery
            .OrderByDescending(c => c.StartDate)
            .Select(c => new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var targetClasses = selectedClassId.HasValue
            ? allClasses.Where(c => c.Id == selectedClassId.Value).ToList()
            : allClasses;

        var targetClassIds = targetClasses.Select(c => c.Id).ToList();
        var allClassIds = allClasses.Select(c => c.Id).ToList();
        var scopeLabel = selectedClassId.HasValue && targetClasses.Count == 1
            ? $"{targetClasses[0].Code} - {targetClasses[0].Name}"
            : "All Active Classes";

        // 1. Active enrollments across accessible classes
        var enrollments = allClassIds.Count == 0
            ? []
            : await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => allClassIds.Contains(e.ClassGroupId) && e.Status == EnrollmentStatus.Active)
                .Select(e => new { e.ClassGroupId, e.StudentId })
                .ToListAsync(cancellationToken);

        var targetStudentIds = enrollments
            .Where(e => targetClassIds.Contains(e.ClassGroupId))
            .Select(e => e.StudentId)
            .Distinct()
            .ToList();

        // 2. Progress grades (normalized to 10-point scale)
        var progressGrades = allClassIds.Count == 0
            ? []
            : await dbContext.ProgressGrades
                .AsNoTracking()
                .Where(g => allClassIds.Contains(g.ClassGroupId) && g.MaxScore > 0 && !g.IsExempt)
                .Select(g => new { g.ClassGroupId, g.StudentId, Score10 = g.Score / g.MaxScore * 10m, g.GradedAt })
                .ToListAsync(cancellationToken);

        var targetScores = progressGrades
            .Where(g => targetClassIds.Contains(g.ClassGroupId))
            .ToList();

        // Score distribution (5 buckets)
        var scoreValues = targetScores.Select(s => s.Score10).ToList();
        var totalScoreSamples = scoreValues.Count;
        var bucketDefs = new (string Label, Func<decimal, bool> Match)[]
        {
            ("< 5.0", s => s < 5.0m),
            ("5.0 - 6.4", s => s >= 5.0m && s < 6.5m),
            ("6.5 - 7.9", s => s >= 6.5m && s < 8.0m),
            ("8.0 - 8.9", s => s >= 8.0m && s < 9.0m),
            (">= 9.0", s => s >= 9.0m),
        };
        var distribution = bucketDefs.Select(b =>
        {
            var cnt = scoreValues.Count(b.Match);
            var pct = totalScoreSamples == 0 ? 0m : Math.Round(cnt / (decimal)totalScoreSamples * 100m, 1, MidpointRounding.AwayFromZero);
            return new ScoreDistributionBucketDto(b.Label, cnt, pct);
        }).ToList();

        // Score trends by month (last 6 months with data)
        var scoreTrends = targetScores
            .GroupBy(s => new { s.GradedAt.Year, s.GradedAt.Month })
            .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
            .TakeLast(6)
            .Select(g => new ScoreTrendPointDto(
                $"{g.Key.Year}-{g.Key.Month:00}",
                Math.Round(g.Average(x => x.Score10), 2, MidpointRounding.AwayFromZero),
                g.Count()))
            .ToList();

        decimal? overallAvgScore10 = totalScoreSamples > 0
            ? Math.Round(scoreValues.Average(), 2, MidpointRounding.AwayFromZero)
            : null;

        // 3. Attendance trends by session
        var allAttendance = allClassIds.Count == 0
            ? []
            : await dbContext.AttendanceRecords
                .AsNoTracking()
                .Where(a => allClassIds.Contains(a.ClassSession.ClassGroupId))
                .Select(a => new
                {
                    a.ClassSessionId,
                    a.ClassSession.ClassGroupId,
                    a.ClassSession.StartsAt,
                    a.ClassSession.TopicTitle,
                    a.Status,
                })
                .ToListAsync(cancellationToken);

        var targetAtt = allAttendance.Where(a => targetClassIds.Contains(a.ClassGroupId)).ToList();
        decimal? overallAttRate = targetAtt.Count > 0
            ? Math.Round(
                targetAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused) / (decimal)targetAtt.Count * 100m,
                1,
                MidpointRounding.AwayFromZero)
            : null;

        var attendanceTrends = targetAtt
            .GroupBy(a => new { a.ClassSessionId, a.StartsAt, a.TopicTitle })
            .OrderBy(g => g.Key.StartsAt)
            .TakeLast(12)
            .Select(g =>
            {
                var total = g.Count();
                var present = g.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused);
                var pct = total == 0 ? 0m : Math.Round(present / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero);
                return new AttendanceTrendPointDto(g.Key.ClassSessionId, g.Key.StartsAt, g.Key.TopicTitle, present, total, pct);
            })
            .ToList();

        // 4. Assignment completion rates
        var assignments = allClassIds.Count == 0
            ? []
            : await dbContext.Assignments
                .AsNoTracking()
                .Where(a => allClassIds.Contains(a.ClassGroupId) && !a.IsArchived)
                .OrderByDescending(a => a.DueAt)
                .Select(a => new { a.Id, a.ClassGroupId, a.Title, a.DueAt, a.MaxScore })
                .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? []
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId))
                .Select(s => new { s.AssignmentId, s.Score })
                .ToListAsync(cancellationToken);

        var enrolledCountByClass = enrollments
            .GroupBy(e => e.ClassGroupId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.StudentId).Distinct().Count());

        var targetAssignments = assignments.Where(a => targetClassIds.Contains(a.ClassGroupId)).Take(15).ToList();
        var assignmentCompletions = targetAssignments.Select(a =>
        {
            var subs = submissions.Where(s => s.AssignmentId == a.Id).ToList();
            var activeCount = enrolledCountByClass.GetValueOrDefault(a.ClassGroupId, 0);
            var rate = activeCount == 0 ? 0m : Math.Min(100m, Math.Round(subs.Count / (decimal)activeCount * 100m, 1, MidpointRounding.AwayFromZero));
            var gradedScores = subs.Where(s => s.Score.HasValue && a.MaxScore > 0).Select(s => s.Score!.Value / a.MaxScore * 10m).ToList();
            decimal? avg10 = gradedScores.Count > 0 ? Math.Round(gradedScores.Average(), 2, MidpointRounding.AwayFromZero) : null;
            return new AssignmentCompletionItemDto(a.Id, a.Title, a.DueAt, subs.Count, activeCount, rate, avg10);
        }).ToList();

        decimal? overallAssignRate = assignmentCompletions.Count > 0
            ? Math.Round(assignmentCompletions.Average(x => x.CompletionRatePercent), 1, MidpointRounding.AwayFromZero)
            : null;

        // 5. Pro-Only: Topic Mastery Heatmap & Anonymized Cross-Class Comparison
        var topicMastery = new List<TopicMasteryItemDto>();
        var classComparisons = new List<ClassComparisonAnalyticsDto>();

        if (hasPro)
        {
            var answerQuery =
                from ans in dbContext.AttemptAnswers.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
                join q in dbContext.Questions.AsNoTracking() on ans.QuestionId equals q.Id
                where att.Status != AttemptStatus.InProgress && ans.IsCorrect != null
                select new
                {
                    att.ExamId,
                    att.StudentId,
                    q.TopicId,
                    TopicName = q.Topic.Name,
                    SubjectName = q.Subject.Name,
                    IsCorrect = ans.IsCorrect == true,
                };

            if (isTeacherOnly)
            {
                answerQuery = answerQuery.Where(x => accessibleExamIds.Contains(x.ExamId));
            }

            if (selectedClassId.HasValue && targetStudentIds.Count > 0)
            {
                answerQuery = answerQuery.Where(x => targetStudentIds.Contains(x.StudentId));
            }
            else if (selectedClassId.HasValue)
            {
                answerQuery = answerQuery.Where(_ => false);
            }

            var topicStats = await answerQuery
                .GroupBy(x => new { x.TopicId, x.TopicName, x.SubjectName })
                .Select(g => new
                {
                    g.Key.TopicId,
                    g.Key.TopicName,
                    g.Key.SubjectName,
                    Total = g.Count(),
                    Correct = g.Count(x => x.IsCorrect),
                })
                .OrderBy(g => g.Correct * 100.0 / g.Total)
                .Take(30)
                .ToListAsync(cancellationToken);

            foreach (var ts in topicStats)
            {
                var pct = ts.Total == 0 ? 0m : Math.Round(ts.Correct / (decimal)ts.Total * 100m, 1, MidpointRounding.AwayFromZero);
                var level = pct >= 80m ? "Strong" : pct >= 60m ? "Developing" : "NeedsReview";
                topicMastery.Add(new TopicMasteryItemDto(ts.TopicId, ts.TopicName, ts.SubjectName, ts.Total, ts.Correct, pct, level));
            }

            // Anonymized Cross-Class Comparison (zero student PII)
            foreach (var cls in allClasses)
            {
                var clsActive = enrolledCountByClass.GetValueOrDefault(cls.Id, 0);
                var clsScores = progressGrades.Where(g => g.ClassGroupId == cls.Id).Select(g => g.Score10).ToList();
                decimal? clsAvg = clsScores.Count > 0 ? Math.Round(clsScores.Average(), 2, MidpointRounding.AwayFromZero) : null;

                var clsAtt = allAttendance.Where(a => a.ClassGroupId == cls.Id).ToList();
                decimal? clsAttPct = clsAtt.Count > 0
                    ? Math.Round(clsAtt.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused) / (decimal)clsAtt.Count * 100m, 1, MidpointRounding.AwayFromZero)
                    : null;

                var clsAssigns = assignments.Where(a => a.ClassGroupId == cls.Id).ToList();
                decimal? clsAssignPct = null;
                if (clsAssigns.Count > 0 && clsActive > 0)
                {
                    var clsAssignIds = clsAssigns.Select(a => a.Id).ToHashSet();
                    var subCount = submissions.Count(s => clsAssignIds.Contains(s.AssignmentId));
                    clsAssignPct = Math.Min(100m, Math.Round(subCount / (decimal)(clsAssigns.Count * clsActive) * 100m, 1, MidpointRounding.AwayFromZero));
                }

                classComparisons.Add(new ClassComparisonAnalyticsDto(cls.Id, cls.Code, cls.Name, clsActive, clsAvg, clsAttPct, clsAssignPct));
            }
        }

        // 6. Data-driven actionable recommendations (Free)
        var recommendations = new List<AnalyticsRecommendationDto>();

        var weakTopics = topicMastery.Where(t => t.MasteryPercent < 60m && t.TotalAnswers >= 5).Take(3).ToList();
        foreach (var wt in weakTopics)
        {
            recommendations.Add(new AnalyticsRecommendationDto(
                "TopicReview",
                "warning",
                $"Ôn tập lại chủ đề: {wt.TopicName}",
                $"Tỷ lệ trả lời đúng chỉ đạt {wt.MasteryPercent:0.#}% ({wt.CorrectAnswers}/{wt.TotalAnswers} lượt). Nên bổ sung bài tập luyện tập hoặc ôn lại trong buổi tới.",
                "/teacher/questions"));
        }

        if (overallAttRate.HasValue && overallAttRate.Value < 80m)
        {
            recommendations.Add(new AnalyticsRecommendationDto(
                "AttendanceDrop",
                "danger",
                "Tỷ lệ chuyên cần dưới 80%",
                $"Chuyên cần hiện tại là {overallAttRate.Value:0.#}%. Kiểm tra danh sách học viên cần chú ý và liên hệ phụ huynh kịp thời.",
                "/teacher/at-risk"));
        }

        if (overallAssignRate.HasValue && overallAssignRate.Value < 70m)
        {
            recommendations.Add(new AnalyticsRecommendationDto(
                "AssignmentCompletion",
                "warning",
                "Tỷ lệ hoàn thành bài tập thấp",
                $"Trung bình chỉ {overallAssignRate.Value:0.#}% học viên nộp bài tập. Có thể gửi thông báo nhắc nhóm chưa nộp bài.",
                "/teacher/communications"));
        }

        var openIssueCount = await dbContext.QuestionIssueReports
            .AsNoTracking()
            .CountAsync(
                r => r.Status == QuestionIssueStatus.Open
                    && (!isTeacherOnly
                        || accessibleExamIds.Contains(r.ExamId)
                        || dbContext.Questions.Any(q => q.Id == r.QuestionId && q.CreatedBy == userId)),
                cancellationToken);
        if (openIssueCount > 0)
        {
            recommendations.Add(new AnalyticsRecommendationDto(
                "QuestionIssues",
                "info",
                $"Có {openIssueCount} báo lỗi câu hỏi cần rà soát",
                "Kiểm tra các câu hỏi bị học viên báo lỗi hoặc có độ phân biệt kém trong Ngân hàng câu hỏi.",
                "/teacher/questions"));
        }

        return new TeacherTeachingAnalyticsDto(
            now,
            selectedClassId,
            scopeLabel,
            hasPro,
            targetStudentIds.Count,
            overallAvgScore10,
            overallAttRate,
            overallAssignRate,
            distribution,
            scoreTrends,
            attendanceTrends,
            assignmentCompletions,
            topicMastery,
            classComparisons,
            recommendations);
    }
}

public sealed record ExportTeacherAnalyticsCsvQuery(Guid? ClassGroupId = null)
    : IRequest<(string FileName, byte[] Content)>;

internal sealed class ExportTeacherAnalyticsCsvQueryHandler(ISender sender)
    : IRequestHandler<ExportTeacherAnalyticsCsvQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(
        ExportTeacherAnalyticsCsvQuery request,
        CancellationToken cancellationToken)
    {
        var data = await sender.Send(new GetTeacherAnalyticsQuery(request.ClassGroupId), cancellationToken);
        var sb = new StringBuilder();
        sb.AppendLine("Section,Label,Metric1,Metric2,Metric3");

        foreach (var b in data.ScoreDistribution)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"ScoreDistribution,\"{b.Label}\",{b.Count},{b.Percent}%,");
        }

        foreach (var t in data.ScoreTrends)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"ScoreTrend,\"{t.PeriodLabel}\",{t.AverageScore10},{t.SampleCount},");
        }

        foreach (var a in data.AttendanceTrends)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"AttendanceTrend,\"{a.StartsAt:yyyy-MM-dd}\",{a.PresentCount}/{a.TotalMarked},{a.AttendanceRatePercent}%,");
        }

        foreach (var tm in data.TopicMastery)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"TopicMastery,\"{tm.TopicName.Replace("\"", "\"\"", StringComparison.Ordinal)}\",{tm.MasteryPercent}%,{tm.CorrectAnswers}/{tm.TotalAnswers},{tm.Level}");
        }

        foreach (var c in data.ClassComparisons)
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"ClassComparison,\"{c.ClassCode} - {c.ClassName.Replace("\"", "\"\"", StringComparison.Ordinal)}\",{c.ActiveStudents},{c.AverageScore10?.ToString(CultureInfo.InvariantCulture) ?? ""},{c.AttendanceRatePercent?.ToString(CultureInfo.InvariantCulture) ?? ""}%");
        }

        return ("teaching-analytics.csv", Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray());
    }
}
