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
    string? MetadataJson = null,
    int CurrentVersion = 1,
    QuestionApprovalStatus ApprovalStatus = QuestionApprovalStatus.Approved,
    string? ReviewNotes = null,
    Guid? PassageId = null,
    string? PassageTitle = null,
    bool IsPracticeEligible = false,
    Guid? FolderId = null,
    QuestionShareScope ShareScope = QuestionShareScope.Tenant,
    string? AudioUrl = null,
    int MaxAudioPlays = 2);

public sealed record QuestionVersionDto(
    Guid Id,
    Guid QuestionId,
    int VersionNumber,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    string? Explanation,
    string? MetadataJson,
    IReadOnlyList<QuestionOptionSnapshot> Options,
    DateTimeOffset CreatedAt,
    Guid? CreatedByUserId);

public sealed record QuestionPassageDto(
    Guid Id,
    Guid SubjectId,
    Guid TopicId,
    string Title,
    string Content,
    string? AudioUrl,
    string? ImageUrl,
    int QuestionCount,
    DateTimeOffset CreatedAt);

public sealed record QuestionIssueReportDto(
    Guid Id,
    Guid QuestionId,
    string QuestionContentPreview,
    Guid ExamId,
    string ExamTitle,
    Guid AttemptId,
    Guid ReportedByStudentId,
    string StudentName,
    string Reason,
    QuestionIssueStatus Status,
    string? ResolutionNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);
