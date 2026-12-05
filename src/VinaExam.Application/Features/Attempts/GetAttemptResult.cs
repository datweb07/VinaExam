using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Attempts;

public sealed record GetAttemptResultQuery(Guid AttemptId) : IRequest<AttemptResultDto>;

internal sealed class GetAttemptResultQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetAttemptResultQuery, AttemptResultDto>
{
    public async Task<AttemptResultDto> Handle(GetAttemptResultQuery request, CancellationToken cancellationToken)
    {
        var result = await AttemptResultLoader.LoadResultAsync(dbContext, request.AttemptId, cancellationToken);

        if (currentUser.Role is not (UserRole.Admin or UserRole.Teacher)
            && (!currentUser.UserId.HasValue || currentUser.UserId.Value != result.StudentId))
        {
            throw new ForbiddenException("You do not have access to this exam result.");
        }

        return result;
    }
}

internal static class AttemptResultLoader
{
    public static async Task<AttemptResultDto> LoadResultAsync(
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

        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        var questionResults = attempt.Questions
            .OrderBy(aq => aq.DisplayOrder)
            .Select(aq =>
            {
                answersByQuestion.TryGetValue(aq.QuestionId, out var answer);
                var selected = answer?.GetSelectedOptionIds() ?? [];
                var correct = aq.Question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToList();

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
                    aq.Question.Explanation);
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
            activities);
    }
}
