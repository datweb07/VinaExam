using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

/// <summary>
/// ADR-057: Granular per-class Teaching Assistant (TA) assignment.
/// Allows a Teacher user to assist a specific ClassGroup with restricted permissions.
/// </summary>
public sealed class ClassTeachingAssistant : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private ClassTeachingAssistant()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid UserId { get; private set; }

    public bool CanTakeAttendance { get; private set; } = true;

    public bool CanGradeAssignments { get; private set; }

    public bool CanManageMaterials { get; private set; } = true;

    public bool CanViewRoster { get; private set; } = true;

    public bool CanModerateDiscussions { get; private set; } = true;

    public bool CanEditGradebook { get; private set; }

    public bool IsActive { get; private set; } = true;

    public Guid AssignedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassTeachingAssistant Create(
        Guid classGroupId,
        Guid userId,
        Guid assignedByUserId,
        bool canTakeAttendance = true,
        bool canGradeAssignments = false,
        bool canManageMaterials = true,
        bool canViewRoster = true,
        bool canModerateDiscussions = true,
        bool canEditGradebook = false)
    {
        return new ClassTeachingAssistant
        {
            ClassGroupId = classGroupId,
            UserId = userId,
            AssignedByUserId = assignedByUserId,
            CanTakeAttendance = canTakeAttendance,
            CanGradeAssignments = canGradeAssignments,
            CanManageMaterials = canManageMaterials,
            CanViewRoster = canViewRoster,
            CanModerateDiscussions = canModerateDiscussions,
            CanEditGradebook = canEditGradebook,
            IsActive = true,
        };
    }

    public void UpdatePermissions(
        bool canTakeAttendance,
        bool canGradeAssignments,
        bool canManageMaterials,
        bool canViewRoster,
        bool canModerateDiscussions,
        bool canEditGradebook,
        bool isActive = true)
    {
        CanTakeAttendance = canTakeAttendance;
        CanGradeAssignments = canGradeAssignments;
        CanManageMaterials = canManageMaterials;
        CanViewRoster = canViewRoster;
        CanModerateDiscussions = canModerateDiscussions;
        CanEditGradebook = canEditGradebook;
        IsActive = isActive;
    }

    public void Deactivate() => IsActive = false;
}

public enum ConferenceSlotStatus
{
    Open = 0,
    Booked = 1,
    Cancelled = 2,
    Completed = 3,
}

/// <summary>
/// ADR-061: Parent-Teacher conference booking slot managed by a Teacher.
/// </summary>
public sealed class ConferenceSlot : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private ConferenceSlot()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid TeacherId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public string? LocationOrMeetingUrl { get; private set; }

    public string? Notes { get; private set; }

    public ConferenceSlotStatus Status { get; private set; } = ConferenceSlotStatus.Open;

    public Guid? BookedByParentUserId { get; private set; }

    public Guid? StudentId { get; private set; }

    public DateTimeOffset? BookedAt { get; private set; }

    public string? ParentNote { get; private set; }

    public string? TeacherSummary { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ConferenceSlot Create(
        Guid teacherId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        Guid? classGroupId = null,
        string? locationOrMeetingUrl = null,
        string? notes = null)
    {
        if (endsAt <= startsAt)
        {
            throw new DomainException("Conference slot end time must be after start time.");
        }

        return new ConferenceSlot
        {
            TeacherId = teacherId,
            ClassGroupId = classGroupId,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            LocationOrMeetingUrl = string.IsNullOrWhiteSpace(locationOrMeetingUrl) ? null : locationOrMeetingUrl.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = ConferenceSlotStatus.Open,
        };
    }

    public void Book(Guid parentUserId, Guid studentId, DateTimeOffset nowUtc, string? parentNote = null)
    {
        if (Status != ConferenceSlotStatus.Open)
        {
            throw new DomainException("This conference slot is no longer available.");
        }

        BookedByParentUserId = parentUserId;
        StudentId = studentId;
        BookedAt = nowUtc;
        ParentNote = string.IsNullOrWhiteSpace(parentNote) ? null : parentNote.Trim();
        Status = ConferenceSlotStatus.Booked;
    }

    public void ReleaseBooking()
    {
        if (Status != ConferenceSlotStatus.Booked)
        {
            throw new DomainException("Only a booked slot can be released.");
        }

        BookedByParentUserId = null;
        StudentId = null;
        BookedAt = null;
        ParentNote = null;
        Status = ConferenceSlotStatus.Open;
    }

    public void Cancel(string? reason = null)
    {
        Status = ConferenceSlotStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Notes = reason.Trim();
        }
    }

    public void Complete(string? teacherSummary)
    {
        Status = ConferenceSlotStatus.Completed;
        TeacherSummary = string.IsNullOrWhiteSpace(teacherSummary) ? null : teacherSummary.Trim();
    }
}

/// <summary>
/// ADR-062: Named student study group inside a ClassGroup for group assignments.
/// </summary>
public sealed class ClassStudyGroup : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ClassStudyGroup()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassStudyGroup Create(Guid classGroupId, string name, Guid createdByUserId, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new ClassStudyGroup
        {
            ClassGroupId = classGroupId,
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CreatedByUserId = createdByUserId,
        };
    }

    public void Update(string name, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}

public sealed class ClassStudyGroupMember : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ClassStudyGroupMember()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudyGroupId { get; private set; }

    public Guid StudentId { get; private set; }

    public bool IsLeader { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ClassStudyGroupMember Create(Guid studyGroupId, Guid studentId, bool isLeader = false)
    {
        return new ClassStudyGroupMember
        {
            StudyGroupId = studyGroupId,
            StudentId = studentId,
            IsLeader = isLeader,
        };
    }

    public void SetLeader(bool isLeader) => IsLeader = isLeader;
}

public enum LearningOutcomeTargetType
{
    Question = 0,
    Assignment = 1,
}

/// <summary>
/// ADR-062: Course Learning Outcome (CLO/LO) definition for outcome attainment tracking.
/// </summary>
public sealed class LearningOutcome : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private LearningOutcome()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid CourseId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public int DisplayOrder { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static LearningOutcome Create(
        Guid courseId,
        string code,
        string title,
        string? description = null,
        int displayOrder = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        return new LearningOutcome
        {
            CourseId = courseId,
            Code = code.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DisplayOrder = Math.Max(0, displayOrder),
        };
    }

    public void Update(string code, string title, string? description, int displayOrder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Code = code.Trim().ToUpperInvariant();
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        DisplayOrder = Math.Max(0, displayOrder);
    }
}

public sealed class LearningOutcomeMapping : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private LearningOutcomeMapping()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid LearningOutcomeId { get; private set; }

    public LearningOutcomeTargetType TargetType { get; private set; }

    public Guid TargetId { get; private set; }

    public decimal Weight { get; private set; } = 1.0m;

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static LearningOutcomeMapping Create(
        Guid learningOutcomeId,
        LearningOutcomeTargetType targetType,
        Guid targetId,
        decimal weight = 1.0m)
    {
        if (weight <= 0m || weight > 10m)
        {
            throw new DomainException("Mapping weight must be between 0.01 and 10.");
        }

        return new LearningOutcomeMapping
        {
            LearningOutcomeId = learningOutcomeId,
            TargetType = targetType,
            TargetId = targetId,
            Weight = weight,
        };
    }

    public void UpdateWeight(decimal weight)
    {
        if (weight <= 0m || weight > 10m)
        {
            throw new DomainException("Mapping weight must be between 0.01 and 10.");
        }

        Weight = weight;
    }
}
