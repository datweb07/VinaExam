using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Domain.Lms;

public enum ParentThreadStatus
{
    Open = 0,
    Resolved = 1,
    Closed = 2,
}

public sealed class ParentTeacherThread : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private ParentTeacherThread()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ParentUserId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public Guid TeacherUserId { get; private set; }

    public string Subject { get; private set; } = string.Empty;

    public ParentThreadStatus Status { get; private set; } = ParentThreadStatus.Open;

    public DateTimeOffset LastMessageAt { get; private set; }

    public int ParentUnreadCount { get; private set; }

    public int TeacherUnreadCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ParentTeacherThread Create(
        Guid parentUserId,
        Guid studentId,
        Guid teacherUserId,
        Guid? classGroupId,
        string subject,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new DomainException("Thread subject is required.");
        }

        var trimmed = subject.Trim();
        if (trimmed.Length > 200)
        {
            throw new DomainException("Thread subject cannot exceed 200 characters.");
        }

        return new ParentTeacherThread
        {
            ParentUserId = parentUserId,
            StudentId = studentId,
            TeacherUserId = teacherUserId,
            ClassGroupId = classGroupId,
            Subject = trimmed,
            Status = ParentThreadStatus.Open,
            LastMessageAt = now,
            ParentUnreadCount = 0,
            TeacherUnreadCount = 1,
        };
    }

    public void RecordMessage(UserRole senderRole, DateTimeOffset now)
    {
        if (Status == ParentThreadStatus.Closed)
        {
            throw new DomainException("This conversation thread is closed.");
        }

        LastMessageAt = now;
        if (Status == ParentThreadStatus.Resolved)
        {
            Status = ParentThreadStatus.Open;
        }

        if (senderRole == UserRole.Parent)
        {
            TeacherUnreadCount++;
        }
        else
        {
            ParentUnreadCount++;
        }
    }

    public void MarkReadBy(UserRole role)
    {
        if (role == UserRole.Parent)
        {
            ParentUnreadCount = 0;
        }
        else
        {
            TeacherUnreadCount = 0;
        }
    }

    public void SetStatus(ParentThreadStatus status) => Status = status;
}

public sealed class ParentTeacherMessage : Entity, ITenantEntity, IAuditableEntity
{
    private ParentTeacherMessage()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ThreadId { get; private set; }

    public Guid SenderUserId { get; private set; }

    public UserRole SenderRole { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static ParentTeacherMessage Create(
        Guid threadId,
        Guid senderUserId,
        UserRole senderRole,
        string body,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException("Message body is required.");
        }

        var trimmed = body.Trim();
        if (trimmed.Length > 4000)
        {
            throw new DomainException("Message body cannot exceed 4000 characters.");
        }

        return new ParentTeacherMessage
        {
            ThreadId = threadId,
            SenderUserId = senderUserId,
            SenderRole = senderRole,
            Body = trimmed,
            SentAt = now,
        };
    }
}
