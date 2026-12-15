using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Practice;

public enum PracticeMode
{
    Study = 1,
    MockExam = 2,
}

public enum PracticeSessionStatus
{
    InProgress = 1,
    Completed = 2,
}

public sealed class PracticeSession : Entity, ITenantEntity, IAuditableEntity
{
    private PracticeSession()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? SubjectId { get; private set; }

    public Guid? TopicId { get; private set; }

    public Difficulty? Difficulty { get; private set; }

    public PracticeMode Mode { get; private set; }

    public PracticeSessionStatus Status { get; private set; } = PracticeSessionStatus.InProgress;

    public int? DurationMinutes { get; private set; }

    public int TotalQuestions { get; private set; }

    public int AnsweredCount { get; private set; }

    public int CorrectCount { get; private set; }

    /// <summary>Ordered JSON array of Question IDs selected for this practice session.</summary>
    public string QuestionIdsJson { get; private set; } = "[]";

    /// <summary>JSON dictionary mapping QuestionId to submitted answer payload.</summary>
    public string AnswersJson { get; private set; } = "{}";

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static PracticeSession Start(
        Guid studentId,
        Guid? subjectId,
        Guid? topicId,
        Difficulty? difficulty,
        PracticeMode mode,
        int? durationMinutes,
        int totalQuestions,
        string questionIdsJson,
        DateTimeOffset now)
    {
        if (totalQuestions <= 0)
        {
            throw new DomainException("Practice session must contain at least one question.");
        }

        return new PracticeSession
        {
            StudentId = studentId,
            SubjectId = subjectId,
            TopicId = topicId,
            Difficulty = difficulty,
            Mode = mode,
            Status = PracticeSessionStatus.InProgress,
            DurationMinutes = mode == PracticeMode.MockExam ? Math.Clamp(durationMinutes ?? totalQuestions * 2, 5, 180) : null,
            TotalQuestions = totalQuestions,
            QuestionIdsJson = questionIdsJson,
            AnswersJson = "{}",
            StartedAt = now,
        };
    }

    public void UpdateProgress(int answeredCount, int correctCount, string answersJson)
    {
        if (Status == PracticeSessionStatus.Completed)
        {
            return;
        }

        AnsweredCount = Math.Max(0, answeredCount);
        CorrectCount = Math.Max(0, correctCount);
        AnswersJson = answersJson;
    }

    public void Complete(int answeredCount, int correctCount, string answersJson, DateTimeOffset now)
    {
        if (Status == PracticeSessionStatus.Completed)
        {
            return;
        }

        AnsweredCount = Math.Max(0, answeredCount);
        CorrectCount = Math.Max(0, correctCount);
        AnswersJson = answersJson;
        Status = PracticeSessionStatus.Completed;
        CompletedAt = now;
    }
}

public sealed class StudentMistakeNote : Entity, ITenantEntity, IAuditableEntity
{
    private static readonly int[] SpacedIntervalsDays = [1, 3, 7, 14, 30];

    private StudentMistakeNote()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid QuestionId { get; private set; }

    public int WrongCount { get; private set; } = 1;

    public DateTimeOffset LastWrongAt { get; private set; }

    public string? PersonalNote { get; private set; }

    public bool IsMastered { get; private set; }

    public DateTimeOffset? MasteredAt { get; private set; }

    public int ReviewStage { get; private set; }

    public DateTimeOffset? NextReviewAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentMistakeNote Create(Guid studentId, Guid questionId, DateTimeOffset now) =>
        new()
        {
            StudentId = studentId,
            QuestionId = questionId,
            WrongCount = 1,
            LastWrongAt = now,
            IsMastered = false,
            ReviewStage = 0,
            NextReviewAt = now.AddDays(SpacedIntervalsDays[0]),
        };

    public void RecordMistake(DateTimeOffset now)
    {
        WrongCount++;
        LastWrongAt = now;
        IsMastered = false;
        MasteredAt = null;
        ReviewStage = 0;
        NextReviewAt = now.AddDays(SpacedIntervalsDays[0]);
    }

    public void RecordCorrectReview(DateTimeOffset now)
    {
        ReviewStage = Math.Min(SpacedIntervalsDays.Length - 1, ReviewStage + 1);
        NextReviewAt = now.AddDays(SpacedIntervalsDays[ReviewStage]);
    }

    public void UpdateNoteAndMastery(string? personalNote, bool isMastered, DateTimeOffset now)
    {
        PersonalNote = string.IsNullOrWhiteSpace(personalNote) ? null : personalNote.Trim();
        IsMastered = isMastered;
        MasteredAt = isMastered ? (MasteredAt ?? now) : null;
        if (!isMastered && NextReviewAt is null)
        {
            NextReviewAt = now.AddDays(SpacedIntervalsDays[Math.Clamp(ReviewStage, 0, SpacedIntervalsDays.Length - 1)]);
        }
    }
}
