using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum TeacherScheduleRequestType
{
    Leave = 1,
    Reschedule = 2,
}

public enum TeacherScheduleRequestStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
}

/// <summary>
/// Per-session teaching logbook ("Sổ đầu bài") linked to a ClassSession and its AttendanceRecords.
/// </summary>
public sealed class SessionLogbook : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private SessionLogbook()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassSessionId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid TeacherId { get; private set; }

    public string TopicTaught { get; private set; } = string.Empty;

    public string LessonSummary { get; private set; } = string.Empty;

    public string? HomeworkAssigned { get; private set; }

    public string? GeneralRemarks { get; private set; }

    /// <summary>When true, students in the class can view TopicTaught, LessonSummary, and HomeworkAssigned (never GeneralRemarks).</summary>
    public bool ShareHomeworkWithStudents { get; private set; } = true;

    public DateTimeOffset LoggedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static SessionLogbook Create(
        Guid classSessionId,
        Guid classGroupId,
        Guid teacherId,
        string topicTaught,
        string lessonSummary,
        string? homeworkAssigned,
        string? generalRemarks,
        bool shareHomeworkWithStudents,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topicTaught);
        ArgumentException.ThrowIfNullOrWhiteSpace(lessonSummary);

        return new SessionLogbook
        {
            ClassSessionId = classSessionId,
            ClassGroupId = classGroupId,
            TeacherId = teacherId,
            TopicTaught = topicTaught.Trim(),
            LessonSummary = lessonSummary.Trim(),
            HomeworkAssigned = string.IsNullOrWhiteSpace(homeworkAssigned) ? null : homeworkAssigned.Trim(),
            GeneralRemarks = string.IsNullOrWhiteSpace(generalRemarks) ? null : generalRemarks.Trim(),
            ShareHomeworkWithStudents = shareHomeworkWithStudents,
            LoggedAt = now,
        };
    }

    public void Update(
        string topicTaught,
        string lessonSummary,
        string? homeworkAssigned,
        string? generalRemarks,
        bool shareHomeworkWithStudents,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topicTaught);
        ArgumentException.ThrowIfNullOrWhiteSpace(lessonSummary);

        TopicTaught = topicTaught.Trim();
        LessonSummary = lessonSummary.Trim();
        HomeworkAssigned = string.IsNullOrWhiteSpace(homeworkAssigned) ? null : homeworkAssigned.Trim();
        GeneralRemarks = string.IsNullOrWhiteSpace(generalRemarks) ? null : generalRemarks.Trim();
        ShareHomeworkWithStudents = shareHomeworkWithStudents;
        LoggedAt = now;
    }
}

/// <summary>
/// Structured syllabus / lesson plan item per class (Pro feature: lms.lesson_plans).
/// </summary>
public sealed class LessonPlanItem : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private LessonPlanItem()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public int OrderIndex { get; private set; }

    public int SessionNumber { get; private set; } = 1;

    public string Title { get; private set; } = string.Empty;

    public string? Objectives { get; private set; }

    public Guid? LinkedMaterialId { get; private set; }

    public Guid? LinkedAssignmentId { get; private set; }

    public bool IsCompleted { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static LessonPlanItem Create(
        Guid classGroupId,
        int orderIndex,
        int sessionNumber,
        string title,
        string? objectives = null,
        Guid? linkedMaterialId = null,
        Guid? linkedAssignmentId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (sessionNumber <= 0)
        {
            throw new DomainException("Session number must be greater than zero.");
        }

        return new LessonPlanItem
        {
            ClassGroupId = classGroupId,
            OrderIndex = Math.Max(0, orderIndex),
            SessionNumber = sessionNumber,
            Title = title.Trim(),
            Objectives = string.IsNullOrWhiteSpace(objectives) ? null : objectives.Trim(),
            LinkedMaterialId = linkedMaterialId,
            LinkedAssignmentId = linkedAssignmentId,
        };
    }

    public void Update(
        int orderIndex,
        int sessionNumber,
        string title,
        string? objectives,
        Guid? linkedMaterialId,
        Guid? linkedAssignmentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (sessionNumber <= 0)
        {
            throw new DomainException("Session number must be greater than zero.");
        }

        OrderIndex = Math.Max(0, orderIndex);
        SessionNumber = sessionNumber;
        Title = title.Trim();
        Objectives = string.IsNullOrWhiteSpace(objectives) ? null : objectives.Trim();
        LinkedMaterialId = linkedMaterialId;
        LinkedAssignmentId = linkedAssignmentId;
    }

    public void SetCompleted(bool completed, DateTimeOffset now)
    {
        IsCompleted = completed;
        CompletedAt = completed ? now : null;
    }
}

/// <summary>
/// Teacher-submitted request for session leave (with optional substitute) or reschedule/makeup, resolved by Admin.
/// </summary>
public sealed class TeacherScheduleRequest : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private TeacherScheduleRequest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid TeacherId { get; private set; }

    public Guid ClassSessionId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public TeacherScheduleRequestType RequestType { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid? ProposedSubstituteTeacherId { get; private set; }

    public DateTimeOffset? ProposedMakeupStartsAt { get; private set; }

    public DateTimeOffset? ProposedMakeupEndsAt { get; private set; }

    public Guid? ProposedClassroomId { get; private set; }

    public TeacherScheduleRequestStatus Status { get; private set; } = TeacherScheduleRequestStatus.Pending;

    public Guid? ReviewedByAdminId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? AdminNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static TeacherScheduleRequest Create(
        Guid teacherId,
        Guid classSessionId,
        Guid classGroupId,
        TeacherScheduleRequestType requestType,
        string reason,
        Guid? proposedSubstituteTeacherId = null,
        DateTimeOffset? proposedMakeupStartsAt = null,
        DateTimeOffset? proposedMakeupEndsAt = null,
        Guid? proposedClassroomId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (proposedMakeupStartsAt.HasValue && proposedMakeupEndsAt.HasValue
            && proposedMakeupEndsAt.Value <= proposedMakeupStartsAt.Value)
        {
            throw new DomainException("Proposed makeup end time must be after start time.");
        }

        return new TeacherScheduleRequest
        {
            TeacherId = teacherId,
            ClassSessionId = classSessionId,
            ClassGroupId = classGroupId,
            RequestType = requestType,
            Reason = reason.Trim(),
            ProposedSubstituteTeacherId = proposedSubstituteTeacherId,
            ProposedMakeupStartsAt = proposedMakeupStartsAt?.ToUniversalTime(),
            ProposedMakeupEndsAt = proposedMakeupEndsAt?.ToUniversalTime(),
            ProposedClassroomId = proposedClassroomId,
            Status = TeacherScheduleRequestStatus.Pending,
        };
    }

    public void Resolve(bool approve, Guid adminId, string? adminNote, DateTimeOffset now)
    {
        if (Status != TeacherScheduleRequestStatus.Pending)
        {
            throw new DomainException("This schedule request has already been resolved.");
        }

        if (!approve && string.IsNullOrWhiteSpace(adminNote))
        {
            throw new DomainException("A note/reason is required when rejecting a teacher schedule request.");
        }

        Status = approve ? TeacherScheduleRequestStatus.Approved : TeacherScheduleRequestStatus.Rejected;
        ReviewedByAdminId = adminId;
        ReviewedAt = now;
        AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
    }
}
