using System.Diagnostics;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Attempts;

/// <summary>
/// Idempotent student submission. Safe under high concurrency via optimistic concurrency (PostgreSQL <c>xmin</c>).
/// </summary>
public sealed record SubmitAttemptCommand(Guid AttemptId) : IRequest<AttemptResultDto>;

/// <summary>Internal command invoked by the background auto-submit worker for expired attempts.</summary>
public sealed record AutoSubmitAttemptCommand(Guid AttemptId) : IRequest<bool>;

internal sealed class SubmitAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options,
    VinaExamMetrics metrics) : IRequestHandler<SubmitAttemptCommand, AttemptResultDto>
{
    public async Task<AttemptResultDto> Handle(SubmitAttemptCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        return await AttemptSubmissionProcessor.SubmitAsync(
            dbContext,
            tenantContext,
            cache,
            request.AttemptId,
            studentId,
            isSystemAutoSubmit: false,
            timeProvider.GetUtcNow(),
            options.Value.GracePeriodSeconds,
            metrics,
            cancellationToken);
    }
}

internal sealed class AutoSubmitAttemptCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options,
    VinaExamMetrics metrics) : IRequestHandler<AutoSubmitAttemptCommand, bool>
{
    public async Task<bool> Handle(AutoSubmitAttemptCommand request, CancellationToken cancellationToken)
    {
        await AttemptSubmissionProcessor.SubmitAsync(
            dbContext,
            tenantContext,
            cache,
            request.AttemptId,
            expectedStudentId: null,
            isSystemAutoSubmit: true,
            timeProvider.GetUtcNow(),
            options.Value.GracePeriodSeconds,
            metrics,
            cancellationToken);
        return true;
    }
}

internal static class AttemptSubmissionProcessor
{
    public static async Task<AttemptResultDto> SubmitAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        ICacheService cache,
        Guid attemptId,
        Guid? expectedStudentId,
        bool isSystemAutoSubmit,
        DateTimeOffset now,
        int gracePeriodSeconds,
        VinaExamMetrics metrics,
        CancellationToken cancellationToken)
    {
        var startedTicks = Stopwatch.GetTimestamp();

        // Track ONLY ExamAttempt + Answers (single collection, zero Cartesian product, zero tracking of Exam/Questions/Options).
        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Answers)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(attemptId);

        if (expectedStudentId.HasValue && attempt.StudentId != expectedStudentId.Value)
        {
            throw new ForbiddenException("You cannot submit another student's exam attempt.");
        }

        // Idempotency fast path: already graded -> return persisted result without re-grading.
        if (attempt.IsFinished)
        {
            return await AttemptResultLoader.LoadSubmissionResultAsync(
                dbContext,
                tenantContext,
                attemptId,
                isSystemAutoSubmit,
                now,
                cancellationToken);
        }

        var exam = await dbContext.Exams
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == attempt.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(attempt.ExamId);

        var attemptQuestions = await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(aq => aq.AttemptId == attemptId)
            .OrderBy(aq => aq.DisplayOrder)
            .Select(aq => new { aq.QuestionId, aq.DisplayOrder, aq.Points, aq.QuestionVersionId })
            .ToListAsync(cancellationToken);

        var versionIds = attemptQuestions
            .Where(aq => aq.QuestionVersionId.HasValue)
            .Select(aq => aq.QuestionVersionId!.Value)
            .Distinct()
            .ToList();
        var versionsById = versionIds.Count == 0
            ? new Dictionary<Guid, QuestionVersion>()
            : await dbContext.QuestionVersions
                .AsNoTracking()
                .Where(v => versionIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, cancellationToken);

        var unversionedQuestionIds = attemptQuestions
            .Where(aq => !aq.QuestionVersionId.HasValue || !versionsById.ContainsKey(aq.QuestionVersionId.Value))
            .Select(aq => aq.QuestionId)
            .Distinct()
            .ToList();
        var questionsById = unversionedQuestionIds.Count == 0
            ? new Dictionary<Guid, Question>()
            : await dbContext.Questions
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Include(q => q.Options)
                .AsSplitQuery()
                .Where(q => unversionedQuestionIds.Contains(q.Id))
                .ToDictionaryAsync(q => q.Id, cancellationToken);

        var gradableQuestions = new List<GradableQuestion>(attemptQuestions.Count);
        var questionSnapshots = new Dictionary<Guid, AttemptResultLoader.QuestionDetailSnapshot>(attemptQuestions.Count);

        foreach (var aq in attemptQuestions)
        {
            if (aq.QuestionVersionId.HasValue && versionsById.TryGetValue(aq.QuestionVersionId.Value, out var v))
            {
                var orderedOpts = v.GetOptions().OrderBy(o => o.DisplayOrder).ToList();
                var correctIds = orderedOpts.Where(o => o.IsCorrect).Select(o => o.OptionId).ToList();
                gradableQuestions.Add(new GradableQuestion(
                    aq.QuestionId,
                    v.Type,
                    aq.Points,
                    correctIds.ToHashSet(),
                    AcceptedAnswers: v.Type == QuestionType.FillInTheBlank ? orderedOpts.Select(o => o.Content).ToList() : null,
                    ExpectedSequence: v.Type is QuestionType.Matching or QuestionType.Ordering ? orderedOpts.Select(o => o.Content).ToList() : null));
                questionSnapshots[aq.QuestionId] = new AttemptResultLoader.QuestionDetailSnapshot(
                    aq.QuestionId, v.Content, v.Type, v.Explanation, correctIds);
            }
            else if (questionsById.TryGetValue(aq.QuestionId, out var q))
            {
                var orderedOptions = q.Options.OrderBy(o => o.DisplayOrder).ToList();
                var correctIds = orderedOptions.Where(o => o.IsCorrect).Select(o => o.Id).ToList();
                gradableQuestions.Add(new GradableQuestion(
                    aq.QuestionId,
                    q.Type,
                    aq.Points,
                    correctIds.ToHashSet(),
                    AcceptedAnswers: q.Type == QuestionType.FillInTheBlank ? orderedOptions.Select(o => o.Content).ToList() : null,
                    ExpectedSequence: q.Type is QuestionType.Matching or QuestionType.Ordering ? orderedOptions.Select(o => o.Content).ToList() : null));
                questionSnapshots[aq.QuestionId] = new AttemptResultLoader.QuestionDetailSnapshot(
                    q.Id, q.Content, q.Type, q.Explanation, correctIds);
            }
        }

        var submittedByQuestion = attempt.Answers.ToDictionary(
            a => a.QuestionId,
            a => new SubmittedAnswerPayload(
                a.GetSelectedOptionIds().ToHashSet(),
                a.TextAnswer));

        var grading = ExamGrader.Grade(gradableQuestions, submittedByQuestion, exam.WrongAnswerPenaltyRatio);

        foreach (var answer in attempt.Answers)
        {
            if (grading.PerQuestion.TryGetValue(answer.QuestionId, out var qResult))
            {
                answer.ApplyGrade(qResult.EarnedPoints, qResult.IsCorrect, qResult.RequiresManualGrading);
            }
        }

        var isLate = now > attempt.ExpiresAt;
        var beyondGrace = now > attempt.ExpiresAt.AddSeconds(gracePeriodSeconds);
        var autoSubmitted = isSystemAutoSubmit || beyondGrace;

        attempt.CompleteGrading(
            grading.TotalScore,
            grading.MaxScore,
            exam.PassScore,
            now,
            autoSubmitted,
            isLate);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (tenantContext.CurrentTenantId.HasValue)
            {
                cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, attempt.ExamId);
            }

            metrics.RecordExamSubmission(
                autoSubmitted,
                isLate,
                Stopwatch.GetElapsedTime(startedTicks).TotalMilliseconds);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another concurrent submit or the background auto-submit worker won the PostgreSQL xmin race.
            // Clear stale tracked entities and return the already-persisted result idempotently.
            dbContext.ClearChangeTracker();
            return await AttemptResultLoader.LoadSubmissionResultAsync(
                dbContext,
                tenantContext,
                attemptId,
                isSystemAutoSubmit,
                now,
                cancellationToken);
        }

        // Build result directly from in-memory data instead of re-querying Attempt + Questions + Options + Answers.
        if (!isSystemAutoSubmit && !exam.AreResultsVisibleToStudent(now))
        {
            return AttemptResultLoader.MapHiddenResult(attempt, exam.Title);
        }

        var includeCorrectAnswers = isSystemAutoSubmit || exam.ShowCorrectAnswers;

        IReadOnlyList<SuspiciousActivityDto> activities = attempt.SuspiciousEventCount > 0
            ? await dbContext.SuspiciousActivityLogs
                .AsNoTracking()
                .Where(s => s.AttemptId == attempt.Id)
                .OrderBy(s => s.OccurredAt)
                .Select(s => new SuspiciousActivityDto(s.Id, s.EventType, s.Details, s.OccurredAt, s.SnapshotDataUrl, s.CaptureMode))
                .ToListAsync(cancellationToken)
            : [];

        return AttemptResultLoader.BuildResultDto(
            attempt,
            exam.Title,
            attemptQuestions.Select(aq => (aq.QuestionId, aq.DisplayOrder, aq.Points)).ToList(),
            questionSnapshots,
            attempt.Answers,
            activities,
            includeCorrectAnswers);
    }
}
