using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record LinkParentStudentCommand(
    Guid ParentId,
    Guid StudentId,
    string Relationship = "Parent") : IRequest<Guid>;

internal sealed class LinkParentStudentCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<LinkParentStudentCommand, Guid>
{
    public async Task<Guid> Handle(LinkParentStudentCommand request, CancellationToken cancellationToken)
    {
        var parentExists = await dbContext.Users.AnyAsync(
            u => u.Id == request.ParentId && u.Role == UserRole.Parent,
            cancellationToken);
        if (!parentExists)
        {
            throw new NotFoundException($"Parent '{request.ParentId}' was not found.");
        }

        var studentExists = await dbContext.Users.AnyAsync(
            u => u.Id == request.StudentId && u.Role == UserRole.Student,
            cancellationToken);
        if (!studentExists)
        {
            throw new NotFoundException($"Student '{request.StudentId}' was not found.");
        }

        var exists = await dbContext.ParentStudentLinks.AnyAsync(
            l => l.ParentId == request.ParentId && l.StudentId == request.StudentId,
            cancellationToken);
        if (exists)
        {
            throw new ConflictException("This parent-student link already exists.");
        }

        var link = ParentStudentLink.Create(request.ParentId, request.StudentId, request.Relationship);
        dbContext.ParentStudentLinks.Add(link);
        await dbContext.SaveChangesAsync(cancellationToken);
        return link.Id;
    }
}

public sealed record ChildExamSummaryDto(
    Guid AttemptId,
    string ExamTitle,
    decimal Score,
    decimal MaxScore,
    bool IsPassed,
    DateTimeOffset? SubmittedAt);

public sealed record ChildOverviewDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    string Relationship,
    IReadOnlyList<string> EnrolledClasses,
    int PresentCount,
    int AbsentCount,
    int LateCount,
    IReadOnlyList<ProgressGradeDto> ProgressGrades,
    IReadOnlyList<ChildExamSummaryDto> RecentExams,
    bool ShareGradesConsent = true,
    bool ShareAttendanceConsent = true,
    bool ShareScheduleConsent = true);

public sealed record GetMyChildrenOverviewQuery : IRequest<IReadOnlyList<ChildOverviewDto>>;

internal sealed class GetMyChildrenOverviewQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetMyChildrenOverviewQuery, IReadOnlyList<ChildOverviewDto>>
{
    public async Task<IReadOnlyList<ChildOverviewDto>> Handle(
        GetMyChildrenOverviewQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var links = await (
            from l in dbContext.ParentStudentLinks.AsNoTracking()
            join s in dbContext.Users.AsNoTracking() on l.StudentId equals s.Id
            where l.ParentId == parentId
            select new
            {
                l.StudentId,
                s.FullName,
                s.Email,
                l.Relationship,
                l.StudentShareGradesConsent,
                l.StudentShareAttendanceConsent,
                l.StudentShareScheduleConsent,
            })
            .ToListAsync(cancellationToken);

        if (links.Count == 0)
        {
            return [];
        }

        var studentIds = links.Select(l => l.StudentId).ToList();

        var enrollments = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => studentIds.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active)
            .Select(e => new { e.StudentId, ClassName = e.ClassGroup.Name })
            .ToListAsync(cancellationToken);

        var attendance = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(a => studentIds.Contains(a.StudentId))
            .GroupBy(a => new { a.StudentId, a.Status })
            .Select(g => new { g.Key.StudentId, g.Key.Status, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var perParentRowCap = Math.Min(200, Math.Max(20, studentIds.Count * 20));
        var grades = await dbContext.ProgressGrades
            .AsNoTracking()
            .Where(g => studentIds.Contains(g.StudentId) && !g.IsExempt)
            .OrderByDescending(g => g.GradedAt)
            .ThenByDescending(g => g.Id)
            .Take(perParentRowCap)
            .Select(g => new
            {
                g.Id,
                g.ClassGroupId,
                g.StudentId,
                g.Title,
                g.Score,
                g.MaxScore,
                g.Weight,
                g.Comment,
                g.GradedAt,
            })
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var exams = await dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a =>
                studentIds.Contains(a.StudentId)
                && a.Status != AttemptStatus.InProgress
                && (a.Exam.ResultsPublishedAt != null
                    || a.Exam.ResultPolicy == ResultVisibilityPolicy.Immediate
                    || (a.Exam.ResultPolicy == ResultVisibilityPolicy.AfterExamCloses
                        && (a.Exam.EndsAt == null || a.Exam.EndsAt <= now))))
            .OrderByDescending(a => a.SubmittedAt)
            .ThenByDescending(a => a.Id)
            .Take(perParentRowCap)
            .Select(a => new
            {
                a.StudentId,
                a.Id,
                ExamTitle = a.Exam.Title,
                Score = a.Score ?? 0m,
                a.MaxScore,
                IsPassed = a.IsPassed ?? false,
                a.SubmittedAt,
            })
            .ToListAsync(cancellationToken);

        var enrollmentsByStudent = enrollments.ToLookup(e => e.StudentId, e => e.ClassName);
        var attendanceByStudent = attendance.ToLookup(a => a.StudentId);
        var gradesByStudent = grades.ToLookup(g => g.StudentId);
        var examsByStudent = exams.ToLookup(e => e.StudentId);

        return links.Select(link =>
        {
            var attMap = attendanceByStudent[link.StudentId]
                .ToDictionary(a => a.Status, a => a.Count);

            var shareGrades = link.StudentShareGradesConsent;
            var shareAttendance = link.StudentShareAttendanceConsent;
            var shareSchedule = link.StudentShareScheduleConsent;

            return new ChildOverviewDto(
                link.StudentId,
                link.FullName,
                link.Email,
                link.Relationship,
                shareSchedule ? enrollmentsByStudent[link.StudentId].ToList() : [],
                shareAttendance ? attMap.GetValueOrDefault(AttendanceStatus.Present) : 0,
                shareAttendance ? attMap.GetValueOrDefault(AttendanceStatus.Absent) : 0,
                shareAttendance ? attMap.GetValueOrDefault(AttendanceStatus.Late) : 0,
                shareGrades
                    ? gradesByStudent[link.StudentId]
                        .Take(20)
                        .Select(g => new ProgressGradeDto(
                            g.Id,
                            g.ClassGroupId,
                            g.StudentId,
                            link.FullName,
                            g.Title,
                            g.Score,
                            g.MaxScore,
                            g.Weight,
                            g.Comment,
                            g.GradedAt))
                        .ToList()
                    : [],
                shareGrades
                    ? examsByStudent[link.StudentId]
                        .Take(10)
                        .Select(e => new ChildExamSummaryDto(e.Id, e.ExamTitle, e.Score, e.MaxScore, e.IsPassed, e.SubmittedAt))
                        .ToList()
                    : [],
                shareGrades,
                shareAttendance,
                shareSchedule);
        }).ToList();
    }
}
