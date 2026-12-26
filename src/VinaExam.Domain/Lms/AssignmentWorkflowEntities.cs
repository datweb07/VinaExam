using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

[Flags]
public enum AssignmentSubmissionKinds
{
    None = 0,
    Text = 1,
    File = 2,
    Link = 4,
    Any = Text | File | Link,
}

/// <summary>Immutable copy of one submission, written every time a student submits.</summary>
public sealed class AssignmentSubmissionVersion : Entity, ITenantEntity
{
    private AssignmentSubmissionVersion()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid StudentId { get; private set; }

    public int VersionNumber { get; private set; }

    public string? TextContent { get; private set; }

    public string? FileUrl { get; private set; }

    /// <summary>JSON array of {id, fileName, sizeBytes} as they were at submission time.</summary>
    public string FilesJson { get; private set; } = "[]";

    public bool IsLate { get; private set; }

    public Guid SubmittedByStudentId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public static AssignmentSubmissionVersion Capture(
        AssignmentSubmission submission,
        Guid submittedByStudentId,
        string filesJson)
    {
        ArgumentNullException.ThrowIfNull(submission);
        return new AssignmentSubmissionVersion
        {
            AssignmentId = submission.AssignmentId,
            StudentId = submission.StudentId,
            VersionNumber = submission.SubmissionCount,
            TextContent = submission.TextContent,
            FileUrl = submission.FileUrl,
            FilesJson = filesJson,
            IsLate = submission.Status == AssignmentSubmissionStatus.Late,
            SubmittedByStudentId = submittedByStudentId,
            SubmittedAt = submission.SubmittedAt,
        };
    }
}

/// <summary>Different dates or extra tries for one student or one teacher-managed study group.</summary>
public sealed class AssignmentOverride : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AssignmentOverride()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid? StudentId { get; private set; }

    public Guid? StudyGroupId { get; private set; }

    public DateTimeOffset? DueAt { get; private set; }

    public DateTimeOffset? CutoffAt { get; private set; }

    public int ExtraSubmissions { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AssignmentOverride Create(
        Guid assignmentId,
        Guid? studentId,
        Guid? studyGroupId,
        DateTimeOffset? dueAt,
        DateTimeOffset? cutoffAt,
        int extraSubmissions)
    {
        if (studentId.HasValue == studyGroupId.HasValue)
        {
            throw new DomainException("An exception applies to exactly one student or one group.");
        }

        var item = new AssignmentOverride
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            StudyGroupId = studyGroupId,
        };
        item.Update(dueAt, cutoffAt, extraSubmissions);
        return item;
    }

    public void Update(DateTimeOffset? dueAt, DateTimeOffset? cutoffAt, int extraSubmissions)
    {
        if (cutoffAt < dueAt)
        {
            throw new DomainException("The cut-off time cannot be before the due date.");
        }

        if (extraSubmissions is < 0 or > 20)
        {
            throw new DomainException("Extra submissions must be between 0 and 20.");
        }

        DueAt = dueAt?.ToUniversalTime();
        CutoffAt = cutoffAt?.ToUniversalTime();
        ExtraSubmissions = extraSubmissions;
    }
}

/// <summary>Private teacher–student conversation on one student's work.</summary>
public sealed class SubmissionComment : Entity, ITenantEntity, IAuditableEntity
{
    public const int MaxBodyLength = 2000;

    private SubmissionComment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid AuthorUserId { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static SubmissionComment Create(Guid assignmentId, Guid studentId, Guid authorUserId, string body)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        return new SubmissionComment
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            AuthorUserId = authorUserId,
            Body = body.Trim(),
        };
    }
}

/// <summary>Dates and limits that apply to one student after overrides and approved extensions.</summary>
public sealed record AssignmentSchedule(DateTimeOffset DueAt, DateTimeOffset? CutoffAt, int MaxSubmissions)
{
    /// <summary>The student's own exception beats a group one; an approved extension only ever moves dates later.</summary>
    public static AssignmentSchedule Resolve(
        Assignment assignment,
        IEnumerable<AssignmentOverride> overrides,
        DateTimeOffset? approvedExtensionDueAt)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        var chosen = overrides
            .Where(o => o.AssignmentId == assignment.Id)
            .OrderByDescending(o => o.StudentId.HasValue)
            .ThenByDescending(o => o.DueAt ?? DateTimeOffset.MinValue)
            .FirstOrDefault();

        var dueAt = chosen?.DueAt ?? assignment.DueAt;
        if (approvedExtensionDueAt > dueAt)
        {
            dueAt = approvedExtensionDueAt.Value;
        }

        var cutoffAt = chosen?.CutoffAt ?? assignment.CutoffAt;
        if (cutoffAt < dueAt)
        {
            cutoffAt = dueAt;
        }

        var maxSubmissions = assignment.MaxSubmissions == 0
            ? 0
            : assignment.MaxSubmissions + (chosen?.ExtraSubmissions ?? 0);
        return new AssignmentSchedule(dueAt, cutoffAt, maxSubmissions);
    }

    public bool IsClosed(DateTimeOffset now, bool allowLateSubmission) =>
        CutoffAt.HasValue ? now > CutoffAt || (now > DueAt && !allowLateSubmission) : now > DueAt && !allowLateSubmission;
}
