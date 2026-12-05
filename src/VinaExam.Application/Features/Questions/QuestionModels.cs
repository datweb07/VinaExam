using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Questions;

public sealed record QuestionOptionDto(
    Guid Id,
    string Content,
    bool IsCorrect,
    int DisplayOrder);

public sealed record QuestionDto(
    Guid Id,
    Guid SubjectId,
    Guid TopicId,
    string TopicName,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    string? Explanation,
    Guid CreatedByTeacherId,
    DateTimeOffset CreatedAt,
    IReadOnlyList<QuestionOptionDto> Options,
    IReadOnlyList<string>? Tags = null,
    int UsageCount = 0,
    string? MetadataJson = null);
