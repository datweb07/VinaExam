using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum ExtensionRequestStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// Student request to extend an assignment's due date (Phase 9.1, ADR-065).
/// </summary>
public sealed class AssignmentExtensionRequest : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AssignmentExtensionRequest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public Guid StudentId { get; private set; }

    public DateTimeOffset OriginalDueAt { get; private set; }

    public DateTimeOffset RequestedDueAt { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public ExtensionRequestStatus Status { get; private set; } = ExtensionRequestStatus.Pending;

    public Guid? ResolvedByTeacherId { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public string? TeacherNote { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AssignmentExtensionRequest Create(
        Guid assignmentId,
        Guid studentId,
        DateTimeOffset originalDueAt,
        DateTimeOffset requestedDueAt,
        string reason)
    {
        if (requestedDueAt <= originalDueAt)
        {
            throw new DomainException("Requested due date must be after the original due date.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("A reason is required when requesting an assignment extension.");
        }

        var trimmed = reason.Trim();
        if (trimmed.Length > 1000)
        {
            throw new DomainException("Extension reason cannot exceed 1000 characters.");
        }

        return new AssignmentExtensionRequest
        {
            AssignmentId = assignmentId,
            StudentId = studentId,
            OriginalDueAt = originalDueAt,
            RequestedDueAt = requestedDueAt,
            Reason = trimmed,
            Status = ExtensionRequestStatus.Pending,
        };
    }

    public void Resolve(bool approve, Guid teacherId, string? teacherNote, DateTimeOffset now, DateTimeOffset? approvedDueAt = null)
    {
        if (Status != ExtensionRequestStatus.Pending)
        {
            throw new DomainException("This extension request has already been resolved.");
        }

        if (approve && approvedDueAt.HasValue)
        {
            if (approvedDueAt.Value <= OriginalDueAt)
            {
                throw new DomainException("Approved due date must be after the original due date.");
            }

            RequestedDueAt = approvedDueAt.Value;
        }

        Status = approve ? ExtensionRequestStatus.Approved : ExtensionRequestStatus.Rejected;
        ResolvedByTeacherId = teacherId;
        ResolvedAt = now;
        TeacherNote = string.IsNullOrWhiteSpace(teacherNote) ? null : teacherNote.Trim();
    }
}

/// <summary>
/// Strictly private per-session personal study note owned by a student (Phase 9.2, ADR-065).
/// Never visible to teachers, parents, or peers.
/// </summary>
public sealed class StudentSessionNote : Entity, ITenantEntity, IAuditableEntity
{
    private StudentSessionNote()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassSessionId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? KeyTakeaways { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentSessionNote Create(Guid classSessionId, Guid studentId, string content, string? keyTakeaways = null)
    {
        var note = new StudentSessionNote
        {
            ClassSessionId = classSessionId,
            StudentId = studentId,
        };
        note.Update(content, keyTakeaways);
        return note;
    }

    public void Update(string content, string? keyTakeaways)
    {
        var trimmedContent = content?.Trim() ?? string.Empty;
        if (trimmedContent.Length > 4000)
        {
            throw new DomainException("Session note content cannot exceed 4000 characters.");
        }

        var trimmedTakeaways = string.IsNullOrWhiteSpace(keyTakeaways) ? null : keyTakeaways.Trim();
        if (trimmedTakeaways is not null && trimmedTakeaways.Length > 1000)
        {
            throw new DomainException("Key takeaways cannot exceed 1000 characters.");
        }

        Content = trimmedContent;
        KeyTakeaways = trimmedTakeaways;
    }
}

/// <summary>
/// Per-user Google Calendar OAuth 2.0 connection for free two-way sync (Phase 9.4, ADR-065).
/// Deliberately NOT marked IAuditLogged so OAuth tokens are never serialized to AuditLogs.
/// </summary>
public sealed class UserCalendarConnection : Entity, ITenantEntity, IAuditableEntity
{
    private UserCalendarConnection()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    public string Provider { get; private set; } = "Google";

    public string? ExternalAccountEmail { get; private set; }

    public string CalendarId { get; private set; } = "primary";

    public string AccessToken { get; private set; } = string.Empty;

    public string? RefreshToken { get; private set; }

    public DateTimeOffset TokenExpiresAt { get; private set; }

    public bool SyncTwoWayEnabled { get; private set; } = true;

    public DateTimeOffset? LastSyncedAt { get; private set; }

    public string? LastSyncSummary { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static UserCalendarConnection Create(
        Guid userId,
        string accessToken,
        string? refreshToken,
        DateTimeOffset tokenExpiresAt,
        string? externalAccountEmail = null)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new DomainException("Access token is required.");
        }

        return new UserCalendarConnection
        {
            UserId = userId,
            Provider = "Google",
            CalendarId = "primary",
            AccessToken = accessToken,
            RefreshToken = string.IsNullOrWhiteSpace(refreshToken) ? null : refreshToken,
            TokenExpiresAt = tokenExpiresAt,
            ExternalAccountEmail = string.IsNullOrWhiteSpace(externalAccountEmail) ? null : externalAccountEmail.Trim(),
            SyncTwoWayEnabled = true,
        };
    }

    public void UpdateTokens(string accessToken, string? refreshToken, DateTimeOffset tokenExpiresAt, string? externalAccountEmail = null)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new DomainException("Access token is required.");
        }

        AccessToken = accessToken;
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            RefreshToken = refreshToken;
        }

        TokenExpiresAt = tokenExpiresAt;
        if (!string.IsNullOrWhiteSpace(externalAccountEmail))
        {
            ExternalAccountEmail = externalAccountEmail.Trim();
        }
    }

    public void RecordSync(DateTimeOffset syncedAt, string? summary)
    {
        LastSyncedAt = syncedAt;
        LastSyncSummary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
    }
}

/// <summary>
/// Personal student learning goal for a Course Learning Outcome (Phase 9.5, ADR-065).
/// </summary>
public sealed class StudentOutcomeGoal : Entity, ITenantEntity, IAuditableEntity
{
    private StudentOutcomeGoal()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid LearningOutcomeId { get; private set; }

    public decimal TargetPercent { get; private set; } = 80m;

    public DateOnly? TargetDate { get; private set; }

    public string? PersonalPlan { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentOutcomeGoal Create(
        Guid studentId,
        Guid learningOutcomeId,
        decimal targetPercent,
        DateOnly? targetDate,
        string? personalPlan)
    {
        var goal = new StudentOutcomeGoal
        {
            StudentId = studentId,
            LearningOutcomeId = learningOutcomeId,
        };
        goal.Update(targetPercent, targetDate, personalPlan);
        return goal;
    }

    public void Update(decimal targetPercent, DateOnly? targetDate, string? personalPlan)
    {
        if (targetPercent < 1m || targetPercent > 100m)
        {
            throw new DomainException("Target percentage must be between 1 and 100.");
        }

        var trimmedPlan = string.IsNullOrWhiteSpace(personalPlan) ? null : personalPlan.Trim();
        if (trimmedPlan is not null && trimmedPlan.Length > 500)
        {
            throw new DomainException("Personal plan cannot exceed 500 characters.");
        }

        TargetPercent = Math.Round(targetPercent, 1);
        TargetDate = targetDate;
        PersonalPlan = trimmedPlan;
    }
}

/// <summary>
/// Student-created peer self-study group inside an enrolled class (Phase 9.6, ADR-065).
/// Distinct from teacher-managed ClassStudyGroups. Minor-safe: roster exposes full names only (ADR-051).
/// </summary>
public sealed class StudentSelfStudyGroup : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private StudentSelfStudyGroup()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid CreatorStudentId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? StudyGoal { get; private set; }

    public string JoinCode { get; private set; } = string.Empty;

    public int MaxMembers { get; private set; } = 8;

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentSelfStudyGroup Create(
        Guid classGroupId,
        Guid creatorStudentId,
        string name,
        string? studyGoal,
        string joinCode,
        int maxMembers = 8)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("Study group name is required.");
        }

        var trimmedName = name.Trim();
        if (trimmedName.Length > 120)
        {
            throw new DomainException("Study group name cannot exceed 120 characters.");
        }

        var trimmedGoal = string.IsNullOrWhiteSpace(studyGoal) ? null : studyGoal.Trim();
        if (trimmedGoal is not null && trimmedGoal.Length > 400)
        {
            throw new DomainException("Study goal cannot exceed 400 characters.");
        }

        if (maxMembers is < 2 or > 20)
        {
            throw new DomainException("Max members must be between 2 and 20.");
        }

        return new StudentSelfStudyGroup
        {
            ClassGroupId = classGroupId,
            CreatorStudentId = creatorStudentId,
            Name = trimmedName,
            StudyGoal = trimmedGoal,
            JoinCode = joinCode.Trim().ToUpperInvariant(),
            MaxMembers = maxMembers,
        };
    }

    public void SoftDelete(DateTimeOffset now)
    {
        IsDeleted = true;
        DeletedAt = now;
    }
}

public sealed class StudentSelfStudyGroupMember : Entity, ITenantEntity, IAuditableEntity
{
    private StudentSelfStudyGroupMember()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid SelfStudyGroupId { get; private set; }

    public Guid StudentId { get; private set; }

    public bool IsLeader { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentSelfStudyGroupMember Create(
        Guid selfStudyGroupId,
        Guid studentId,
        bool isLeader,
        DateTimeOffset joinedAt) =>
        new()
        {
            SelfStudyGroupId = selfStudyGroupId,
            StudentId = studentId,
            IsLeader = isLeader,
            JoinedAt = joinedAt,
        };
}
