using System.Diagnostics;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;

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
        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Exam)
            .Include(a => a.Questions)
                .ThenInclude(aq => aq.Question)
                    .ThenInclude(q => q.Options)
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
            return await AttemptResultLoader.LoadSubmissionResultAsync(dbContext, attemptId, isSystemAutoSubmit, now, cancellationToken);
        }

        var gradableQuestions = attempt.Questions
            .Select(aq =>
            {
                var orderedOptions = aq.Question.Options.OrderBy(o => o.DisplayOrder).ToList();
                return new GradableQuestion(
                    aq.QuestionId,
                    aq.Question.Type,
                    aq.Points,
                    orderedOptions.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet(),
                    AcceptedAnswers: aq.Question.Type == Domain.Questions.QuestionType.FillInTheBlank
                        ? orderedOptions.Select(o => o.Content).ToList()
                        : null,
                    ExpectedSequence: aq.Question.Type is Domain.Questions.QuestionType.Matching or Domain.Questions.QuestionType.Ordering
                        ? orderedOptions.Select(o => o.Content).ToList()
                        : null);
            })
            .ToList();

        var submittedByQuestion = attempt.Answers.ToDictionary(
            a => a.QuestionId,
            a => new SubmittedAnswerPayload(
                a.GetSelectedOptionIds().ToHashSet(),
                a.TextAnswer));

        var grading = ExamGrader.Grade(gradableQuestions, submittedByQuestion, attempt.Exam.WrongAnswerPenaltyRatio);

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
            attempt.Exam.PassScore,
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
            return await AttemptResultLoader.LoadSubmissionResultAsync(dbContext, attemptId, isSystemAutoSubmit, now, cancellationToken);
        }

        return await AttemptResultLoader.LoadSubmissionResultAsync(dbContext, attemptId, isSystemAutoSubmit, now, cancellationToken);
    }
}
