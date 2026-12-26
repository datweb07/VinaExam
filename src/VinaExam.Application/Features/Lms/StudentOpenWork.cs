using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CenterCare;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.Lms;

public enum StudentWorkKind
{
    Assignment = 1,
    Exam = 2,
    Content = 3,
    Tuition = 4,
}

// ItemId: Course item for StudentWorkKind.Content, otherwise the assignment, exam or invoice.
// OpensAt: Set when the work cannot be started yet.
public sealed record StudentWorkItemDto(
    StudentWorkKind Kind,
    Guid ItemId,
    Guid? ClassGroupId,
    string? ClassName,
    string Title,
    DateTimeOffset? DueAt,
    DateTimeOffset? OpensAt,
    decimal? Amount,
    bool IsOverdue);

public sealed record GetStudentOpenWorkQuery : IRequest<IReadOnlyList<StudentWorkItemDto>>;

/// <summary>Everything the student still has to do, in one list ordered by deadline.</summary>
internal sealed class GetStudentOpenWorkQueryHandler(
    ISender sender,
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetStudentOpenWorkQuery, IReadOnlyList<StudentWorkItemDto>>
{
    public async Task<IReadOnlyList<StudentWorkItemDto>> Handle(GetStudentOpenWorkQuery request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var now = timeProvider.GetUtcNow();
        var zone = await TenantClock.GetZoneAsync(dbContext, tenantContext, cancellationToken);
        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId && e.Status == EnrollmentStatus.Active
            select new { c.Id, c.Name })
            .Distinct()
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var assignments = (await sender.Send(new GetStudentAllAssignmentsQuery(), cancellationToken))
            .Where(a => a.SubmissionStatus == "NotSubmitted" && a.CanSubmitOrResubmit)
            .Select(a => new StudentWorkItemDto(
                StudentWorkKind.Assignment, a.AssignmentId, a.ClassGroupId, a.ClassName, a.Title, a.DueAt, null, null, a.DueAt < now));

        var items = assignments
            .Concat(await LoadExamsAsync(studentId, classes, now, cancellationToken))
            .Concat(await LoadContentAsync(studentId, classes, now, cancellationToken))
            .Concat(await LoadInvoicesAsync(studentId, now, zone, cancellationToken));
        return items.OrderBy(i => i.DueAt ?? DateTimeOffset.MaxValue).ThenBy(i => i.Title, StringComparer.Ordinal).Take(200).ToList();
    }

    private async Task<IEnumerable<StudentWorkItemDto>> LoadExamsAsync(
        Guid studentId, Dictionary<Guid, string> classes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var classIds = classes.Keys.ToList();
        var locked = await LearnerContentLocks.GetLockedReferencesAsync(dbContext, studentId, classIds, now, cancellationToken);
        var exams = await dbContext.Exams.AsNoTracking()
            .VisibleToStudent(dbContext, studentId, classIds, now)
            .Where(e => e.EndsAt == null || e.EndsAt > now)
            // Open practice papers without a deadline are optional, so they are not listed as work to do.
            .Where(e => e.EndsAt != null || e.AssignedClassGroupId != null || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id))
            .Where(e => !dbContext.ExamAttempts.Any(a => a.ExamId == e.Id && a.StudentId == studentId && a.Status != AttemptStatus.InProgress))
            .Select(e => new { e.Id, e.Title, e.AssignedClassGroupId, e.StartsAt, e.EndsAt })
            .Take(100)
            .ToListAsync(cancellationToken);
        return exams
            .Where(e => !locked.Contains((ContentItemType.Exam, e.Id)))
            .Select(e => new StudentWorkItemDto(
                StudentWorkKind.Exam,
                e.Id,
                e.AssignedClassGroupId,
                e.AssignedClassGroupId is { } id ? classes.GetValueOrDefault(id) : null,
                e.Title,
                e.EndsAt,
                e.StartsAt > now ? e.StartsAt : null,
                null,
                false));
    }

    private async Task<IEnumerable<StudentWorkItemDto>> LoadContentAsync(
        Guid studentId, Dictionary<Guid, string> classes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (classes.Count == 0)
        {
            return [];
        }

        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, classes.Keys.ToList(), cancellationToken);
        var courses = await CourseContentState.LoadManyAsync(dbContext, classes.Keys.ToList(), cancellationToken);
        var learner = (await LearnerCourseProgress.LoadAsync(dbContext, courses.Values, [studentId], now, cancellationToken))[studentId];
        return courses.SelectMany(pair =>
        {
            var access = pair.Value.Evaluate(learner, now);
            return pair.Value.Items
                .Where(i => i.Type is not (ContentItemType.Assignment or ContentItemType.Exam)
                    && i.CompletionRule != ContentCompletionRule.None
                    && access[i.Id] is { IsListed: true, CanOpen: true, IsCompleted: false })
                .Select(i => new StudentWorkItemDto(
                    StudentWorkKind.Content, i.Id, pair.Key, classes[pair.Key], pair.Value.TitleOf(i) ?? string.Empty, i.AvailableUntil, null, null, false));
        }).ToList();
    }

    private async Task<IEnumerable<StudentWorkItemDto>> LoadInvoicesAsync(
        Guid studentId, DateTimeOffset now, TimeZoneInfo zone, CancellationToken cancellationToken)
    {
        var today = TenantClock.Today(now, zone);
        var invoices = await dbContext.Invoices.AsNoTracking()
            .Where(i => i.StudentId == studentId
                && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.Refunded && i.Status != InvoiceStatus.Paid)
            .ToListAsync(cancellationToken);
        return invoices.Where(i => i.BalanceDue > 0).Select(i => new StudentWorkItemDto(
            StudentWorkKind.Tuition,
            i.Id,
            i.ClassGroupId,
            null,
            string.IsNullOrWhiteSpace(i.Description) ? i.InvoiceCode : i.Description,
            TenantClock.StartOfDay(i.DueDate.AddDays(1), zone).AddMinutes(-1),
            null,
            i.BalanceDue,
            i.DueDate < today));
    }
}
