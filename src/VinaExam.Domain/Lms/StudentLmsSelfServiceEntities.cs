using System.Security.Cryptography;
using System.Text;
using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum StudentRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
}

public enum EnrollmentRequestType
{
    Enroll = 1,
    Hold = 2,
    Transfer = 3,
}

public sealed class StudentMaterialProgress : Entity, ITenantEntity, IAuditableEntity
{
    private StudentMaterialProgress()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>Set for learning materials; null when the row tracks another kind of course item.</summary>
    public Guid? LearningMaterialId { get; private set; }

    /// <summary>Set for pages and other course items that have no learning material behind them.</summary>
    public Guid? ContentItemId { get; private set; }

    public bool IsCompleted { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsFavorite { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentMaterialProgress Create(
        Guid studentId,
        Guid learningMaterialId,
        bool isCompleted,
        bool isFavorite,
        DateTimeOffset now) =>
        new()
        {
            StudentId = studentId,
            LearningMaterialId = learningMaterialId,
            IsCompleted = isCompleted,
            CompletedAt = isCompleted ? now : null,
            IsFavorite = isFavorite,
        };

    public static StudentMaterialProgress CreateForItem(Guid studentId, Guid contentItemId, bool isCompleted, DateTimeOffset now) =>
        new()
        {
            StudentId = studentId,
            ContentItemId = contentItemId,
            IsCompleted = isCompleted,
            CompletedAt = isCompleted ? now : null,
        };

    public void Update(bool isCompleted, bool isFavorite, DateTimeOffset now)
    {
        IsCompleted = isCompleted;
        CompletedAt = isCompleted ? (CompletedAt ?? now) : null;
        IsFavorite = isFavorite;
    }
}

public sealed class ClassDiscussionPost : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ClassDiscussionPost()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid? ParentPostId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string AuthorDisplayName { get; private set; } = string.Empty;

    public string AuthorRole { get; private set; } = string.Empty;

    public string? Title { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public bool IsHiddenByModerator { get; private set; }

    public int ReportCount { get; private set; }

    public string? ModerationNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassDiscussionPost Create(
        Guid classGroupId,
        Guid authorUserId,
        string authorDisplayName,
        string authorRole,
        string content,
        string? title = null,
        Guid? parentPostId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        return new ClassDiscussionPost
        {
            ClassGroupId = classGroupId,
            ParentPostId = parentPostId,
            AuthorUserId = authorUserId,
            AuthorDisplayName = authorDisplayName.Trim(),
            AuthorRole = authorRole.Trim(),
            Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim(),
            Content = content.Trim(),
        };
    }

    public void Report() => ReportCount++;

    public void Moderate(bool hide, string? note)
    {
        IsHiddenByModerator = hide;
        ModerationNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}

public sealed class StudentLeaveRequest : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private StudentLeaveRequest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid? ClassSessionId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string? AttachmentUrl { get; private set; }

    public string? MakeupPreference { get; private set; }

    public StudentRequestStatus Status { get; private set; } = StudentRequestStatus.Pending;

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentLeaveRequest Create(
        Guid classGroupId,
        Guid studentId,
        string reason,
        Guid? classSessionId = null,
        string? attachmentUrl = null,
        string? makeupPreference = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new StudentLeaveRequest
        {
            ClassGroupId = classGroupId,
            ClassSessionId = classSessionId,
            StudentId = studentId,
            Reason = reason.Trim(),
            AttachmentUrl = string.IsNullOrWhiteSpace(attachmentUrl) ? null : attachmentUrl.Trim(),
            MakeupPreference = string.IsNullOrWhiteSpace(makeupPreference) ? null : makeupPreference.Trim(),
            Status = StudentRequestStatus.Pending,
        };
    }

    public void Resolve(bool approve, Guid reviewerUserId, string? reviewNote, DateTimeOffset now)
    {
        if (Status != StudentRequestStatus.Pending)
        {
            throw new DomainException("This leave request has already been resolved.");
        }

        Status = approve ? StudentRequestStatus.Approved : StudentRequestStatus.Rejected;
        ReviewedByUserId = reviewerUserId;
        ReviewedAt = now;
        ReviewNote = string.IsNullOrWhiteSpace(reviewNote) ? null : reviewNote.Trim();
    }
}

public sealed class StudentEnrollmentRequest : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private StudentEnrollmentRequest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public EnrollmentRequestType RequestType { get; private set; }

    public Guid? TargetClassGroupId { get; private set; }

    public Guid? FromClassGroupId { get; private set; }

    public string? Reason { get; private set; }

    public StudentRequestStatus Status { get; private set; } = StudentRequestStatus.Pending;

    public Guid? ReviewedByUserId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentEnrollmentRequest Create(
        Guid studentId,
        EnrollmentRequestType requestType,
        Guid? targetClassGroupId,
        Guid? fromClassGroupId,
        string? reason)
    {
        if (requestType == EnrollmentRequestType.Enroll && !targetClassGroupId.HasValue)
        {
            throw new DomainException("Target class is required for an enrollment request.");
        }

        if (requestType == EnrollmentRequestType.Hold && !fromClassGroupId.HasValue)
        {
            throw new DomainException("Current class is required for a hold request.");
        }

        if (requestType == EnrollmentRequestType.Transfer && (!fromClassGroupId.HasValue || !targetClassGroupId.HasValue))
        {
            throw new DomainException("Both current and target classes are required for a transfer request.");
        }

        return new StudentEnrollmentRequest
        {
            StudentId = studentId,
            RequestType = requestType,
            TargetClassGroupId = targetClassGroupId,
            FromClassGroupId = fromClassGroupId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Status = StudentRequestStatus.Pending,
        };
    }

    public void Resolve(bool approve, Guid reviewerUserId, string? reviewNote, DateTimeOffset now)
    {
        if (Status != StudentRequestStatus.Pending)
        {
            throw new DomainException("This enrollment request has already been resolved.");
        }

        Status = approve ? StudentRequestStatus.Approved : StudentRequestStatus.Rejected;
        ReviewedByUserId = reviewerUserId;
        ReviewedAt = now;
        ReviewNote = string.IsNullOrWhiteSpace(reviewNote) ? null : reviewNote.Trim();
    }
}

public sealed class ClassFeedbackSurvey : Entity, ITenantEntity, IAuditableEntity
{
    private ClassFeedbackSurvey()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    /// <summary>One-way SHA-256 hash of (TenantId, ClassGroupId, StudentId) preventing duplicates while keeping feedback anonymous.</summary>
    public string StudentHash { get; private set; } = string.Empty;

    public int Rating { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static string ComputeAnonymousHash(Guid tenantId, Guid classGroupId, Guid studentId)
    {
        var raw = $"{tenantId:N}:{classGroupId:N}:{studentId:N}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes);
    }

    public static ClassFeedbackSurvey Create(
        Guid tenantId,
        Guid classGroupId,
        Guid studentId,
        int rating,
        string? comment,
        DateTimeOffset now)
    {
        if (rating is < 1 or > 5)
        {
            throw new DomainException("Survey rating must be between 1 and 5.");
        }

        return new ClassFeedbackSurvey
        {
            ClassGroupId = classGroupId,
            StudentHash = ComputeAnonymousHash(tenantId, classGroupId, studentId),
            Rating = rating,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            SubmittedAt = now,
        };
    }
}
