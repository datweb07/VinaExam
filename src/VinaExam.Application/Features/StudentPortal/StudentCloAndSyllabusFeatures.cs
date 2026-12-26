using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

// =========================================================================
// 1. Personal CLO Mastery (Pro: analytics.clo_mapping, ADR-063)
// =========================================================================

public static class StudentCloHelper
{
    public const string StatusAchieved = "Achieved";
    public const string StatusNearTarget = "NearTarget";
    public const string StatusNeedsImprovement = "NeedsImprovement";
    public const string StatusNoEvidence = "NoEvidence";

    public static string ClassifyStatus(decimal? attainmentPercent)
    {
        if (!attainmentPercent.HasValue)
        {
            return StatusNoEvidence;
        }

        if (attainmentPercent.Value >= 80m)
        {
            return StatusAchieved;
        }

        if (attainmentPercent.Value >= 60m)
        {
            return StatusNearTarget;
        }

        return StatusNeedsImprovement;
    }
}

public sealed record StudentOutcomeEvidenceDto(
    string TargetType,
    Guid TargetId,
    string Title,
    decimal ScorePercent,
    DateTimeOffset? RecordedAt);

public sealed record StudentLearningOutcomeItemDto(
    Guid OutcomeId,
    string Code,
    string Title,
    string? Description,
    decimal? AttainmentPercent,
    string Status,
    int EvidenceCount,
    IReadOnlyList<StudentOutcomeEvidenceDto> Evidences);

public sealed record StudentCourseOutcomesDto(
    Guid CourseId,
    string CourseName,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    IReadOnlyList<StudentLearningOutcomeItemDto> Outcomes);

public sealed record StudentLearningOutcomesOverviewDto(
    bool HasProFeature,
    IReadOnlyList<StudentCourseOutcomesDto> Courses);

public sealed record GetStudentLearningOutcomesQuery(
    Guid? ClassGroupId = null) : IRequest<StudentLearningOutcomesOverviewDto>;

internal sealed class GetStudentLearningOutcomesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements,
    TimeProvider timeProvider) : IRequestHandler<GetStudentLearningOutcomesQuery, StudentLearningOutcomesOverviewDto>
{
    public async Task<StudentLearningOutcomesOverviewDto> Handle(
        GetStudentLearningOutcomesQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        if (!await entitlements.HasFeatureAsync("analytics.clo_mapping", cancellationToken))
        {
            return new StudentLearningOutcomesOverviewDto(false, []);
        }

        var now = timeProvider.GetUtcNow();

        var enrolledClasses = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join course in dbContext.Courses.AsNoTracking() on c.CourseId equals course.Id
            where e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold || e.Status == EnrollmentStatus.Completed)
                && (!request.ClassGroupId.HasValue || c.Id == request.ClassGroupId.Value)
            select new
            {
                ClassGroupId = c.Id,
                ClassCode = c.Code,
                ClassName = c.Name,
                CourseId = course.Id,
                CourseName = course.Name,
            })
            .ToListAsync(cancellationToken);

        if (enrolledClasses.Count == 0)
        {
            return new StudentLearningOutcomesOverviewDto(true, []);
        }

        var courseIds = enrolledClasses.Select(c => c.CourseId).Distinct().ToList();
        var outcomes = await dbContext.LearningOutcomes
            .AsNoTracking()
            .Where(o => courseIds.Contains(o.CourseId))
            .OrderBy(o => o.DisplayOrder)
            .ThenBy(o => o.Code)
            .ToListAsync(cancellationToken);

        if (outcomes.Count == 0)
        {
            return new StudentLearningOutcomesOverviewDto(true, []);
        }

        var outcomeIds = outcomes.Select(o => o.Id).ToList();
        var mappings = await dbContext.LearningOutcomeMappings
            .AsNoTracking()
            .Where(m => outcomeIds.Contains(m.LearningOutcomeId))
            .ToListAsync(cancellationToken);

        var assignmentIds = mappings
            .Where(m => m.TargetType == LearningOutcomeTargetType.Assignment)
            .Select(m => m.TargetId)
            .Distinct()
            .ToList();

        var questionIds = mappings
            .Where(m => m.TargetType == LearningOutcomeTargetType.Question)
            .Select(m => m.TargetId)
            .Distinct()
            .ToList();

        // Load ONLY published assignment grades for THIS student
        var publishedAssignments = new Dictionary<Guid, (string Title, decimal ScorePercent, DateTimeOffset RecordedAt)>();
        if (assignmentIds.Count > 0)
        {
            var rawSubs = await (
                from sub in dbContext.AssignmentSubmissions.AsNoTracking()
                join asg in dbContext.Assignments.AsNoTracking() on sub.AssignmentId equals asg.Id
                where sub.StudentId == studentId
                    && assignmentIds.Contains(sub.AssignmentId)
                    && sub.Score.HasValue
                    && sub.IsGradePublished
                    && asg.MaxScore > 0m
                select new { sub, asg })
                .ToListAsync(cancellationToken);

            foreach (var x in rawSubs)
            {
                if (!x.asg.AreGradesVisibleToStudent(now))
                {
                    continue;
                }

                var pct = Math.Clamp(Math.Round(x.sub.Score!.Value / x.asg.MaxScore * 100m, 1, MidpointRounding.AwayFromZero), 0m, 100m);
                publishedAssignments[x.asg.Id] = (x.asg.Title, pct, x.sub.GradedAt ?? x.sub.SubmittedAt);
            }
        }

        // Load ONLY reviewable exam answers for THIS student
        var reviewableQuestionStats = new Dictionary<Guid, (string Label, decimal ScorePercent, DateTimeOffset? RecordedAt)>();
        if (questionIds.Count > 0)
        {
            var rawAnswers = await (
                from ans in dbContext.AttemptAnswers.AsNoTracking()
                join att in dbContext.ExamAttempts.AsNoTracking() on ans.AttemptId equals att.Id
                join exam in dbContext.Exams.AsNoTracking() on att.ExamId equals exam.Id
                join q in dbContext.Questions.AsNoTracking() on ans.QuestionId equals q.Id
                where att.StudentId == studentId
                    && questionIds.Contains(ans.QuestionId)
                    && ans.IsCorrect.HasValue
                    && (att.Status == AttemptStatus.Submitted || att.Status == AttemptStatus.AutoSubmitted)
                select new
                {
                    ans.QuestionId,
                    IsCorrect = ans.IsCorrect!.Value,
                    QuestionText = q.Content,
                    Exam = exam,
                    RecordedAt = att.SubmittedAt,
                })
                .ToListAsync(cancellationToken);

            var visibleAnswers = rawAnswers
                .Where(x => x.Exam.AreResultsVisibleToStudent(now) && x.Exam.ShowCorrectAnswers)
                .ToList();

            foreach (var grp in visibleAnswers.GroupBy(x => x.QuestionId))
            {
                var correct = grp.Count(x => x.IsCorrect);
                var total = grp.Count();
                var pct = Math.Round((decimal)correct / total * 100m, 1, MidpointRounding.AwayFromZero);
                var firstText = grp.First().QuestionText;
                var label = firstText.Length > 72 ? firstText[..72] + "..." : firstText;
                reviewableQuestionStats[grp.Key] = (label, pct, grp.Max(x => x.RecordedAt));
            }
        }

        var mappingsByOutcome = mappings.ToLookup(m => m.LearningOutcomeId);
        var outcomesByCourse = outcomes.ToLookup(o => o.CourseId);

        var courseResults = new List<StudentCourseOutcomesDto>();
        foreach (var cls in enrolledClasses)
        {
            var courseOutcomes = outcomesByCourse[cls.CourseId].ToList();
            if (courseOutcomes.Count == 0)
            {
                continue;
            }

            var itemDtos = new List<StudentLearningOutcomeItemDto>(courseOutcomes.Count);
            foreach (var outcome in courseOutcomes)
            {
                decimal weightedSum = 0m;
                decimal totalWeight = 0m;
                var evidences = new List<StudentOutcomeEvidenceDto>();

                foreach (var map in mappingsByOutcome[outcome.Id])
                {
                    var weight = map.Weight > 0m ? map.Weight : 1m;
                    if (map.TargetType == LearningOutcomeTargetType.Assignment
                        && publishedAssignments.TryGetValue(map.TargetId, out var asgEv))
                    {
                        weightedSum += asgEv.ScorePercent * weight;
                        totalWeight += weight;
                        evidences.Add(new StudentOutcomeEvidenceDto(
                            "Assignment",
                            map.TargetId,
                            asgEv.Title,
                            asgEv.ScorePercent,
                            asgEv.RecordedAt));
                    }
                    else if (map.TargetType == LearningOutcomeTargetType.Question
                        && reviewableQuestionStats.TryGetValue(map.TargetId, out var qEv))
                    {
                        weightedSum += qEv.ScorePercent * weight;
                        totalWeight += weight;
                        evidences.Add(new StudentOutcomeEvidenceDto(
                            "Question",
                            map.TargetId,
                            qEv.Label,
                            qEv.ScorePercent,
                            qEv.RecordedAt));
                    }
                }

                decimal? attainment = totalWeight > 0m
                    ? Math.Round(weightedSum / totalWeight, 1, MidpointRounding.AwayFromZero)
                    : null;

                itemDtos.Add(new StudentLearningOutcomeItemDto(
                    outcome.Id,
                    outcome.Code,
                    outcome.Title,
                    outcome.Description,
                    attainment,
                    StudentCloHelper.ClassifyStatus(attainment),
                    evidences.Count,
                    evidences));
            }

            courseResults.Add(new StudentCourseOutcomesDto(
                cls.CourseId,
                cls.CourseName,
                cls.ClassGroupId,
                cls.ClassCode,
                cls.ClassName,
                itemDtos));
        }

        return new StudentLearningOutcomesOverviewDto(true, courseResults);
    }
}

// =========================================================================
// 2. Opt-in Read-Only Class Syllabus / Course Roadmap (Pro: lms.lesson_plans)
// =========================================================================

public sealed record StudentLessonPlanItemDto(
    Guid Id,
    int OrderIndex,
    int SessionNumber,
    string Title,
    string? Objectives,
    bool IsCompleted,
    DateTimeOffset? CompletedAt,
    Guid? LinkedMaterialId,
    string? LinkedMaterialTitle,
    string? LinkedMaterialUrl,
    Guid? LinkedAssignmentId,
    string? LinkedAssignmentTitle);

public sealed record StudentClassLessonPlanDto(
    bool HasProFeature,
    bool IsShared,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    int PlannedSessionsCount,
    int TaughtSessionsCount,
    int TotalItems,
    int CompletedItems,
    IReadOnlyList<StudentLessonPlanItemDto> Items);

public sealed record GetStudentClassLessonPlanQuery(
    Guid ClassGroupId) : IRequest<StudentClassLessonPlanDto>;

internal sealed class GetStudentClassLessonPlanQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements,
    TimeProvider timeProvider) : IRequestHandler<GetStudentClassLessonPlanQuery, StudentClassLessonPlanDto>
{
    public async Task<StudentClassLessonPlanDto> Handle(
        GetStudentClassLessonPlanQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var cls = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join course in dbContext.Courses.AsNoTracking() on c.CourseId equals course.Id
            where c.Id == request.ClassGroupId
                && e.StudentId == studentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold || e.Status == EnrollmentStatus.Completed)
            select new
            {
                c.Id,
                c.Code,
                c.Name,
                c.ShareLessonPlanWithStudents,
                PlannedSessions = course.TotalSessions,
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (!await entitlements.HasFeatureAsync("lms.lesson_plans", cancellationToken))
        {
            return new StudentClassLessonPlanDto(false, false, cls.Id, cls.Code, cls.Name, cls.PlannedSessions, 0, 0, 0, []);
        }

        if (!cls.ShareLessonPlanWithStudents)
        {
            return new StudentClassLessonPlanDto(true, false, cls.Id, cls.Code, cls.Name, cls.PlannedSessions, 0, 0, 0, []);
        }

        var now = timeProvider.GetUtcNow();

        var taughtSessions = await dbContext.ClassSessions
            .AsNoTracking()
            .CountAsync(
                s => s.ClassGroupId == cls.Id
                    && s.Status != ClassSessionStatus.Cancelled
                    && (s.Status == ClassSessionStatus.Completed || s.EndsAt <= now),
                cancellationToken);

        var items = await dbContext.LessonPlanItems
            .AsNoTracking()
            .Where(i => i.ClassGroupId == cls.Id)
            .OrderBy(i => i.OrderIndex)
            .ThenBy(i => i.SessionNumber)
            .ToListAsync(cancellationToken);

        var matIds = items.Where(i => i.LinkedMaterialId.HasValue).Select(i => i.LinkedMaterialId!.Value).Distinct().ToList();
        var asgIds = items.Where(i => i.LinkedAssignmentId.HasValue).Select(i => i.LinkedAssignmentId!.Value).Distinct().ToList();

        // Only expose unlocked, non-archived materials
        var materials = matIds.Count == 0
            ? new Dictionary<Guid, (string Title, string Url)>()
            : await dbContext.LearningMaterials
                .AsNoTracking()
                .Where(m => matIds.Contains(m.Id))
                .VisibleToLearners(dbContext, now)
                .ToDictionaryAsync(m => m.Id, m => (m.Title, m.Url), cancellationToken);

        var assignments = asgIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Assignments
                .AsNoTracking()
                .Where(a => asgIds.Contains(a.Id))
                .VisibleToStudent(dbContext, studentId, now)
                .ToDictionaryAsync(a => a.Id, a => a.Title, cancellationToken);

        var itemDtos = items.Select(i =>
        {
            (string Title, string Url) mat = default;
            var hasMat = i.LinkedMaterialId.HasValue && materials.TryGetValue(i.LinkedMaterialId.Value, out mat);
            string? asgTitle = null;
            var hasAsg = i.LinkedAssignmentId.HasValue && assignments.TryGetValue(i.LinkedAssignmentId.Value, out asgTitle);
            return new StudentLessonPlanItemDto(
                i.Id,
                i.OrderIndex,
                i.SessionNumber,
                i.Title,
                i.Objectives,
                i.IsCompleted,
                i.CompletedAt,
                hasMat ? i.LinkedMaterialId : null,
                hasMat ? mat.Title : null,
                hasMat ? mat.Url : null,
                hasAsg ? i.LinkedAssignmentId : null,
                hasAsg ? asgTitle : null);
        }).ToList();

        return new StudentClassLessonPlanDto(
            true,
            true,
            cls.Id,
            cls.Code,
            cls.Name,
            cls.PlannedSessions,
            taughtSessions,
            itemDtos.Count,
            itemDtos.Count(i => i.IsCompleted),
            itemDtos);
    }
}
