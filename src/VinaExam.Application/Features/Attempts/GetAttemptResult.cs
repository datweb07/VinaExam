using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Attempts;

public sealed record GetAttemptResultQuery(Guid AttemptId) : IRequest<AttemptResultDto>;

internal sealed class GetAttemptResultQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetAttemptResultQuery, AttemptResultDto>
{
    public async Task<AttemptResultDto> Handle(GetAttemptResultQuery request, CancellationToken cancellationToken)
    {
        var isPrivileged = currentUser.Role is UserRole.Admin or UserRole.Teacher;
        var attempt = await AttemptResultLoader.LoadAttemptAsync(dbContext, request.AttemptId, cancellationToken);

        if (!isPrivileged
            && (!currentUser.UserId.HasValue || currentUser.UserId.Value != attempt.StudentId))
        {
            throw new ForbiddenException("You do not have access to this exam result.");
        }

        var now = timeProvider.GetUtcNow();
        if (!isPrivileged && !attempt.Exam.AreResultsVisibleToStudent(now))
        {
            var reason = attempt.Exam.ResultPolicy == ResultVisibilityPolicy.Hidden
                ? "Exam results are currently hidden by the instructor."
                : $"Exam results will be available after the exam closes ({attempt.Exam.EndsAt:O}).";
            throw new ForbiddenException(reason, ErrorCodes.ExamResultHidden);
        }

        var includeCorrectAnswers = isPrivileged || attempt.Exam.ShowCorrectAnswers;
        return AttemptResultLoader.MapResult(attempt, includeCorrectAnswers);
    }
}

internal static class AttemptResultLoader
{
    public static async Task<ExamAttempt> LoadAttemptAsync(
        IAppDbContext dbContext,
        Guid attemptId,
        CancellationToken cancellationToken)
    {
        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .Include(a => a.Questions)
                .ThenInclude(aq => aq.Question)
                    .ThenInclude(q => q.Options)
            .Include(a => a.Answers)
            .Include(a => a.SuspiciousActivities)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(attemptId);

        if (!attempt.IsFinished)
        {
            throw new DomainException("Results are only available after the exam attempt is submitted.");
        }

        return attempt;
    }

    public static async Task<AttemptResultDto> LoadSubmissionResultAsync(
        IAppDbContext dbContext,
        Guid attemptId,
        bool isSystemAutoSubmit,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var attempt = await LoadAttemptAsync(dbContext, attemptId, cancellationToken);

        if (!isSystemAutoSubmit && !attempt.Exam.AreResultsVisibleToStudent(now))
        {
            return MapHiddenResult(attempt);
        }

        var includeCorrectAnswers = isSystemAutoSubmit || attempt.Exam.ShowCorrectAnswers;
        return MapResult(attempt, includeCorrectAnswers);
    }

    public static AttemptResultDto MapResult(ExamAttempt attempt, bool includeCorrectAnswers)
    {
        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        var questionResults = attempt.Questions
            .OrderBy(aq => aq.DisplayOrder)
            .Select(aq =>
            {
                answersByQuestion.TryGetValue(aq.QuestionId, out var answer);
                var selected = answer?.GetSelectedOptionIds() ?? [];
                IReadOnlyList<Guid> correct = includeCorrectAnswers
                    ? aq.Question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToList()
                    : [];
                var explanation = includeCorrectAnswers ? aq.Question.Explanation : null;

                return new QuestionResultDto(
                    aq.QuestionId,
                    aq.DisplayOrder,
                    aq.Question.Content,
                    aq.Question.Type,
                    aq.Points,
                    answer?.EarnedPoints ?? 0m,
                    answer?.IsCorrect ?? false,
                    selected,
                    correct,
                    explanation);
            })
            .ToList();

        var activities = attempt.SuspiciousActivities
            .OrderBy(s => s.OccurredAt)
            .Select(s => new SuspiciousActivityDto(s.Id, s.EventType, s.Details, s.OccurredAt))
            .ToList();

        return new AttemptResultDto(
            attempt.Id,
            attempt.ExamId,
            attempt.Exam.Title,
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
    private static AttemptResultDto MapHiddenResult(ExamAttempt attempt) => new(
        attempt.Id,
        attempt.ExamId,
        attempt.Exam.Title,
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
