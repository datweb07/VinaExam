using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Attempts;

/// <summary>
/// Starts a new attempt for the authenticated student, or resumes their existing <c>InProgress</c>
/// attempt (idempotent and safe against concurrent double-click races).
/// </summary>
public sealed record StartExamAttemptCommand(Guid ExamId, string? AccessCode = null) : IRequest<AttemptPaperDto>;

internal sealed class StartExamAttemptCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<StartExamAttemptCommand, AttemptPaperDto>
{
    public async Task<AttemptPaperDto> Handle(StartExamAttemptCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var exam = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.MatrixRules)
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        if (!exam.IsPublished)
        {
            throw new DomainException("This exam is not published yet.");
        }

        if (exam.StartsAt.HasValue && now < exam.StartsAt.Value)
        {
            throw new DomainException("This exam has not opened yet.");
        }

        if (exam.EndsAt.HasValue && now > exam.EndsAt.Value)
        {
            throw new DomainException("This exam window has closed.");
        }

        // Fast path: resume existing active attempt.
        var existingId = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status == AttemptStatus.InProgress)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (existingId.HasValue)
        {
            return await AttemptPaperLoader.LoadPaperAsync(dbContext, tenantContext, existingId.Value, studentId, now, cancellationToken);
        }

        // Enforce optional access code.
        if (!string.IsNullOrWhiteSpace(exam.AccessCode)
            && !string.Equals(exam.AccessCode, request.AccessCode?.Trim(), StringComparison.Ordinal))
        {
            throw new DomainException("Invalid or missing exam access code.");
        }

        // Enforce optional class assignment.
        if (exam.AssignedClassGroupId.HasValue)
        {
            var enrolled = await dbContext.Enrollments.AnyAsync(
                e => e.ClassGroupId == exam.AssignedClassGroupId.Value
                    && e.StudentId == studentId
                    && e.Status == Domain.Lms.EnrollmentStatus.Active,
                cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("This exam is restricted to students enrolled in the assigned class.");
            }
        }

        // Load optional per-student accommodation (extra minutes / extra attempts).
        var accommodation = await dbContext.ExamAccommodations
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == studentId, cancellationToken);

        // Enforce max attempts (0 = unlimited).
        if (exam.MaxAttempts > 0)
        {
            var allowedAttempts = exam.MaxAttempts + (accommodation?.ExtraAttempts ?? 0);
            var completedCount = await dbContext.ExamAttempts.CountAsync(
                a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status != AttemptStatus.InProgress,
                cancellationToken);
            if (completedCount >= allowedAttempts)
            {
                throw new DomainException($"You have reached the maximum number of attempts ({allowedAttempts}) for this exam.");
            }
        }

        // Generate a fresh seeded paper from the question bank using split query to avoid option duplication.
        var topicIds = exam.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var pool = await dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .AsSplitQuery()
            .Where(q => q.SubjectId == exam.SubjectId && topicIds.Contains(q.TopicId))
            .ToListAsync(cancellationToken);

        var seed = RandomNumberGenerator.GetInt32(1, int.MaxValue);
        var paper = ExamPaperGenerator.Generate(
            exam.MatrixRules.ToList(),
            pool,
            seed,
            exam.ShuffleQuestions,
            exam.ShuffleOptions);

        var effectiveDuration = exam.DurationMinutes + (accommodation?.ExtraMinutes ?? 0);
        var attempt = ExamAttempt.Start(exam.Id, studentId, paper, now, effectiveDuration);
        dbContext.ExamAttempts.Add(attempt);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Race condition: two concurrent start requests hit the unique index on (ExamId, StudentId, ActiveSlot).
            // Clear failed tracked entities and return the winning InProgress attempt.
            dbContext.ClearChangeTracker();
            var racedAttemptId = await dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status == AttemptStatus.InProgress)
                .Select(a => (Guid?)a.Id)
                .SingleOrDefaultAsync(cancellationToken);

            if (racedAttemptId.HasValue)
            {
                return await AttemptPaperLoader.LoadPaperAsync(dbContext, tenantContext, racedAttemptId.Value, studentId, now, cancellationToken);
            }

            throw;
        }

        // Bulk increment usage counters in a single SQL UPDATE (no entity tracking or N UPDATE statements).
        var usedQuestionIds = paper.Questions.Select(q => q.QuestionId).Distinct().ToList();
        if (usedQuestionIds.Count > 0)
        {
            await dbContext.Questions
                .Where(q => usedQuestionIds.Contains(q.Id))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(q => q.UsageCount, q => q.UsageCount + 1),
                    cancellationToken);
        }

        // Build paper response directly from in-memory pool instead of re-querying the DB.
        return BuildFreshPaperDto(attempt, exam.Title, pool, now);
    }

    private static AttemptPaperDto BuildFreshPaperDto(
        ExamAttempt attempt,
        string examTitle,
        IReadOnlyList<Question> pool,
        DateTimeOffset now)
    {
        var poolById = pool.ToDictionary(q => q.Id);
        var questionViews = attempt.Questions
            .OrderBy(aq => aq.DisplayOrder)
            .Select(aq =>
            {
                var q = poolById[aq.QuestionId];
                var optionsById = q.Options.ToDictionary(o => o.Id);
                var orderedIds = aq.GetOrderedOptionIds();
                var options = orderedIds
                    .Where(optionsById.ContainsKey)
                    .Select((optId, idx) => new AttemptOptionViewDto(optId, optionsById[optId].Content, idx + 1))
                    .ToList();

                return new AttemptQuestionViewDto(
                    aq.QuestionId,
                    aq.DisplayOrder,
                    aq.Points,
                    q.Type,
                    q.Content,
                    q.ImageUrl,
                    options,
                    [],
                    TextAnswer: null);
            })
            .ToList();

        return new AttemptPaperDto(
            attempt.Id,
            attempt.ExamId,
            examTitle,
            attempt.Status,
            attempt.StartedAt,
            attempt.ExpiresAt,
            now,
            attempt.GetRemainingSeconds(now),
            attempt.MaxScore,
            questionViews);
    }
}

public sealed record GetActiveAttemptQuery(Guid AttemptId) : IRequest<AttemptPaperDto>;

internal sealed class GetActiveAttemptQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetActiveAttemptQuery, AttemptPaperDto>
{
    public async Task<AttemptPaperDto> Handle(GetActiveAttemptQuery request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        return await AttemptPaperLoader.LoadPaperAsync(
            dbContext,
            tenantContext,
            request.AttemptId,
            studentId,
            timeProvider.GetUtcNow(),
            cancellationToken);
    }
}

internal static class AttemptPaperLoader
{
    /// <summary>
    /// Loads an active exam paper via targeted split queries instead of a 3-collection Cartesian JOIN,
    /// preserving soft-deleted questions if an instructor archives a question mid-exam.
    /// </summary>
    public static async Task<AttemptPaperDto> LoadPaperAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        Guid attemptId,
        Guid studentId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var attempt = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken)
            ?? throw NotFoundException.For<ExamAttempt>(attemptId);

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        var attemptQuestions = await dbContext.AttemptQuestions
            .AsNoTracking()
            .Where(aq => aq.AttemptId == attemptId)
            .OrderBy(aq => aq.DisplayOrder)
            .ToListAsync(cancellationToken);

        var questionIds = attemptQuestions.Select(aq => aq.QuestionId).Distinct().ToList();
        var questionsById = questionIds.Count == 0
            ? new Dictionary<Guid, Question>()
            : await dbContext.Questions
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Include(q => q.Options)
                .AsSplitQuery()
                .Where(q => questionIds.Contains(q.Id))
                .ToDictionaryAsync(q => q.Id, cancellationToken);

        var answersByQuestion = await dbContext.AttemptAnswers
            .AsNoTracking()
            .Where(a => a.AttemptId == attemptId)
            .ToDictionaryAsync(a => a.QuestionId, cancellationToken);

        var questionViews = attemptQuestions
            .Select(aq =>
            {
                questionsById.TryGetValue(aq.QuestionId, out var question);
                var optionsById = question?.Options.ToDictionary(o => o.Id) ?? new Dictionary<Guid, QuestionOption>();
                var orderedIds = aq.GetOrderedOptionIds();
                var options = orderedIds
                    .Where(optionsById.ContainsKey)
                    .Select((optId, idx) => new AttemptOptionViewDto(optId, optionsById[optId].Content, idx + 1))
                    .ToList();

                answersByQuestion.TryGetValue(aq.QuestionId, out var existingAns);
                var selected = existingAns?.GetSelectedOptionIds() ?? [];

                return new AttemptQuestionViewDto(
                    aq.QuestionId,
                    aq.DisplayOrder,
                    aq.Points,
                    question?.Type ?? QuestionType.SingleChoice,
                    question?.Content ?? string.Empty,
                    question?.ImageUrl,
                    options,
                    selected,
                    existingAns?.TextAnswer);
            })
            .ToList();

        return new AttemptPaperDto(
            attempt.Id,
            attempt.ExamId,
            attempt.Exam.Title,
            attempt.Status,
            attempt.StartedAt,
            attempt.ExpiresAt,
            now,
            attempt.GetRemainingSeconds(now),
            attempt.MaxScore,
            questionViews);
    }
}
