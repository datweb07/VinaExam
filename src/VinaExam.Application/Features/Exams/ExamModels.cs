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
    DateTimeOffset CreatedAt);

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
    IReadOnlyList<ExamMatrixRuleDto> MatrixRules);
