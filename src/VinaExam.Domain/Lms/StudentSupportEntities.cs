using VinaExam.Domain.Common;

namespace VinaExam.Domain.Lms;

public enum ReportCardStatus
{
    Draft = 1,
    Published = 2,
}

/// <summary>
/// Strictly author-only pedagogical note written by a teacher about a student (ADR-056).
/// NEVER visible to Student, Parent, other Teachers, or Admin.
/// </summary>
public sealed class TeacherPrivateNote : Entity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    private TeacherPrivateNote()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid AuthorTeacherId { get; private set; }

    public Guid StudentId { get; private set; }

    public Guid? ClassGroupId { get; private set; }

    public Guid? ClassSessionId { get; private set; }

    public string Content { get; private set; } = string.Empty;

    public string? TagsCsv { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static TeacherPrivateNote Create(
        Guid authorTeacherId,
        Guid studentId,
        string content,
        Guid? classGroupId = null,
        Guid? classSessionId = null,
        string? tagsCsv = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        return new TeacherPrivateNote
        {
            AuthorTeacherId = authorTeacherId,
            StudentId = studentId,
            ClassGroupId = classGroupId,
            ClassSessionId = classSessionId,
            Content = content.Trim(),
            TagsCsv = string.IsNullOrWhiteSpace(tagsCsv) ? null : tagsCsv.Trim(),
        };
    }

    public void Update(string content, string? tagsCsv)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        Content = content.Trim();
        TagsCsv = string.IsNullOrWhiteSpace(tagsCsv) ? null : tagsCsv.Trim();
    }
}

/// <summary>
/// Periodic/term student report card combining weighted grades, attendance rate, and teacher remarks (Pro: certificates.pdf).
/// Only visible to Student/Parent once explicitly published by the teacher.
/// </summary>
public sealed class StudentReportCard : Entity, ITenantEntity, IAuditableEntity, IAuditLogged
{
    private StudentReportCard()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ClassGroupId { get; private set; }

    public Guid StudentId { get; private set; }

    public string PeriodLabel { get; private set; } = string.Empty;

    public decimal AttendanceScore10 { get; private set; }

    public decimal AssignmentScore10 { get; private set; }

    public decimal ExamScore10 { get; private set; }

    public decimal ProgressScore10 { get; private set; }

    public decimal FinalScore10 { get; private set; }

    public decimal AttendanceRatePercent { get; private set; }

    public string? TeacherRemark { get; private set; }

    public ReportCardStatus Status { get; private set; } = ReportCardStatus.Draft;

    public Guid CreatedByTeacherId { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? PublishedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public static StudentReportCard CreateDraft(
        Guid classGroupId,
        Guid studentId,
        string periodLabel,
        decimal attendanceScore10,
        decimal assignmentScore10,
        decimal examScore10,
        decimal progressScore10,
        decimal finalScore10,
        decimal attendanceRatePercent,
        Guid createdByTeacherId,
        string? teacherRemark = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(periodLabel);
        return new StudentReportCard
        {
            ClassGroupId = classGroupId,
            StudentId = studentId,
            PeriodLabel = periodLabel.Trim(),
            AttendanceScore10 = attendanceScore10,
            AssignmentScore10 = assignmentScore10,
            ExamScore10 = examScore10,
            ProgressScore10 = progressScore10,
            FinalScore10 = finalScore10,
            AttendanceRatePercent = attendanceRatePercent,
            TeacherRemark = string.IsNullOrWhiteSpace(teacherRemark) ? null : teacherRemark.Trim(),
            Status = ReportCardStatus.Draft,
            CreatedByTeacherId = createdByTeacherId,
        };
    }

    public void UpdateScoresAndRemark(
        decimal attendanceScore10,
        decimal assignmentScore10,
        decimal examScore10,
        decimal progressScore10,
        decimal finalScore10,
        decimal attendanceRatePercent,
        string? teacherRemark)
    {
        AttendanceScore10 = attendanceScore10;
        AssignmentScore10 = assignmentScore10;
        ExamScore10 = examScore10;
        ProgressScore10 = progressScore10;
        FinalScore10 = finalScore10;
        AttendanceRatePercent = attendanceRatePercent;
        TeacherRemark = string.IsNullOrWhiteSpace(teacherRemark) ? null : teacherRemark.Trim();
    }

    public void UpdateRemark(string? teacherRemark) =>
        TeacherRemark = string.IsNullOrWhiteSpace(teacherRemark) ? null : teacherRemark.Trim();

    public void Publish(Guid publisherUserId, DateTimeOffset now)
    {
        Status = ReportCardStatus.Published;
        PublishedByUserId = publisherUserId;
        PublishedAt = now;
    }
}
