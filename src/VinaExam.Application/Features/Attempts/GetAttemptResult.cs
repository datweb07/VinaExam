using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Attempts;

public sealed record GetAttemptResultQuery(Guid AttemptId) : IRequest<AttemptResultDto>;

internal sealed class GetAttemptResultQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetAttemptResultQuery, AttemptResultDto>
{
    public async Task<AttemptResultDto> Handle(GetAttemptResultQuery request, CancellationToken cancellationToken)
    {
        var isPrivileged = currentUser.Role is UserRole.Admin or UserRole.Teacher;
        var summary = await AttemptResultLoader.LoadAttemptSummaryAsync(dbContext, request.AttemptId, cancellationToken);

        if (!isPrivileged
            && (!currentUser.UserId.HasValue || currentUser.UserId.Value != summary.Attempt.StudentId))
        {
            throw new ForbiddenException("You do not have access to this exam result.");
        }

        var now = timeProvider.GetUtcNow();
        if (!isPrivileged && !summary.Exam.AreResultsVisibleToStudent(now))
        {
            var reason = summary.Exam.ResultPolicy == ResultVisibilityPolicy.Hidden
                ? "Exam results are currently hidden by the instructor."
                : $"Exam results will be available after the exam closes ({summary.Exam.EndsAt:O}).";
            throw new ForbiddenException(reason, ErrorCodes.ExamResultHidden);
        }

        var includeCorrectAnswers = isPrivileged || summary.Exam.ShowCorrectAnswers;
        return await AttemptResultLoader.LoadFullResultAsync(
            dbContext,
            tenantContext,
            summary.Attempt,
            summary.Exam.Title,
            includeCorrectAnswers,
            cancellationToken);
    }
}

internal static class AttemptResultLoader
{
    internal sealed record AttemptSummaryRow(ExamAttempt Attempt, Exam Exam);

    internal sealed record QuestionDetailSnapshot(
        Guid Id,
        string Content,
        QuestionType Type,
        string? Explanation,
        IReadOnlyList<Guid> CorrectOptionIds);

    public static async Task<AttemptSummaryRow> LoadAttemptSummaryAsync(
        IAppDbContext dbContext,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(attemptId);

        if (!attempt.IsFinished)
        {
            throw new DomainException("Results are only available after the exam attempt is submitted.");
        }

        return new AttemptSummaryRow(attempt, attempt.Exam);
    }

    public static async Task<AttemptResultDto> LoadSubmissionResultAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        Guid attemptId,
        bool isSystemAutoSubmit,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var summary = await LoadAttemptSummaryAsync(dbContext, attemptId, cancellationToken);

        if (!isSystemAutoSubmit && !summary.Exam.AreResultsVisibleToStudent(now))
        {
            return MapHiddenResult(summary.Attempt, summary.Exam.Title);
        }

        var includeCorrectAnswers = isSystemAutoSubmit || summary.Exam.ShowCorrectAnswers;
        return await LoadFullResultAsync(
            dbContext,
            tenantContext,
            summary.Attempt,
            summary.Exam.Title,
            includeCorrectAnswers,
            cancellationToken);
    }

    /// <summary>
    /// Loads attempt questions, question options (including soft-deleted historical questions),
    /// answers, and suspicious activities via targeted split queries instead of a 4-collection
    /// Cartesian JOIN.
    /// </summary>
    public static async Task<AttemptResultDto> LoadFullResultAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        ExamAttempt attempt,
        string examTitle,
        bool includeCorrectAnswers,
        CancellationToken cancellationToken)
    {
        var attemptQuestions = await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(aq => aq.AttemptId == attempt.Id)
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
        var fallbackById = unversionedQuestionIds.Count == 0
            ? new Dictionary<Guid, QuestionDetailSnapshot>()
            : await dbContext.Questions
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(q => unversionedQuestionIds.Contains(q.Id))
                .Select(q => new QuestionDetailSnapshot(
                    q.Id,
                    q.Content,
                    q.Type,
                    q.Explanation,
                    q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToList()))
                .ToDictionaryAsync(q => q.Id, cancellationToken);

        var questionsById = new Dictionary<Guid, QuestionDetailSnapshot>(attemptQuestions.Count);
        foreach (var aq in attemptQuestions)
        {
            if (aq.QuestionVersionId.HasValue && versionsById.TryGetValue(aq.QuestionVersionId.Value, out var v))
            {
                questionsById[aq.QuestionId] = new QuestionDetailSnapshot(
                    aq.QuestionId,
                    v.Content,
                    v.Type,
                    v.Explanation,
                    v.GetOptions().Where(o => o.IsCorrect).Select(o => o.OptionId).ToList());
            }
            else if (fallbackById.TryGetValue(aq.QuestionId, out var fb))
            {
                questionsById[aq.QuestionId] = fb;
            }
        }

        var answers = await dbContext.AttemptAnswers
            .AsNoTracking()
            .Where(a => a.AttemptId == attempt.Id)
            .ToListAsync(cancellationToken);

        IReadOnlyList<SuspiciousActivityDto> activities = attempt.SuspiciousEventCount > 0
            ? await dbContext.SuspiciousActivityLogs
                .AsNoTracking()
                .Where(s => s.AttemptId == attempt.Id)
                .OrderBy(s => s.OccurredAt)
                .Select(s => new SuspiciousActivityDto(s.Id, s.EventType, s.Details, s.OccurredAt, s.SnapshotDataUrl, s.CaptureMode))
                .ToListAsync(cancellationToken)
            : [];

        return BuildResultDto(
            attempt,
            examTitle,
            attemptQuestions.Select(aq => (aq.QuestionId, aq.DisplayOrder, aq.Points)).ToList(),
            questionsById,
            answers,
            activities,
            includeCorrectAnswers);
    }

    public static AttemptResultDto BuildResultDto(
        ExamAttempt attempt,
        string examTitle,
        IReadOnlyList<(Guid QuestionId, int DisplayOrder, decimal Points)> orderedQuestions,
        IReadOnlyDictionary<Guid, QuestionDetailSnapshot> questionsById,
        IReadOnlyCollection<AttemptAnswer> answers,
        IReadOnlyList<SuspiciousActivityDto> activities,
        bool includeCorrectAnswers)
    {
        var answersByQuestion = answers.ToDictionary(a => a.QuestionId);

        var questionResults = orderedQuestions
            .OrderBy(aq => aq.DisplayOrder)
            .Select(aq =>
            {
                answersByQuestion.TryGetValue(aq.QuestionId, out var answer);
                questionsById.TryGetValue(aq.QuestionId, out var question);
                var selected = answer?.GetSelectedOptionIds() ?? [];
                IReadOnlyList<Guid> correct = includeCorrectAnswers && question is not null
                    ? question.CorrectOptionIds
                    : [];
                var explanation = includeCorrectAnswers ? question?.Explanation : null;

                return new QuestionResultDto(
                    aq.QuestionId,
                    aq.DisplayOrder,
                    question?.Content ?? string.Empty,
                    question?.Type ?? QuestionType.SingleChoice,
                    aq.Points,
                    answer?.EarnedPoints ?? 0m,
                    answer?.IsCorrect ?? false,
                    selected,
                    correct,
                    explanation);
            })
            .ToList();

        return new AttemptResultDto(
            attempt.Id,
            attempt.ExamId,
            examTitle,
            attempt.StudentId,
            attempt.Status,
            attempt.StartedAt,
            attempt.ExpiresAt,
            attempt.SubmittedAt,
            attempt.Score ?? 0m,
            attempt.MaxScore,
            attempt.IsPassed ?? false,
            attempt.AutoSubmitted,
            attempt.IsLateSubmission,
            attempt.FlaggedForReview,
            attempt.SuspiciousEventCount,
            questionResults,
            activities,
            ResultsVisible: true,
            CorrectAnswersVisible: includeCorrectAnswers);
    }

    /// <summary>
    /// Returns a redacted confirmation DTO on student submit when the exam's <see cref="ResultVisibilityPolicy"/>
    /// hides scores/answers so the submission completes without leaking graded data.
    /// </summary>
    public static AttemptResultDto MapHiddenResult(ExamAttempt attempt, string examTitle) => new(
        attempt.Id,
        attempt.ExamId,
        examTitle,
        attempt.StudentId,
        attempt.Status,
        attempt.StartedAt,
        attempt.ExpiresAt,
        attempt.SubmittedAt,
        Score: 0m,
        attempt.MaxScore,
        IsPassed: false,
        attempt.AutoSubmitted,
        attempt.IsLateSubmission,
        FlaggedForReview: false,
        SuspiciousEventCount: 0,
        Questions: [],
        SuspiciousActivities: [],
        ResultsVisible: false,
        CorrectAnswersVisible: false);
}
