using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Application.Features.Exams;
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
            .Include(e => e.Sections)
            .Include(e => e.FixedQuestions)
            .AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        if (!exam.IsPublished)
        {
            throw new DomainException("This exam is not published yet.");
        }

        if (exam.IsArchived)
        {
            throw new DomainException("This exam has been archived and is no longer accepting new attempts.");
        }

        if (exam.StartsAt.HasValue && now < exam.StartsAt.Value)
        {
            throw new DomainException("This exam has not opened yet.");
        }

        if (exam.EndsAt.HasValue && now > exam.EndsAt.Value)
        {
            throw new DomainException("This exam window has closed.");
        }

        // Fast path: resume existing active attempt (resuming is always allowed before EndsAt even after late-entry cutoff).
        var existingId = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status == AttemptStatus.InProgress)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (existingId.HasValue)
        {
            return await AttemptPaperLoader.LoadPaperAsync(dbContext, tenantContext, existingId.Value, studentId, now, cancellationToken);
        }

        // Enforce late-entry cutoff for NEW attempts.
        if (exam.IsLateEntryClosed(now))
        {
            throw new DomainException(
                $"Late entry window closed ({exam.LateEntryMinutes} minutes after exam start).",
                ErrorCodes.ExamLateEntryClosed);
        }

        // Enforce optional access code.
        if (!string.IsNullOrWhiteSpace(exam.AccessCode)
            && !string.Equals(exam.AccessCode, request.AccessCode?.Trim(), StringComparison.Ordinal))
        {
            throw new DomainException("Invalid or missing exam access code.");
        }

        // Enforce multi-class / per-student assignments (backward compatible with legacy AssignedClassGroupId).
        var examAssignments = await dbContext.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id)
            .Select(a => new { a.ClassGroupId, a.StudentId })
            .ToListAsync(cancellationToken);

        if (exam.AssignedClassGroupId.HasValue || examAssignments.Count > 0)
        {
            var directlyAssigned = examAssignments.Any(a => a.StudentId == studentId);
            if (!directlyAssigned)
            {
                var allowedClassIds = examAssignments
                    .Where(a => a.ClassGroupId.HasValue)
                    .Select(a => a.ClassGroupId!.Value)
                    .Concat(exam.AssignedClassGroupId.HasValue ? [exam.AssignedClassGroupId.Value] : [])
                    .Distinct()
                    .ToList();

                var enrolled = allowedClassIds.Count > 0 && await dbContext.Enrollments.AnyAsync(
                    e => allowedClassIds.Contains(e.ClassGroupId)
                        && e.StudentId == studentId
                        && e.Status == Domain.Lms.EnrollmentStatus.Active,
                    cancellationToken);

                if (!enrolled)
                {
                    throw new ForbiddenException("This exam is restricted to assigned classes or students.");
                }

                var myClassIds = await dbContext.Enrollments.AsNoTracking()
                    .Where(e => allowedClassIds.Contains(e.ClassGroupId)
                        && e.StudentId == studentId
                        && e.Status == Domain.Lms.EnrollmentStatus.Active)
                    .Select(e => e.ClassGroupId)
                    .ToListAsync(cancellationToken);
                if (!await dbContext.Exams.VisibleToStudent(dbContext, studentId, myClassIds, now).AnyAsync(e => e.Id == exam.Id, cancellationToken))
                {
                    // Same answer as a missing exam: the teacher hid it on the course page.
                    throw NotFoundException.For<Exam>(request.ExamId);
                }

                await LearnerContentLocks.EnsureUnlockedAsync(
                    dbContext, studentId, myClassIds, Domain.Lms.ContentItemType.Exam, exam.Id, now, cancellationToken);
            }
        }

        // Load optional per-student accommodation (extra minutes / extra attempts).
        var accommodation = await dbContext.ExamAccommodations
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.ExamId == exam.Id && a.StudentId == studentId, cancellationToken);

        // Enforce max attempts (0 = unlimited) and retake cooldown.
        var finishedAttempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == exam.Id && a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .Select(a => a.SubmittedAt)
            .ToListAsync(cancellationToken);

        if (exam.MaxAttempts > 0)
        {
            var allowedAttempts = exam.MaxAttempts + (accommodation?.ExtraAttempts ?? 0);
            if (finishedAttempts.Count >= allowedAttempts)
            {
                throw new DomainException($"You have reached the maximum number of attempts ({allowedAttempts}) for this exam.");
            }
        }

        if (exam.CooldownMinutes > 0 && finishedAttempts.Count > 0)
        {
            var lastSubmittedAt = finishedAttempts.Where(t => t.HasValue).Select(t => t!.Value).DefaultIfEmpty().Max();
            if (lastSubmittedAt != default)
            {
                var nextAllowedAt = lastSubmittedAt.AddMinutes(exam.CooldownMinutes);
                if (now < nextAllowedAt)
                {
                    var waitMinutes = (int)Math.Ceiling((nextAllowedAt - now).TotalMinutes);
                    throw new DomainException(
                        $"Retake cooldown active. Please wait {waitMinutes} more minute(s) before starting a new attempt.",
                        ErrorCodes.ExamRetakeCooldown);
                }
            }
        }

        // Generate a fresh seeded paper from APPROVED questions using split query to avoid option duplication.
        var pool = await ExamPool.LoadAsync(dbContext, exam, cancellationToken);

        var seed = RandomNumberGenerator.GetInt32(1, int.MaxValue);
        var paper = ExamPool.Generate(exam, pool, seed);

        // Pin immutable QuestionVersion snapshots for every selected question (lazy-create v1 for legacy questions).
        var selectedQuestionIds = paper.Questions.Select(q => q.QuestionId).Distinct().ToList();
        var existingVersions = await dbContext.QuestionVersions
            .AsNoTracking()
            .Where(v => selectedQuestionIds.Contains(v.QuestionId))
            .Select(v => new { v.Id, v.QuestionId, v.VersionNumber })
            .ToListAsync(cancellationToken);

        var versionIdByKey = existingVersions.ToDictionary(v => (v.QuestionId, v.VersionNumber), v => v.Id);
        var poolById = pool.ToDictionary(q => q.Id);
        var pinnedVersionIds = new Dictionary<Guid, Guid>(selectedQuestionIds.Count);
        var createdLegacySnapshots = false;

        foreach (var qid in selectedQuestionIds)
        {
            var q = poolById[qid];
            if (versionIdByKey.TryGetValue((qid, q.CurrentVersion), out var vid))
            {
                pinnedVersionIds[qid] = vid;
            }
            else
            {
                var snap = QuestionVersion.CreateFromQuestion(q, q.CurrentVersion, q.CreatedByTeacherId, q.CreatedAt == default ? now : q.CreatedAt);
                dbContext.QuestionVersions.Add(snap);
                createdLegacySnapshots = true;
                pinnedVersionIds[qid] = snap.Id;
            }
        }

        if (createdLegacySnapshots)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            // Re-read generated IDs for newly inserted snapshots.
            var refreshed = await dbContext.QuestionVersions
                .AsNoTracking()
                .Where(v => selectedQuestionIds.Contains(v.QuestionId))
                .Select(v => new { v.Id, v.QuestionId, v.VersionNumber })
                .ToListAsync(cancellationToken);
            foreach (var qid in selectedQuestionIds)
            {
                var q = poolById[qid];
                var match = refreshed.FirstOrDefault(v => v.QuestionId == qid && v.VersionNumber == q.CurrentVersion);
                if (match is not null)
                {
                    pinnedVersionIds[qid] = match.Id;
                }
            }
        }

        var effectiveDuration = exam.DurationMinutes + (accommodation?.ExtraMinutes ?? 0);
        var effectiveExpiresAt = exam.CalculateEffectiveExpiresAt(now, effectiveDuration);
        var attempt = ExamAttempt.Start(exam.Id, studentId, paper, now, effectiveDuration, effectiveExpiresAt, pinnedVersionIds);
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
        var passageIds = pool.Where(q => q.PassageId.HasValue).Select(q => q.PassageId!.Value).Distinct().ToList();
        var passagesById = passageIds.Count == 0
            ? new Dictionary<Guid, AttemptPassageViewDto>()
            : await dbContext.QuestionPassages
                .AsNoTracking()
                .Where(p => passageIds.Contains(p.Id))
                .ToDictionaryAsync(
                    p => p.Id,
                    p => new AttemptPassageViewDto(p.Id, p.Title, p.Content, p.AudioUrl, p.ImageUrl),
                    cancellationToken);

        return BuildFreshPaperDto(attempt, exam, pool, passagesById, now);
    }

    private static AttemptPaperDto BuildFreshPaperDto(
        ExamAttempt attempt,
        Exam exam,
        IReadOnlyList<Question> pool,
        Dictionary<Guid, AttemptPassageViewDto> passagesById,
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
                var rawOptions = orderedIds
                    .Where(optionsById.ContainsKey)
                    .Select((optId, idx) => new AttemptOptionViewDto(optId, optionsById[optId].Content, idx + 1))
                    .ToList();

                var passage = q.PassageId.HasValue && passagesById.TryGetValue(q.PassageId.Value, out var pDto)
                    ? pDto
                    : null;

                return AttemptPaperLoader.BuildSafeQuestionView(
                    attempt.Id,
                    aq.QuestionId,
                    aq.DisplayOrder,
                    aq.Points,
                    q.Type,
                    q.Content,
                    q.ImageUrl,
                    rawOptions,
                    [],
                    textAnswer: null,
                    passage) with { SectionOrder = aq.SectionOrder };
            })
            .ToList();

        return new AttemptPaperDto(
            attempt.Id,
            attempt.ExamId,
            exam.Title,
            attempt.Status,
            attempt.StartedAt,
            attempt.ExpiresAt,
            now,
            attempt.GetRemainingSeconds(now),
            attempt.MaxScore,
            questionViews,
            exam.Sections.OrderBy(s => s.DisplayOrder).Select(s => new ExamSectionDto(s.DisplayOrder, s.Title, s.Instructions)).ToList());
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

        var answersByQuestion = await dbContext.AttemptAnswers
            .AsNoTracking()
            .Where(a => a.AttemptId == attemptId)
            .ToDictionaryAsync(a => a.QuestionId, cancellationToken);

        // Load passage links for all questions in this attempt (single targeted query, 0 N+1).
        var allAttemptQuestionIds = attemptQuestions.Select(aq => aq.QuestionId).Distinct().ToList();
        var passageIdByQuestion = allAttemptQuestionIds.Count == 0
            ? new Dictionary<Guid, Guid>()
            : await dbContext.Questions
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(q => allAttemptQuestionIds.Contains(q.Id) && q.PassageId != null)
                .ToDictionaryAsync(q => q.Id, q => q.PassageId!.Value, cancellationToken);

        var distinctPassageIds = passageIdByQuestion.Values.Distinct().ToList();
        var passagesById = distinctPassageIds.Count == 0
            ? new Dictionary<Guid, AttemptPassageViewDto>()
            : await dbContext.QuestionPassages
                .AsNoTracking()
                .Where(p => distinctPassageIds.Contains(p.Id))
                .ToDictionaryAsync(
                    p => p.Id,
                    p => new AttemptPassageViewDto(p.Id, p.Title, p.Content, p.AudioUrl, p.ImageUrl),
                    cancellationToken);

        var questionViews = attemptQuestions
            .Select(aq =>
            {
                answersByQuestion.TryGetValue(aq.QuestionId, out var existingAns);
                var selected = existingAns?.GetSelectedOptionIds() ?? [];
                var orderedIds = aq.GetOrderedOptionIds();
                var passage = passageIdByQuestion.TryGetValue(aq.QuestionId, out var pid)
                    && passagesById.TryGetValue(pid, out var pDto)
                    ? pDto
                    : null;

                if (aq.QuestionVersionId.HasValue && versionsById.TryGetValue(aq.QuestionVersionId.Value, out var version))
                {
                    var optById = version.GetOptions().ToDictionary(o => o.OptionId);
                    var rawOptions = orderedIds
                        .Where(optById.ContainsKey)
                        .Select((optId, idx) => new AttemptOptionViewDto(optId, optById[optId].Content, idx + 1))
                        .ToList();

                    return BuildSafeQuestionView(
                        attempt.Id,
                        aq.QuestionId,
                        aq.DisplayOrder,
                        aq.Points,
                        version.Type,
                        version.Content,
                        version.ImageUrl,
                        rawOptions,
                        selected,
                        existingAns?.TextAnswer,
                        passage) with { SectionOrder = aq.SectionOrder };
                }

                questionsById.TryGetValue(aq.QuestionId, out var question);
                var optionsById = question?.Options.ToDictionary(o => o.Id) ?? new Dictionary<Guid, QuestionOption>();
                var fallbackOptions = orderedIds
                    .Where(optionsById.ContainsKey)
                    .Select((optId, idx) => new AttemptOptionViewDto(optId, optionsById[optId].Content, idx + 1))
                    .ToList();

                return BuildSafeQuestionView(
                    attempt.Id,
                    aq.QuestionId,
                    aq.DisplayOrder,
                    aq.Points,
                    question?.Type ?? QuestionType.SingleChoice,
                    question?.Content ?? string.Empty,
                    question?.ImageUrl,
                    fallbackOptions,
                    selected,
                    existingAns?.TextAnswer,
                    passage) with { SectionOrder = aq.SectionOrder };
            })
            .ToList();

        var sections = attemptQuestions.TrueForAll(q => q.SectionOrder is null)
            ? []
            : await dbContext.ExamSections.AsNoTracking()
                .Where(s => s.ExamId == attempt.ExamId).OrderBy(s => s.DisplayOrder)
                .Select(s => new ExamSectionDto(s.DisplayOrder, s.Title, s.Instructions))
                .ToListAsync(cancellationToken);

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
            questionViews,
            sections);
    }

    /// <summary>
    /// Builds a student-safe question view that never leaks answer keys for FillInTheBlank, Matching, or Ordering.
    /// </summary>
    internal static AttemptQuestionViewDto BuildSafeQuestionView(
        Guid attemptId,
        Guid questionId,
        int order,
        decimal points,
        QuestionType type,
        string content,
        string? imageUrl,
        IReadOnlyList<AttemptOptionViewDto> rawOptions,
        IReadOnlyList<Guid> selectedOptionIds,
        string? textAnswer,
        AttemptPassageViewDto? passage)
    {
        var seed = HashCode.Combine(attemptId, questionId);

        if (type is QuestionType.FillInTheBlank or QuestionType.Essay)
        {
            return new AttemptQuestionViewDto(
                questionId,
                order,
                points,
                type,
                content,
                imageUrl,
                [],
                selectedOptionIds,
                textAnswer,
                passage);
        }

        if (type == QuestionType.Matching)
        {
            var lefts = new List<string>();
            var rights = new List<string>();
            foreach (var opt in rawOptions)
            {
                var sep = opt.Content.IndexOf("=>", StringComparison.Ordinal);
                if (sep > 0)
                {
                    lefts.Add(opt.Content[..sep].Trim());
                    rights.Add(opt.Content[(sep + 2)..].Trim());
                }
            }

            var shuffledRights = DeterministicShuffle(rights, seed);
            return new AttemptQuestionViewDto(
                questionId,
                order,
                points,
                type,
                content,
                imageUrl,
                [],
                selectedOptionIds,
                textAnswer,
                passage,
                MatchingLeftItems: lefts,
                MatchingRightItems: shuffledRights);
        }

        if (type == QuestionType.Ordering)
        {
            var items = rawOptions.Select(o => o.Content.Trim()).Where(s => s.Length > 0).ToList();
            var shuffledItems = DeterministicShuffle(items, seed);
            return new AttemptQuestionViewDto(
                questionId,
                order,
                points,
                type,
                content,
                imageUrl,
                [],
                selectedOptionIds,
                textAnswer,
                passage,
                OrderingItems: shuffledItems);
        }

        return new AttemptQuestionViewDto(
            questionId,
            order,
            points,
            type,
            content,
            imageUrl,
            rawOptions,
            selectedOptionIds,
            textAnswer,
            passage);
    }

    private static List<string> DeterministicShuffle(List<string> source, int seed)
    {
        var copy = new List<string>(source);
        var rng = new Random(seed);
        for (var i = copy.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }

        // If the shuffle happened to produce the exact original order (and count > 1), rotate by 1.
        if (copy.Count > 1 && copy.SequenceEqual(source))
        {
            var first = copy[0];
            copy.RemoveAt(0);
            copy.Add(first);
        }

        return copy;
    }
}
