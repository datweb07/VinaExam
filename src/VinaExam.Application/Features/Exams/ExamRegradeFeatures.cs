using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Exams;

/// <summary>
/// Safely regrades all submitted attempts of an exam for a specific question in batches of 50,
/// protected by PostgreSQL <c>xmin</c> optimistic concurrency and optional <c>IdempotencyKey</c>.
/// </summary>
public sealed record RegradeExamCommand(
    Guid ExamId,
    Guid QuestionId,
    RegradeAction Action,
    string Reason,
    IReadOnlyList<Guid>? NewCorrectOptionIds = null,
    string? IdempotencyKey = null) : IRequest<RegradeRunDto>;

internal sealed class RegradeExamCommandValidator : AbstractValidator<RegradeExamCommand>
{
    public RegradeExamCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.QuestionId).NotEmpty();
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.IdempotencyKey).MaximumLength(128);
        RuleFor(x => x.NewCorrectOptionIds)
            .NotEmpty()
            .When(x => x.Action is RegradeAction.ChangeCorrectOptions or RegradeAction.AcceptMultipleOptions)
            .WithMessage("NewCorrectOptionIds is required when changing or accepting multiple correct options.");
    }
}

internal sealed class RegradeExamCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ICacheService cache,
    TimeProvider timeProvider) : IRequestHandler<RegradeExamCommand, RegradeRunDto>
{
    private const int BatchSize = 50;
    private const int MaxConcurrencyRetries = 3;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<RegradeRunDto> Handle(RegradeExamCommand request, CancellationToken cancellationToken)
    {
        var actorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        // 1. Idempotency check: return prior run if the same IdempotencyKey was already executed.
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            var existingRun = await dbContext.RegradeRuns
                .AsNoTracking()
                .SingleOrDefaultAsync(r => r.IdempotencyKey == trimmedKey, cancellationToken);
            if (existingRun is not null)
            {
                return MapToDto(existingRun);
            }
        }

        var exam = await dbContext.Exams
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(exam.CreatedByTeacherId, currentUser);

        var question = await dbContext.Questions
            .IncludeSoftDeletedForTenant(tenantContext)
            .Include(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        var now = timeProvider.GetUtcNow();
        HashSet<Guid> targetCorrectOptionIds = [];

        // 2. If updating correct options on the question bank, preserve history with a new QuestionVersion.
        if (request.Action is RegradeAction.ChangeCorrectOptions or RegradeAction.AcceptMultipleOptions)
        {
            targetCorrectOptionIds = (request.NewCorrectOptionIds ?? []).ToHashSet();

            // Ensure prior version snapshot exists before mutating options.
            var hasPriorVersion = await dbContext.QuestionVersions
                .AnyAsync(v => v.QuestionId == question.Id && v.VersionNumber == question.CurrentVersion, cancellationToken);
            if (!hasPriorVersion)
            {
                dbContext.QuestionVersions.Add(QuestionVersion.CreateFromQuestion(question, question.CurrentVersion, actorId, now));
            }

            if (request.Action == RegradeAction.AcceptMultipleOptions)
            {
                // Merge existing correct options with newly accepted ones.
                foreach (var existingOpt in question.Options.Where(o => o.IsCorrect))
                {
                    targetCorrectOptionIds.Add(existingOpt.Id);
                }
            }

            question.ApplyRegradeCorrectOptions(targetCorrectOptionIds);
            question.IncrementVersion();
            dbContext.QuestionVersions.Add(QuestionVersion.CreateFromQuestion(question, question.CurrentVersion, actorId, now));
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        // 3. Find all finished attempts of this exam containing the target question.
        var affectedAttemptIds = await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(aq => aq.QuestionId == question.Id
                && dbContext.ExamAttempts.Any(a => a.Id == aq.AttemptId && a.ExamId == exam.Id && a.Status != AttemptStatus.InProgress))
            .Select(aq => aq.AttemptId)
            .Distinct()
            .OrderBy(id => id)
            .ToListAsync(cancellationToken);

        var deltas = new List<RegradeAttemptDeltaDto>();
        var totalProcessed = 0;

        // 4. Process in bounded batches of 50 with xmin optimistic concurrency retry.
        for (var offset = 0; offset < affectedAttemptIds.Count; offset += BatchSize)
        {
            var batchIds = affectedAttemptIds.Skip(offset).Take(BatchSize).ToList();
            var batchDeltas = await ProcessBatchWithRetryAsync(
                exam,
                question,
                request.Action,
                targetCorrectOptionIds,
                batchIds,
                now,
                cancellationToken);
            deltas.AddRange(batchDeltas);
            totalProcessed += batchIds.Count;
        }

        // 5. Persist RegradeRun audit record & notify students whose score changed.
        var summaryJson = JsonSerializer.Serialize(deltas.Take(100).ToList(), JsonOptions);
        var run = RegradeRun.Create(
            exam.Id,
            question.Id,
            request.Action,
            request.Reason,
            targetCorrectOptionIds.Count > 0 ? targetCorrectOptionIds : null,
            actorId,
            now,
            totalProcessed,
            deltas.Count,
            summaryJson,
            request.IdempotencyKey);

        dbContext.RegradeRuns.Add(run);

        var slug = tenantContext.CurrentTenantSlug ?? "default";
        foreach (var delta in deltas)
        {
            dbContext.Notifications.Add(Notification.Create(
                delta.StudentId,
                NotificationType.GradePublished,
                $"Điểm bài thi \"{exam.Title}\" đã được chấm lại",
                $"Điểm của bạn thay đổi từ {delta.OldScore:0.##} thành {delta.NewScore:0.##}. Lý do: {request.Reason.Trim()}",
                now,
                $"/t/{slug}/student/attempts/{delta.AttemptId}/result"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        if (tenantContext.CurrentTenantId.HasValue)
        {
            cache.InvalidateClosedExamStats(tenantContext.CurrentTenantId.Value, exam.Id);
        }

        return MapToDto(run);
    }

    private async Task<List<RegradeAttemptDeltaDto>> ProcessBatchWithRetryAsync(
        Exam exam,
        Question question,
        RegradeAction action,
        HashSet<Guid> targetCorrectOptionIds,
        List<Guid> batchIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        for (var attemptTry = 1; attemptTry <= MaxConcurrencyRetries; attemptTry++)
        {
            var deltas = new List<RegradeAttemptDeltaDto>();

            var attempts = await dbContext.ExamAttempts
                .Include(a => a.Answers)
                .Where(a => batchIds.Contains(a.Id))
                .ToListAsync(cancellationToken);

            var pointsByAttempt = await dbContext.AttemptQuestions
                .AsNoTracking()
                .Where(aq => batchIds.Contains(aq.AttemptId) && aq.QuestionId == question.Id)
                .ToDictionaryAsync(aq => aq.AttemptId, aq => aq.Points, cancellationToken);

            foreach (var attempt in attempts)
            {
                if (!pointsByAttempt.TryGetValue(attempt.Id, out var questionPoints))
                {
                    continue;
                }

                var oldScore = attempt.Score ?? 0m;
                var oldPassed = attempt.IsPassed ?? false;

                var answer = attempt.Answers.SingleOrDefault(a => a.QuestionId == question.Id);
                if (answer is null)
                {
                    answer = AttemptAnswer.Create(attempt.Id, question.Id, [], now);
                    dbContext.AttemptAnswers.Add(answer);
                }

                var oldEarned = answer.EarnedPoints ?? 0m;
                var (newEarned, newIsCorrect) = EvaluateAnswer(
                    question.Type,
                    questionPoints,
                    exam.WrongAnswerPenaltyRatio,
                    action,
                    targetCorrectOptionIds,
                    answer);

                answer.ApplyGrade(newEarned, newIsCorrect, requiresManualGrading: false);

                var newTotal = Math.Max(0m, oldScore - oldEarned + newEarned);
                attempt.RecalculateScore(newTotal, exam.PassScore);

                if (newTotal != oldScore || (attempt.IsPassed ?? false) != oldPassed)
                {
                    deltas.Add(new RegradeAttemptDeltaDto(
                        attempt.Id,
                        attempt.StudentId,
                        oldScore,
                        newTotal,
                        oldPassed,
                        attempt.IsPassed ?? false));
                }
            }

            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
                return deltas;
            }
            catch (DbUpdateConcurrencyException) when (attemptTry < MaxConcurrencyRetries)
            {
                dbContext.ClearChangeTracker();
            }
        }

        throw new ConflictException("Concurrent modification detected while regrading attempts. Please retry.", ErrorCodes.ConcurrencyConflict);
    }

    private static (decimal EarnedPoints, bool IsCorrect) EvaluateAnswer(
        QuestionType questionType,
        decimal questionPoints,
        decimal wrongPenaltyRatio,
        RegradeAction action,
        HashSet<Guid> targetCorrectOptionIds,
        AttemptAnswer answer)
    {
        if (action == RegradeAction.VoidQuestionAwardAll)
        {
            return (questionPoints, true);
        }

        var selected = answer.GetSelectedOptionIds().ToHashSet();
        if (selected.Count == 0)
        {
            return (0m, false);
        }

        if (action == RegradeAction.AcceptMultipleOptions && questionType is QuestionType.SingleChoice or QuestionType.TrueFalse)
        {
            // Any single selected option that is in the accepted set earns full credit.
            var isHit = selected.Count == 1 && targetCorrectOptionIds.Contains(selected.First());
            return isHit
                ? (questionPoints, true)
                : (-Math.Round(questionPoints * wrongPenaltyRatio, 2, MidpointRounding.AwayFromZero), false);
        }

        // Use standard ExamGrader so SingleChoice / MultipleChoice / TrueFalse rules stay 100% consistent.
        var gq = new GradableQuestion(answer.QuestionId, questionType, questionPoints, targetCorrectOptionIds);
        var result = ExamGrader.Grade(
            [gq],
            new Dictionary<Guid, SubmittedAnswerPayload>
            {
                [answer.QuestionId] = new(selected, answer.TextAnswer),
            },
            wrongPenaltyRatio);

        var qRes = result.PerQuestion[answer.QuestionId];
        return (qRes.EarnedPoints, qRes.IsCorrect);
    }

    internal static RegradeRunDto MapToDto(RegradeRun run)
    {
        IReadOnlyList<RegradeAttemptDeltaDto> deltas = string.IsNullOrWhiteSpace(run.SummaryJson)
            ? []
            : JsonSerializer.Deserialize<List<RegradeAttemptDeltaDto>>(run.SummaryJson, JsonOptions) ?? [];

        return new RegradeRunDto(
            run.Id,
            run.ExamId,
            run.QuestionId,
            run.Action,
            run.Reason,
            run.TriggeredByUserId,
            run.TriggeredAt,
            run.AffectedAttemptCount,
            run.ScoreChangedCount,
            run.IdempotencyKey,
            deltas);
    }
}

public sealed record GetExamRegradeRunsQuery(Guid ExamId) : IRequest<IReadOnlyList<RegradeRunDto>>;

internal sealed class GetExamRegradeRunsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetExamRegradeRunsQuery, IReadOnlyList<RegradeRunDto>>
{
    public async Task<IReadOnlyList<RegradeRunDto>> Handle(GetExamRegradeRunsQuery request, CancellationToken cancellationToken)
    {
        var runs = await dbContext.RegradeRuns
            .AsNoTracking()
            .Where(r => r.ExamId == request.ExamId)
            .OrderByDescending(r => r.TriggeredAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return runs.Select(RegradeExamCommandHandler.MapToDto).ToList();
    }
}
