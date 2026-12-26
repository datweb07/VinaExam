using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

// =========================================================================
// 1. TEACHING ASSISTANTS (TA) - ADR-057 (Pro: lms.teaching_assistants)
// =========================================================================

public sealed record ClassTeachingAssistantDto(
    Guid Id,
    Guid ClassGroupId,
    Guid UserId,
    string FullName,
    string Email,
    bool CanTakeAttendance,
    bool CanGradeAssignments,
    bool CanManageMaterials,
    bool CanViewRoster,
    bool CanModerateDiscussions,
    bool CanEditGradebook,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record TaCandidateDto(Guid UserId, string FullName, string Email);

public sealed record ClassTeachingAssistantOverviewDto(
    bool HasProFeature,
    IReadOnlyList<ClassTeachingAssistantDto> Assistants,
    IReadOnlyList<TaCandidateDto> Candidates);

public sealed record GetClassTeachingAssistantsQuery(Guid ClassGroupId) : IRequest<ClassTeachingAssistantOverviewDto>;

internal sealed class GetClassTeachingAssistantsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlementService)
    : IRequestHandler<GetClassTeachingAssistantsQuery, ClassTeachingAssistantOverviewDto>
{
    public async Task<ClassTeachingAssistantOverviewDto> Handle(
        GetClassTeachingAssistantsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (!isAdmin && classGroup.TeacherId != userId)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }

        var hasPro = await entitlementService.HasFeatureAsync("lms.teaching_assistants", cancellationToken);
        if (!hasPro)
        {
            return new ClassTeachingAssistantOverviewDto(false, [], []);
        }

        var rawTas = await dbContext.ClassTeachingAssistants
            .AsNoTracking()
            .Where(t => t.ClassGroupId == request.ClassGroupId)
            .OrderByDescending(t => t.IsActive)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        var taUserIds = rawTas.Select(t => t.UserId).Distinct().ToList();
        var userMap = await dbContext.Users
            .AsNoTracking()
            .Where(u => taUserIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FullName, u.Email), cancellationToken);

        var dtos = rawTas
            .Select(t =>
            {
                var info = userMap.TryGetValue(t.UserId, out var u) ? u : (FullName: "Unknown", Email: string.Empty);
                return new ClassTeachingAssistantDto(
                    t.Id,
                    t.ClassGroupId,
                    t.UserId,
                    info.FullName,
                    info.Email,
                    t.CanTakeAttendance,
                    t.CanGradeAssignments,
                    t.CanManageMaterials,
                    t.CanViewRoster,
                    t.CanModerateDiscussions,
                    t.CanEditGradebook,
                    t.IsActive,
                    t.CreatedAt);
            })
            .ToList();

        var candidates = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Teacher && u.Id != classGroup.TeacherId && u.IsActive)
            .OrderBy(u => u.FullName)
            .Take(100)
            .Select(u => new TaCandidateDto(u.Id, u.FullName, u.Email))
            .ToListAsync(cancellationToken);

        return new ClassTeachingAssistantOverviewDto(true, dtos, candidates);
    }
}

public sealed record UpsertClassTeachingAssistantCommand(
    Guid ClassGroupId,
    Guid UserId,
    bool CanTakeAttendance = true,
    bool CanGradeAssignments = false,
    bool CanManageMaterials = true,
    bool CanViewRoster = true,
    bool CanModerateDiscussions = true,
    bool CanEditGradebook = false,
    bool IsActive = true) : IRequest<ClassTeachingAssistantDto>;

internal sealed class UpsertClassTeachingAssistantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlementService)
    : IRequestHandler<UpsertClassTeachingAssistantCommand, ClassTeachingAssistantDto>
{
    public async Task<ClassTeachingAssistantDto> Handle(
        UpsertClassTeachingAssistantCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        await entitlementService.EnsureFeatureAsync("lms.teaching_assistants", cancellationToken);

        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (!isAdmin && classGroup.TeacherId != callerId)
        {
            throw new ForbiddenException("Only the primary class teacher or an Admin can assign teaching assistants.");
        }

        if (request.UserId == classGroup.TeacherId)
        {
            throw new DomainException("The primary class teacher cannot be assigned as a teaching assistant for their own class.");
        }

        var targetUser = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.UserId && u.IsActive, cancellationToken)
            ?? throw NotFoundException.For<User>(request.UserId);

        if (targetUser.Role != UserRole.Teacher)
        {
            throw new DomainException("Only active Teacher accounts can be assigned as class Teaching Assistants.");
        }

        var existing = await dbContext.ClassTeachingAssistants
            .SingleOrDefaultAsync(
                x => x.ClassGroupId == request.ClassGroupId && x.UserId == request.UserId,
                cancellationToken);

        if (existing is null)
        {
            existing = ClassTeachingAssistant.Create(
                request.ClassGroupId,
                request.UserId,
                callerId,
                request.CanTakeAttendance,
                request.CanGradeAssignments,
                request.CanManageMaterials,
                request.CanViewRoster,
                request.CanModerateDiscussions,
                request.CanEditGradebook);
            dbContext.ClassTeachingAssistants.Add(existing);
        }
        else
        {
            existing.UpdatePermissions(
                request.CanTakeAttendance,
                request.CanGradeAssignments,
                request.CanManageMaterials,
                request.CanViewRoster,
                request.CanModerateDiscussions,
                request.CanEditGradebook,
                request.IsActive);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassTeachingAssistantDto(
            existing.Id,
            existing.ClassGroupId,
            existing.UserId,
            targetUser.FullName,
            targetUser.Email,
            existing.CanTakeAttendance,
            existing.CanGradeAssignments,
            existing.CanManageMaterials,
            existing.CanViewRoster,
            existing.CanModerateDiscussions,
            existing.CanEditGradebook,
            existing.IsActive,
            existing.CreatedAt);
    }
}

public sealed record RemoveClassTeachingAssistantCommand(Guid ClassGroupId, Guid TaRecordId) : IRequest;

internal sealed class RemoveClassTeachingAssistantCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<RemoveClassTeachingAssistantCommand>
{
    public async Task Handle(RemoveClassTeachingAssistantCommand request, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (!isAdmin && classGroup.TeacherId != callerId)
        {
            throw new ForbiddenException("Only the primary class teacher or an Admin can remove teaching assistants.");
        }

        var record = await dbContext.ClassTeachingAssistants
            .SingleOrDefaultAsync(x => x.Id == request.TaRecordId && x.ClassGroupId == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassTeachingAssistant>(request.TaRecordId);

        dbContext.ClassTeachingAssistants.Remove(record);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// =========================================================================
// 2. ONLINE MEETING (ZOOM / MEET) + TRACKED JOIN-LINK - ADR-058 (Free)
// =========================================================================

public sealed record SessionOnlineMeetingDto(
    Guid SessionId,
    string? OnlineMeetingUrl,
    string? OnlineMeetingProvider,
    bool AutoAttendanceOnJoin,
    int JoinWindowMinutesBefore);

public sealed record ConfigureSessionOnlineMeetingCommand(
    Guid SessionId,
    string? OnlineMeetingUrl,
    string? OnlineMeetingProvider,
    bool AutoAttendanceOnJoin = true,
    int JoinWindowMinutesBefore = 15) : IRequest<SessionOnlineMeetingDto>;

internal sealed class ConfigureSessionOnlineMeetingCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<ConfigureSessionOnlineMeetingCommand, SessionOnlineMeetingDto>
{
    public async Task<SessionOnlineMeetingDto> Handle(
        ConfigureSessionOnlineMeetingCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var session = await dbContext.ClassSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            session.ClassGroupId,
            ClassTaCapability.TakeAttendance,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to configure this session's online meeting link.");
        }

        if (!string.IsNullOrWhiteSpace(request.OnlineMeetingUrl))
        {
            var trimmed = request.OnlineMeetingUrl.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                throw new DomainException("Online meeting URL must be a valid http:// or https:// link.");
            }
        }

        session.ConfigureOnlineMeeting(
            request.OnlineMeetingUrl,
            request.OnlineMeetingProvider,
            request.AutoAttendanceOnJoin,
            request.JoinWindowMinutesBefore);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new SessionOnlineMeetingDto(
            session.Id,
            session.OnlineMeetingUrl,
            session.OnlineMeetingProvider,
            session.AutoAttendanceOnJoin,
            session.JoinWindowMinutesBefore);
    }
}

public sealed record StudentOnlineJoinResultDto(
    Guid SessionId,
    string OnlineMeetingUrl,
    string? Provider,
    string AttendanceStatus,
    bool AutoMarkedNow);

public sealed record StudentJoinOnlineSessionCommand(Guid SessionId) : IRequest<StudentOnlineJoinResultDto>;

internal sealed class StudentJoinOnlineSessionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<StudentJoinOnlineSessionCommand, StudentOnlineJoinResultDto>
{
    public async Task<StudentOnlineJoinResultDto> Handle(
        StudentJoinOnlineSessionCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var now = timeProvider.GetUtcNow();

        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        if (session.Status == ClassSessionStatus.Cancelled)
        {
            throw new DomainException("This session has been cancelled.");
        }

        if (string.IsNullOrWhiteSpace(session.OnlineMeetingUrl))
        {
            throw new DomainException("This session does not have an online meeting link configured.");
        }

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == session.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You are not actively enrolled in this class.");
        }

        var earliestJoin = session.StartsAt.AddMinutes(-session.JoinWindowMinutesBefore);
        var inWindow = now >= earliestJoin && now <= session.EndsAt;

        var existing = await dbContext.AttendanceRecords
            .SingleOrDefaultAsync(
                a => a.ClassSessionId == session.Id && a.StudentId == studentId,
                cancellationToken);

        var autoMarked = false;
        var statusLabel = existing?.Status.ToString() ?? "NotMarked";

        if (session.AutoAttendanceOnJoin && inWindow && existing is null)
        {
            var status = now <= session.StartsAt.AddMinutes(15)
                ? AttendanceStatus.Present
                : AttendanceStatus.Late;

            var note = $"Auto check-in via {session.OnlineMeetingProvider ?? "Online"} link at {now:HH:mm} UTC";
            var record = AttendanceRecord.Create(session.Id, studentId, status, note);
            dbContext.AttendanceRecords.Add(record);
            await dbContext.SaveChangesAsync(cancellationToken);

            autoMarked = true;
            statusLabel = status.ToString();
        }

        return new StudentOnlineJoinResultDto(
            session.Id,
            session.OnlineMeetingUrl,
            session.OnlineMeetingProvider,
            statusLabel,
            autoMarked);
    }
}

// =========================================================================
// 3. DYNAMIC SIGNED QR ATTENDANCE - ADR-059 (Free)
// =========================================================================

public static class QrAttendanceTokenHelper
{
    public static string GenerateSalt()
    {
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string GenerateToken(Guid tenantId, Guid sessionId, DateTimeOffset expiresAtUtc, string salt)
    {
        var payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{tenantId:N}|{sessionId:N}|{expiresAtUtc.ToUnixTimeSeconds()}");
        var payloadB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(payload));
        var sigB64 = ComputeSignature(payloadB64, salt);
        return $"{payloadB64}.{sigB64}";
    }

    public static bool TryParsePayload(
        string token,
        out Guid tenantId,
        out Guid sessionId,
        out DateTimeOffset expiresAtUtc,
        out string payloadB64,
        out string sigB64)
    {
        tenantId = Guid.Empty;
        sessionId = Guid.Empty;
        expiresAtUtc = default;
        payloadB64 = string.Empty;
        sigB64 = string.Empty;

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parts = token.Trim().Split('.', 2);
        if (parts.Length != 2)
        {
            return false;
        }

        payloadB64 = parts[0];
        sigB64 = parts[1];

        try
        {
            var raw = Encoding.UTF8.GetString(Base64UrlDecode(payloadB64));
            var fields = raw.Split('|');
            if (fields.Length != 3)
            {
                return false;
            }

            if (!Guid.TryParseExact(fields[0], "N", out tenantId)
                || !Guid.TryParseExact(fields[1], "N", out sessionId)
                || !long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix))
            {
                return false;
            }

            expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expUnix);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool VerifySignature(string payloadB64, string providedSigB64, string salt)
    {
        if (string.IsNullOrWhiteSpace(salt))
        {
            return false;
        }

        var expected = ComputeSignature(payloadB64, salt);
        var a = Encoding.UTF8.GetBytes(expected);
        var b = Encoding.UTF8.GetBytes(providedSigB64);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static string ComputeSignature(string payloadB64, string salt)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(salt));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            _ => padded,
        };
        return Convert.FromBase64String(padded);
    }
}

public sealed record SessionQrTokenDto(
    Guid SessionId,
    string Token,
    DateTimeOffset ExpiresAtUtc,
    int TtlSeconds);

public sealed record GenerateSessionQrTokenCommand(
    Guid SessionId,
    int TtlSeconds = 90,
    bool RotateSalt = false) : IRequest<SessionQrTokenDto>;

internal sealed class GenerateSessionQrTokenCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider)
    : IRequestHandler<GenerateSessionQrTokenCommand, SessionQrTokenDto>
{
    public async Task<SessionQrTokenDto> Handle(
        GenerateSessionQrTokenCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;
        var tenantId = tenantContext.GetRequiredTenantId();

        var session = await dbContext.ClassSessions
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            session.ClassGroupId,
            ClassTaCapability.TakeAttendance,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to generate a QR check-in code for this session.");
        }

        if (request.RotateSalt || string.IsNullOrWhiteSpace(session.QrRotationSalt))
        {
            session.RotateQrSalt(QrAttendanceTokenHelper.GenerateSalt());
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var ttl = Math.Clamp(request.TtlSeconds, 30, 300);
        var expiresAt = timeProvider.GetUtcNow().AddSeconds(ttl);
        var token = QrAttendanceTokenHelper.GenerateToken(tenantId, session.Id, expiresAt, session.QrRotationSalt!);

        return new SessionQrTokenDto(session.Id, token, expiresAt, ttl);
    }
}

public sealed record StudentQrCheckInResultDto(
    Guid SessionId,
    string ClassName,
    string AttendanceStatus,
    bool AlreadyMarked);

public sealed record StudentQrCheckInCommand(string Token) : IRequest<StudentQrCheckInResultDto>;

internal sealed class StudentQrCheckInCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider)
    : IRequestHandler<StudentQrCheckInCommand, StudentQrCheckInResultDto>
{
    public async Task<StudentQrCheckInResultDto> Handle(
        StudentQrCheckInCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var tenantId = tenantContext.GetRequiredTenantId();
        var now = timeProvider.GetUtcNow();

        if (!QrAttendanceTokenHelper.TryParsePayload(
                request.Token,
                out var tokenTenantId,
                out var sessionId,
                out var expiresAt,
                out var payloadB64,
                out var sigB64))
        {
            throw new DomainException("Invalid QR attendance code.");
        }

        if (tokenTenantId != tenantId)
        {
            throw new ForbiddenException("This QR code belongs to a different organization.");
        }

        if (now > expiresAt)
        {
            throw new DomainException("This QR attendance code has expired. Please scan the latest code on screen.");
        }

        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == sessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(sessionId);

        if (string.IsNullOrWhiteSpace(session.QrRotationSalt)
            || !QrAttendanceTokenHelper.VerifySignature(payloadB64, sigB64, session.QrRotationSalt))
        {
            throw new DomainException("QR attendance signature is invalid or has been revoked.");
        }

        var isEnrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(
                e => e.ClassGroupId == session.ClassGroupId
                    && e.StudentId == studentId
                    && e.Status == EnrollmentStatus.Active,
                cancellationToken);
        if (!isEnrolled)
        {
            throw new ForbiddenException("You are not enrolled in this class.");
        }

        var existing = await dbContext.AttendanceRecords
            .SingleOrDefaultAsync(
                a => a.ClassSessionId == session.Id && a.StudentId == studentId,
                cancellationToken);

        if (existing is not null)
        {
            return new StudentQrCheckInResultDto(
                session.Id,
                session.ClassGroup.Name,
                existing.Status.ToString(),
                AlreadyMarked: true);
        }

        var status = now <= session.StartsAt.AddMinutes(15)
            ? AttendanceStatus.Present
            : AttendanceStatus.Late;

        var record = AttendanceRecord.Create(session.Id, studentId, status, $"QR check-in at {now:HH:mm} UTC");
        dbContext.AttendanceRecords.Add(record);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new StudentQrCheckInResultDto(
            session.Id,
            session.ClassGroup.Name,
            status.ToString(),
            AlreadyMarked: false);
    }
}

// =========================================================================
// 4. PARENT-TEACHER CONFERENCE BOOKING - ADR-061 (Free)
// =========================================================================

public sealed record ConferenceSlotDto(
    Guid Id,
    Guid TeacherId,
    string TeacherName,
    Guid? ClassGroupId,
    string? ClassName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? LocationOrMeetingUrl,
    string? Notes,
    string Status,
    Guid? BookedByParentUserId,
    string? ParentName,
    Guid? StudentId,
    string? StudentName,
    DateTimeOffset? BookedAt,
    string? ParentNote,
    string? TeacherSummary);

public sealed record GetTeacherConferenceSlotsQuery(Guid? ClassGroupId = null) : IRequest<IReadOnlyList<ConferenceSlotDto>>;

internal sealed class GetTeacherConferenceSlotsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetTeacherConferenceSlotsQuery, IReadOnlyList<ConferenceSlotDto>>
{
    public async Task<IReadOnlyList<ConferenceSlotDto>> Handle(
        GetTeacherConferenceSlotsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var query = dbContext.ConferenceSlots.AsNoTracking();
        if (!isAdmin)
        {
            query = query.Where(s => s.TeacherId == userId);
        }

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(s => s.ClassGroupId == request.ClassGroupId.Value);
        }

        var slots = await query
            .OrderBy(s => s.StartsAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return await MapConferenceSlotsAsync(dbContext, slots, cancellationToken);
    }

    internal static async Task<IReadOnlyList<ConferenceSlotDto>> MapConferenceSlotsAsync(
        IAppDbContext dbContext,
        IReadOnlyList<ConferenceSlot> slots,
        CancellationToken cancellationToken)
    {
        if (slots.Count == 0)
        {
            return [];
        }

        var userIds = slots
            .SelectMany(s => new Guid?[] { s.TeacherId, s.BookedByParentUserId, s.StudentId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var classIds = slots
            .Where(s => s.ClassGroupId.HasValue)
            .Select(s => s.ClassGroupId!.Value)
            .Distinct()
            .ToList();

        var userNames = await dbContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var classNames = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => $"{c.Code} - {c.Name}", cancellationToken);

        return slots
            .Select(s => new ConferenceSlotDto(
                s.Id,
                s.TeacherId,
                userNames.GetValueOrDefault(s.TeacherId, "Teacher"),
                s.ClassGroupId,
                s.ClassGroupId.HasValue ? classNames.GetValueOrDefault(s.ClassGroupId.Value) : null,
                s.StartsAt,
                s.EndsAt,
                s.LocationOrMeetingUrl,
                s.Notes,
                s.Status.ToString(),
                s.BookedByParentUserId,
                s.BookedByParentUserId.HasValue ? userNames.GetValueOrDefault(s.BookedByParentUserId.Value) : null,
                s.StudentId,
                s.StudentId.HasValue ? userNames.GetValueOrDefault(s.StudentId.Value) : null,
                s.BookedAt,
                s.ParentNote,
                s.TeacherSummary))
            .ToList();
    }
}

public sealed record CreateConferenceSlotCommand(
    Guid? ClassGroupId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? LocationOrMeetingUrl = null,
    string? Notes = null) : IRequest<ConferenceSlotDto>;

internal sealed class CreateConferenceSlotCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<CreateConferenceSlotCommand, ConferenceSlotDto>
{
    public async Task<ConferenceSlotDto> Handle(
        CreateConferenceSlotCommand request,
        CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        if (request.ClassGroupId.HasValue && !isAdmin)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId.Value, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }

        var startUtc = request.StartsAt.ToUniversalTime();
        var endUtc = request.EndsAt.ToUniversalTime();

        var hasOverlap = await dbContext.ConferenceSlots
            .AsNoTracking()
            .AnyAsync(
                s => s.TeacherId == teacherId
                    && s.Status != ConferenceSlotStatus.Cancelled
                    && s.StartsAt < endUtc
                    && s.EndsAt > startUtc,
                cancellationToken);
        if (hasOverlap)
        {
            throw new DomainException("This conference slot overlaps with another active slot on your calendar.");
        }

        var slot = ConferenceSlot.Create(
            teacherId,
            startUtc,
            endUtc,
            request.ClassGroupId,
            request.LocationOrMeetingUrl,
            request.Notes);

        dbContext.ConferenceSlots.Add(slot);
        await dbContext.SaveChangesAsync(cancellationToken);

        var mapped = await GetTeacherConferenceSlotsQueryHandler.MapConferenceSlotsAsync(dbContext, [slot], cancellationToken);
        return mapped[0];
    }
}

public sealed record UpdateConferenceSlotCommand(
    Guid SlotId,
    string Action,
    string? SummaryOrReason = null) : IRequest<ConferenceSlotDto>;

internal sealed class UpdateConferenceSlotCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<UpdateConferenceSlotCommand, ConferenceSlotDto>
{
    public async Task<ConferenceSlotDto> Handle(
        UpdateConferenceSlotCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var slot = await dbContext.ConferenceSlots
            .SingleOrDefaultAsync(s => s.Id == request.SlotId, cancellationToken)
            ?? throw NotFoundException.For<ConferenceSlot>(request.SlotId);

        if (!isAdmin && slot.TeacherId != callerId)
        {
            throw new ForbiddenException("You can only manage your own conference slots.");
        }

        if (string.Equals(request.Action, "Complete", StringComparison.OrdinalIgnoreCase))
        {
            slot.Complete(request.SummaryOrReason);
        }
        else if (string.Equals(request.Action, "Cancel", StringComparison.OrdinalIgnoreCase))
        {
            var bookedParentId = slot.BookedByParentUserId;
            slot.Cancel(request.SummaryOrReason);
            if (bookedParentId.HasValue)
            {
                dbContext.Notifications.Add(Notification.Create(
                    bookedParentId.Value,
                    NotificationType.System,
                    "Lịch họp phụ huynh đã bị hủy",
                    $"Khung giờ họp ngày {slot.StartsAt:dd/MM HH:mm} đã bị giáo viên hủy. {request.SummaryOrReason ?? string.Empty}".Trim(),
                    DateTimeOffset.UtcNow,
                    "/parent"));
            }
        }
        else
        {
            throw new DomainException("Supported actions are 'Complete' and 'Cancel'.");
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var mapped = await GetTeacherConferenceSlotsQueryHandler.MapConferenceSlotsAsync(dbContext, [slot], cancellationToken);
        return mapped[0];
    }
}

public sealed record GetParentAvailableConferenceSlotsQuery : IRequest<IReadOnlyList<ConferenceSlotDto>>;

internal sealed class GetParentAvailableConferenceSlotsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<GetParentAvailableConferenceSlotsQuery, IReadOnlyList<ConferenceSlotDto>>
{
    public async Task<IReadOnlyList<ConferenceSlotDto>> Handle(
        GetParentAvailableConferenceSlotsQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var now = timeProvider.GetUtcNow();

        var studentIds = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => l.ParentId == parentId)
            .Select(l => l.StudentId)
            .ToListAsync(cancellationToken);

        var classIds = studentIds.Count == 0
            ? new List<Guid>()
            : await dbContext.Enrollments
                .AsNoTracking()
                .Where(e => studentIds.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active)
                .Select(e => e.ClassGroupId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var teacherIds = classIds.Count == 0
            ? new List<Guid>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .Select(c => c.TeacherId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var slots = await dbContext.ConferenceSlots
            .AsNoTracking()
            .Where(s =>
                s.BookedByParentUserId == parentId
                || (s.Status == ConferenceSlotStatus.Open
                    && s.EndsAt >= now
                    && ((s.ClassGroupId != null && classIds.Contains(s.ClassGroupId.Value))
                        || (s.ClassGroupId == null && teacherIds.Contains(s.TeacherId)))))
            .OrderBy(s => s.StartsAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        return await GetTeacherConferenceSlotsQueryHandler.MapConferenceSlotsAsync(dbContext, slots, cancellationToken);
    }
}

public sealed record BookConferenceSlotCommand(Guid SlotId, Guid StudentId, string? ParentNote = null) : IRequest<ConferenceSlotDto>;

internal sealed class BookConferenceSlotCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<BookConferenceSlotCommand, ConferenceSlotDto>
{
    public async Task<ConferenceSlotDto> Handle(
        BookConferenceSlotCommand request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var now = timeProvider.GetUtcNow();

        var isLinked = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .AnyAsync(l => l.ParentId == parentId && l.StudentId == request.StudentId, cancellationToken);
        if (!isLinked)
        {
            throw new ForbiddenException("You can only book conferences for your linked children.");
        }

        var slot = await dbContext.ConferenceSlots
            .SingleOrDefaultAsync(s => s.Id == request.SlotId, cancellationToken)
            ?? throw NotFoundException.For<ConferenceSlot>(request.SlotId);

        if (slot.ClassGroupId.HasValue)
        {
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(
                    e => e.ClassGroupId == slot.ClassGroupId.Value
                        && e.StudentId == request.StudentId
                        && e.Status == EnrollmentStatus.Active,
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("Selected student is not enrolled in the class for this conference slot.");
            }
        }

        slot.Book(parentId, request.StudentId, now, request.ParentNote);

        dbContext.Notifications.Add(Notification.Create(
            slot.TeacherId,
            NotificationType.System,
            "Có lịch họp phụ huynh mới được đặt",
            $"Phụ huynh đã đặt khung giờ họp ngày {slot.StartsAt:dd/MM HH:mm}.",
            now,
            "/teacher/advanced"));

        await dbContext.SaveChangesAsync(cancellationToken);
        var mapped = await GetTeacherConferenceSlotsQueryHandler.MapConferenceSlotsAsync(dbContext, [slot], cancellationToken);
        return mapped[0];
    }
}

public sealed record CancelParentConferenceBookingCommand(Guid SlotId) : IRequest<ConferenceSlotDto>;

internal sealed class CancelParentConferenceBookingCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<CancelParentConferenceBookingCommand, ConferenceSlotDto>
{
    public async Task<ConferenceSlotDto> Handle(
        CancelParentConferenceBookingCommand request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var slot = await dbContext.ConferenceSlots
            .SingleOrDefaultAsync(s => s.Id == request.SlotId, cancellationToken)
            ?? throw NotFoundException.For<ConferenceSlot>(request.SlotId);

        if (slot.BookedByParentUserId != parentId)
        {
            throw new ForbiddenException("You can only cancel your own conference booking.");
        }

        slot.ReleaseBooking();
        dbContext.Notifications.Add(Notification.Create(
            slot.TeacherId,
            NotificationType.System,
            "Phụ huynh đã hủy đặt lịch họp",
            $"Khung giờ họp ngày {slot.StartsAt:dd/MM HH:mm} đã mở lại.",
            DateTimeOffset.UtcNow,
            "/teacher/advanced"));

        await dbContext.SaveChangesAsync(cancellationToken);
        var mapped = await GetTeacherConferenceSlotsQueryHandler.MapConferenceSlotsAsync(dbContext, [slot], cancellationToken);
        return mapped[0];
    }
}

// =========================================================================
// 5. GROUP ASSIGNMENTS - ADR-062 (Free)
// =========================================================================

public sealed record StudyGroupMemberDto(Guid StudentId, string StudentName, bool IsLeader);

public sealed record ClassStudyGroupDto(
    Guid Id,
    Guid ClassGroupId,
    string Name,
    string? Description,
    IReadOnlyList<StudyGroupMemberDto> Members);

public sealed record GetClassStudyGroupsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassStudyGroupDto>>;

internal sealed class GetClassStudyGroupsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetClassStudyGroupsQuery, IReadOnlyList<ClassStudyGroupDto>>
{
    public async Task<IReadOnlyList<ClassStudyGroupDto>> Handle(
        GetClassStudyGroupsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        if (!isAdmin)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }

        var groups = await dbContext.ClassStudyGroups
            .AsNoTracking()
            .Where(g => g.ClassGroupId == request.ClassGroupId)
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);

        if (groups.Count == 0)
        {
            return [];
        }

        var groupIds = groups.Select(g => g.Id).ToList();
        var members = await dbContext.ClassStudyGroupMembers
            .AsNoTracking()
            .Where(m => groupIds.Contains(m.StudyGroupId))
            .ToListAsync(cancellationToken);

        var studentIds = members.Select(m => m.StudentId).Distinct().ToList();
        var names = await dbContext.Users
            .AsNoTracking()
            .Where(u => studentIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var membersByGroup = members.ToLookup(m => m.StudyGroupId);

        return groups
            .Select(g => new ClassStudyGroupDto(
                g.Id,
                g.ClassGroupId,
                g.Name,
                g.Description,
                membersByGroup[g.Id]
                    .Select(m => new StudyGroupMemberDto(m.StudentId, names.GetValueOrDefault(m.StudentId, "Student"), m.IsLeader))
                    .OrderByDescending(m => m.IsLeader)
                    .ThenBy(m => m.StudentName)
                    .ToList()))
            .ToList();
    }
}

public sealed record CreateClassStudyGroupCommand(
    Guid ClassGroupId,
    string Name,
    string? Description,
    IReadOnlyList<Guid> StudentIds,
    Guid? LeaderStudentId = null) : IRequest<ClassStudyGroupDto>;

internal sealed class CreateClassStudyGroupCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<CreateClassStudyGroupCommand, ClassStudyGroupDto>
{
    public async Task<ClassStudyGroupDto> Handle(
        CreateClassStudyGroupCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            request.ClassGroupId,
            ClassTaCapability.ManageMaterials,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to create study groups in this class.");
        }

        var distinctStudentIds = request.StudentIds.Distinct().ToList();
        var enrolledIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == request.ClassGroupId && distinctStudentIds.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);

        var group = ClassStudyGroup.Create(request.ClassGroupId, request.Name, callerId, request.Description);
        dbContext.ClassStudyGroups.Add(group);

        foreach (var studentId in enrolledIds)
        {
            dbContext.ClassStudyGroupMembers.Add(ClassStudyGroupMember.Create(
                group.Id,
                studentId,
                isLeader: request.LeaderStudentId == studentId));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var names = await dbContext.Users
            .AsNoTracking()
            .Where(u => enrolledIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return new ClassStudyGroupDto(
            group.Id,
            group.ClassGroupId,
            group.Name,
            group.Description,
            enrolledIds
                .Select(id => new StudyGroupMemberDto(id, names.GetValueOrDefault(id, "Student"), request.LeaderStudentId == id))
                .ToList());
    }
}

public sealed record DeleteClassStudyGroupCommand(Guid StudyGroupId) : IRequest;

internal sealed class DeleteClassStudyGroupCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<DeleteClassStudyGroupCommand>
{
    public async Task Handle(DeleteClassStudyGroupCommand request, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var group = await dbContext.ClassStudyGroups
            .SingleOrDefaultAsync(g => g.Id == request.StudyGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassStudyGroup>(request.StudyGroupId);

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            group.ClassGroupId,
            ClassTaCapability.ManageMaterials,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to delete this study group.");
        }

        var members = await dbContext.ClassStudyGroupMembers
            .Where(m => m.StudyGroupId == group.Id)
            .ToListAsync(cancellationToken);
        dbContext.ClassStudyGroupMembers.RemoveRange(members);
        dbContext.ClassStudyGroups.Remove(group);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ToggleAssignmentGroupModeCommand(Guid AssignmentId, bool IsGroupAssignment) : IRequest;

internal sealed class ToggleAssignmentGroupModeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<ToggleAssignmentGroupModeCommand>
{
    public async Task Handle(ToggleAssignmentGroupModeCommand request, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var assignment = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            assignment.ClassGroupId,
            ClassTaCapability.ManageMaterials,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to modify this assignment.");
        }

        assignment.SetGroupAssignment(request.IsGroupAssignment);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GradeGroupAssignmentResultDto(int UpdatedStudentCount, decimal AppliedScore);

public sealed record GradeGroupAssignmentCommand(
    Guid AssignmentId,
    Guid StudyGroupId,
    decimal Score,
    string? Feedback = null,
    string? Reason = null) : IRequest<GradeGroupAssignmentResultDto>;

internal sealed class GradeGroupAssignmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<GradeGroupAssignmentCommand, GradeGroupAssignmentResultDto>
{
    public async Task<GradeGroupAssignmentResultDto> Handle(
        GradeGroupAssignmentCommand request,
        CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;
        var now = timeProvider.GetUtcNow();

        var assignment = await dbContext.Assignments
            .AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        var allowed = await TeacherScopeHelper.HasClassPermissionAsync(
            dbContext,
            callerId,
            isAdmin,
            assignment.ClassGroupId,
            ClassTaCapability.GradeAssignments,
            cancellationToken);
        if (!allowed)
        {
            throw new ForbiddenException("You do not have permission to grade assignments in this class.");
        }

        await GradebookLock.EnsureOpenAsync(dbContext, assignment.ClassGroupId, cancellationToken);
        var group = await dbContext.ClassStudyGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(g => g.Id == request.StudyGroupId && g.ClassGroupId == assignment.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassStudyGroup>(request.StudyGroupId);

        var memberIds = await dbContext.ClassStudyGroupMembers
            .AsNoTracking()
            .Where(m => m.StudyGroupId == group.Id)
            .Select(m => m.StudentId)
            .ToListAsync(cancellationToken);

        if (memberIds.Count == 0)
        {
            throw new DomainException("This study group has no members.");
        }

        var existingSubs = await dbContext.AssignmentSubmissions
            .Where(s => s.AssignmentId == assignment.Id && memberIds.Contains(s.StudentId))
            .ToDictionaryAsync(s => s.StudentId, cancellationToken);

        var publishNow = assignment.GradeReleasePolicy == AssignmentGradeReleasePolicy.Immediate;
        var updatedCount = 0;

        foreach (var studentId in memberIds)
        {
            if (!existingSubs.TryGetValue(studentId, out var sub))
            {
                sub = AssignmentSubmission.Submit(
                    assignment.Id,
                    studentId,
                    assignment.DueAt,
                    allowLateSubmission: true,
                    now,
                    $"[Group: {group.Name}] Submitted via study group.",
                    fileUrl: null);
                sub.SetStudyGroup(group.Id);
                dbContext.AssignmentSubmissions.Add(sub);
            }
            else
            {
                sub.SetStudyGroup(group.Id);
            }

            var oldScore = sub.Score;
            sub.Grade(request.Score, assignment.MaxScore, request.Feedback, callerId, now, publishImmediately: publishNow);

            dbContext.GradeChangeLogs.Add(GradeChangeLog.Record(
                "AssignmentSubmission",
                sub.Id,
                studentId,
                oldScore,
                sub.Score ?? request.Score,
                assignment.MaxScore,
                callerId,
                now,
                wasPublishedAtChange: oldScore.HasValue && sub.IsGradePublished,
                reason: string.IsNullOrWhiteSpace(request.Reason) ? $"Group grade applied ({group.Name})" : request.Reason,
                classGroupId: assignment.ClassGroupId));
            updatedCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new GradeGroupAssignmentResultDto(updatedCount, request.Score);
    }
}

// =========================================================================
// 6. LEARNING OUTCOME MAPPING (CLO/LO) - ADR-062 (Pro: analytics.clo_mapping)
// =========================================================================

public sealed record LearningOutcomeMappingDto(
    Guid Id,
    Guid LearningOutcomeId,
    string TargetType,
    Guid TargetId,
    string TargetLabel,
    decimal Weight);

public sealed record LearningOutcomeSummaryDto(
    Guid Id,
    Guid CourseId,
    string Code,
    string Title,
    string? Description,
    int DisplayOrder,
    int MappedQuestionCount,
    int MappedAssignmentCount,
    decimal? AttainmentPercent,
    int SampleCount,
    IReadOnlyList<LearningOutcomeMappingDto> Mappings);

public sealed record CourseLearningOutcomesOverviewDto(
    bool HasProFeature,
    Guid CourseId,
    IReadOnlyList<LearningOutcomeSummaryDto> Outcomes);

public sealed record GetCourseLearningOutcomesQuery(Guid CourseId, Guid? ClassGroupId = null)
    : IRequest<CourseLearningOutcomesOverviewDto>;

internal sealed class GetCourseLearningOutcomesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlementService)
    : IRequestHandler<GetCourseLearningOutcomesQuery, CourseLearningOutcomesOverviewDto>
{
    public async Task<CourseLearningOutcomesOverviewDto> Handle(
        GetCourseLearningOutcomesQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("User is not authenticated.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        if (!await entitlementService.HasFeatureAsync("analytics.clo_mapping", cancellationToken))
        {
            return new CourseLearningOutcomesOverviewDto(false, request.CourseId, []);
        }

        var accessibleClassIds = isAdmin
            ? await dbContext.ClassGroups.AsNoTracking().Where(c => c.CourseId == request.CourseId).Select(c => c.Id).ToListAsync(cancellationToken)
            : await dbContext.ClassGroups.AsNoTracking()
                .Where(c => c.CourseId == request.CourseId)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

        if (!isAdmin)
        {
            var myClasses = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, userId, cancellationToken);
            accessibleClassIds = accessibleClassIds.Intersect(myClasses).ToList();
        }

        if (request.ClassGroupId.HasValue)
        {
            accessibleClassIds = accessibleClassIds.Where(id => id == request.ClassGroupId.Value).ToList();
        }

        var outcomes = await dbContext.LearningOutcomes
            .AsNoTracking()
            .Where(o => o.CourseId == request.CourseId)
            .OrderBy(o => o.DisplayOrder)
            .ThenBy(o => o.Code)
            .ToListAsync(cancellationToken);

        if (outcomes.Count == 0)
        {
            return new CourseLearningOutcomesOverviewDto(true, request.CourseId, []);
        }

        var outcomeIds = outcomes.Select(o => o.Id).ToList();
        var mappings = await dbContext.LearningOutcomeMappings
            .AsNoTracking()
            .Where(m => outcomeIds.Contains(m.LearningOutcomeId))
            .ToListAsync(cancellationToken);

        var qIds = mappings.Where(m => m.TargetType == LearningOutcomeTargetType.Question).Select(m => m.TargetId).Distinct().ToList();
        var aIds = mappings.Where(m => m.TargetType == LearningOutcomeTargetType.Assignment).Select(m => m.TargetId).Distinct().ToList();

        var qLabels = qIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Questions
                .AsNoTracking()
                .Where(q => qIds.Contains(q.Id))
                .ToDictionaryAsync(q => q.Id, q => q.Content.Length > 70 ? q.Content[..70] + "..." : q.Content, cancellationToken);

        var aMeta = aIds.Count == 0
            ? new Dictionary<Guid, (string Title, decimal MaxScore)>()
            : await dbContext.Assignments
                .AsNoTracking()
                .Where(a => aIds.Contains(a.Id))
                .ToDictionaryAsync(a => a.Id, a => (a.Title, a.MaxScore), cancellationToken);

        var qScores = qIds.Count == 0
            ? new List<(Guid QuestionId, bool IsCorrect)>()
            : (await dbContext.AttemptAnswers
                .AsNoTracking()
                .Where(ans => qIds.Contains(ans.QuestionId) && ans.IsCorrect.HasValue)
                .Select(ans => new { ans.QuestionId, IsCorrect = ans.IsCorrect!.Value })
                .ToListAsync(cancellationToken))
                .Select(x => (x.QuestionId, x.IsCorrect))
                .ToList();

        var aScores = aIds.Count == 0
            ? new List<(Guid AssignmentId, decimal Score)>()
            : (await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => aIds.Contains(s.AssignmentId) && s.Score.HasValue)
                .Select(s => new { s.AssignmentId, Score = s.Score!.Value })
                .ToListAsync(cancellationToken))
                .Select(x => (x.AssignmentId, x.Score))
                .ToList();

        var mappingsByOutcome = mappings.ToLookup(m => m.LearningOutcomeId);
        var qScoreLookup = qScores.ToLookup(x => x.QuestionId);
        var aScoreLookup = aScores.ToLookup(x => x.AssignmentId);

        var result = new List<LearningOutcomeSummaryDto>(outcomes.Count);
        foreach (var outcome in outcomes)
        {
            var oMappings = mappingsByOutcome[outcome.Id].ToList();
            decimal weightedSum = 0m;
            decimal totalWeight = 0m;
            int samples = 0;

            var mappingDtos = new List<LearningOutcomeMappingDto>(oMappings.Count);
            foreach (var m in oMappings)
            {
                if (m.TargetType == LearningOutcomeTargetType.Question)
                {
                    var label = qLabels.GetValueOrDefault(m.TargetId, "Question");
                    mappingDtos.Add(new LearningOutcomeMappingDto(m.Id, m.LearningOutcomeId, m.TargetType.ToString(), m.TargetId, label, m.Weight));
                    var list = qScoreLookup[m.TargetId].ToList();
                    if (list.Count > 0)
                    {
                        var pct = (decimal)list.Count(x => x.IsCorrect) / list.Count * 100m;
                        weightedSum += pct * m.Weight;
                        totalWeight += m.Weight;
                        samples += list.Count;
                    }
                }
                else
                {
                    var info = aMeta.TryGetValue(m.TargetId, out var a) ? a : (Title: "Assignment", MaxScore: 10m);
                    mappingDtos.Add(new LearningOutcomeMappingDto(m.Id, m.LearningOutcomeId, m.TargetType.ToString(), m.TargetId, info.Title, m.Weight));
                    var list = aScoreLookup[m.TargetId].ToList();
                    if (list.Count > 0 && info.MaxScore > 0m)
                    {
                        var avgPct = list.Average(x => x.Score / info.MaxScore * 100m);
                        weightedSum += avgPct * m.Weight;
                        totalWeight += m.Weight;
                        samples += list.Count;
                    }
                }
            }

            decimal? attainment = totalWeight > 0m ? Math.Round(weightedSum / totalWeight, 1) : null;
            result.Add(new LearningOutcomeSummaryDto(
                outcome.Id,
                outcome.CourseId,
                outcome.Code,
                outcome.Title,
                outcome.Description,
                outcome.DisplayOrder,
                oMappings.Count(m => m.TargetType == LearningOutcomeTargetType.Question),
                oMappings.Count(m => m.TargetType == LearningOutcomeTargetType.Assignment),
                attainment,
                samples,
                mappingDtos));
        }

        return new CourseLearningOutcomesOverviewDto(true, request.CourseId, result);
    }
}

public sealed record CreateLearningOutcomeCommand(
    Guid CourseId,
    string Code,
    string Title,
    string? Description = null,
    int DisplayOrder = 0) : IRequest<LearningOutcomeSummaryDto>;

internal sealed class CreateLearningOutcomeCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService)
    : IRequestHandler<CreateLearningOutcomeCommand, LearningOutcomeSummaryDto>
{
    public async Task<LearningOutcomeSummaryDto> Handle(
        CreateLearningOutcomeCommand request,
        CancellationToken cancellationToken)
    {
        await entitlementService.EnsureFeatureAsync("analytics.clo_mapping", cancellationToken);

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var exists = await dbContext.LearningOutcomes
            .AsNoTracking()
            .AnyAsync(o => o.CourseId == request.CourseId && o.Code == normalizedCode, cancellationToken);
        if (exists)
        {
            throw new DomainException($"Learning outcome code '{normalizedCode}' already exists in this course.");
        }

        var outcome = LearningOutcome.Create(request.CourseId, request.Code, request.Title, request.Description, request.DisplayOrder);
        dbContext.LearningOutcomes.Add(outcome);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new LearningOutcomeSummaryDto(outcome.Id, outcome.CourseId, outcome.Code, outcome.Title, outcome.Description, outcome.DisplayOrder, 0, 0, null, 0, []);
    }
}

public sealed record DeleteLearningOutcomeCommand(Guid LearningOutcomeId) : IRequest;

internal sealed class DeleteLearningOutcomeCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService)
    : IRequestHandler<DeleteLearningOutcomeCommand>
{
    public async Task Handle(DeleteLearningOutcomeCommand request, CancellationToken cancellationToken)
    {
        await entitlementService.EnsureFeatureAsync("analytics.clo_mapping", cancellationToken);

        var outcome = await dbContext.LearningOutcomes
            .SingleOrDefaultAsync(o => o.Id == request.LearningOutcomeId, cancellationToken)
            ?? throw NotFoundException.For<LearningOutcome>(request.LearningOutcomeId);

        var mappings = await dbContext.LearningOutcomeMappings
            .Where(m => m.LearningOutcomeId == outcome.Id)
            .ToListAsync(cancellationToken);
        dbContext.LearningOutcomeMappings.RemoveRange(mappings);
        dbContext.LearningOutcomes.Remove(outcome);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record MapLearningOutcomeCommand(
    Guid LearningOutcomeId,
    LearningOutcomeTargetType TargetType,
    Guid TargetId,
    decimal Weight = 1.0m) : IRequest<LearningOutcomeMappingDto>;

internal sealed class MapLearningOutcomeCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService)
    : IRequestHandler<MapLearningOutcomeCommand, LearningOutcomeMappingDto>
{
    public async Task<LearningOutcomeMappingDto> Handle(
        MapLearningOutcomeCommand request,
        CancellationToken cancellationToken)
    {
        await entitlementService.EnsureFeatureAsync("analytics.clo_mapping", cancellationToken);

        _ = await dbContext.LearningOutcomes
            .AsNoTracking()
            .SingleOrDefaultAsync(o => o.Id == request.LearningOutcomeId, cancellationToken)
            ?? throw NotFoundException.For<LearningOutcome>(request.LearningOutcomeId);

        var existing = await dbContext.LearningOutcomeMappings
            .SingleOrDefaultAsync(
                m => m.LearningOutcomeId == request.LearningOutcomeId
                    && m.TargetType == request.TargetType
                    && m.TargetId == request.TargetId,
                cancellationToken);

        if (existing is null)
        {
            existing = LearningOutcomeMapping.Create(request.LearningOutcomeId, request.TargetType, request.TargetId, request.Weight);
            dbContext.LearningOutcomeMappings.Add(existing);
        }
        else
        {
            existing.UpdateWeight(request.Weight);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new LearningOutcomeMappingDto(existing.Id, existing.LearningOutcomeId, existing.TargetType.ToString(), existing.TargetId, existing.TargetType.ToString(), existing.Weight);
    }
}

public sealed record UnmapLearningOutcomeCommand(Guid MappingId) : IRequest;

internal sealed class UnmapLearningOutcomeCommandHandler(
    IAppDbContext dbContext,
    IEntitlementService entitlementService)
    : IRequestHandler<UnmapLearningOutcomeCommand>
{
    public async Task Handle(UnmapLearningOutcomeCommand request, CancellationToken cancellationToken)
    {
        await entitlementService.EnsureFeatureAsync("analytics.clo_mapping", cancellationToken);

        var mapping = await dbContext.LearningOutcomeMappings
            .SingleOrDefaultAsync(m => m.Id == request.MappingId, cancellationToken)
            ?? throw NotFoundException.For<LearningOutcomeMapping>(request.MappingId);

        dbContext.LearningOutcomeMappings.Remove(mapping);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
