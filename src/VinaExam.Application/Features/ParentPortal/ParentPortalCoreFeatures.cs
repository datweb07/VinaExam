using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;

namespace VinaExam.Application.Features.ParentPortal;

// ---------------------------------------------------------------------------
// 1. Navigation Badges & Family Dashboard
// ---------------------------------------------------------------------------

public sealed record ParentNavBadgesDto(
    int UnreadNotificationsCount,
    int UnacknowledgedContactBookCount,
    int UnpaidInvoicesCount,
    int UpcomingConferencesCount,
    int PendingLeaveRequestsCount,
    int UnreadMessagesCount);

public sealed record GetParentNavBadgesQuery : IRequest<ParentNavBadgesDto>;

internal sealed class GetParentNavBadgesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetParentNavBadgesQuery, ParentNavBadgesDto>
{
    public async Task<ParentNavBadgesDto> Handle(GetParentNavBadgesQuery request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var childIds = links.Select(l => l.StudentId).ToList();

        var unreadNotifications = await dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == parentId && !n.IsRead, cancellationToken);

        var upcomingConferences = await dbContext.ConferenceSlots
            .AsNoTracking()
            .CountAsync(s => s.BookedByParentUserId == parentId && s.Status == ConferenceSlotStatus.Booked && s.EndsAt >= now, cancellationToken);

        if (childIds.Count == 0)
        {
            return new ParentNavBadgesDto(unreadNotifications, 0, 0, upcomingConferences, 0, 0);
        }

        var unackContactBook = await dbContext.ContactBookEntries
            .AsNoTracking()
            .CountAsync(c => childIds.Contains(c.StudentId) && c.VisibleToParent && c.ParentAcknowledgedAt == null, cancellationToken);

        var unpaidInvoices = await dbContext.Invoices
            .AsNoTracking()
            .CountAsync(
                i => childIds.Contains(i.StudentId)
                    && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid),
                cancellationToken);

        var pendingLeaveRequests = await dbContext.StudentLeaveRequests
            .AsNoTracking()
            .CountAsync(
                r => childIds.Contains(r.StudentId) && r.Status == StudentRequestStatus.Pending,
                cancellationToken);

        var unreadMessages = await dbContext.ParentTeacherThreads
            .AsNoTracking()
            .Where(t => t.ParentUserId == parentId)
            .SumAsync(t => (int?)t.ParentUnreadCount, cancellationToken) ?? 0;

        return new ParentNavBadgesDto(
            unreadNotifications,
            unackContactBook,
            unpaidInvoices,
            upcomingConferences,
            pendingLeaveRequests,
            UnreadMessagesCount: unreadMessages);
    }
}

public sealed record ParentUpcomingSessionDto(
    Guid SessionId,
    Guid ClassGroupId,
    string ClassName,
    string ClassroomName,
    string? TeacherName,
    string? TopicTitle,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    ClassSessionStatus Status,
    IReadOnlyList<Guid> StudentIds);

public sealed record ParentUpcomingConferenceDto(
    Guid SlotId,
    string TeacherName,
    Guid? StudentId,
    string? StudentName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? MeetingUrl,
    string? ParentNote);

public sealed record ParentDashboardDto(
    IReadOnlyList<ChildOverviewDto> Children,
    IReadOnlyList<ParentUpcomingSessionDto> UpcomingSessions,
    IReadOnlyList<ParentUpcomingConferenceDto> UpcomingConferences,
    IReadOnlyList<ContactBookEntryDto> RecentContactBook,
    int UnreadNotificationsCount,
    int UnacknowledgedContactBookCount,
    int UnpaidInvoicesCount,
    decimal UnpaidInvoicesTotal,
    int PendingLeaveRequestsCount);

public sealed record GetParentDashboardQuery : IRequest<ParentDashboardDto>;

internal sealed class GetParentDashboardQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    ISender sender,
    TimeProvider timeProvider) : IRequestHandler<GetParentDashboardQuery, ParentDashboardDto>
{
    public async Task<ParentDashboardDto> Handle(GetParentDashboardQuery request, CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var children = await sender.Send(new GetMyChildrenOverviewQuery(), cancellationToken);
        var childIds = children.Select(c => c.StudentId).ToList();
        var childNameMap = children.ToDictionary(c => c.StudentId, c => c.StudentName);

        var unreadNotifications = await dbContext.Notifications
            .AsNoTracking()
            .CountAsync(n => n.UserId == parentId && !n.IsRead, cancellationToken);

        var conferencesRaw = await (
            from s in dbContext.ConferenceSlots.AsNoTracking()
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on s.TeacherId equals t.Id
            where s.BookedByParentUserId == parentId && s.Status == ConferenceSlotStatus.Booked && s.EndsAt >= now
            orderby s.StartsAt
            select new
            {
                s.Id,
                TeacherName = t.FullName,
                s.StudentId,
                s.StartsAt,
                s.EndsAt,
                s.LocationOrMeetingUrl,
                s.ParentNote,
            })
            .Take(5)
            .ToListAsync(cancellationToken);

        var upcomingConferences = conferencesRaw
            .Select(c => new ParentUpcomingConferenceDto(
                c.Id,
                c.TeacherName,
                c.StudentId,
                c.StudentId.HasValue ? childNameMap.GetValueOrDefault(c.StudentId.Value) : null,
                c.StartsAt,
                c.EndsAt,
                c.LocationOrMeetingUrl,
                c.ParentNote))
            .ToList();

        if (childIds.Count == 0)
        {
            return new ParentDashboardDto(
                children,
                [],
                upcomingConferences,
                [],
                unreadNotifications,
                0,
                0,
                0m,
                0);
        }

        // Upcoming sessions only for children who consented to schedule sharing
        var scheduleChildIds = children.Where(c => c.ShareScheduleConsent).Select(c => c.StudentId).ToList();
        List<ParentUpcomingSessionDto> upcomingSessions = [];
        if (scheduleChildIds.Count > 0)
        {
            var enrollmentRows = await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => scheduleChildIds.Contains(e.StudentId)
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
                .Select(e => new { e.ClassGroupId, e.StudentId })
                .ToListAsync(cancellationToken);

            var studentsByClass = enrollmentRows
                .GroupBy(e => e.ClassGroupId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<Guid>)g.Select(x => x.StudentId).Distinct().ToList());

            var classIds = studentsByClass.Keys.ToList();
            if (classIds.Count > 0)
            {
                var horizon = now.AddDays(14);
                var sessionRows = await (
                    from s in dbContext.ClassSessions.AsNoTracking()
                    join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on s.TeacherId equals t.Id
                    where classIds.Contains(s.ClassGroupId) && s.EndsAt >= now && s.StartsAt <= horizon
                    orderby s.StartsAt
                    select new
                    {
                        s.Id,
                        s.ClassGroupId,
                        ClassName = s.ClassGroup.Name,
                        ClassroomName = s.Classroom.Name,
                        TeacherName = t.FullName,
                        s.TopicTitle,
                        s.StartsAt,
                        s.EndsAt,
                        s.Status,
                    })
                    .Take(8)
                    .ToListAsync(cancellationToken);

                upcomingSessions = sessionRows
                    .Select(s => new ParentUpcomingSessionDto(
                        s.Id,
                        s.ClassGroupId,
                        s.ClassName,
                        s.ClassroomName,
                        s.TeacherName,
                        s.TopicTitle,
                        s.StartsAt,
                        s.EndsAt,
                        s.Status,
                        studentsByClass.GetValueOrDefault(s.ClassGroupId, [])))
                    .ToList();
            }
        }

        var unpaidRows = await dbContext.Invoices
            .AsNoTracking()
            .Where(i => childIds.Contains(i.StudentId)
                && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid))
            .Select(i => new { i.OriginalAmount, i.DiscountAmount, i.PaidAmount })
            .ToListAsync(cancellationToken);

        var unpaidTotal = unpaidRows.Sum(i => Math.Max(0m, i.OriginalAmount - i.DiscountAmount - i.PaidAmount));

        var pendingLeaveRequests = await dbContext.StudentLeaveRequests
            .AsNoTracking()
            .CountAsync(r => childIds.Contains(r.StudentId) && r.Status == StudentRequestStatus.Pending, cancellationToken);

        var unackContactBookCount = await dbContext.ContactBookEntries
            .AsNoTracking()
            .CountAsync(c => childIds.Contains(c.StudentId) && c.VisibleToParent && c.ParentAcknowledgedAt == null, cancellationToken);

        var recentCb = await dbContext.ContactBookEntries
            .AsNoTracking()
            .Where(c => childIds.Contains(c.StudentId) && c.VisibleToParent)
            .OrderByDescending(c => c.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        var authorIds = recentCb.Select(c => c.AuthorUserId).Distinct().ToList();
        var authors = authorIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => authorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var recentCbDtos = recentCb
            .Select(c => new ContactBookEntryDto(
                c.Id,
                c.ClassGroupId,
                c.StudentId,
                childNameMap.GetValueOrDefault(c.StudentId, string.Empty),
                c.AuthorUserId,
                authors.GetValueOrDefault(c.AuthorUserId, string.Empty),
                c.Category,
                c.Content,
                c.VisibleToParent,
                c.ParentAcknowledgedAt,
                c.CreatedAt))
            .ToList();

        return new ParentDashboardDto(
            children,
            upcomingSessions,
            upcomingConferences,
            recentCbDtos,
            unreadNotifications,
            unackContactBookCount,
            unpaidRows.Count,
            unpaidTotal,
            pendingLeaveRequests);
    }
}

// ---------------------------------------------------------------------------
// 2. Parent Attendance Detail & Statistics
// ---------------------------------------------------------------------------

public sealed record ParentAttendanceRecordDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    Guid ClassGroupId,
    string ClassName,
    Guid ClassSessionId,
    DateTimeOffset SessionStartsAt,
    DateTimeOffset SessionEndsAt,
    string? TopicTitle,
    string? TeacherName,
    AttendanceStatus Status,
    string? Note,
    DateTimeOffset RecordedAt);

public sealed record ParentAttendanceMonthlySummaryDto(
    string MonthKey,
    int Total,
    int Present,
    int Late,
    int Absent,
    int Excused,
    decimal AttendanceRatePercent);

public sealed record ParentAttendanceOverviewDto(
    bool ConsentRevoked,
    int TotalSessions,
    int PresentCount,
    int LateCount,
    int AbsentCount,
    int ExcusedCount,
    decimal AttendanceRatePercent,
    IReadOnlyList<ParentAttendanceMonthlySummaryDto> MonthlyBreakdown,
    IReadOnlyList<ParentAttendanceRecordDto> Records);

public sealed record GetParentAttendanceQuery(
    Guid? StudentId = null,
    Guid? ClassGroupId = null,
    AttendanceStatus? Status = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null) : IRequest<ParentAttendanceOverviewDto>;

internal sealed class GetParentAttendanceQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentAttendanceQuery, ParentAttendanceOverviewDto>
{
    public async Task<ParentAttendanceOverviewDto> Handle(
        GetParentAttendanceQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);

        if (request.StudentId.HasValue)
        {
            var selectedLink = links.SingleOrDefault(l => l.StudentId == request.StudentId.Value)
                ?? throw new ForbiddenException("You are not linked to this student.");
            if (!selectedLink.ShareAttendanceConsent)
            {
                return new ParentAttendanceOverviewDto(true, 0, 0, 0, 0, 0, 0m, [], []);
            }

            links = [selectedLink];
        }

        var consentedStudentIds = links
            .Where(l => l.ShareAttendanceConsent)
            .Select(l => l.StudentId)
            .ToList();

        if (consentedStudentIds.Count == 0)
        {
            return new ParentAttendanceOverviewDto(
                ConsentRevoked: links.Count > 0,
                0,
                0,
                0,
                0,
                0,
                0m,
                [],
                []);
        }

        var query = from a in dbContext.AttendanceRecords.AsNoTracking()
                    join s in dbContext.ClassSessions.AsNoTracking() on a.ClassSessionId equals s.Id
                    join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
                    join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on s.TeacherId equals t.Id
                    where consentedStudentIds.Contains(a.StudentId)
                    select new
                    {
                        a.Id,
                        a.StudentId,
                        StudentName = u.FullName,
                        s.ClassGroupId,
                        ClassName = c.Name,
                        a.ClassSessionId,
                        s.StartsAt,
                        s.EndsAt,
                        s.TopicTitle,
                        TeacherName = t.FullName,
                        a.Status,
                        a.Note,
                        RecordedAt = a.CreatedAt,
                    };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.ClassGroupId == request.ClassGroupId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.Status == request.Status.Value);
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(x => x.StartsAt >= request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(x => x.StartsAt <= request.ToUtc.Value);
        }

        var rows = await query
            .OrderByDescending(x => x.StartsAt)
            .Take(300)
            .ToListAsync(cancellationToken);

        var total = rows.Count;
        var present = rows.Count(r => r.Status == AttendanceStatus.Present);
        var late = rows.Count(r => r.Status == AttendanceStatus.Late);
        var absent = rows.Count(r => r.Status == AttendanceStatus.Absent);
        var excused = rows.Count(r => r.Status == AttendanceStatus.Excused);
        var attended = present + late + excused;
        var rate = total == 0 ? 100m : Math.Round(attended / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero);

        var monthly = rows
            .GroupBy(r => r.StartsAt.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture))
            .OrderByDescending(g => g.Key)
            .Take(6)
            .Select(g =>
            {
                var mTotal = g.Count();
                var mPresent = g.Count(x => x.Status == AttendanceStatus.Present);
                var mLate = g.Count(x => x.Status == AttendanceStatus.Late);
                var mAbsent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var mExcused = g.Count(x => x.Status == AttendanceStatus.Excused);
                var mRate = mTotal == 0
                    ? 100m
                    : Math.Round((mPresent + mLate + mExcused) / (decimal)mTotal * 100m, 1, MidpointRounding.AwayFromZero);
                return new ParentAttendanceMonthlySummaryDto(g.Key, mTotal, mPresent, mLate, mAbsent, mExcused, mRate);
            })
            .ToList();

        var records = rows
            .Select(r => new ParentAttendanceRecordDto(
                r.Id,
                r.StudentId,
                r.StudentName,
                r.ClassGroupId,
                r.ClassName,
                r.ClassSessionId,
                r.StartsAt,
                r.EndsAt,
                r.TopicTitle,
                r.TeacherName,
                r.Status,
                r.Note,
                r.RecordedAt))
            .ToList();

        return new ParentAttendanceOverviewDto(
            ConsentRevoked: false,
            total,
            present,
            late,
            absent,
            excused,
            rate,
            monthly,
            records);
    }
}

// ---------------------------------------------------------------------------
// 3. Parent Leave Requests (extending existing StudentLeaveRequest workflow)
// ---------------------------------------------------------------------------

public sealed record GetParentLeaveRequestsQuery(
    Guid? StudentId = null,
    StudentRequestStatus? Status = null) : IRequest<IReadOnlyList<StudentLeaveRequestDto>>;

internal sealed class GetParentLeaveRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentLeaveRequestsQuery, IReadOnlyList<StudentLeaveRequestDto>>
{
    public async Task<IReadOnlyList<StudentLeaveRequestDto>> Handle(
        GetParentLeaveRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var childIds = links.Select(l => l.StudentId).ToList();

        if (request.StudentId.HasValue)
        {
            if (!childIds.Contains(request.StudentId.Value))
            {
                throw new ForbiddenException("You are not linked to this student.");
            }

            childIds = [request.StudentId.Value];
        }

        if (childIds.Count == 0)
        {
            return [];
        }

        var query = from r in dbContext.StudentLeaveRequests.AsNoTracking()
                    join c in dbContext.ClassGroups.AsNoTracking() on r.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on r.StudentId equals u.Id
                    where childIds.Contains(r.StudentId)
                    select new { r, ClassName = c.Name, StudentName = u.FullName };

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.r.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(x => x.r.CreatedAt)
            .Take(100)
            .Select(x => new StudentLeaveRequestDto(
                x.r.Id,
                x.r.ClassGroupId,
                x.ClassName,
                x.r.ClassSessionId,
                x.r.StudentId,
                x.StudentName,
                x.r.Reason,
                x.r.AttachmentUrl,
                x.r.MakeupPreference,
                x.r.Status,
                x.r.ReviewNote,
                x.r.CreatedAt,
                x.r.ReviewedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateParentLeaveRequestCommand(
    Guid StudentId,
    Guid ClassGroupId,
    Guid? ClassSessionId,
    string Reason,
    string? AttachmentUrl = null,
    string? MakeupPreference = null,
    Guid? FileId = null) : IRequest<StudentLeaveRequestDto>;

internal sealed class CreateParentLeaveRequestCommandValidator : AbstractValidator<CreateParentLeaveRequestCommand>
{
    public CreateParentLeaveRequestCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(1500);
        RuleFor(x => x.AttachmentUrl).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.AttachmentUrl));
        RuleFor(x => x.MakeupPreference).MaximumLength(500).When(x => !string.IsNullOrWhiteSpace(x.MakeupPreference));
    }
}

internal sealed class CreateParentLeaveRequestCommandHandler(
    IAppDbContext dbContext,
    IFileAssetStore files,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateParentLeaveRequestCommand, StudentLeaveRequestDto>
{
    public async Task<StudentLeaveRequestDto> Handle(
        CreateParentLeaveRequestCommand request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ParentScopeHelper.RequireLinkedChildAsync(dbContext, parentId, request.StudentId, cancellationToken);

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.StudentId == request.StudentId
                    && e.ClassGroupId == request.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("The selected student is not enrolled in this class.");
        }

        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId)
            .Select(c => new { c.Id, c.Name, c.TeacherId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (request.ClassSessionId.HasValue)
        {
            var validSession = await dbContext.ClassSessions
                .AsNoTracking()
                .AnyAsync(s => s.Id == request.ClassSessionId.Value && s.ClassGroupId == request.ClassGroupId, cancellationToken);
            if (!validSession)
            {
                throw new DomainException("The selected class session does not belong to this class.");
            }
        }

        var entity = StudentLeaveRequest.Create(
            request.ClassGroupId,
            request.StudentId,
            request.Reason,
            request.ClassSessionId,
            request.FileId is { } fileId ? FileAssetUrls.ContentUrl(fileId) : request.AttachmentUrl,
            request.MakeupPreference);

        dbContext.StudentLeaveRequests.Add(entity);
        if (request.FileId.HasValue)
        {
            await files.SetUsagesAsync(FileOwnerType.LeaveRequest, entity.Id, [request.FileId.Value], cancellationToken);
        }

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == request.StudentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        dbContext.Notifications.Add(Notification.Create(
            cls.TeacherId,
            NotificationType.System,
            $"Phụ huynh gửi đơn xin nghỉ ({cls.Name})",
            $"Học sinh {studentName}: {request.Reason.Trim()}",
            now,
            "/teacher/attendance"));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentLeaveRequestDto(
            entity.Id,
            entity.ClassGroupId,
            cls.Name,
            entity.ClassSessionId,
            entity.StudentId,
            studentName,
            entity.Reason,
            entity.AttachmentUrl,
            entity.MakeupPreference,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}
