using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Features.Attempts;

public sealed record AnswerItemInput(Guid QuestionId, IReadOnlyList<Guid> SelectedOptionIds, string? TextAnswer = null);

public sealed record SaveAttemptAnswersCommand(
    Guid AttemptId,
    IReadOnlyList<AnswerItemInput> Answers) : IRequest<AutosaveResponse>;

internal sealed class SaveAttemptAnswersCommandValidator : AbstractValidator<SaveAttemptAnswersCommand>
{
    public SaveAttemptAnswersCommandValidator()
    {
        RuleFor(x => x.AttemptId).NotEmpty();
        RuleFor(x => x.Answers).NotNull();
    }
}

internal sealed class SaveAttemptAnswersCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<ExamAttemptOptions> options) : IRequestHandler<SaveAttemptAnswersCommand, AutosaveResponse>
{
    public async Task<AutosaveResponse> Handle(SaveAttemptAnswersCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        // Load ONLY Attempt + Answers (single collection -> zero Cartesian explosion on every 15s autosave).
        var attempt = await dbContext.ExamAttempts
            .Include(a => a.Answers)
            .SingleOrDefaultAsync(a => a.Id == request.AttemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(request.AttemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You cannot save answers for another student's attempt.");
        }

        if (attempt.IsFinished)
        {
            throw new DomainException("This exam attempt has already been submitted.");
        }

        var hardDeadline = attempt.ExpiresAt.AddSeconds(options.Value.GracePeriodSeconds);
        if (now > hardDeadline)
        {
            throw new DomainException("The exam time has expired. Please submit your attempt.");
        }

        var validQuestionIds = (await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(q => q.AttemptId == attempt.Id)
            .Select(q => q.QuestionId)
            .ToListAsync(cancellationToken))
            .ToHashSet();
        var existingByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        var savedCount = 0;
        foreach (var item in request.Answers)
        {
            if (!validQuestionIds.Contains(item.QuestionId))
            {
                continue;
            }

            if (existingByQuestion.TryGetValue(item.QuestionId, out var existing))
            {
                existing.UpdateSelection(item.SelectedOptionIds, now, item.TextAnswer);
            }
            else
            {
                var created = AttemptAnswer.Create(attempt.Id, item.QuestionId, item.SelectedOptionIds, now, item.TextAnswer);
                dbContext.AttemptAnswers.Add(created);
                existingByQuestion[item.QuestionId] = created;
            }

            savedCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AutosaveResponse(attempt.Id, savedCount, now, attempt.GetRemainingSeconds(now));
    }
}
