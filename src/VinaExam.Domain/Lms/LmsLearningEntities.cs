using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public sealed class ClassAnnouncement : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ClassAnnouncement()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public bool IsPinned { get; private set; }

    public DateTimeOffset? ScheduledPublishAt { get; private set; }

    public bool IsArchived { get; private set; }

    public string? AttachmentsJson { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassAnnouncement Create(
        Guid classGroupId,
        Guid authorUserId,
        string title,
        string content,
        bool isPinned = false,
        DateTimeOffset? scheduledPublishAt = null,
        string? attachmentsJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        return new ClassAnnouncement
        {
            ClassGroupId = classGroupId,
            AuthorUserId = authorUserId,
            Title = title.Trim(),
            Content = content.Trim(),
            IsPinned = isPinned,
            ScheduledPublishAt = scheduledPublishAt?.ToUniversalTime(),
            AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson.Trim(),
        };
    }

    public void Update(string title, string content, bool isPinned, DateTimeOffset? scheduledPublishAt, string? attachmentsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(content);

        Title = title.Trim();
        Content = content.Trim();
        IsPinned = isPinned;
        ScheduledPublishAt = scheduledPublishAt?.ToUniversalTime();
        AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson.Trim();
    }

    public void SetArchived(bool archived) => IsArchived = archived;
}

public sealed class LearningMaterial : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private LearningMaterial()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string ChapterName { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public MaterialType Type { get; private set; }

    public string Url { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int SortOrder { get; private set; }

    public DateTimeOffset? UnlockAt { get; private set; }

    public bool IsArchived { get; private set; }

    public string? AttachmentsJson { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static LearningMaterial Create(
        Guid classGroupId,
        string chapterName,
        string title,
        MaterialType type,
        string url,
        Guid uploadedByUserId,
        string? description = null,
        int sortOrder = 0,
        DateTimeOffset? unlockAt = null,
        string? attachmentsJson = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chapterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        return new LearningMaterial
        {
            ClassGroupId = classGroupId,
            ChapterName = chapterName.Trim(),
            Title = title.Trim(),
            Type = type,
            Url = url.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            SortOrder = Math.Max(0, sortOrder),
            UnlockAt = unlockAt?.ToUniversalTime(),
            AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson.Trim(),
            UploadedByUserId = uploadedByUserId,
        };
    }

    public void Update(
        string chapterName,
        string title,
        MaterialType type,
        string url,
        string? description,
        int sortOrder,
        DateTimeOffset? unlockAt,
        string? attachmentsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chapterName);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(url);

        ChapterName = chapterName.Trim();
        Title = title.Trim();
        Type = type;
        Url = url.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        SortOrder = Math.Max(0, sortOrder);
        UnlockAt = unlockAt?.ToUniversalTime();
        AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson.Trim();
    }

    public void SetArchived(bool archived) => IsArchived = archived;

    public void ShiftDates(TimeSpan offset) => UnlockAt = UnlockAt?.Add(offset);
}

public sealed class Assignment : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private Assignment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public decimal MaxScore { get; private set; } = 10m;

    public bool AllowLateSubmission { get; private set; } = true;

    public decimal LatePenaltyPercentPerDay { get; private set; }

    public bool AllowResubmission { get; private set; } = true;

    public Guid? RubricId { get; private set; }

    public AssignmentGradeReleasePolicy GradeReleasePolicy { get; private set; } = AssignmentGradeReleasePolicy.Immediate;

    public DateTimeOffset? GradesPublishedAt { get; private set; }

    public bool IsArchived { get; private set; }

    public bool IsGroupAssignment { get; private set; }

    public void SetGroupAssignment(bool isGroup) => IsGroupAssignment = isGroup;

    /// <summary>Drafts are visible to staff only.</summary>
    public bool IsDraft { get; private set; }

    /// <summary>Learners cannot see the assignment before this time.</summary>
    public DateTimeOffset? OpensAt { get; private set; }

    /// <summary>Hard stop: nothing is accepted after this time, even when late submissions are allowed.</summary>
    public DateTimeOffset? CutoffAt { get; private set; }

    public AssignmentSubmissionKinds AllowedSubmissionKinds { get; private set; } = AssignmentSubmissionKinds.Any;

    /// <summary>Lower-case extensions separated by commas (".pdf,.docx"); null accepts every supported type.</summary>
    public string? AllowedFileExtensions { get; private set; }

    public int MaxFiles { get; private set; } = DefaultMaxFiles;

    /// <summary>Number of times a student may submit; 0 = unlimited while resubmission is allowed.</summary>
    public int MaxSubmissions { get; private set; }

    /// <summary>When true, only students or groups with an <see cref="AssignmentOverride"/> receive it.</summary>
    public bool OnlyForOverrides { get; private set; }

    public const int DefaultMaxFiles = 5;

    public const int AbsoluteMaxFiles = 10;

    public string? AttachmentsJson { get; private set; }

    public Guid CreatedByTeacherId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Assignment Create(
        Guid classGroupId,
        string title,
        DateTimeOffset dueAt,
        decimal maxScore,
        bool allowLateSubmission,
        Guid createdByTeacherId,
        string? description = null,
        decimal latePenaltyPercentPerDay = 0m,
        bool allowResubmission = true,
        Guid? rubricId = null,
        AssignmentGradeReleasePolicy gradeReleasePolicy = AssignmentGradeReleasePolicy.Immediate,
        DateTimeOffset? gradesPublishedAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (maxScore <= 0m)
        {
            throw new DomainException("Assignment max score must be greater than zero.");
        }

        if (latePenaltyPercentPerDay is < 0m or > 100m)
        {
            throw new DomainException("Late penalty percent per day must be between 0 and 100.");
        }

        return new Assignment
        {
            ClassGroupId = classGroupId,
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DueAt = dueAt,
            MaxScore = maxScore,
            AllowLateSubmission = allowLateSubmission,
            LatePenaltyPercentPerDay = latePenaltyPercentPerDay,
            AllowResubmission = allowResubmission,
            RubricId = rubricId,
            GradeReleasePolicy = gradeReleasePolicy,
            GradesPublishedAt = gradesPublishedAt,
            CreatedByTeacherId = createdByTeacherId,
        };
    }

    public void ConfigurePolicy(
        DateTimeOffset dueAt,
        decimal maxScore,
        bool allowLateSubmission,
        decimal latePenaltyPercentPerDay,
        bool allowResubmission,
        Guid? rubricId,
        AssignmentGradeReleasePolicy gradeReleasePolicy,
        DateTimeOffset? gradesPublishedAt)
    {
        if (maxScore <= 0m)
        {
            throw new DomainException("Assignment max score must be greater than zero.");
        }

        if (latePenaltyPercentPerDay is < 0m or > 100m)
        {
            throw new DomainException("Late penalty percent per day must be between 0 and 100.");
        }

        DueAt = dueAt;
        MaxScore = maxScore;
        AllowLateSubmission = allowLateSubmission;
        LatePenaltyPercentPerDay = latePenaltyPercentPerDay;
        AllowResubmission = allowResubmission;
        RubricId = rubricId;
        GradeReleasePolicy = gradeReleasePolicy;
        GradesPublishedAt = gradesPublishedAt;
    }

    public void PublishGrades(DateTimeOffset now) => GradesPublishedAt = now;

    public void ConfigureSubmission(
        bool isDraft,
        DateTimeOffset? opensAt,
        DateTimeOffset? cutoffAt,
        AssignmentSubmissionKinds kinds,
        IEnumerable<string>? allowedExtensions,
        int maxFiles,
        int maxSubmissions,
        bool onlyForOverrides)
    {
        if (opensAt >= DueAt)
        {
            throw new DomainException("The opening time must be before the due date.");
        }

        if (cutoffAt < DueAt)
        {
            throw new DomainException("The cut-off time cannot be before the due date.");
        }

        if ((kinds & AssignmentSubmissionKinds.Any) == 0 || (kinds & ~AssignmentSubmissionKinds.Any) != 0)
        {
            throw new DomainException("Choose at least one way to submit: text, file or link.");
        }

        if (maxFiles is < 1 or > AbsoluteMaxFiles)
        {
            throw new DomainException($"The number of files must be between 1 and {AbsoluteMaxFiles}.");
        }

        if (maxSubmissions is < 0 or > 50)
        {
            throw new DomainException("The number of submissions must be between 0 and 50.");
        }

        var extensions = (allowedExtensions ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => "." + e.Trim().TrimStart('.').ToLowerInvariant())
            .Distinct()
            .ToList();

        IsDraft = isDraft;
        OpensAt = opensAt?.ToUniversalTime();
        CutoffAt = cutoffAt?.ToUniversalTime();
        AllowedSubmissionKinds = kinds;
        AllowedFileExtensions = extensions.Count == 0 ? null : string.Join(',', extensions);
        MaxFiles = maxFiles;
        MaxSubmissions = maxSubmissions;
        OnlyForOverrides = onlyForOverrides;
    }

    public void Publish() => IsDraft = false;

    public void ShiftDates(TimeSpan offset)
    {
        DueAt = DueAt.Add(offset);
        OpensAt = OpensAt?.Add(offset);
        CutoffAt = CutoffAt?.Add(offset);
    }

    public bool AcceptsExtension(string extension) =>
        AllowedFileExtensions is null
        || AllowedFileExtensions.Split(',').Contains(extension, StringComparer.OrdinalIgnoreCase);

    public void EnsureKindsAllowed(string? textContent, string? fileUrl, bool hasAttachments)
    {
        if (!string.IsNullOrWhiteSpace(textContent) && !AllowedSubmissionKinds.HasFlag(AssignmentSubmissionKinds.Text))
        {
            throw new DomainException("This assignment does not accept typed answers.");
        }

        if (!string.IsNullOrWhiteSpace(fileUrl) && !AllowedSubmissionKinds.HasFlag(AssignmentSubmissionKinds.Link))
        {
            throw new DomainException("This assignment does not accept links.");
        }

        if (hasAttachments && !AllowedSubmissionKinds.HasFlag(AssignmentSubmissionKinds.File))
        {
            throw new DomainException("This assignment does not accept uploaded files.");
        }
    }

    public void UpdateContent(string title, string? description, string? attachmentsJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        AttachmentsJson = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson.Trim();
    }

    public void SetArchived(bool archived) => IsArchived = archived;

    public bool AreGradesVisibleToStudent(DateTimeOffset now) =>
        GradeReleasePolicy switch
        {
            AssignmentGradeReleasePolicy.Immediate => true,
            AssignmentGradeReleasePolicy.ManualBatch => GradesPublishedAt.HasValue && GradesPublishedAt.Value <= now,
            AssignmentGradeReleasePolicy.Scheduled => GradesPublishedAt.HasValue && GradesPublishedAt.Value <= now,
            _ => true,
        };

    public decimal ComputeLatePenalty(DateTimeOffset submittedAt, decimal rawScore) =>
        ComputeLatePenalty(submittedAt, rawScore, DueAt);

    // dueAt: the due date that applies to this student (after exceptions and extensions).
    public decimal ComputeLatePenalty(DateTimeOffset submittedAt, decimal rawScore, DateTimeOffset dueAt)
    {
        if (LatePenaltyPercentPerDay <= 0m || submittedAt <= DueAt || rawScore <= 0m)
        {
            return 0m;
        }

        var lateDays = (int)Math.Ceiling((submittedAt - DueAt).TotalDays);
        var penaltyRatio = Math.Min(1m, LatePenaltyPercentPerDay / 100m * lateDays);
        return Math.Round(rawScore * penaltyRatio, 2, MidpointRounding.AwayFromZero);
    }
}

public sealed class AssignmentSubmission : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AssignmentSubmission()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? StudyGroupId { get; private set; }

    public Guid? SubmittedByStudentId { get; private set; }

    public void SetStudyGroup(Guid? studyGroupId) => StudyGroupId = studyGroupId;

    public void SetSubmittedBy(Guid? submittedByStudentId) => SubmittedByStudentId = submittedByStudentId;

    public string? TextContent { get; private set; }

    public string? FileUrl { get; private set; }

    public AssignmentSubmissionStatus Status { get; private set; } = AssignmentSubmissionStatus.Submitted;

    public DateTimeOffset SubmittedAt { get; private set; }

    /// <summary>How many times the student has submitted, including the current one.</summary>
    public int SubmissionCount { get; private set; } = 1;

    public decimal? Score { get; private set; }

    public decimal LatePenaltyApplied { get; private set; }

    public string? RubricScoresJson { get; private set; }

    public bool IsGradePublished { get; private set; } = true;

    public string? Feedback { get; private set; }

    public Guid? GradedByTeacherId { get; private set; }

    public DateTimeOffset? GradedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AssignmentSubmission Submit(
        Guid assignmentId,
        Guid studentId,
        DateTimeOffset dueAt,
        bool allowLateSubmission,
        DateTimeOffset now,
        string? textContent,
        string? fileUrl,
        bool hasAttachments = false)
    {
        if (string.IsNullOrWhiteSpace(textContent) && string.IsNullOrWhiteSpace(fileUrl) && !hasAttachments)
        {
            throw new DomainException("Submission must include text content or an uploaded file.");
        }

        var isLate = now > dueAt;
        if (isLate && !allowLateSubmission)
        {
            throw new DomainException("Late submissions are not allowed for this assignment.");
        }

        return new AssignmentSubmission
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            TextContent = string.IsNullOrWhiteSpace(textContent) ? null : textContent.Trim(),
            FileUrl = string.IsNullOrWhiteSpace(fileUrl) ? null : fileUrl.Trim(),
            Status = isLate ? AssignmentSubmissionStatus.Late : AssignmentSubmissionStatus.Submitted,
            SubmittedAt = now,
        };
    }

    public void Resubmit(
        DateTimeOffset dueAt,
        bool allowLateSubmission,
        DateTimeOffset now,
        string? textContent,
        string? fileUrl,
        bool hasAttachments = false)
    {
        if (Status == AssignmentSubmissionStatus.Graded)
        {
            throw new DomainException("This assignment has already been graded and cannot be resubmitted.");
        }

        if (string.IsNullOrWhiteSpace(textContent) && string.IsNullOrWhiteSpace(fileUrl) && !hasAttachments)
        {
            throw new DomainException("Submission must contain text content or an attachment.");
        }

        var isLate = now > dueAt;
        if (isLate && !allowLateSubmission)
        {
            throw new DomainException("Late submissions are not allowed for this assignment.");
        }

        TextContent = string.IsNullOrWhiteSpace(textContent) ? null : textContent.Trim();
        FileUrl = string.IsNullOrWhiteSpace(fileUrl) ? null : fileUrl.Trim();
        Status = isLate ? AssignmentSubmissionStatus.Late : AssignmentSubmissionStatus.Submitted;
        SubmittedAt = now;
        SubmissionCount++;
    }

    public void Grade(
        decimal score,
        decimal maxScore,
        string? feedback,
        Guid teacherId,
        DateTimeOffset now,
        string? rubricScoresJson = null,
        decimal latePenaltyApplied = 0m,
        bool publishImmediately = true)
    {
        if (score < 0m || score > maxScore)
        {
            throw new DomainException($"Assignment score ({score}) must be between 0 and {maxScore}.");
        }

        Score = Math.Max(0m, Math.Round(score - Math.Max(0m, latePenaltyApplied), 2, MidpointRounding.AwayFromZero));
        LatePenaltyApplied = Math.Max(0m, latePenaltyApplied);
        RubricScoresJson = string.IsNullOrWhiteSpace(rubricScoresJson) ? null : rubricScoresJson.Trim();
        IsGradePublished = publishImmediately;
        Feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        GradedByTeacherId = teacherId;
        GradedAt = now;
        Status = AssignmentSubmissionStatus.Graded;
    }

    public void PublishGrade() => IsGradePublished = true;
}

/// <summary>
/// Private file attachment uploaded by a student for an assignment submission (draft or submitted).
/// Served exclusively through authenticated short-lived signed download URLs.
/// </summary>
public sealed class AssignmentSubmissionAttachment : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AssignmentSubmissionAttachment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? SubmissionId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public string Sha256Hash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AssignmentSubmissionAttachment Create(
        Guid assignmentId,
        Guid studentId,
        Guid? submissionId,
        string fileName,
        string contentType,
        long sizeBytes,
        string storageKey,
        string sha256Hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256Hash);
        if (sizeBytes <= 0)
        {
            throw new DomainException("Attachment size must be greater than zero.");
        }

        return new AssignmentSubmissionAttachment
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            SubmissionId = submissionId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            SizeBytes = sizeBytes,
            StorageKey = storageKey.Trim(),
            Sha256Hash = sha256Hash.Trim(),
        };
    }

    public void AttachToSubmission(Guid submissionId) => SubmissionId = submissionId;

    /// <summary>The student removed it after an earlier submission included it; kept so that version stays readable.</summary>
    public bool IsSuperseded { get; private set; }

    public void Supersede() => IsSuperseded = true;
}

/// <summary>
/// Configurable per-class gradebook weights (must sum to 100%).
/// </summary>
public sealed class GradebookWeightConfig : Entity, ITenantEntity, IAuditableEntity
{
    private GradebookWeightConfig()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public decimal AttendanceWeight { get; private set; } = 10m;

    public decimal AssignmentWeight { get; private set; } = 30m;

    public decimal ExamWeight { get; private set; } = 40m;

    public decimal ProgressWeight { get; private set; } = 20m;

    public const int MaxDropLowest = 10;

    public int DropLowestAssignments { get; private set; }

    public int DropLowestProgress { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static GradebookWeightConfig Create(
        Guid classGroupId,
        decimal attendanceWeight,
        decimal assignmentWeight,
        decimal examWeight,
        decimal progressWeight,
        decimal otherGroupsWeight = 0m)
    {
        ValidateWeights(attendanceWeight, assignmentWeight, examWeight, progressWeight, otherGroupsWeight);
        return new GradebookWeightConfig
        {
            ClassGroupId = classGroupId,
            AttendanceWeight = attendanceWeight,
            AssignmentWeight = assignmentWeight,
            ExamWeight = examWeight,
            ProgressWeight = progressWeight,
        };
    }

    public void Update(decimal attendanceWeight, decimal assignmentWeight, decimal examWeight, decimal progressWeight, decimal otherGroupsWeight = 0m)
    {
        ValidateWeights(attendanceWeight, assignmentWeight, examWeight, progressWeight, otherGroupsWeight);
        AttendanceWeight = attendanceWeight;
        AssignmentWeight = assignmentWeight;
        ExamWeight = examWeight;
        ProgressWeight = progressWeight;
    }

    public void SetDropLowest(int assignments, int progress)
    {
        if (assignments is < 0 or > MaxDropLowest || progress is < 0 or > MaxDropLowest)
        {
            throw new DomainException($"The number of dropped grades must be between 0 and {MaxDropLowest}.");
        }

        DropLowestAssignments = assignments;
        DropLowestProgress = progress;
    }

    public void SetLocked(DateTimeOffset? lockedAt) => LockedAt = lockedAt;

    private static void ValidateWeights(decimal att, decimal asg, decimal ex, decimal prog, decimal other)
    {
        if (att < 0m || asg < 0m || ex < 0m || prog < 0m)
        {
            throw new DomainException("Gradebook weights cannot be negative.");
        }

        if (att + asg + ex + prog + other != 100m)
        {
            throw new DomainException("Gradebook weights must sum to exactly 100.");
        }
    }
}

/// <summary>Pure domain service computing normalized 0-10 weighted final scores for the Gradebook.</summary>
public static class GradebookCalculator
{
    /// <summary>
    /// Weighted average on the 0-10 scale after leaving out the lowest grades. At least one grade always counts.
    /// </summary>
    public static decimal Average(IEnumerable<(decimal Score10, decimal Weight)> grades, int dropLowest)
    {
        var all = grades.OrderBy(g => g.Score10).ToList();
        var kept = all.Skip(Math.Clamp(dropLowest, 0, Math.Max(0, all.Count - 1))).ToList();
        return kept.Count == 0
            ? 0m
            : Math.Round(kept.Sum(g => g.Score10 * g.Weight) / kept.Sum(g => g.Weight), 2, MidpointRounding.AwayFromZero);
    }

    public static decimal ComputeFinalScore(
        decimal attendanceScore10,
        decimal assignmentScore10,
        decimal examScore10,
        decimal progressScore10,
        decimal attendanceWeight,
        decimal assignmentWeight,
        decimal examWeight,
        decimal progressWeight,
        IEnumerable<(decimal Score10, decimal Weight)>? otherGroups = null)
    {
        var weighted =
            (attendanceScore10 * attendanceWeight
            + assignmentScore10 * assignmentWeight
            + examScore10 * examWeight
            + progressScore10 * progressWeight
            + (otherGroups?.Sum(g => g.Score10 * g.Weight) ?? 0m)) / 100m;

        return Math.Round(Math.Clamp(weighted, 0m, 10m), 2, MidpointRounding.AwayFromZero);
    }
}
