using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public sealed class Course : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private Course()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public decimal TuitionFee { get; private set; }

    public int TotalSessions { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static string NormalizeCode(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return code.Trim().ToUpperInvariant();
    }

    public static Course Create(string code, string name, decimal tuitionFee, int totalSessions, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (tuitionFee < 0)
        {
            throw new DomainException("Tuition fee cannot be negative.");
        }

        if (totalSessions <= 0)
        {
            throw new DomainException("Total sessions must be greater than zero.");
        }

        return new Course
        {
            Code = NormalizeCode(code),
            Name = name.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            TuitionFee = tuitionFee,
            TotalSessions = totalSessions,
        };
    }

    public void Update(string name, decimal tuitionFee, int totalSessions, string? description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (tuitionFee < 0)
        {
            throw new DomainException("Tuition fee cannot be negative.");
        }

        if (totalSessions <= 0)
        {
            throw new DomainException("Total sessions must be greater than zero.");
        }

        Name = name.Trim();
        TuitionFee = tuitionFee;
        TotalSessions = totalSessions;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }
}

public sealed class Classroom : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private Classroom()
    {
    }

    public Guid TenantId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public int Capacity { get; private set; }

    public string? Location { get; private set; }

    public Guid? BranchId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static Classroom Create(string code, string name, int capacity, string? location = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (capacity <= 0)
        {
            throw new DomainException("Classroom capacity must be greater than zero.");
        }

        return new Classroom
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Capacity = capacity,
            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
        };
    }

    public void Update(string name, int capacity, string? location)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (capacity <= 0)
        {
            throw new DomainException("Classroom capacity must be greater than zero.");
        }

        Name = name.Trim();
        Capacity = capacity;
        Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
    }

    public void SetBranch(Guid? branchId) => BranchId = branchId;
}

public sealed class ClassGroup : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable, IAuditLogged
{
    private readonly List<ClassSession> _sessions = [];
    private readonly List<Enrollment> _enrollments = [];

    private ClassGroup()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid CourseId { get; private set; }

    public Course Course { get; private set; } = null!;

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Guid TeacherId { get; private set; }

    public Guid? BranchId { get; private set; }

    public int MaxStudents { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public bool IsActive { get; private set; } = true;

    public ClassGroupStatus Status { get; private set; } = ClassGroupStatus.Active;

    public string? CancellationReason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public void SetBranch(Guid? branchId) => BranchId = branchId;

    public Guid? AcademicTermId { get; private set; }

    public void SetAcademicTerm(Guid? academicTermId) => AcademicTermId = academicTermId;

    public IReadOnlyCollection<ClassSession> Sessions => _sessions.AsReadOnly();

    public IReadOnlyCollection<Enrollment> Enrollments => _enrollments.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public int AtRiskAbsenceThreshold { get; private set; } = 3;

    public decimal AtRiskMinScore10 { get; private set; } = 5.0m;

    public bool ShareLessonPlanWithStudents { get; private set; }

    public void SetShareLessonPlanWithStudents(bool share) => ShareLessonPlanWithStudents = share;

    public void UpdateAtRiskThresholds(int absenceThreshold, decimal minScore10)
    {
        if (absenceThreshold is < 1 or > 30)
        {
            throw new DomainException("AtRiskAbsenceThreshold must be between 1 and 30.");
        }

        if (minScore10 is < 0m or > 10m)
        {
            throw new DomainException("AtRiskMinScore10 must be between 0 and 10.");
        }

        AtRiskAbsenceThreshold = absenceThreshold;
        AtRiskMinScore10 = minScore10;
    }

    public static ClassGroup Create(
        Guid courseId,
        string code,
        string name,
        Guid teacherId,
        int maxStudents,
        DateOnly startDate,
        DateOnly? endDate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (maxStudents <= 0)
        {
            throw new DomainException("Max students must be greater than zero.");
        }

        if (endDate.HasValue && endDate.Value < startDate)
        {
            throw new DomainException("Class end date cannot be before start date.");
        }

        return new ClassGroup
        {
            CourseId = courseId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            TeacherId = teacherId,
            MaxStudents = maxStudents,
            StartDate = startDate,
            EndDate = endDate,
            IsActive = true,
            Status = ClassGroupStatus.Active,
        };
    }

    public void Update(
        string name,
        Guid teacherId,
        int maxStudents,
        DateOnly startDate,
        DateOnly? endDate,
        ClassGroupStatus status)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (maxStudents <= 0)
        {
            throw new DomainException("Max students must be greater than zero.");
        }

        if (endDate.HasValue && endDate.Value < startDate)
        {
            throw new DomainException("Class end date cannot be before start date.");
        }

        Name = name.Trim();
        TeacherId = teacherId;
        MaxStudents = maxStudents;
        StartDate = startDate;
        EndDate = endDate;
        Status = status;
        IsActive = status is ClassGroupStatus.Active or ClassGroupStatus.Planned;
    }

    public void Cancel(string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = ClassGroupStatus.Cancelled;
        IsActive = false;
        CancellationReason = reason.Trim();
        CancelledAt = now;
    }
}

public sealed class ClassSession : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ClassSession()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public ClassGroup ClassGroup { get; private set; } = null!;

    public Guid ClassroomId { get; private set; }

    public Classroom Classroom { get; private set; } = null!;

    public Guid TeacherId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public string? TopicTitle { get; private set; }

    public string? Notes { get; private set; }

    public ClassSessionStatus Status { get; private set; } = ClassSessionStatus.Scheduled;

    public bool IsMakeup { get; private set; }

    public Guid? OriginalSessionId { get; private set; }

    public Guid? SubstituteTeacherId { get; private set; }

    public string? CancelReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public TimeInterval Interval => new(StartsAt, EndsAt);

    public static ClassSession Create(
        Guid classGroupId,
        Guid classroomId,
        Guid teacherId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        string? topicTitle = null,
        string? notes = null)
    {
        _ = new TimeInterval(startsAt, endsAt); // validates EndsAt > StartsAt

        return new ClassSession
        {
            ClassGroupId = classGroupId,
            ClassroomId = classroomId,
            TeacherId = teacherId,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            TopicTitle = string.IsNullOrWhiteSpace(topicTitle) ? null : topicTitle.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = ClassSessionStatus.Scheduled,
            IsMakeup = false,
        };
    }

    public static ClassSession CreateMakeup(
        Guid classGroupId,
        Guid classroomId,
        Guid teacherId,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        Guid? originalSessionId = null,
        string? topicTitle = null,
        string? notes = null)
    {
        _ = new TimeInterval(startsAt, endsAt);
        return new ClassSession
        {
            ClassGroupId = classGroupId,
            ClassroomId = classroomId,
            TeacherId = teacherId,
            StartsAt = startsAt.ToUniversalTime(),
            EndsAt = endsAt.ToUniversalTime(),
            TopicTitle = string.IsNullOrWhiteSpace(topicTitle) ? "Makeup Session" : topicTitle.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Status = ClassSessionStatus.Scheduled,
            IsMakeup = true,
            OriginalSessionId = originalSessionId,
        };
    }

    public void Reschedule(Guid classroomId, DateTimeOffset startsAt, DateTimeOffset endsAt, string? notes = null)
    {
        if (Status == ClassSessionStatus.Cancelled)
        {
            throw new DomainException("Cannot reschedule a cancelled session.");
        }

        _ = new TimeInterval(startsAt, endsAt);
        ClassroomId = classroomId;
        StartsAt = startsAt.ToUniversalTime();
        EndsAt = endsAt.ToUniversalTime();
        Status = ClassSessionStatus.Rescheduled;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            Notes = notes.Trim();
        }
    }

    public void Cancel(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Status = ClassSessionStatus.Cancelled;
        CancelReason = reason.Trim();
    }

    public void AssignSubstitute(Guid substituteTeacherId, string? notes = null)
    {
        if (Status == ClassSessionStatus.Cancelled)
        {
            throw new DomainException("Cannot assign a substitute teacher to a cancelled session.");
        }

        SubstituteTeacherId = substituteTeacherId;
        TeacherId = substituteTeacherId;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            Notes = notes.Trim();
        }
    }

    public void MarkCompleted() => Status = ClassSessionStatus.Completed;

    public DateTimeOffset? AttendanceUnlockedUntil { get; private set; }

    public Guid? AttendanceUnlockedByAdminId { get; private set; }

    public void UnlockAttendance(Guid adminUserId, DateTimeOffset untilUtc)
    {
        AttendanceUnlockedByAdminId = adminUserId;
        AttendanceUnlockedUntil = untilUtc.ToUniversalTime();
    }

    public string? OnlineMeetingUrl { get; private set; }

    public string? OnlineMeetingProvider { get; private set; }

    public bool AutoAttendanceOnJoin { get; private set; } = true;

    public int JoinWindowMinutesBefore { get; private set; } = 15;

    public string? QrRotationSalt { get; private set; }

    public void ConfigureOnlineMeeting(
        string? meetingUrl,
        string? provider,
        bool autoAttendanceOnJoin = true,
        int joinWindowMinutesBefore = 15)
    {
        if (joinWindowMinutesBefore is < 0 or > 120)
        {
            throw new DomainException("JoinWindowMinutesBefore must be between 0 and 120.");
        }

        OnlineMeetingUrl = string.IsNullOrWhiteSpace(meetingUrl) ? null : meetingUrl.Trim();
        OnlineMeetingProvider = string.IsNullOrWhiteSpace(provider) ? null : provider.Trim();
        AutoAttendanceOnJoin = autoAttendanceOnJoin;
        JoinWindowMinutesBefore = joinWindowMinutesBefore;
    }

    public void RotateQrSalt(string salt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(salt);
        QrRotationSalt = salt.Trim();
    }

    public bool IsAttendanceEditLocked(DateTimeOffset nowUtc, int windowDays)
    {
        if (AttendanceUnlockedUntil.HasValue && AttendanceUnlockedUntil.Value > nowUtc)
        {
            return false;
        }

        var safeWindowDays = Math.Max(1, windowDays);
        return nowUtc > EndsAt.AddDays(safeWindowDays);
    }
}

public sealed class Enrollment : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private Enrollment()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public ClassGroup ClassGroup { get; private set; } = null!;

    public Guid StudentId { get; private set; }

    public DateTimeOffset EnrolledAt { get; private set; }

    public EnrollmentStatus Status { get; private set; } = EnrollmentStatus.Active;

    public DateOnly? HoldUntil { get; private set; }

    public string? StatusReason { get; private set; }

    public Guid? TransferredFromClassId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static Enrollment Create(Guid classGroupId, Guid studentId, DateTimeOffset enrolledAt) =>
        new()
        {
            ClassGroupId = classGroupId,
            StudentId = studentId,
            EnrolledAt = enrolledAt,
            Status = EnrollmentStatus.Active,
        };

    public static Enrollment CreateWaitlisted(Guid classGroupId, Guid studentId, DateTimeOffset enrolledAt) =>
        new()
        {
            ClassGroupId = classGroupId,
            StudentId = studentId,
            EnrolledAt = enrolledAt,
            Status = EnrollmentStatus.Waitlisted,
        };

    public void PromoteFromWaitlist()
    {
        if (Status != EnrollmentStatus.Waitlisted)
        {
            throw new DomainException("Only waitlisted enrollments can be promoted.");
        }

        Status = EnrollmentStatus.Active;
    }

    public static Enrollment CreateTransferred(
        Guid targetClassGroupId,
        Guid studentId,
        Guid fromClassGroupId,
        DateTimeOffset enrolledAt,
        string? reason = null) =>
        new()
        {
            ClassGroupId = targetClassGroupId,
            StudentId = studentId,
            EnrolledAt = enrolledAt,
            Status = EnrollmentStatus.Active,
            TransferredFromClassId = fromClassGroupId,
            StatusReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };

    public void PutOnHold(DateOnly? holdUntil = null, string? reason = null)
    {
        if (Status != EnrollmentStatus.Active)
        {
            throw new DomainException("Only active enrollments can be put on hold.");
        }

        Status = EnrollmentStatus.OnHold;
        HoldUntil = holdUntil;
        StatusReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Resume()
    {
        if (Status != EnrollmentStatus.OnHold)
        {
            throw new DomainException("Only on-hold enrollments can be resumed.");
        }

        Status = EnrollmentStatus.Active;
        HoldUntil = null;
        StatusReason = null;
    }

    public void Drop(string? reason = null)
    {
        Status = EnrollmentStatus.Dropped;
        StatusReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Complete() => Status = EnrollmentStatus.Completed;
}

public sealed class AttendanceRecord : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private AttendanceRecord()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassSessionId { get; private set; }

    public ClassSession ClassSession { get; private set; } = null!;

    public Guid StudentId { get; private set; }

    public AttendanceStatus Status { get; private set; }

    public string? Note { get; private set; }

    public string? LateEditReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static AttendanceRecord Create(
        Guid classSessionId,
        Guid studentId,
        AttendanceStatus status,
        string? note = null,
        string? lateEditReason = null) =>
        new()
        {
            ClassSessionId = classSessionId,
            StudentId = studentId,
            Status = status,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            LateEditReason = string.IsNullOrWhiteSpace(lateEditReason) ? null : lateEditReason.Trim(),
        };

    public void Update(AttendanceStatus status, string? note, string? lateEditReason = null)
    {
        Status = status;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (!string.IsNullOrWhiteSpace(lateEditReason))
        {
            LateEditReason = lateEditReason.Trim();
        }
    }
}

public sealed class ProgressGrade : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private ProgressGrade()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public ClassGroup ClassGroup { get; private set; } = null!;

    public Guid StudentId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public decimal Score { get; private set; }

    public decimal MaxScore { get; private set; }

    public decimal Weight { get; private set; } = 1.0m;

    /// <summary>An exempt grade stays visible but does not count towards any average.</summary>
    public bool IsExempt { get; private set; }

    /// <summary>A group added by the center. Empty means the built-in group for other grades.</summary>
    public Guid? GradeCategoryId { get; private set; }

    public void SetCategory(Guid? gradeCategoryId) => GradeCategoryId = gradeCategoryId;

    public string? Comment { get; private set; }

    public Guid GradedByTeacherId { get; private set; }

    public DateTimeOffset GradedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ProgressGrade Create(
        Guid classGroupId,
        Guid studentId,
        string title,
        decimal score,
        decimal maxScore,
        decimal weight,
        Guid gradedByTeacherId,
        DateTimeOffset gradedAt,
        string? comment = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (maxScore <= 0)
        {
            throw new DomainException("Max score must be greater than zero.");
        }

        if (score < 0 || score > maxScore)
        {
            throw new DomainException($"Score ({score}) must be between 0 and {maxScore}.");
        }

        if (weight <= 0)
        {
            throw new DomainException("Grade weight must be greater than zero.");
        }

        return new ProgressGrade
        {
            ClassGroupId = classGroupId,
            StudentId = studentId,
            Title = title.Trim(),
            Score = score,
            MaxScore = maxScore,
            Weight = weight,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            GradedByTeacherId = gradedByTeacherId,
            GradedAt = gradedAt,
        };
    }

    public void Update(
        string title,
        decimal score,
        decimal maxScore,
        decimal weight,
        Guid gradedByTeacherId,
        DateTimeOffset gradedAt,
        string? comment = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (maxScore <= 0)
        {
            throw new DomainException("Max score must be greater than zero.");
        }

        if (score < 0 || score > maxScore)
        {
            throw new DomainException($"Score ({score}) must be between 0 and {maxScore}.");
        }

        if (weight <= 0)
        {
            throw new DomainException("Grade weight must be greater than zero.");
        }

        Title = title.Trim();
        Score = score;
        MaxScore = maxScore;
        Weight = weight;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        GradedByTeacherId = gradedByTeacherId;
        GradedAt = gradedAt;
    }

    public void SetExempt(bool isExempt) => IsExempt = isExempt;
}

public sealed class ParentStudentLink : Entity, ITenantEntity, IAuditableEntity
{
    private ParentStudentLink()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ParentId { get; private set; }

    public Guid StudentId { get; private set; }

    public string Relationship { get; private set; } = "Parent";

    public bool StudentShareGradesConsent { get; private set; } = true;

    public bool StudentShareAttendanceConsent { get; private set; } = true;

    public bool StudentShareScheduleConsent { get; private set; } = true;

    public DateTimeOffset? ConsentUpdatedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ParentStudentLink Create(Guid parentId, Guid studentId, string relationship = "Parent")
    {
        if (parentId == studentId)
        {
            throw new DomainException("Parent and student cannot be the same user.");
        }

        return new ParentStudentLink
        {
            ParentId = parentId,
            StudentId = studentId,
            Relationship = string.IsNullOrWhiteSpace(relationship) ? "Parent" : relationship.Trim(),
            StudentShareGradesConsent = true,
            StudentShareAttendanceConsent = true,
            StudentShareScheduleConsent = true,
        };
    }

    public void UpdateStudentConsent(
        bool shareGrades,
        bool shareAttendance,
        bool shareSchedule,
        DateTimeOffset now)
    {
        StudentShareGradesConsent = shareGrades;
        StudentShareAttendanceConsent = shareAttendance;
        StudentShareScheduleConsent = shareSchedule;
        ConsentUpdatedAt = now;
    }
}
