using VinaExam.Application.Features.Files;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

public sealed record ClassContentDto(
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string CourseName,
    string TeacherName,
    int Version,
    bool CanEdit,
    bool IsLearnerView,
    int TrackedCount,
    int CompletedCount,
    int ProgressPercent,
    Guid? NextItemId,
    IReadOnlyList<ContentSectionDto> Sections,
    IReadOnlyList<ContentStudyGroupDto> StudyGroups);

public sealed record ContentStudyGroupDto(Guid Id, string Name);

// Title: Null for learners while the section has not opened yet.
public sealed record ContentSectionDto(
    Guid Id,
    string? Title,
    string? Description,
    bool IsHidden,
    DateTimeOffset? AvailableFrom,
    Guid? LessonPlanItemId,
    IReadOnlyList<ContentItemDto> Items);

// Title: Null for learners while the item has not opened yet, so its name does not leak.
public sealed record ContentItemDto(
    Guid Id,
    Guid SectionId,
    ContentItemType Type,
    Guid? ReferenceId,
    string? Title,
    string? Body,
    int Indent,
    ContentVisibility Visibility,
    DateTimeOffset? AvailableFrom,
    DateTimeOffset? AvailableUntil,
    ContentCompletionRule CompletionRule,
    decimal? CompletionMinScore,
    Guid? RestrictedToStudyGroupId,
    ContentLockReason LockReason,
    DateTimeOffset? OpensAt,
    bool IsCompleted,
    decimal? Score,
    IReadOnlyList<ContentPrerequisiteDto> Prerequisites,
    ContentMaterialDto? Material,
    ContentAssignmentDto? Assignment,
    ContentExamDto? Exam,
    ContentSessionDto? Session,
    IReadOnlyList<FileAssetDto> Files,
    bool IsFromTemplate = false);

// RequiredTitle: Null when the required content is not visible to the learner.
public sealed record ContentPrerequisiteDto(
    Guid? RequiredItemId,
    Guid? RequiredSectionId,
    string? RequiredTitle,
    decimal? MinScore,
    bool IsMet);

public sealed record ContentMaterialDto(MaterialType Type, string Url, string? Description);

public sealed record ContentAssignmentDto(
    DateTimeOffset DueAt,
    DateTimeOffset? CutoffAt,
    decimal MaxScore,
    bool IsDraft,
    AssignmentSubmissionStatus? MyStatus);

public sealed record ContentExamDto(
    int DurationMinutes,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool IsPublished,
    decimal TotalPoints);

public sealed record ContentSessionDto(DateTimeOffset StartsAt, DateTimeOffset EndsAt, ClassSessionStatus Status, bool HasOnlineLink);
