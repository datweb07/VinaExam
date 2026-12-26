using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.CourseContent;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.StudentPortal;

// =========================================================================
// 9.1 Assignment Extension Requests (Student + minimal Teacher approval)
// =========================================================================

public sealed record AssignmentExtensionRequestDto(
    Guid Id,
    Guid AssignmentId,
    string AssignmentTitle,
    Guid ClassGroupId,
    string ClassName,
    Guid StudentId,
    string StudentName,
    DateTimeOffset OriginalDueAt,
    DateTimeOffset RequestedDueAt,
    string Reason,
    ExtensionRequestStatus Status,
    string? TeacherNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public sealed record GetStudentExtensionRequestsQuery(Guid? AssignmentId = null)
    : IRequest<IReadOnlyList<AssignmentExtensionRequestDto>>;

internal sealed class GetStudentExtensionRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetStudentExtensionRequestsQuery, IReadOnlyList<AssignmentExtensionRequestDto>>
{
    public async Task<IReadOnlyList<AssignmentExtensionRequestDto>> Handle(
        GetStudentExtensionRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var query = from r in dbContext.AssignmentExtensionRequests.AsNoTracking()
                    join a in dbContext.Assignments.AsNoTracking() on r.AssignmentId equals a.Id
                    join c in dbContext.ClassGroups.AsNoTracking() on a.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking() on r.StudentId equals u.Id
                    where r.StudentId == studentId
                    select new { r, a, c, u };

        if (request.AssignmentId.HasValue)
        {
            query = query.Where(x => x.r.AssignmentId == request.AssignmentId.Value);
        }

        return await query
            .OrderByDescending(x => x.r.CreatedAt)
            .Take(100)
            .Select(x => new AssignmentExtensionRequestDto(
                x.r.Id,
                x.r.AssignmentId,
                x.a.Title,
                x.a.ClassGroupId,
                x.c.Name,
                x.r.StudentId,
                x.u.FullName,
                x.r.OriginalDueAt,
                x.r.RequestedDueAt,
                x.r.Reason,
                x.r.Status,
                x.r.TeacherNote,
                x.r.CreatedAt,
                x.r.ResolvedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateAssignmentExtensionRequestCommand(
    Guid AssignmentId,
    DateTimeOffset RequestedDueAt,
    string Reason) : IRequest<AssignmentExtensionRequestDto>;

internal sealed class CreateAssignmentExtensionRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CreateAssignmentExtensionRequestCommand, AssignmentExtensionRequestDto>
{
    public async Task<AssignmentExtensionRequestDto> Handle(
        CreateAssignmentExtensionRequestCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .VisibleToStudent(dbContext, studentId, timeProvider.GetUtcNow())
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw new NotFoundException($"Assignment '{request.AssignmentId}' was not found.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == assignment.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You are not actively enrolled in this assignment's class.");
        }

        var hasPending = await dbContext.AssignmentExtensionRequests
            .AsNoTracking()
            .AnyAsync(
                r => r.AssignmentId == assignment.Id
                    && r.StudentId == studentId
                    && r.Status == ExtensionRequestStatus.Pending,
                cancellationToken);
        if (hasPending)
        {
            throw new ConflictException("You already have a pending extension request for this assignment.");
        }

        var entity = AssignmentExtensionRequest.Create(
            assignment.Id,
            studentId,
            assignment.DueAt,
            request.RequestedDueAt.ToUniversalTime(),
            request.Reason);

        dbContext.AssignmentExtensionRequests.Add(entity);

        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleAsync(c => c.Id == assignment.ClassGroupId, cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Student";

        if (classGroup.TeacherId != Guid.Empty)
        {
            dbContext.Notifications.Add(Notification.Create(
                classGroup.TeacherId,
                NotificationType.AssignmentDue,
                $"Yêu cầu gia hạn bài tập - {assignment.Title}",
                $"{studentName} đề nghị gia hạn bài \"{assignment.Title}\" đến {entity.RequestedDueAt:dd/MM/yyyy HH:mm}.",
                DateTimeOffset.UtcNow,
                "/teacher/assignments"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AssignmentExtensionRequestDto(
            entity.Id,
            entity.AssignmentId,
            assignment.Title,
            classGroup.Id,
            classGroup.Name,
            studentId,
            studentName,
            entity.OriginalDueAt,
            entity.RequestedDueAt,
            entity.Reason,
            entity.Status,
            entity.TeacherNote,
            entity.CreatedAt,
            entity.ResolvedAt);
    }
}

public sealed record GetTeacherExtensionRequestsQuery(ExtensionRequestStatus? Status = null)
    : IRequest<IReadOnlyList<AssignmentExtensionRequestDto>>;

internal sealed class GetTeacherExtensionRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetTeacherExtensionRequestsQuery, IReadOnlyList<AssignmentExtensionRequestDto>>
{
    public async Task<IReadOnlyList<AssignmentExtensionRequestDto>> Handle(
        GetTeacherExtensionRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role is UserRole.Admin or UserRole.SuperAdmin;

        var query = from r in dbContext.AssignmentExtensionRequests.AsNoTracking()
                    join a in dbContext.Assignments.AsNoTracking() on r.AssignmentId equals a.Id
                    join c in dbContext.ClassGroups.AsNoTracking() on a.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking() on r.StudentId equals u.Id
                    select new { r, a, c, u };

        if (!isAdmin)
        {
            var taClassIds = await dbContext.ClassTeachingAssistants
                .AsNoTracking()
                .Where(t => t.UserId == callerId)
                .Select(t => t.ClassGroupId)
                .ToListAsync(cancellationToken);

            query = query.Where(x => x.c.TeacherId == callerId || taClassIds.Contains(x.c.Id));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.r.Status == request.Status.Value);
        }

        return await query
            .OrderBy(x => x.r.Status)
            .ThenByDescending(x => x.r.CreatedAt)
            .Take(100)
            .Select(x => new AssignmentExtensionRequestDto(
                x.r.Id,
                x.r.AssignmentId,
                x.a.Title,
                x.a.ClassGroupId,
                x.c.Name,
                x.r.StudentId,
                x.u.FullName,
                x.r.OriginalDueAt,
                x.r.RequestedDueAt,
                x.r.Reason,
                x.r.Status,
                x.r.TeacherNote,
                x.r.CreatedAt,
                x.r.ResolvedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ResolveAssignmentExtensionRequestCommand(
    Guid RequestId,
    bool Approve,
    string? TeacherNote = null,
    DateTimeOffset? ApprovedDueAt = null) : IRequest<AssignmentExtensionRequestDto>;

internal sealed class ResolveAssignmentExtensionRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<ResolveAssignmentExtensionRequestCommand, AssignmentExtensionRequestDto>
{
    public async Task<AssignmentExtensionRequestDto> Handle(
        ResolveAssignmentExtensionRequestCommand request,
        CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role is UserRole.Admin or UserRole.SuperAdmin;

        var entity = await dbContext.AssignmentExtensionRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw new NotFoundException($"Extension request '{request.RequestId}' was not found.");

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .SingleAsync(a => a.Id == entity.AssignmentId, cancellationToken);

        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleAsync(c => c.Id == assignment.ClassGroupId, cancellationToken);

        if (!isAdmin && classGroup.TeacherId != teacherId)
        {
            var isTa = await dbContext.ClassTeachingAssistants
                .AsNoTracking()
                .AnyAsync(t => t.ClassGroupId == classGroup.Id && t.UserId == teacherId, cancellationToken);
            if (!isTa)
            {
                throw new ForbiddenException("You do not have permission to resolve extension requests for this class.");
            }
        }

        entity.Resolve(
            request.Approve,
            teacherId,
            request.TeacherNote,
            DateTimeOffset.UtcNow,
            request.ApprovedDueAt?.ToUniversalTime());

        dbContext.Notifications.Add(Notification.Create(
            entity.StudentId,
            NotificationType.AssignmentDue,
            request.Approve
                ? $"Đã duyệt gia hạn bài tập - {assignment.Title}"
                : $"Từ chối gia hạn bài tập - {assignment.Title}",
            request.Approve
                ? $"Yêu cầu gia hạn bài \"{assignment.Title}\" đã được chấp thuận. Hạn nộp mới: {entity.RequestedDueAt:dd/MM/yyyy HH:mm}."
                : $"Yêu cầu gia hạn bài \"{assignment.Title}\" không được chấp thuận.{(string.IsNullOrWhiteSpace(entity.TeacherNote) ? "" : $" Ghi chú: {entity.TeacherNote}")}",
            DateTimeOffset.UtcNow,
            "/student/assignments"));

        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == entity.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Student";

        return new AssignmentExtensionRequestDto(
            entity.Id,
            entity.AssignmentId,
            assignment.Title,
            classGroup.Id,
            classGroup.Name,
            entity.StudentId,
            studentName,
            entity.OriginalDueAt,
            entity.RequestedDueAt,
            entity.Reason,
            entity.Status,
            entity.TeacherNote,
            entity.CreatedAt,
            entity.ResolvedAt);
    }
}

// =========================================================================
// 9.2 Personal Session Study Journal / Notes (Strictly private to student)
// =========================================================================

public sealed record StudentSessionNoteDto(
    Guid ClassSessionId,
    string Content,
    string? KeyTakeaways,
    DateTimeOffset? UpdatedAt);

public sealed record GetStudentSessionNoteQuery(Guid ClassSessionId) : IRequest<StudentSessionNoteDto>;

internal sealed class GetStudentSessionNoteQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetStudentSessionNoteQuery, StudentSessionNoteDto>
{
    public async Task<StudentSessionNoteDto> Handle(
        GetStudentSessionNoteQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw new NotFoundException($"Session '{request.ClassSessionId}' was not found.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e => e.ClassGroupId == session.ClassGroupId && e.StudentId == studentId, cancellationToken);
        if (!isEnrolled)
        {
            throw new NotFoundException($"Session '{request.ClassSessionId}' was not found.");
        }

        var note = await dbContext.StudentSessionNotes
            .AsNoTracking()
            .SingleOrDefaultAsync(
                n => n.ClassSessionId == request.ClassSessionId && n.StudentId == studentId,
                cancellationToken);

        return note is null
            ? new StudentSessionNoteDto(request.ClassSessionId, string.Empty, null, null)
            : new StudentSessionNoteDto(note.ClassSessionId, note.Content, note.KeyTakeaways, note.UpdatedAt ?? note.CreatedAt);
    }
}

public sealed record UpsertStudentSessionNoteCommand(
    Guid ClassSessionId,
    string Content,
    string? KeyTakeaways) : IRequest<StudentSessionNoteDto>;

internal sealed class UpsertStudentSessionNoteCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<UpsertStudentSessionNoteCommand, StudentSessionNoteDto>
{
    public async Task<StudentSessionNoteDto> Handle(
        UpsertStudentSessionNoteCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw new NotFoundException($"Session '{request.ClassSessionId}' was not found.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e => e.ClassGroupId == session.ClassGroupId && e.StudentId == studentId, cancellationToken);
        if (!isEnrolled)
        {
            throw new NotFoundException($"Session '{request.ClassSessionId}' was not found.");
        }

        var note = await dbContext.StudentSessionNotes
            .SingleOrDefaultAsync(
                n => n.ClassSessionId == request.ClassSessionId && n.StudentId == studentId,
                cancellationToken);

        if (note is null)
        {
            note = StudentSessionNote.Create(request.ClassSessionId, studentId, request.Content, request.KeyTakeaways);
            dbContext.StudentSessionNotes.Add(note);
        }
        else
        {
            note.Update(request.Content, request.KeyTakeaways);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentSessionNoteDto(note.ClassSessionId, note.Content, note.KeyTakeaways, note.UpdatedAt ?? note.CreatedAt);
    }
}

// =========================================================================
// 9.3 Student-Consented Progress Sharing with Parents
// =========================================================================

public sealed record StudentParentConsentDto(
    Guid LinkId,
    string ParentFullName,
    string Relationship,
    bool ShareGradesConsent,
    bool ShareAttendanceConsent,
    bool ShareScheduleConsent,
    DateTimeOffset? ConsentUpdatedAt);

public sealed record GetStudentParentConsentsQuery : IRequest<IReadOnlyList<StudentParentConsentDto>>;

internal sealed class GetStudentParentConsentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetStudentParentConsentsQuery, IReadOnlyList<StudentParentConsentDto>>
{
    public async Task<IReadOnlyList<StudentParentConsentDto>> Handle(
        GetStudentParentConsentsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        return await (
            from l in dbContext.ParentStudentLinks.AsNoTracking()
            join p in dbContext.Users.AsNoTracking() on l.ParentId equals p.Id
            where l.StudentId == studentId
            orderby l.CreatedAt
            select new StudentParentConsentDto(
                l.Id,
                p.FullName,
                l.Relationship,
                l.StudentShareGradesConsent,
                l.StudentShareAttendanceConsent,
                l.StudentShareScheduleConsent,
                l.ConsentUpdatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record UpdateStudentParentConsentCommand(
    Guid LinkId,
    bool ShareGradesConsent,
    bool ShareAttendanceConsent,
    bool ShareScheduleConsent) : IRequest<StudentParentConsentDto>;

internal sealed class UpdateStudentParentConsentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateStudentParentConsentCommand, StudentParentConsentDto>
{
    public async Task<StudentParentConsentDto> Handle(
        UpdateStudentParentConsentCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var link = await dbContext.ParentStudentLinks
            .SingleOrDefaultAsync(l => l.Id == request.LinkId && l.StudentId == studentId, cancellationToken)
            ?? throw new NotFoundException($"Parent link '{request.LinkId}' was not found.");

        link.UpdateStudentConsent(
            request.ShareGradesConsent,
            request.ShareAttendanceConsent,
            request.ShareScheduleConsent,
            DateTimeOffset.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);

        var parentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == link.ParentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Parent";

        return new StudentParentConsentDto(
            link.Id,
            parentName,
            link.Relationship,
            link.StudentShareGradesConsent,
            link.StudentShareAttendanceConsent,
            link.StudentShareScheduleConsent,
            link.ConsentUpdatedAt);
    }
}

// =========================================================================
// 9.4 Two-Way Google Calendar Sync (100% Free Google Calendar API v3)
// =========================================================================

public sealed record StudentGoogleCalendarStatusDto(
    bool IsServerConfigured,
    bool IsConnected,
    string? ExternalAccountEmail,
    DateTimeOffset? LastSyncedAt,
    string? LastSyncSummary);

public sealed record StudentGoogleCalendarAuthUrlDto(string AuthorizationUrl, string State);

public sealed record StudentGoogleCalendarSyncResultDto(
    int PushedEventsCount,
    IReadOnlyList<ExternalCalendarEventDto> ExternalEvents,
    DateTimeOffset SyncedAt);

public sealed record GetStudentGoogleCalendarStatusQuery : IRequest<StudentGoogleCalendarStatusDto>;

internal sealed class GetStudentGoogleCalendarStatusQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IGoogleCalendarSyncService calendarService)
    : IRequestHandler<GetStudentGoogleCalendarStatusQuery, StudentGoogleCalendarStatusDto>
{
    public async Task<StudentGoogleCalendarStatusDto> Handle(
        GetStudentGoogleCalendarStatusQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var conn = await dbContext.UserCalendarConnections
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Provider == "Google", cancellationToken);

        return new StudentGoogleCalendarStatusDto(
            calendarService.IsServerConfigured,
            conn is not null,
            conn?.ExternalAccountEmail,
            conn?.LastSyncedAt,
            conn?.LastSyncSummary);
    }
}

public sealed record GetStudentGoogleCalendarAuthUrlQuery : IRequest<StudentGoogleCalendarAuthUrlDto>;

internal sealed class GetStudentGoogleCalendarAuthUrlQueryHandler(
    ICurrentUser currentUser,
    IGoogleCalendarSyncService calendarService)
    : IRequestHandler<GetStudentGoogleCalendarAuthUrlQuery, StudentGoogleCalendarAuthUrlDto>
{
    public Task<StudentGoogleCalendarAuthUrlDto> Handle(
        GetStudentGoogleCalendarAuthUrlQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var state = $"{userId:N}:{nonce}";
        var url = calendarService.BuildAuthorizationUrl(state);
        return Task.FromResult(new StudentGoogleCalendarAuthUrlDto(url, state));
    }
}

/// <summary>Encrypts Google Calendar tokens at rest; values without the marker are legacy plaintext.</summary>
internal static class CalendarTokenCipher
{
    private const string Marker = "enc1:";

    public static bool IsProtected(string? stored) => stored?.StartsWith(Marker, StringComparison.Ordinal) == true;

    public static string? Protect(ITenantSecretProtector protector, string? token) =>
        string.IsNullOrWhiteSpace(token) ? null : Marker + protector.Protect(token);

    public static string? Unprotect(ITenantSecretProtector protector, string? stored) =>
        IsProtected(stored) ? protector.Unprotect(stored![Marker.Length..]) : stored;
}

public sealed record ConnectStudentGoogleCalendarCommand(string Code) : IRequest<StudentGoogleCalendarStatusDto>;

internal sealed class ConnectStudentGoogleCalendarCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantSecretProtector secretProtector,
    IGoogleCalendarSyncService calendarService)
    : IRequestHandler<ConnectStudentGoogleCalendarCommand, StudentGoogleCalendarStatusDto>
{
    public async Task<StudentGoogleCalendarStatusDto> Handle(
        ConnectStudentGoogleCalendarCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (string.IsNullOrWhiteSpace(request.Code))
        {
            throw new DomainException("Authorization code is required.");
        }

        var token = await calendarService.ExchangeCodeAsync(request.Code.Trim(), cancellationToken);

        var conn = await dbContext.UserCalendarConnections
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Provider == "Google", cancellationToken);

        if (conn is null)
        {
            conn = UserCalendarConnection.Create(
                userId,
                CalendarTokenCipher.Protect(secretProtector, token.AccessToken)!,
                CalendarTokenCipher.Protect(secretProtector, token.RefreshToken),
                token.ExpiresAt,
                token.AccountEmail);
            dbContext.UserCalendarConnections.Add(conn);
        }
        else
        {
            conn.UpdateTokens(
                CalendarTokenCipher.Protect(secretProtector, token.AccessToken)!,
                CalendarTokenCipher.Protect(secretProtector, token.RefreshToken),
                token.ExpiresAt,
                token.AccountEmail);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentGoogleCalendarStatusDto(
            calendarService.IsServerConfigured,
            true,
            conn.ExternalAccountEmail,
            conn.LastSyncedAt,
            conn.LastSyncSummary);
    }
}

public sealed record SyncStudentGoogleCalendarCommand : IRequest<StudentGoogleCalendarSyncResultDto>;

internal sealed class SyncStudentGoogleCalendarCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantSecretProtector secretProtector,
    IGoogleCalendarSyncService calendarService)
    : IRequestHandler<SyncStudentGoogleCalendarCommand, StudentGoogleCalendarSyncResultDto>
{
    public async Task<StudentGoogleCalendarSyncResultDto> Handle(
        SyncStudentGoogleCalendarCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = DateTimeOffset.UtcNow;

        var conn = await dbContext.UserCalendarConnections
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Provider == "Google", cancellationToken)
            ?? throw new NotFoundException("Google Calendar is not connected.");

        var accessToken = CalendarTokenCipher.Unprotect(secretProtector, conn.AccessToken);
        var refreshToken = CalendarTokenCipher.Unprotect(secretProtector, conn.RefreshToken);
        if (accessToken is null || conn.TokenExpiresAt <= now.AddMinutes(2))
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new DomainException("Google Calendar session expired. Please reconnect.");
            }

            var refreshed = await calendarService.RefreshAccessTokenAsync(refreshToken, cancellationToken);
            accessToken = refreshed.AccessToken;
            refreshToken = refreshed.RefreshToken ?? refreshToken;
            conn.UpdateTokens(
                CalendarTokenCipher.Protect(secretProtector, accessToken)!,
                CalendarTokenCipher.Protect(secretProtector, refreshToken),
                refreshed.ExpiresAt);
        }
        else if (!CalendarTokenCipher.IsProtected(conn.AccessToken))
        {
            // Connections made before encryption was introduced are upgraded on first use.
            conn.UpdateTokens(
                CalendarTokenCipher.Protect(secretProtector, accessToken)!,
                CalendarTokenCipher.Protect(secretProtector, refreshToken),
                conn.TokenExpiresAt);
        }

        var classIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == userId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.ClassGroupId)
            .ToListAsync(cancellationToken);

        var windowStart = now.AddDays(-1);
        var windowEnd = now.AddDays(30);

        var pushItems = new List<CalendarPushItem>();
        if (classIds.Count > 0)
        {
            var sessions = await (
                from s in dbContext.ClassSessions.AsNoTracking()
                join c in dbContext.ClassGroups.AsNoTracking() on s.ClassGroupId equals c.Id
                where classIds.Contains(s.ClassGroupId)
                    && s.StartsAt >= windowStart
                    && s.StartsAt <= windowEnd
                orderby s.StartsAt
                select new { s.Id, c.Name, s.TopicTitle, s.StartsAt, s.EndsAt, s.OnlineMeetingUrl })
                .Take(25)
                .ToListAsync(cancellationToken);

            foreach (var s in sessions)
            {
                var summary = string.IsNullOrWhiteSpace(s.TopicTitle)
                    ? $"[VinaExam] {s.Name}"
                    : $"[VinaExam] {s.Name}: {s.TopicTitle}";
                pushItems.Add(new CalendarPushItem(
                    $"session-{s.Id:N}",
                    summary,
                    "Class session synced from VinaExam",
                    s.OnlineMeetingUrl,
                    s.StartsAt,
                    s.EndsAt));
            }

            var assignments = await (
                from a in dbContext.Assignments.AsNoTracking().VisibleToStudent(dbContext, userId, now)
                join c in dbContext.ClassGroups.AsNoTracking() on a.ClassGroupId equals c.Id
                where classIds.Contains(a.ClassGroupId)
                    && a.DueAt >= now
                    && a.DueAt <= windowEnd
                orderby a.DueAt
                select new { a.Id, a.Title, ClassName = c.Name, a.DueAt })
                .Take(15)
                .ToListAsync(cancellationToken);

            foreach (var a in assignments)
            {
                pushItems.Add(new CalendarPushItem(
                    $"assignment-{a.Id:N}",
                    $"[VinaExam Due] {a.Title} ({a.ClassName})",
                    "Assignment deadline synced from VinaExam",
                    null,
                    a.DueAt.AddMinutes(-30),
                    a.DueAt));
            }
        }

        var pushed = await calendarService.UpsertEventsAsync(accessToken, conn.CalendarId, pushItems, cancellationToken);
        var externalEvents = await calendarService.PullExternalEventsAsync(
            accessToken,
            conn.CalendarId,
            now,
            windowEnd,
            cancellationToken);

        conn.RecordSync(now, $"Pushed {pushed} events, pulled {externalEvents.Count} external events");
        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentGoogleCalendarSyncResultDto(pushed, externalEvents, now);
    }
}

public sealed record DisconnectStudentGoogleCalendarCommand : IRequest;

internal sealed class DisconnectStudentGoogleCalendarCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<DisconnectStudentGoogleCalendarCommand>
{
    public async Task Handle(DisconnectStudentGoogleCalendarCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var conn = await dbContext.UserCalendarConnections
            .SingleOrDefaultAsync(c => c.UserId == userId && c.Provider == "Google", cancellationToken);
        if (conn is not null)
        {
            dbContext.UserCalendarConnections.Remove(conn);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

// =========================================================================
// 9.5 Personal CLO Learning Goals
// =========================================================================

public sealed record StudentOutcomeGoalDto(
    Guid Id,
    Guid LearningOutcomeId,
    decimal TargetPercent,
    DateOnly? TargetDate,
    string? PersonalPlan,
    DateTimeOffset UpdatedAt);

public sealed record GetStudentOutcomeGoalsQuery : IRequest<IReadOnlyList<StudentOutcomeGoalDto>>;

internal sealed class GetStudentOutcomeGoalsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetStudentOutcomeGoalsQuery, IReadOnlyList<StudentOutcomeGoalDto>>
{
    public async Task<IReadOnlyList<StudentOutcomeGoalDto>> Handle(
        GetStudentOutcomeGoalsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        return await dbContext.StudentOutcomeGoals
            .AsNoTracking()
            .Where(g => g.StudentId == studentId)
            .OrderByDescending(g => g.UpdatedAt ?? g.CreatedAt)
            .Select(g => new StudentOutcomeGoalDto(
                g.Id,
                g.LearningOutcomeId,
                g.TargetPercent,
                g.TargetDate,
                g.PersonalPlan,
                g.UpdatedAt ?? g.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record UpsertStudentOutcomeGoalCommand(
    Guid LearningOutcomeId,
    decimal TargetPercent,
    DateOnly? TargetDate,
    string? PersonalPlan) : IRequest<StudentOutcomeGoalDto>;

internal sealed class UpsertStudentOutcomeGoalCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<UpsertStudentOutcomeGoalCommand, StudentOutcomeGoalDto>
{
    public async Task<StudentOutcomeGoalDto> Handle(
        UpsertStudentOutcomeGoalCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var outcomeExists = await dbContext.LearningOutcomes
            .AsNoTracking()
            .AnyAsync(o => o.Id == request.LearningOutcomeId, cancellationToken);
        if (!outcomeExists)
        {
            throw new NotFoundException($"Learning outcome '{request.LearningOutcomeId}' was not found.");
        }

        var goal = await dbContext.StudentOutcomeGoals
            .SingleOrDefaultAsync(
                g => g.StudentId == studentId && g.LearningOutcomeId == request.LearningOutcomeId,
                cancellationToken);

        if (goal is null)
        {
            goal = StudentOutcomeGoal.Create(
                studentId,
                request.LearningOutcomeId,
                request.TargetPercent,
                request.TargetDate,
                request.PersonalPlan);
            dbContext.StudentOutcomeGoals.Add(goal);
        }
        else
        {
            goal.Update(request.TargetPercent, request.TargetDate, request.PersonalPlan);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentOutcomeGoalDto(
            goal.Id,
            goal.LearningOutcomeId,
            goal.TargetPercent,
            goal.TargetDate,
            goal.PersonalPlan,
            goal.UpdatedAt ?? goal.CreatedAt);
    }
}

public sealed record DeleteStudentOutcomeGoalCommand(Guid LearningOutcomeId) : IRequest;

internal sealed class DeleteStudentOutcomeGoalCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<DeleteStudentOutcomeGoalCommand>
{
    public async Task Handle(DeleteStudentOutcomeGoalCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var goal = await dbContext.StudentOutcomeGoals
            .SingleOrDefaultAsync(
                g => g.StudentId == studentId && g.LearningOutcomeId == request.LearningOutcomeId,
                cancellationToken);
        if (goal is not null)
        {
            dbContext.StudentOutcomeGoals.Remove(goal);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

// =========================================================================
// 9.6 Student-Created Self-Study Groups (Minor-safe ADR-051: FullName only)
// =========================================================================

public sealed record SelfStudyGroupMemberDto(
    Guid StudentId,
    string FullName,
    bool IsLeader,
    DateTimeOffset JoinedAt);

public sealed record SelfStudyGroupDto(
    Guid Id,
    Guid ClassGroupId,
    string Name,
    string? StudyGoal,
    string? JoinCode,
    int MaxMembers,
    bool IsMember,
    bool IsLeader,
    IReadOnlyList<SelfStudyGroupMemberDto> Members,
    DateTimeOffset CreatedAt);

public sealed record GetClassSelfStudyGroupsQuery(Guid ClassGroupId)
    : IRequest<IReadOnlyList<SelfStudyGroupDto>>;

internal sealed class GetClassSelfStudyGroupsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetClassSelfStudyGroupsQuery, IReadOnlyList<SelfStudyGroupDto>>
{
    public async Task<IReadOnlyList<SelfStudyGroupDto>> Handle(
        GetClassSelfStudyGroupsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == request.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new NotFoundException($"Class '{request.ClassGroupId}' was not found.");
        }

        var groups = await dbContext.StudentSelfStudyGroups
            .AsNoTracking()
            .Where(g => g.ClassGroupId == request.ClassGroupId)
            .OrderByDescending(g => g.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (groups.Count == 0)
        {
            return [];
        }

        var groupIds = groups.Select(g => g.Id).ToList();
        var members = await (
            from m in dbContext.StudentSelfStudyGroupMembers.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on m.StudentId equals u.Id
            where groupIds.Contains(m.SelfStudyGroupId)
            orderby m.IsLeader descending, m.JoinedAt
            select new
            {
                m.SelfStudyGroupId,
                m.StudentId,
                u.FullName, // ADR-051 minor safety: FullName ONLY, never Email or Phone
                m.IsLeader,
                m.JoinedAt,
            })
            .ToListAsync(cancellationToken);

        var membersByGroup = members.ToLookup(m => m.SelfStudyGroupId);

        return groups.Select(g =>
        {
            var groupMembers = membersByGroup[g.Id]
                .Select(m => new SelfStudyGroupMemberDto(m.StudentId, m.FullName, m.IsLeader, m.JoinedAt))
                .ToList();
            var myMembership = groupMembers.FirstOrDefault(m => m.StudentId == studentId);
            var isMember = myMembership is not null;

            return new SelfStudyGroupDto(
                g.Id,
                g.ClassGroupId,
                g.Name,
                g.StudyGoal,
                isMember ? g.JoinCode : null,
                g.MaxMembers,
                isMember,
                myMembership?.IsLeader ?? false,
                groupMembers,
                g.CreatedAt);
        }).ToList();
    }
}

public sealed record CreateSelfStudyGroupCommand(
    Guid ClassGroupId,
    string Name,
    string? StudyGoal,
    int MaxMembers = 8) : IRequest<SelfStudyGroupDto>;

internal sealed class CreateSelfStudyGroupCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<CreateSelfStudyGroupCommand, SelfStudyGroupDto>
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task<SelfStudyGroupDto> Handle(
        CreateSelfStudyGroupCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == request.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You must be actively enrolled in this class to create a self-study group.");
        }

        var joinCode = GenerateJoinCode();
        var group = StudentSelfStudyGroup.Create(
            request.ClassGroupId,
            studentId,
            request.Name,
            request.StudyGoal,
            joinCode,
            request.MaxMembers);

        var now = DateTimeOffset.UtcNow;
        dbContext.StudentSelfStudyGroups.Add(group); // Assigns the id the member refers to.
        var leader = StudentSelfStudyGroupMember.Create(group.Id, studentId, isLeader: true, now);
        dbContext.StudentSelfStudyGroupMembers.Add(leader);
        await dbContext.SaveChangesAsync(cancellationToken);

        var fullName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Student";

        return new SelfStudyGroupDto(
            group.Id,
            group.ClassGroupId,
            group.Name,
            group.StudyGoal,
            group.JoinCode,
            group.MaxMembers,
            IsMember: true,
            IsLeader: true,
            [new SelfStudyGroupMemberDto(studentId, fullName, true, now)],
            group.CreatedAt);
    }

    private static string GenerateJoinCode()
    {
        Span<char> chars = stackalloc char[8];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        }

        return new string(chars);
    }
}

public sealed record JoinSelfStudyGroupByCodeCommand(string JoinCode) : IRequest<SelfStudyGroupDto>;

internal sealed class JoinSelfStudyGroupByCodeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<JoinSelfStudyGroupByCodeCommand, SelfStudyGroupDto>
{
    public async Task<SelfStudyGroupDto> Handle(
        JoinSelfStudyGroupByCodeCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var normalizedCode = (request.JoinCode ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            throw new DomainException("Join code is required.");
        }

        var studyGroup = await dbContext.StudentSelfStudyGroups
            .SingleOrDefaultAsync(g => g.JoinCode == normalizedCode, cancellationToken)
            ?? throw new NotFoundException("Self-study group code was not found.");

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == studyGroup.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You must be enrolled in this class to join its self-study group.");
        }

        var existingMembers = await dbContext.StudentSelfStudyGroupMembers
            .Where(m => m.SelfStudyGroupId == studyGroup.Id)
            .ToListAsync(cancellationToken);

        if (existingMembers.Any(m => m.StudentId == studentId))
        {
            throw new ConflictException("You are already a member of this self-study group.");
        }

        if (existingMembers.Count >= studyGroup.MaxMembers)
        {
            throw new ConflictException("This self-study group is already full.");
        }

        var member = StudentSelfStudyGroupMember.Create(studyGroup.Id, studentId, isLeader: false, DateTimeOffset.UtcNow);
        dbContext.StudentSelfStudyGroupMembers.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);

        var roster = await (
            from m in dbContext.StudentSelfStudyGroupMembers.AsNoTracking()
            join u in dbContext.Users.AsNoTracking() on m.StudentId equals u.Id
            where m.SelfStudyGroupId == studyGroup.Id
            orderby m.IsLeader descending, m.JoinedAt
            select new SelfStudyGroupMemberDto(m.StudentId, u.FullName, m.IsLeader, m.JoinedAt))
            .ToListAsync(cancellationToken);

        return new SelfStudyGroupDto(
            studyGroup.Id,
            studyGroup.ClassGroupId,
            studyGroup.Name,
            studyGroup.StudyGoal,
            studyGroup.JoinCode,
            studyGroup.MaxMembers,
            IsMember: true,
            IsLeader: false,
            roster,
            studyGroup.CreatedAt);
    }
}

public sealed record LeaveSelfStudyGroupCommand(Guid GroupId) : IRequest;

internal sealed class LeaveSelfStudyGroupCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<LeaveSelfStudyGroupCommand>
{
    public async Task Handle(LeaveSelfStudyGroupCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var membership = await dbContext.StudentSelfStudyGroupMembers
            .SingleOrDefaultAsync(
                m => m.SelfStudyGroupId == request.GroupId && m.StudentId == studentId,
                cancellationToken)
            ?? throw new NotFoundException("You are not a member of this self-study group.");

        dbContext.StudentSelfStudyGroupMembers.Remove(membership);

        var remainingCount = await dbContext.StudentSelfStudyGroupMembers
            .CountAsync(m => m.SelfStudyGroupId == request.GroupId && m.StudentId != studentId, cancellationToken);

        if (remainingCount == 0)
        {
            var group = await dbContext.StudentSelfStudyGroups
                .SingleOrDefaultAsync(g => g.Id == request.GroupId, cancellationToken);
            group?.SoftDelete(DateTimeOffset.UtcNow);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
