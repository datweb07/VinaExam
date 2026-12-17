using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Exams;

public sealed record ExamMatrixRuleDto(
    Guid Id,
    Guid TopicId,
    string TopicName,
    Difficulty Difficulty,
    int QuestionCount,
    decimal PointsPerQuestion);

public sealed record ExamSummaryDto(
    Guid Id,
    Guid SubjectId,
    string SubjectName,
    string Title,
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal PassScore,
    int TotalQuestions,
    decimal TotalPoints,
    bool IsPublished,
    Guid CreatedByTeacherId,
    DateTimeOffset CreatedAt,
    int MaxAttempts = 1,
    decimal WrongAnswerPenaltyRatio = 0m,
    ResultVisibilityPolicy ResultPolicy = ResultVisibilityPolicy.Immediate,
    bool ShowCorrectAnswers = true,
    bool HasAccessCode = false,
    Guid? AssignedClassGroupId = null,
    bool IsArchived = false,
    bool IsTemplate = false,
    int? LateEntryMinutes = null,
    int CooldownMinutes = 0,
    AttemptScoringMethod ScoringMethod = AttemptScoringMethod.Highest,
    int AttemptCount = 0,
    bool RequireScreenProctoring = false);

public sealed record ExamDetailDto(
    Guid Id,
    Guid SubjectId,
    string SubjectName,
    string Title,
    string? Description,
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    decimal PassScore,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    bool IsPublished,
    Guid CreatedByTeacherId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ExamMatrixRuleDto> MatrixRules,
    int MaxAttempts = 1,
    decimal WrongAnswerPenaltyRatio = 0m,
    ResultVisibilityPolicy ResultPolicy = ResultVisibilityPolicy.Immediate,
    bool ShowCorrectAnswers = true,
    bool HasAccessCode = false,
    Guid? AssignedClassGroupId = null,
    bool IsArchived = false,
    bool IsTemplate = false,
    int? LateEntryMinutes = null,
    int CooldownMinutes = 0,
    AttemptScoringMethod ScoringMethod = AttemptScoringMethod.Highest,
    int AttemptCount = 0,
    IReadOnlyList<Guid>? AssignedClassGroupIds = null,
    IReadOnlyList<Guid>? AssignedStudentIds = null,
    bool RequireScreenProctoring = false);

public sealed record ExamAccommodationDto(
    Guid Id,
    Guid ExamId,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    int ExtraMinutes,
    int ExtraAttempts,
    string? Reason);

public sealed record ExamAssignmentDto(
    Guid Id,
    Guid ExamId,
    Guid? ClassGroupId,
    string? ClassGroupName,
    Guid? StudentId,
    string? StudentName,
    string? StudentEmail,
    DateTimeOffset AssignedAt);

public sealed record StudentExamAttemptBriefDto(
    Guid AttemptId,
    decimal Score,
    decimal MaxScore,
    bool IsPassed,
    DateTimeOffset? SubmittedAt);

public sealed record StudentExamSummaryDto(
    Guid ExamId,
    AttemptScoringMethod ScoringMethod,
    decimal? OfficialScore,
    decimal PassScore,
    bool IsPassed,
    int CompletedAttempts,
    int MaxAttempts,
    int? RemainingAttempts,
    DateTimeOffset? NextRetakeAvailableAt,
    IReadOnlyList<StudentExamAttemptBriefDto> Attempts,
    bool ResultsVisible = true,
    DateTimeOffset? ResultsPublishedAt = null);

public sealed record RegradeAttemptDeltaDto(
    Guid AttemptId,
    Guid StudentId,
    decimal OldScore,
    decimal NewScore,
    bool OldPassed,
    bool NewPassed);

public sealed record RegradeRunDto(
    Guid Id,
    Guid ExamId,
    Guid QuestionId,
    RegradeAction Action,
    string Reason,
    Guid TriggeredByUserId,
    DateTimeOffset TriggeredAt,
    int AffectedAttemptCount,
    int ScoreChangedCount,
    string? IdempotencyKey,
    IReadOnlyList<RegradeAttemptDeltaDto> Deltas);
