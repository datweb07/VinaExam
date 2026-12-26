using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Attempts;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Practice;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Practice;

// ---------------------------------------------------------------------------
// DTOs
// ---------------------------------------------------------------------------

public sealed record StartPracticeSessionCommand(
    Guid? SubjectId = null,
    Guid? TopicId = null,
    Difficulty? Difficulty = null,
    int QuestionCount = 10,
    PracticeMode Mode = PracticeMode.Study,
    int? DurationMinutes = null,
    bool MistakesOnly = false) : IRequest<PracticeSessionPaperDto>;

public sealed record PracticeSessionPaperDto(
    Guid SessionId,
    PracticeMode Mode,
    PracticeSessionStatus Status,
    int? DurationMinutes,
    DateTimeOffset StartedAt,
    int TotalQuestions,
    IReadOnlyList<AttemptQuestionViewDto> Questions);

public sealed record SubmitPracticeAnswerCommand(
    Guid SessionId,
    Guid QuestionId,
    IReadOnlyList<Guid>? SelectedOptionIds = null,
    string? TextAnswer = null) : IRequest<PracticeAnswerFeedbackDto>;

public sealed record PracticeAnswerFeedbackDto(
    Guid QuestionId,
    bool IsCorrect,
    IReadOnlyList<Guid> CorrectOptionIds,
    string? Explanation,
    int AnsweredCount,
    int CorrectCount);

public sealed record PracticeAnswerItemInput(
    Guid QuestionId,
    IReadOnlyList<Guid>? SelectedOptionIds = null,
    string? TextAnswer = null);

public sealed record CompletePracticeSessionCommand(
    Guid SessionId,
    IReadOnlyList<PracticeAnswerItemInput> Answers) : IRequest<PracticeSessionResultDto>;

public sealed record PracticeTopicBreakdownDto(
    Guid TopicId,
    string TopicName,
    int Total,
    int Correct,
    decimal AccuracyPercent);

public sealed record PracticeQuestionReviewDto(
    Guid QuestionId,
    int Order,
    string Content,
    QuestionType Type,
    string TopicName,
    bool IsCorrect,
    IReadOnlyList<Guid> SelectedOptionIds,
    IReadOnlyList<Guid> CorrectOptionIds,
    string? Explanation);

public sealed record PracticeSessionResultDto(
    Guid SessionId,
    PracticeMode Mode,
    int TotalQuestions,
    int AnsweredCount,
    int CorrectCount,
    decimal AccuracyPercent,
    DateTimeOffset CompletedAt,
    IReadOnlyList<PracticeTopicBreakdownDto> ByTopic,
    IReadOnlyList<PracticeQuestionReviewDto> Questions);

public sealed record PracticeSessionSummaryDto(
    Guid SessionId,
    PracticeMode Mode,
    PracticeSessionStatus Status,
    int TotalQuestions,
    int AnsweredCount,
    int CorrectCount,
    decimal AccuracyPercent,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt);

public sealed record StudentPracticeHistoryDto(
    int TotalSessions,
    int TotalQuestionsPracticed,
    int SessionsThisWeek,
    int CurrentStreakDays,
    IReadOnlyList<PracticeSessionSummaryDto> RecentSessions);

public sealed record StudentMistakeItemDto(
    Guid QuestionId,
    Guid SubjectId,
    string SubjectName,
    Guid TopicId,
    string TopicName,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? Explanation,
    int WrongCount,
    DateTimeOffset LastWrongAt,
    string? PersonalNote,
    bool IsMastered,
    int ReviewStage,
    DateTimeOffset? NextReviewAt,
    bool IsDueForReview);

public sealed record UpdateMistakeNoteCommand(
    Guid QuestionId,
    string? PersonalNote,
    bool IsMastered) : IRequest<StudentMistakeItemDto>;

// ---------------------------------------------------------------------------
// Safe Question Pool Helper (ADR-050: Never leaks upcoming/active exam items)
// ---------------------------------------------------------------------------

internal static class PracticePoolSafetyHelper
{
    /// <summary>
    /// Returns true if a question is strictly safe to serve in practice mode:
    /// approved, marked practice-eligible, not locked by any active/upcoming exam matrix rule
    /// or active exam attempt.
    /// </summary>
    public static bool IsSafeForPractice(
        Question question,
        IReadOnlySet<(Guid TopicId, Difficulty Difficulty)> lockedTopicDifficulties,
        IReadOnlySet<Guid> lockedQuestionIds) =>
        question.ApprovalStatus == QuestionApprovalStatus.Approved
        && question.IsPracticeEligible
        && !lockedQuestionIds.Contains(question.Id)
        && !lockedTopicDifficulties.Contains((question.TopicId, question.Difficulty));

    public static async Task<(HashSet<(Guid TopicId, Difficulty Difficulty)> LockedPairs, HashSet<Guid> LockedQuestionIds)>
        LoadExamLocksAsync(IAppDbContext dbContext, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Any published, non-archived, non-template exam that has not closed yet (upcoming or currently open).
        var activeOrUpcomingExamIds = await dbContext.Exams
            .AsNoTracking()
            .Where(e =>
                e.IsPublished
                && !e.IsArchived
                && !e.IsTemplate
                && (e.EndsAt == null || e.EndsAt > now))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken);

        if (activeOrUpcomingExamIds.Count == 0)
        {
            return ([], []);
        }

        var lockedPairs = (await dbContext.ExamMatrixRules
            .AsNoTracking()
            .Where(r => activeOrUpcomingExamIds.Contains(r.ExamId))
            .Select(r => new { r.TopicId, r.Difficulty })
            .ToListAsync(cancellationToken))
            .Select(x => (x.TopicId, x.Difficulty))
            .ToHashSet();

        var lockedQuestionIds = (await (
            from aq in dbContext.AttemptQuestions.AsNoTracking()
            join att in dbContext.ExamAttempts.AsNoTracking() on aq.AttemptId equals att.Id
            where activeOrUpcomingExamIds.Contains(att.ExamId)
            select aq.QuestionId)
            .Distinct()
            .ToListAsync(cancellationToken))
            .ToHashSet();

        lockedQuestionIds.UnionWith(await dbContext.ExamFixedQuestions.AsNoTracking()
            .Where(q => activeOrUpcomingExamIds.Contains(q.ExamId))
            .Select(q => q.QuestionId)
            .ToListAsync(cancellationToken));

        return (lockedPairs, lockedQuestionIds);
    }

    public static GradableQuestion ToGradable(Question q)
    {
        var correctIds = q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
        IReadOnlyList<string>? accepted = q.Type == QuestionType.FillInTheBlank
            ? q.Options.Select(o => o.Content).ToList()
            : null;
        IReadOnlyList<string>? expectedSeq = q.Type is QuestionType.Matching or QuestionType.Ordering
            ? q.Options.OrderBy(o => o.DisplayOrder).Select(o => o.Content).ToList()
            : null;

        return new GradableQuestion(
            q.Id,
            q.Type,
            1m,
            correctIds,
            AcceptedAnswers: accepted,
            ExpectedSequence: expectedSeq);
    }
}

// ---------------------------------------------------------------------------
// 1. Start Practice Session
// ---------------------------------------------------------------------------

internal sealed class StartPracticeSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<StartPracticeSessionCommand, PracticeSessionPaperDto>
{
    public async Task<PracticeSessionPaperDto> Handle(
        StartPracticeSessionCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var count = Math.Clamp(request.QuestionCount, 1, 30);

        List<Question> selectedQuestions;

        if (request.MistakesOnly)
        {
            var mistakeIds = await dbContext.StudentMistakeNotes
                .AsNoTracking()
                .Where(m => m.StudentId == studentId && !m.IsMastered)
                .OrderBy(m => m.NextReviewAt ?? m.LastWrongAt)
                .Select(m => m.QuestionId)
                .Take(count * 2)
                .ToListAsync(cancellationToken);

            var query = dbContext.Questions
                .AsNoTracking()
                .Include(q => q.Options)
                .Where(q => mistakeIds.Contains(q.Id));

            if (request.SubjectId.HasValue)
            {
                query = query.Where(q => q.SubjectId == request.SubjectId.Value);
            }

            if (request.TopicId.HasValue)
            {
                query = query.Where(q => q.TopicId == request.TopicId.Value);
            }

            selectedQuestions = await query.Take(count).ToListAsync(cancellationToken);
        }
        else
        {
            var (lockedPairs, lockedQuestionIds) = await PracticePoolSafetyHelper.LoadExamLocksAsync(
                dbContext,
                now,
                cancellationToken);

            var poolQuery = dbContext.Questions
                .AsNoTracking()
                .Include(q => q.Options)
                .Where(q =>
                    q.ApprovalStatus == QuestionApprovalStatus.Approved
                    && q.IsPracticeEligible
                    && q.Type != QuestionType.Essay);

            if (request.SubjectId.HasValue)
            {
                poolQuery = poolQuery.Where(q => q.SubjectId == request.SubjectId.Value);
            }

            if (request.TopicId.HasValue)
            {
                poolQuery = poolQuery.Where(q => q.TopicId == request.TopicId.Value);
            }

            if (request.Difficulty.HasValue)
            {
                poolQuery = poolQuery.Where(q => q.Difficulty == request.Difficulty.Value);
            }

            var candidates = await poolQuery
                .OrderBy(_ => Guid.NewGuid())
                .Take(count * 4)
                .ToListAsync(cancellationToken);

            selectedQuestions = candidates
                .Where(q => PracticePoolSafetyHelper.IsSafeForPractice(q, lockedPairs, lockedQuestionIds))
                .Take(count)
                .ToList();
        }

        if (selectedQuestions.Count == 0)
        {
            throw new DomainException("No practice-eligible questions are currently available for the selected filters.");
        }

        var questionIdsJson = JsonSerializer.Serialize(selectedQuestions.Select(q => q.Id).ToList());
        var session = PracticeSession.Start(
            studentId,
            request.SubjectId,
            request.TopicId,
            request.Difficulty,
            request.Mode,
            request.DurationMinutes,
            selectedQuestions.Count,
            questionIdsJson,
            now);

        dbContext.PracticeSessions.Add(session);
        await dbContext.SaveChangesAsync(cancellationToken);

        var passageIds = selectedQuestions.Where(q => q.PassageId.HasValue).Select(q => q.PassageId!.Value).Distinct().ToList();
        var passagesById = passageIds.Count == 0
            ? new Dictionary<Guid, AttemptPassageViewDto>()
            : await dbContext.QuestionPassages
                .AsNoTracking()
                .Where(p => passageIds.Contains(p.Id))
                .ToDictionaryAsync(
                    p => p.Id,
                    p => new AttemptPassageViewDto(p.Id, p.Title, p.Content, p.AudioUrl, p.ImageUrl),
                    cancellationToken);

        var questionViews = selectedQuestions
            .Select((q, idx) =>
            {
                var rawOptions = q.Options
                    .OrderBy(o => o.DisplayOrder)
                    .Select((o, oi) => new AttemptOptionViewDto(o.Id, o.Content, oi + 1))
                    .ToList();
                var passage = q.PassageId.HasValue && passagesById.TryGetValue(q.PassageId.Value, out var pDto)
                    ? pDto
                    : null;

                return AttemptPaperLoader.BuildSafeQuestionView(
                    session.Id,
                    q.Id,
                    idx + 1,
                    1m,
                    q.Type,
                    q.Content,
                    q.ImageUrl,
                    rawOptions,
                    [],
                    null,
                    passage);
            })
            .ToList();

        return new PracticeSessionPaperDto(
            session.Id,
            session.Mode,
            session.Status,
            session.DurationMinutes,
            session.StartedAt,
            session.TotalQuestions,
            questionViews);
    }
}

// ---------------------------------------------------------------------------
// 2. Submit Single Answer (Study Mode Immediate Feedback)
// ---------------------------------------------------------------------------

internal sealed class SubmitPracticeAnswerCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<SubmitPracticeAnswerCommand, PracticeAnswerFeedbackDto>
{
    public async Task<PracticeAnswerFeedbackDto> Handle(
        SubmitPracticeAnswerCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var session = await dbContext.PracticeSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId && s.StudentId == studentId, cancellationToken)
            ?? throw NotFoundException.For<PracticeSession>(request.SessionId);

        if (session.Mode != PracticeMode.Study)
        {
            throw new DomainException("Immediate answer feedback is only available in Study mode.");
        }

        var sessionQuestionIds = JsonSerializer.Deserialize<List<Guid>>(session.QuestionIdsJson) ?? [];
        if (!sessionQuestionIds.Contains(request.QuestionId))
        {
            throw new NotFoundException($"Question '{request.QuestionId}' is not part of this practice session.");
        }

        var question = await dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId, cancellationToken)
            ?? throw NotFoundException.For<Question>(request.QuestionId);

        var gradable = PracticePoolSafetyHelper.ToGradable(question);
        var payload = new SubmittedAnswerPayload(
            request.SelectedOptionIds is null ? null : request.SelectedOptionIds.ToHashSet(),
            request.TextAnswer);
        var grade = ExamGrader.Grade(
            [gradable],
            new Dictionary<Guid, SubmittedAnswerPayload> { [question.Id] = payload },
            wrongPenaltyRatio: 0m);
        var isCorrect = grade.PerQuestion[question.Id].IsCorrect;

        var now = timeProvider.GetUtcNow();
        var answersMap = JsonSerializer.Deserialize<Dictionary<Guid, PracticeAnswerRecord>>(session.AnswersJson)
            ?? new Dictionary<Guid, PracticeAnswerRecord>();
        answersMap[question.Id] = new PracticeAnswerRecord(
            request.SelectedOptionIds?.ToList() ?? [],
            request.TextAnswer,
            isCorrect);

        session.UpdateProgress(
            answersMap.Count,
            answersMap.Values.Count(a => a.IsCorrect),
            JsonSerializer.Serialize(answersMap));

        // Update StudentMistakeNote
        var mistake = await dbContext.StudentMistakeNotes
            .SingleOrDefaultAsync(m => m.StudentId == studentId && m.QuestionId == question.Id, cancellationToken);

        if (!isCorrect)
        {
            if (mistake is null)
            {
                dbContext.StudentMistakeNotes.Add(StudentMistakeNote.Create(studentId, question.Id, now));
            }
            else
            {
                mistake.RecordMistake(now);
            }
        }
        else if (mistake is not null && !mistake.IsMastered)
        {
            mistake.RecordCorrectReview(now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new PracticeAnswerFeedbackDto(
            question.Id,
            isCorrect,
            gradable.CorrectOptionIds.ToList(),
            question.Explanation,
            session.AnsweredCount,
            session.CorrectCount);
    }

    private sealed record PracticeAnswerRecord(
        List<Guid> SelectedOptionIds,
        string? TextAnswer,
        bool IsCorrect);
}

// ---------------------------------------------------------------------------
// 3. Complete Practice Session (Study or MockExam)
// ---------------------------------------------------------------------------

internal sealed class CompletePracticeSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<CompletePracticeSessionCommand, PracticeSessionResultDto>
{
    public async Task<PracticeSessionResultDto> Handle(
        CompletePracticeSessionCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var session = await dbContext.PracticeSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId && s.StudentId == studentId, cancellationToken)
            ?? throw NotFoundException.For<PracticeSession>(request.SessionId);

        var sessionQuestionIds = JsonSerializer.Deserialize<List<Guid>>(session.QuestionIdsJson) ?? [];
        var questions = await dbContext.Questions
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Include(q => q.Options)
            .Include(q => q.Topic)
            .Where(q => sessionQuestionIds.Contains(q.Id))
            .ToListAsync(cancellationToken);

        var qById = questions.ToDictionary(q => q.Id);
        var orderedQuestions = sessionQuestionIds.Where(qById.ContainsKey).Select(id => qById[id]).ToList();

        var inputByQId = (request.Answers ?? [])
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.Last());

        var gradables = orderedQuestions.Select(PracticePoolSafetyHelper.ToGradable).ToList();
        var payloads = orderedQuestions.ToDictionary(
            q => q.Id,
            q => inputByQId.TryGetValue(q.Id, out var inp)
                ? new SubmittedAnswerPayload(inp.SelectedOptionIds?.ToHashSet(), inp.TextAnswer)
                : new SubmittedAnswerPayload());

        var graded = ExamGrader.Grade(gradables, payloads, wrongPenaltyRatio: 0m);
        var now = timeProvider.GetUtcNow();

        var existingMistakes = await dbContext.StudentMistakeNotes
            .Where(m => m.StudentId == studentId && sessionQuestionIds.Contains(m.QuestionId))
            .ToDictionaryAsync(m => m.QuestionId, cancellationToken);

        var answeredCount = 0;
        var correctCount = 0;
        var storedAnswers = new Dictionary<Guid, object>();
        var reviews = new List<PracticeQuestionReviewDto>(orderedQuestions.Count);

        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            var q = orderedQuestions[i];
            var outcome = graded.PerQuestion[q.Id];
            inputByQId.TryGetValue(q.Id, out var inp);
            var hasAnswer = (inp?.SelectedOptionIds?.Count ?? 0) > 0 || !string.IsNullOrWhiteSpace(inp?.TextAnswer);
            if (hasAnswer) answeredCount++;
            if (outcome.IsCorrect) correctCount++;

            storedAnswers[q.Id] = new
            {
                SelectedOptionIds = inp?.SelectedOptionIds ?? [],
                inp?.TextAnswer,
                outcome.IsCorrect,
            };

            if (!outcome.IsCorrect)
            {
                if (existingMistakes.TryGetValue(q.Id, out var existing))
                {
                    existing.RecordMistake(now);
                }
                else
                {
                    var created = StudentMistakeNote.Create(studentId, q.Id, now);
                    dbContext.StudentMistakeNotes.Add(created);
                    existingMistakes[q.Id] = created;
                }
            }
            else if (existingMistakes.TryGetValue(q.Id, out var existing) && !existing.IsMastered)
            {
                existing.RecordCorrectReview(now);
            }

            reviews.Add(new PracticeQuestionReviewDto(
                q.Id,
                i + 1,
                q.Content,
                q.Type,
                q.Topic.Name,
                outcome.IsCorrect,
                inp?.SelectedOptionIds ?? [],
                q.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToList(),
                q.Explanation));
        }

        session.Complete(answeredCount, correctCount, JsonSerializer.Serialize(storedAnswers), now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var byTopic = orderedQuestions
            .GroupBy(q => new { q.TopicId, q.Topic.Name })
            .Select(g =>
            {
                var total = g.Count();
                var correct = g.Count(q => graded.PerQuestion[q.Id].IsCorrect);
                var pct = total > 0 ? Math.Round((decimal)correct / total * 100m, 1, MidpointRounding.AwayFromZero) : 0m;
                return new PracticeTopicBreakdownDto(g.Key.TopicId, g.Key.Name, total, correct, pct);
            })
            .OrderBy(x => x.AccuracyPercent)
            .ToList();

        var accuracy = orderedQuestions.Count > 0
            ? Math.Round((decimal)correctCount / orderedQuestions.Count * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        return new PracticeSessionResultDto(
            session.Id,
            session.Mode,
            orderedQuestions.Count,
            answeredCount,
            correctCount,
            accuracy,
            session.CompletedAt ?? now,
            byTopic,
            reviews);
    }
}

// ---------------------------------------------------------------------------
// 4. Practice History & Gentle Streak
// ---------------------------------------------------------------------------

public sealed record GetStudentPracticeHistoryQuery : IRequest<StudentPracticeHistoryDto>;

internal sealed class GetStudentPracticeHistoryQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentPracticeHistoryQuery, StudentPracticeHistoryDto>
{
    public async Task<StudentPracticeHistoryDto> Handle(
        GetStudentPracticeHistoryQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var weekStart = now.AddDays(-7);

        var sessions = await dbContext.PracticeSessions
            .AsNoTracking()
            .Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.StartedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        var totalSessions = sessions.Count(s => s.Status == PracticeSessionStatus.Completed);
        var totalQuestions = sessions.Where(s => s.Status == PracticeSessionStatus.Completed).Sum(s => s.AnsweredCount);
        var sessionsThisWeek = sessions.Count(s => s.Status == PracticeSessionStatus.Completed && (s.CompletedAt ?? s.StartedAt) >= weekStart);

        // Compute gentle daily streak (UTC dates with at least 1 completed practice session).
        var activeDates = sessions
            .Where(s => s.Status == PracticeSessionStatus.Completed)
            .Select(s => DateOnly.FromDateTime((s.CompletedAt ?? s.StartedAt).UtcDateTime))
            .Distinct()
            .OrderByDescending(d => d)
            .ToList();

        var streak = 0;
        var cursor = DateOnly.FromDateTime(now.UtcDateTime);
        foreach (var d in activeDates)
        {
            if (d == cursor || (streak == 0 && d == cursor.AddDays(-1)))
            {
                streak++;
                cursor = d.AddDays(-1);
            }
            else if (d < cursor)
            {
                break;
            }
        }

        var recent = sessions
            .Take(20)
            .Select(s => new PracticeSessionSummaryDto(
                s.Id,
                s.Mode,
                s.Status,
                s.TotalQuestions,
                s.AnsweredCount,
                s.CorrectCount,
                s.TotalQuestions > 0 ? Math.Round((decimal)s.CorrectCount / s.TotalQuestions * 100m, 1, MidpointRounding.AwayFromZero) : 0m,
                s.StartedAt,
                s.CompletedAt))
            .ToList();

        return new StudentPracticeHistoryDto(totalSessions, totalQuestions, sessionsThisWeek, streak, recent);
    }
}

// ---------------------------------------------------------------------------
// 5. Mistake Notebook (Auto-collects from Reviewable Exams + Practice)
// ---------------------------------------------------------------------------

public sealed record GetStudentMistakesQuery(
    Guid? SubjectId = null,
    Guid? TopicId = null,
    bool? IsMastered = null,
    bool DueForReviewOnly = false) : IRequest<IReadOnlyList<StudentMistakeItemDto>>;

internal sealed class GetStudentMistakesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetStudentMistakesQuery, IReadOnlyList<StudentMistakeItemDto>>
{
    public async Task<IReadOnlyList<StudentMistakeItemDto>> Handle(
        GetStudentMistakesQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        // Auto-sync wrong answers from completed exams ONLY when ResultPolicy & ShowCorrectAnswers permit viewing.
        var completedAttempts = await dbContext.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .Where(a => a.StudentId == studentId && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.SubmittedAt ?? a.StartedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        var reviewableAttemptIds = completedAttempts
            .Where(a => a.Exam.AreResultsVisibleToStudent(now) && a.Exam.ShowCorrectAnswers)
            .Select(a => a.Id)
            .ToList();

        var existingNotes = await dbContext.StudentMistakeNotes
            .Where(m => m.StudentId == studentId)
            .ToDictionaryAsync(m => m.QuestionId, cancellationToken);

        if (reviewableAttemptIds.Count > 0)
        {
            var wrongExamQuestionIds = await dbContext.AttemptAnswers
                .AsNoTracking()
                .Where(a => reviewableAttemptIds.Contains(a.AttemptId) && a.IsCorrect == false)
                .Select(a => a.QuestionId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var addedAny = false;
            foreach (var qid in wrongExamQuestionIds)
            {
                if (!existingNotes.ContainsKey(qid))
                {
                    var note = StudentMistakeNote.Create(studentId, qid, now);
                    dbContext.StudentMistakeNotes.Add(note);
                    existingNotes[qid] = note;
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        var notes = existingNotes.Values.ToList();
        if (request.IsMastered.HasValue)
        {
            notes = notes.Where(n => n.IsMastered == request.IsMastered.Value).ToList();
        }

        if (request.DueForReviewOnly)
        {
            notes = notes.Where(n => !n.IsMastered && (n.NextReviewAt == null || n.NextReviewAt <= now)).ToList();
        }

        if (notes.Count == 0)
        {
            return [];
        }

        var qIds = notes.Select(n => n.QuestionId).ToList();
        var questions = await dbContext.Questions
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Include(q => q.Topic)
            .Include(q => q.Subject)
            .Where(q => qIds.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, cancellationToken);

        var result = new List<StudentMistakeItemDto>();
        foreach (var note in notes.OrderBy(n => n.IsMastered).ThenByDescending(n => n.LastWrongAt))
        {
            if (!questions.TryGetValue(note.QuestionId, out var q)) continue;
            if (request.SubjectId.HasValue && q.SubjectId != request.SubjectId.Value) continue;
            if (request.TopicId.HasValue && q.TopicId != request.TopicId.Value) continue;

            var due = !note.IsMastered && (note.NextReviewAt is null || note.NextReviewAt <= now);
            result.Add(new StudentMistakeItemDto(
                q.Id,
                q.SubjectId,
                q.Subject.Name,
                q.TopicId,
                q.Topic.Name,
                q.Difficulty,
                q.Type,
                q.Content,
                q.Explanation,
                note.WrongCount,
                note.LastWrongAt,
                note.PersonalNote,
                note.IsMastered,
                note.ReviewStage,
                note.NextReviewAt,
                due));
        }

        return result;
    }
}

internal sealed class UpdateMistakeNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<UpdateMistakeNoteCommand, StudentMistakeItemDto>
{
    public async Task<StudentMistakeItemDto> Handle(
        UpdateMistakeNoteCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var note = await dbContext.StudentMistakeNotes
            .SingleOrDefaultAsync(m => m.StudentId == studentId && m.QuestionId == request.QuestionId, cancellationToken)
            ?? throw new NotFoundException($"Mistake note for question '{request.QuestionId}' was not found.");

        note.UpdateNoteAndMastery(request.PersonalNote, request.IsMastered, now);
        await dbContext.SaveChangesAsync(cancellationToken);

        var q = await dbContext.Questions
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Include(x => x.Topic)
            .Include(x => x.Subject)
            .SingleAsync(x => x.Id == request.QuestionId, cancellationToken);

        var due = !note.IsMastered && (note.NextReviewAt is null || note.NextReviewAt <= now);
        return new StudentMistakeItemDto(
            q.Id,
            q.SubjectId,
            q.Subject.Name,
            q.TopicId,
            q.Topic.Name,
            q.Difficulty,
            q.Type,
            q.Content,
            q.Explanation,
            note.WrongCount,
            note.LastWrongAt,
            note.PersonalNote,
            note.IsMastered,
            note.ReviewStage,
            note.NextReviewAt,
            due);
    }
}
