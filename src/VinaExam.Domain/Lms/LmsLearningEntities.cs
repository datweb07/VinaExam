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
        bool isPinned = false)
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
        };
    }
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
        string? description = null)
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
            UploadedByUserId = uploadedByUserId,
        };
    }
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
        string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (maxScore <= 0m)
        {
            throw new DomainException("Assignment max score must be greater than zero.");
        }

        return new Assignment
        {
            ClassGroupId = classGroupId,
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DueAt = dueAt,
            MaxScore = maxScore,
            AllowLateSubmission = allowLateSubmission,
            CreatedByTeacherId = createdByTeacherId,
        };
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

    public string? TextContent { get; private set; }

    public string? FileUrl { get; private set; }

    public AssignmentSubmissionStatus Status { get; private set; } = AssignmentSubmissionStatus.Submitted;

    public DateTimeOffset SubmittedAt { get; private set; }

    public decimal? Score { get; private set; }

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
        string? fileUrl)
    {
        if (string.IsNullOrWhiteSpace(textContent) && string.IsNullOrWhiteSpace(fileUrl))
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
        string? fileUrl)
    {
        if (Status == AssignmentSubmissionStatus.Graded)
        {
            throw new DomainException("This assignment has already been graded and cannot be resubmitted.");
        }

        if (string.IsNullOrWhiteSpace(textContent) && string.IsNullOrWhiteSpace(fileUrl))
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
    }

    public void Grade(decimal score, decimal maxScore, string? feedback, Guid teacherId, DateTimeOffset now)
    {
        if (score < 0m || score > maxScore)
        {
            throw new DomainException($"Assignment score ({score}) must be between 0 and {maxScore}.");
        }

        Score = score;
        Feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        GradedByTeacherId = teacherId;
        GradedAt = now;
        Status = AssignmentSubmissionStatus.Graded;
    }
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

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static GradebookWeightConfig Create(
        Guid classGroupId,
        decimal attendanceWeight,
        decimal assignmentWeight,
        decimal examWeight,
        decimal progressWeight)
    {
        ValidateWeights(attendanceWeight, assignmentWeight, examWeight, progressWeight);
        return new GradebookWeightConfig
        {
            ClassGroupId = classGroupId,
            AttendanceWeight = attendanceWeight,
            AssignmentWeight = assignmentWeight,
            ExamWeight = examWeight,
            ProgressWeight = progressWeight,
        };
    }

    public void Update(decimal attendanceWeight, decimal assignmentWeight, decimal examWeight, decimal progressWeight)
    {
        ValidateWeights(attendanceWeight, assignmentWeight, examWeight, progressWeight);
        AttendanceWeight = attendanceWeight;
        AssignmentWeight = assignmentWeight;
        ExamWeight = examWeight;
        ProgressWeight = progressWeight;
    }

    private static void ValidateWeights(decimal att, decimal asg, decimal ex, decimal prog)
    {
        if (att < 0m || asg < 0m || ex < 0m || prog < 0m)
        {
            throw new DomainException("Gradebook weights cannot be negative.");
        }

        if (att + asg + ex + prog != 100m)
        {
            throw new DomainException("Gradebook weights must sum to exactly 100.");
        }
    }
}

/// <summary>Pure domain service computing normalized 0-10 weighted final scores for the Gradebook.</summary>
public static class GradebookCalculator
{
    public static decimal ComputeFinalScore(
        decimal attendanceScore10,
        decimal assignmentScore10,
        decimal examScore10,
        decimal progressScore10,
        decimal attendanceWeight,
        decimal assignmentWeight,
        decimal examWeight,
        decimal progressWeight)
    {
        var weighted =
            (attendanceScore10 * attendanceWeight
            + assignmentScore10 * assignmentWeight
            + examScore10 * examWeight
            + progressScore10 * progressWeight) / 100m;

        return Math.Round(Math.Clamp(weighted, 0m, 10m), 2, MidpointRounding.AwayFromZero);
    }
}
