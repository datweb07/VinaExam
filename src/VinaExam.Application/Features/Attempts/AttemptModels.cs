using VinaExam.Application.Features.Exams;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Attempts;

public sealed record AttemptOptionViewDto(Guid OptionId, string Content, int Order);

public sealed record AttemptPassageViewDto(
    Guid PassageId,
    string Title,
    string Content,
    string? AudioUrl,
    string? ImageUrl);

public sealed record AttemptQuestionViewDto(
    Guid QuestionId,
    int Order,
    decimal Points,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    IReadOnlyList<AttemptOptionViewDto> Options,
    IReadOnlyList<Guid> SelectedOptionIds,
    string? TextAnswer = null,
    AttemptPassageViewDto? Passage = null,
    IReadOnlyList<string>? MatchingLeftItems = null,
    IReadOnlyList<string>? MatchingRightItems = null,
    IReadOnlyList<string>? OrderingItems = null,
    int? SectionOrder = null);

/// <summary>
/// Active exam paper returned to the student on start/resume.
/// Never exposes <c>IsCorrect</c> or <c>Explanation</c> while the attempt is in progress.
/// </summary>
public sealed record AttemptPaperDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset ServerTimeUtc,
    int RemainingSeconds,
    decimal MaxScore,
    IReadOnlyList<AttemptQuestionViewDto> Questions,
    IReadOnlyList<ExamSectionDto>? Sections = null);

public sealed record AutosaveResponse(
    Guid AttemptId,
    int SavedAnswerCount,
    DateTimeOffset ServerTimeUtc,
    int RemainingSeconds);

public sealed record SuspiciousActivityDto(
    Guid Id,
    SuspiciousEventType EventType,
    string? Details,
    DateTimeOffset OccurredAt,
    string? SnapshotDataUrl = null,
    string? CaptureMode = null);

public sealed record QuestionResultDto(
    Guid QuestionId,
    int Order,
    string Content,
    QuestionType Type,
    decimal MaxPoints,
    decimal EarnedPoints,
    bool IsCorrect,
    IReadOnlyList<Guid> SelectedOptionIds,
    IReadOnlyList<Guid> CorrectOptionIds,
    string? Explanation);

public sealed record AttemptResultDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    Guid StudentId,
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? SubmittedAt,
    decimal Score,
    decimal MaxScore,
    bool IsPassed,
    bool AutoSubmitted,
    bool IsLateSubmission,
    bool FlaggedForReview,
    int SuspiciousEventCount,
    IReadOnlyList<QuestionResultDto> Questions,
    IReadOnlyList<SuspiciousActivityDto> SuspiciousActivities,
    bool ResultsVisible = true,
    bool CorrectAnswersVisible = true,
    DateTimeOffset? ResultsPublishedAt = null);
