using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.StudentPortal;

public sealed record StudentNavBadgesDto(
    int UpcomingAssignmentsCount,
    int UpcomingExamsCount,
    int UnpaidInvoicesCount,
    int UnreadNotificationsCount);

public sealed record GetStudentNavBadgesQuery : IRequest<StudentNavBadgesDto>;

internal sealed class GetStudentNavBadgesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentNavBadgesQuery, StudentNavBadgesDto>
{
    public async Task<StudentNavBadgesDto> Handle(
        GetStudentNavBadgesQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();
        var soonCutoff = now.AddDays(7);

        var enrolledClassIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(en => en.StudentId == studentId && en.Status == EnrollmentStatus.Active)
            .Select(en => en.ClassGroupId)
            .ToListAsync(cancellationToken);

        var upcomingAssignmentsCount = enrolledClassIds.Count == 0
            ? 0
            : await dbContext.Assignments
                .AsNoTracking()
                .VisibleToStudent(dbContext, studentId, now)
                .Where(a =>
                    enrolledClassIds.Contains(a.ClassGroupId)
                    && a.DueAt >= now
                    && a.DueAt <= soonCutoff
                    && !dbContext.AssignmentSubmissions.Any(s => s.AssignmentId == a.Id && s.StudentId == studentId))
                .CountAsync(cancellationToken);

        var upcomingExamsCount = await dbContext.Exams
            .AsNoTracking()
            .VisibleToStudent(dbContext, studentId, enrolledClassIds, now)
            .Where(e => (e.EndsAt == null || e.EndsAt > now) && (e.StartsAt == null || e.StartsAt <= soonCutoff))
            .CountAsync(cancellationToken);

        var unpaidInvoicesCount = await dbContext.Invoices
            .AsNoTracking()
            .Where(i =>
                i.StudentId == studentId
                && (i.Status == InvoiceStatus.Issued
                    || i.Status == InvoiceStatus.PartiallyPaid
                    || i.Status == InvoiceStatus.Overdue)
                && (i.OriginalAmount - i.DiscountAmount - i.PaidAmount) > 0m)
            .CountAsync(cancellationToken);

        var unreadNotificationsCount = await dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == studentId && !n.IsRead)
            .CountAsync(cancellationToken);

        return new StudentNavBadgesDto(
            upcomingAssignmentsCount,
            upcomingExamsCount,
            unpaidInvoicesCount,
            unreadNotificationsCount);
    }
}
