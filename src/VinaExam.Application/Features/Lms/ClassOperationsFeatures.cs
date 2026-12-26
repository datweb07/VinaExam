using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

// --- DTOs ---

public sealed record ClassEnrollmentDetailDto(
    Guid Id,
    Guid ClassGroupId,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    EnrollmentStatus Status,
    DateOnly? HoldUntil,
    string? StatusReason,
    Guid? TransferredFromClassId,
    DateTimeOffset EnrolledAt);

public sealed record GetClassEnrollmentsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassEnrollmentDetailDto>>;

internal sealed class GetClassEnrollmentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetClassEnrollmentsQuery, IReadOnlyList<ClassEnrollmentDetailDto>>
{
    public async Task<IReadOnlyList<ClassEnrollmentDetailDto>> Handle(
        GetClassEnrollmentsQuery request,
        CancellationToken cancellationToken)
    {
        var classExists = await dbContext.ClassGroups
            .AsNoTracking()
            .AnyAsync(c => c.Id == request.ClassGroupId, cancellationToken);
        if (!classExists)
        {
            throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        }

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view rosters for classes assigned to you.");
            }
        }

        return await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == request.ClassGroupId
            orderby e.Status, e.EnrolledAt descending
            select new ClassEnrollmentDetailDto(
                e.Id,
                e.ClassGroupId,
                e.StudentId,
                u.FullName,
                u.Email,
                e.Status,
                e.HoldUntil,
                e.StatusReason,
                e.TransferredFromClassId,
                e.EnrolledAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ClassSessionProgressDto(
    Guid ClassGroupId,
    string ClassName,
    ClassGroupStatus Status,
    int PlannedTotalSessions,
    int ScheduledCount,
    int CompletedCount,
    int CancelledCount,
    int RescheduledCount,
    int MakeupCount,
    int RemainingSessions);

public sealed record TenantHolidayDto(
    Guid Id,
    DateOnly Date,
    string Name,
    bool IsRecurringAnnual);

public sealed record ContactBookEntryDto(
    Guid Id,
    Guid ClassGroupId,
    Guid StudentId,
    string StudentName,
    Guid AuthorUserId,
    string AuthorName,
    ContactBookCategory Category,
    string Content,
    bool VisibleToParent,
    DateTimeOffset? ParentAcknowledgedAt,
    DateTimeOffset CreatedAt);

public sealed record StudentProfileClassDto(
    Guid EnrollmentId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    EnrollmentStatus Status,
    DateOnly? HoldUntil,
    string? StatusReason,
    DateTimeOffset EnrolledAt);

public sealed record StudentProfileAttemptDto(
    Guid AttemptId,
    Guid ExamId,
    string ExamTitle,
    decimal Score,
    decimal MaxScore,
    bool IsPassed,
    DateTimeOffset? SubmittedAt);

public sealed record StudentProfileSummaryDto(
    Guid StudentId,
    string FullName,
    string Email,
    int TotalSessionsAttended,
    int TotalSessionsRecorded,
    decimal AttendanceRatePercent,
    IReadOnlyList<StudentProfileClassDto> Enrollments,
    IReadOnlyList<StudentProfileAttemptDto> RecentAttempts,
    IReadOnlyList<ContactBookEntryDto> RecentContactBookEntries);

// --- 1. Class Lifecycle (Update / Cancel / Session Progress) ---

public sealed record UpdateClassGroupCommand(
    Guid ClassGroupId,
    string Name,
    Guid TeacherId,
    int MaxStudents,
    DateOnly StartDate,
    DateOnly? EndDate,
    ClassGroupStatus Status) : IRequest<ClassGroupDto>;

internal sealed class UpdateClassGroupCommandValidator : AbstractValidator<UpdateClassGroupCommand>
{
    public UpdateClassGroupCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TeacherId).NotEmpty();
        RuleFor(x => x.MaxStudents).InclusiveBetween(1, 200);
        RuleFor(x => x.Status).IsInEnum();
    }
}

internal sealed class UpdateClassGroupCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateClassGroupCommand, ClassGroupDto>
{
    public async Task<ClassGroupDto> Handle(UpdateClassGroupCommand request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .Include(c => c.Course)
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var teacher = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.TeacherId && u.Role == UserRole.Teacher, cancellationToken)
            ?? throw new NotFoundException($"Teacher '{request.TeacherId}' was not found.");

        classGroup.Update(request.Name, request.TeacherId, request.MaxStudents, request.StartDate, request.EndDate, request.Status);
        await dbContext.SaveChangesAsync(cancellationToken);

        var activeCount = await dbContext.Enrollments
            .CountAsync(e => e.ClassGroupId == classGroup.Id && e.Status == EnrollmentStatus.Active, cancellationToken);

        return new ClassGroupDto(
            classGroup.Id,
            classGroup.CourseId,
            classGroup.Course.Name,
            classGroup.Code,
            classGroup.Name,
            classGroup.TeacherId,
            teacher.FullName,
            classGroup.MaxStudents,
            activeCount,
            classGroup.StartDate,
            classGroup.EndDate,
            classGroup.IsActive,
            classGroup.BranchId,
            classGroup.AcademicTermId);
    }
}

public sealed record CancelClassGroupCommand(Guid ClassGroupId, string Reason) : IRequest;

internal sealed class CancelClassGroupCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<CancelClassGroupCommand>
{
    public async Task Handle(CancelClassGroupCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new DomainException("Cancellation reason is required.");
        }

        var classGroup = await dbContext.ClassGroups
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var now = timeProvider.GetUtcNow();
        classGroup.Cancel(request.Reason, now);

        // Cancel all future non-cancelled sessions for this class.
        var futureSessions = await dbContext.ClassSessions
            .Where(s => s.ClassGroupId == classGroup.Id && s.StartsAt > now && s.Status != ClassSessionStatus.Cancelled)
            .ToListAsync(cancellationToken);
        foreach (var s in futureSessions)
        {
            s.Cancel($"Class cancelled: {request.Reason.Trim()}");
        }

        // Notify active students and teacher.
        var studentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == classGroup.Id && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);

        var recipients = studentIds.Append(classGroup.TeacherId).Distinct();
        foreach (var uid in recipients)
        {
            dbContext.Notifications.Add(Notification.Create(
                uid,
                NotificationType.System,
                $"Thông báo hủy lớp: {classGroup.Name}",
                $"Lớp \"{classGroup.Name}\" đã bị hủy. Lý do: {request.Reason.Trim()}",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetClassSessionProgressQuery(Guid ClassGroupId) : IRequest<ClassSessionProgressDto>;

internal sealed class GetClassSessionProgressQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<GetClassSessionProgressQuery, ClassSessionProgressDto>
{
    public async Task<ClassSessionProgressDto> Handle(GetClassSessionProgressQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId
                ?? throw new UnauthorizedException("Authenticated student identity is required.");
            var isEnrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(
                    e => e.ClassGroupId == request.ClassGroupId
                        && e.StudentId == studentId
                        && (e.Status == EnrollmentStatus.Active
                            || e.Status == EnrollmentStatus.OnHold
                            || e.Status == EnrollmentStatus.Completed),
                    cancellationToken);
            if (!isEnrolled)
            {
                throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
            }
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var parentId = currentUser.UserId
                ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await ParentScopeHelper.CanAccessClassAsync(
                dbContext,
                parentId,
                request.ClassGroupId,
                requireScheduleConsent: true,
                includeCompleted: true,
                cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You do not have access to this class.");
            }
        }

        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId)
            .Select(c => new { c.Id, c.Name, c.Status, Planned = c.Course.TotalSessions })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var sessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.ClassGroupId == cls.Id)
            .Select(s => new { s.Status, s.IsMakeup })
            .ToListAsync(cancellationToken);

        var scheduled = sessions.Count(s => s.Status == ClassSessionStatus.Scheduled);
        var completed = sessions.Count(s => s.Status == ClassSessionStatus.Completed);
        var cancelled = sessions.Count(s => s.Status == ClassSessionStatus.Cancelled);
        var rescheduled = sessions.Count(s => s.Status == ClassSessionStatus.Rescheduled);
        var makeup = sessions.Count(s => s.IsMakeup && s.Status != ClassSessionStatus.Cancelled);
        var effectiveTaughtOrPlanned = sessions.Count(s => s.Status != ClassSessionStatus.Cancelled);

        return new ClassSessionProgressDto(
            cls.Id,
            cls.Name,
            cls.Status,
            cls.Planned,
            scheduled,
            completed,
            cancelled,
            rescheduled,
            makeup,
            Math.Max(0, cls.Planned - effectiveTaughtOrPlanned));
    }
}

// --- 2. Session Operations (Reschedule / Cancel / Substitute / Makeup) ---

public sealed record RescheduleSessionCommand(
    Guid SessionId,
    Guid ClassroomId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? Notes = null) : IRequest<ClassSessionDto>;

internal sealed class RescheduleSessionCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<RescheduleSessionCommand, ClassSessionDto>
{
    public async Task<ClassSessionDto> Handle(RescheduleSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        var classroom = await dbContext.Classrooms
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == request.ClassroomId, cancellationToken)
            ?? throw NotFoundException.For<Classroom>(request.ClassroomId);

        var newInterval = new TimeInterval(request.StartsAt.ToUniversalTime(), request.EndsAt.ToUniversalTime());

        // Check room/teacher conflicts excluding THIS session and cancelled sessions.
        var overlapping = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.Id != session.Id
                && s.Status != ClassSessionStatus.Cancelled
                && (s.ClassroomId == request.ClassroomId || s.TeacherId == session.TeacherId)
                && s.StartsAt < newInterval.EndsAt
                && s.EndsAt > newInterval.StartsAt)
            .Select(s => new { s.Id, s.ClassroomId, s.TeacherId, s.StartsAt, s.EndsAt, ClassName = s.ClassGroup.Name })
            .ToListAsync(cancellationToken);

        var proposed = new List<ScheduledSlot> { new(session.Id, request.ClassroomId, session.TeacherId, newInterval, session.ClassGroup.Name) };
        var existing = overlapping.Select(s => new ScheduledSlot(s.Id, s.ClassroomId, s.TeacherId, new TimeInterval(s.StartsAt, s.EndsAt), s.ClassName)).ToList();
        var conflicts = ScheduleConflictDetector.FindRoomAndTeacherConflicts(proposed, existing);
        if (conflicts.Count > 0)
        {
            var first = conflicts[0];
            throw new ConflictException(
                $"{first.ConflictType} schedule conflict with '{first.ExistingLabel}' ({first.ExistingInterval.StartsAt.ToString("u", CultureInfo.InvariantCulture)}).");
        }

        session.Reschedule(request.ClassroomId, request.StartsAt, request.EndsAt, request.Notes);

        var now = timeProvider.GetUtcNow();
        var studentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == session.ClassGroupId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);
        foreach (var uid in studentIds.Append(session.TeacherId).Distinct())
        {
            dbContext.Notifications.Add(Notification.Create(
                uid,
                NotificationType.System,
                $"Dời lịch buổi học: {session.ClassGroup.Name}",
                $"Buổi học đã được dời sang {session.StartsAt:dd/MM/yyyy HH:mm} UTC tại phòng {classroom.Name}.",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ClassSessionDto(
            session.Id,
            session.ClassGroupId,
            session.ClassGroup.Name,
            session.ClassroomId,
            classroom.Name,
            session.TeacherId,
            session.StartsAt,
            session.EndsAt,
            session.TopicTitle);
    }
}

public sealed record CancelSessionCommand(Guid SessionId, string Reason) : IRequest;

internal sealed class CancelSessionCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<CancelSessionCommand>
{
    public async Task Handle(CancelSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        session.Cancel(request.Reason);
        var now = timeProvider.GetUtcNow();
        var studentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == session.ClassGroupId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);
        foreach (var uid in studentIds.Append(session.TeacherId).Distinct())
        {
            dbContext.Notifications.Add(Notification.Create(
                uid,
                NotificationType.System,
                $"Hủy buổi học: {session.ClassGroup.Name}",
                $"Buổi học lúc {session.StartsAt:dd/MM/yyyy HH:mm} UTC đã bị hủy. Lý do: {request.Reason.Trim()}",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AssignSubstituteTeacherCommand(
    Guid SessionId,
    Guid SubstituteTeacherId,
    string? Notes = null) : IRequest;

internal sealed class AssignSubstituteTeacherCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<AssignSubstituteTeacherCommand>
{
    public async Task Handle(AssignSubstituteTeacherCommand request, CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.SessionId);

        var subExists = await dbContext.Users
            .AnyAsync(u => u.Id == request.SubstituteTeacherId && u.Role == UserRole.Teacher, cancellationToken);
        if (!subExists)
        {
            throw new NotFoundException($"Teacher '{request.SubstituteTeacherId}' was not found.");
        }

        var teacherBusy = await dbContext.ClassSessions
            .AsNoTracking()
            .AnyAsync(s => s.Id != session.Id
                && s.Status != ClassSessionStatus.Cancelled
                && s.TeacherId == request.SubstituteTeacherId
                && s.StartsAt < session.EndsAt
                && s.EndsAt > session.StartsAt, cancellationToken);
        if (teacherBusy)
        {
            throw new ConflictException("The substitute teacher already has another session scheduled during this time.");
        }

        var originalTeacherId = session.TeacherId;
        session.AssignSubstitute(request.SubstituteTeacherId, request.Notes);

        var now = timeProvider.GetUtcNow();
        dbContext.Notifications.Add(Notification.Create(
            request.SubstituteTeacherId,
            NotificationType.System,
            $"Phân công dạy thay: {session.ClassGroup.Name}",
            $"Bạn được phân công dạy thay buổi học lúc {session.StartsAt:dd/MM/yyyy HH:mm} UTC.",
            now));
        if (originalTeacherId != request.SubstituteTeacherId)
        {
            dbContext.Notifications.Add(Notification.Create(
                originalTeacherId,
                NotificationType.System,
                $"Đã sắp xếp giáo viên dạy thay: {session.ClassGroup.Name}",
                $"Buổi học lúc {session.StartsAt:dd/MM/yyyy HH:mm} UTC đã có giáo viên dạy thay.",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record CreateMakeupSessionCommand(
    Guid ClassGroupId,
    Guid ClassroomId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    Guid? SubstituteTeacherId = null,
    Guid? OriginalSessionId = null,
    string? TopicTitle = null,
    string? Notes = null) : IRequest<ClassSessionDto>;

internal sealed class CreateMakeupSessionCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<CreateMakeupSessionCommand, ClassSessionDto>
{
    public async Task<ClassSessionDto> Handle(CreateMakeupSessionCommand request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        var classroom = await dbContext.Classrooms
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == request.ClassroomId, cancellationToken)
            ?? throw NotFoundException.For<Classroom>(request.ClassroomId);

        var teacherId = request.SubstituteTeacherId ?? classGroup.TeacherId;
        var interval = new TimeInterval(request.StartsAt.ToUniversalTime(), request.EndsAt.ToUniversalTime());

        var overlap = await dbContext.ClassSessions
            .AsNoTracking()
            .AnyAsync(s => s.Status != ClassSessionStatus.Cancelled
                && (s.ClassroomId == request.ClassroomId || s.TeacherId == teacherId)
                && s.StartsAt < interval.EndsAt
                && s.EndsAt > interval.StartsAt, cancellationToken);
        if (overlap)
        {
            throw new ConflictException("Classroom or teacher has a scheduling conflict for the requested makeup session.");
        }

        var makeup = ClassSession.CreateMakeup(
            classGroup.Id,
            classroom.Id,
            teacherId,
            request.StartsAt,
            request.EndsAt,
            request.OriginalSessionId,
            request.TopicTitle,
            request.Notes);

        dbContext.ClassSessions.Add(makeup);

        var now = timeProvider.GetUtcNow();
        var studentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == classGroup.Id && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);
        foreach (var sid in studentIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                sid,
                NotificationType.System,
                $"Lịch học bù: {classGroup.Name}",
                $"Buổi học bù được xếp vào {makeup.StartsAt:dd/MM/yyyy HH:mm} UTC tại phòng {classroom.Name}.",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new ClassSessionDto(
            makeup.Id,
            makeup.ClassGroupId,
            classGroup.Name,
            makeup.ClassroomId,
            classroom.Name,
            makeup.TeacherId,
            makeup.StartsAt,
            makeup.EndsAt,
            makeup.TopicTitle);
    }
}

// --- 3. Tenant Holidays ---

public sealed record GetTenantHolidaysQuery : IRequest<IReadOnlyList<TenantHolidayDto>>;

internal sealed class GetTenantHolidaysQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetTenantHolidaysQuery, IReadOnlyList<TenantHolidayDto>>
{
    public async Task<IReadOnlyList<TenantHolidayDto>> Handle(GetTenantHolidaysQuery request, CancellationToken cancellationToken) =>
        await dbContext.TenantHolidays
            .AsNoTracking()
            .OrderBy(h => h.Date)
            .Select(h => new TenantHolidayDto(h.Id, h.Date, h.Name, h.IsRecurringAnnual))
            .ToListAsync(cancellationToken);
}

public sealed record CreateTenantHolidayCommand(DateOnly Date, string Name, bool IsRecurringAnnual = false) : IRequest<TenantHolidayDto>;

internal sealed class CreateTenantHolidayCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<CreateTenantHolidayCommand, TenantHolidayDto>
{
    public async Task<TenantHolidayDto> Handle(CreateTenantHolidayCommand request, CancellationToken cancellationToken)
    {
        var exists = await dbContext.TenantHolidays.AnyAsync(h => h.Date == request.Date, cancellationToken);
        if (exists)
        {
            throw new ConflictException($"A holiday on {request.Date:yyyy-MM-dd} already exists.");
        }

        var holiday = TenantHoliday.Create(request.Date, request.Name, request.IsRecurringAnnual);
        dbContext.TenantHolidays.Add(holiday);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new TenantHolidayDto(holiday.Id, holiday.Date, holiday.Name, holiday.IsRecurringAnnual);
    }
}

public sealed record DeleteTenantHolidayCommand(Guid HolidayId) : IRequest;

internal sealed class DeleteTenantHolidayCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteTenantHolidayCommand>
{
    public async Task Handle(DeleteTenantHolidayCommand request, CancellationToken cancellationToken)
    {
        var holiday = await dbContext.TenantHolidays
            .SingleOrDefaultAsync(h => h.Id == request.HolidayId, cancellationToken)
            ?? throw NotFoundException.For<TenantHoliday>(request.HolidayId);

        dbContext.TenantHolidays.Remove(holiday);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 4. Enrollment Lifecycle (Hold / Resume / Drop / Transfer) ---

public sealed record HoldEnrollmentCommand(Guid EnrollmentId, DateOnly? HoldUntil, string? Reason) : IRequest;

internal sealed class HoldEnrollmentCommandHandler(IAppDbContext dbContext) : IRequestHandler<HoldEnrollmentCommand>
{
    public async Task Handle(HoldEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var enrollment = await dbContext.Enrollments
            .SingleOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken)
            ?? throw NotFoundException.For<Enrollment>(request.EnrollmentId);

        enrollment.PutOnHold(request.HoldUntil, request.Reason);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ResumeEnrollmentCommand(Guid EnrollmentId) : IRequest;

internal sealed class ResumeEnrollmentCommandHandler(IAppDbContext dbContext) : IRequestHandler<ResumeEnrollmentCommand>
{
    public async Task Handle(ResumeEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var enrollment = await dbContext.Enrollments
            .Include(e => e.ClassGroup)
            .SingleOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken)
            ?? throw NotFoundException.For<Enrollment>(request.EnrollmentId);

        var activeCount = await dbContext.Enrollments
            .CountAsync(e => e.ClassGroupId == enrollment.ClassGroupId && e.Status == EnrollmentStatus.Active, cancellationToken);
        if (activeCount >= enrollment.ClassGroup.MaxStudents)
        {
            throw new ConflictException($"Class '{enrollment.ClassGroup.Name}' is currently at full capacity.");
        }

        enrollment.Resume();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DropEnrollmentCommand(Guid EnrollmentId, string? Reason) : IRequest;

internal sealed class DropEnrollmentCommandHandler(IAppDbContext dbContext) : IRequestHandler<DropEnrollmentCommand>
{
    public async Task Handle(DropEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var enrollment = await dbContext.Enrollments
            .SingleOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken)
            ?? throw NotFoundException.For<Enrollment>(request.EnrollmentId);

        enrollment.Drop(request.Reason);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record TransferEnrollmentCommand(
    Guid EnrollmentId,
    Guid TargetClassGroupId,
    string? Reason = null) : IRequest<EnrollmentDto>;

internal sealed class TransferEnrollmentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<TransferEnrollmentCommand, EnrollmentDto>
{
    public async Task<EnrollmentDto> Handle(TransferEnrollmentCommand request, CancellationToken cancellationToken)
    {
        var source = await dbContext.Enrollments
            .Include(e => e.ClassGroup)
            .SingleOrDefaultAsync(e => e.Id == request.EnrollmentId, cancellationToken)
            ?? throw NotFoundException.For<Enrollment>(request.EnrollmentId);

        if (source.Status != EnrollmentStatus.Active && source.Status != EnrollmentStatus.OnHold)
        {
            throw new DomainException("Only Active or OnHold enrollments can be transferred.");
        }

        if (source.ClassGroupId == request.TargetClassGroupId)
        {
            throw new DomainException("Target class must be different from the current class.");
        }

        var targetClass = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.TargetClassGroupId && c.IsActive, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.TargetClassGroupId);
        currentUser.EnsureBranch(source.ClassGroup.BranchId);
        currentUser.EnsureBranch(targetClass.BranchId);

        var targetActiveCount = await dbContext.Enrollments
            .CountAsync(e => e.ClassGroupId == targetClass.Id && e.Status == EnrollmentStatus.Active, cancellationToken);
        if (targetActiveCount >= targetClass.MaxStudents)
        {
            throw new ConflictException($"Target class '{targetClass.Name}' is full ({targetClass.MaxStudents} students).");
        }

        var alreadyInTarget = await dbContext.Enrollments
            .AnyAsync(e => e.ClassGroupId == targetClass.Id && e.StudentId == source.StudentId, cancellationToken);
        if (alreadyInTarget)
        {
            throw new ConflictException("Student already has an enrollment record in the target class.");
        }

        var now = timeProvider.GetUtcNow();
        source.Drop($"Transferred to {targetClass.Name}" + (string.IsNullOrWhiteSpace(request.Reason) ? string.Empty : $": {request.Reason.Trim()}"));
        var transferred = Enrollment.CreateTransferred(targetClass.Id, source.StudentId, source.ClassGroupId, now, request.Reason);
        dbContext.Enrollments.Add(transferred);

        var parentIds = await dbContext.ParentStudentLinks
            .AsNoTracking()
            .Where(l => l.StudentId == source.StudentId)
            .Select(l => l.ParentId)
            .ToListAsync(cancellationToken);

        foreach (var uid in parentIds.Append(source.StudentId).Distinct())
        {
            dbContext.Notifications.Add(Notification.Create(
                uid,
                NotificationType.System,
                $"Thông báo chuyển lớp: {targetClass.Name}",
                $"Học viên đã được chuyển từ lớp \"{source.ClassGroup.Name}\" sang lớp \"{targetClass.Name}\".",
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var student = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == source.StudentId)
            .Select(u => new { u.FullName, u.Email })
            .SingleAsync(cancellationToken);

        return new EnrollmentDto(
            transferred.Id,
            transferred.ClassGroupId,
            transferred.StudentId,
            student.FullName,
            transferred.Status,
            transferred.EnrolledAt);
    }
}

public sealed record MoveStudentsResultDto(int Moved);

/// <summary>
/// Moves several students to another class in one step, to merge or split classes. Everyone moves, or nobody does.
/// Grades, attendance and invoices stay with the class where they were recorded.
/// </summary>
public sealed record MoveStudentsCommand(Guid SourceClassGroupId, Guid TargetClassGroupId, IReadOnlyList<Guid> EnrollmentIds, string Reason)
    : IRequest<MoveStudentsResultDto>;

internal sealed class MoveStudentsCommandValidator : AbstractValidator<MoveStudentsCommand>
{
    public MoveStudentsCommandValidator()
    {
        RuleFor(x => x.TargetClassGroupId).NotEmpty().NotEqual(x => x.SourceClassGroupId);
        RuleFor(x => x.EnrollmentIds).NotEmpty().Must(ids => ids is null || ids.Count <= 200).WithMessage("At most 200 students can be moved at once.");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(300);
    }
}

internal sealed class MoveStudentsCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<MoveStudentsCommand, MoveStudentsResultDto>
{
    public async Task<MoveStudentsResultDto> Handle(MoveStudentsCommand request, CancellationToken cancellationToken)
    {
        var source = await dbContext.ClassGroups.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.SourceClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.SourceClassGroupId);
        var target = await dbContext.ClassGroups.AsNoTracking().SingleOrDefaultAsync(c => c.Id == request.TargetClassGroupId && c.IsActive, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.TargetClassGroupId);
        currentUser.EnsureBranch(source.BranchId);
        currentUser.EnsureBranch(target.BranchId);

        var ids = request.EnrollmentIds.Distinct().ToList();
        var moving = await dbContext.Enrollments
            .Where(e => e.ClassGroupId == source.Id && ids.Contains(e.Id)
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
            .ToListAsync(cancellationToken);
        if (moving.Count != ids.Count)
        {
            throw new DomainException("Some of the chosen students are no longer active in this class. Reload the list and try again.");
        }

        var studentIds = moving.Select(e => e.StudentId).ToList();
        var known = await dbContext.Enrollments.CountAsync(e => e.ClassGroupId == target.Id && studentIds.Contains(e.StudentId), cancellationToken);
        if (known > 0)
        {
            throw new ConflictException($"{known} of the chosen students already have a record in the target class.");
        }

        var seatsTaken = await dbContext.Enrollments.CountAsync(e => e.ClassGroupId == target.Id && e.Status == EnrollmentStatus.Active, cancellationToken);
        if (seatsTaken + moving.Count > target.MaxStudents)
        {
            throw new ConflictException($"Target class has {Math.Max(0, target.MaxStudents - seatsTaken)} free seats for {moving.Count} students.");
        }

        var now = timeProvider.GetUtcNow();
        var parents = (await dbContext.ParentStudentLinks.AsNoTracking()
            .Where(l => studentIds.Contains(l.StudentId))
            .Select(l => new { l.StudentId, l.ParentId })
            .ToListAsync(cancellationToken)).ToLookup(l => l.StudentId, l => l.ParentId);
        foreach (var enrollment in moving)
        {
            enrollment.Drop($"Transferred to {target.Name}: {request.Reason.Trim()}");
            dbContext.Enrollments.Add(Enrollment.CreateTransferred(target.Id, enrollment.StudentId, source.Id, now, request.Reason));
            foreach (var userId in parents[enrollment.StudentId].Append(enrollment.StudentId).Distinct())
            {
                dbContext.Notifications.Add(Notification.Create(
                    userId,
                    NotificationType.System,
                    $"Thông báo chuyển lớp: {target.Name}",
                    $"Học viên đã được chuyển từ lớp \"{source.Name}\" sang lớp \"{target.Name}\".",
                    now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new MoveStudentsResultDto(moving.Count);
    }
}

// --- 5. Contact Book (Sổ liên lạc) & Student 360° Profile ---

public sealed record GetContactBookEntriesQuery(Guid ClassGroupId, Guid? StudentId = null)
    : IRequest<IReadOnlyList<ContactBookEntryDto>>;

internal sealed class GetContactBookEntriesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetContactBookEntriesQuery, IReadOnlyList<ContactBookEntryDto>>
{
    public async Task<IReadOnlyList<ContactBookEntryDto>> Handle(GetContactBookEntriesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ContactBookEntries
            .AsNoTracking()
            .Where(c => c.ClassGroupId == request.ClassGroupId);

        if (currentUser.Role == UserRole.Student)
        {
            query = query.Where(c => c.StudentId == (currentUser.UserId ?? Guid.Empty));
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var linked = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => l.ParentId == (currentUser.UserId ?? Guid.Empty))
                .Select(l => l.StudentId)
                .ToListAsync(cancellationToken);
            if (request.StudentId.HasValue)
            {
                linked = linked.Where(id => id == request.StudentId.Value).ToList();
            }

            query = query.Where(c => linked.Contains(c.StudentId) && c.VisibleToParent);
        }
        else if (request.StudentId.HasValue)
        {
            query = query.Where(c => c.StudentId == request.StudentId.Value);
        }

        var items = await query.OrderByDescending(c => c.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var userIds = items.SelectMany(c => new[] { c.StudentId, c.AuthorUserId }).Distinct().ToList();
        var users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return items.Select(c => new ContactBookEntryDto(
            c.Id,
            c.ClassGroupId,
            c.StudentId,
            users.GetValueOrDefault(c.StudentId, string.Empty),
            c.AuthorUserId,
            users.GetValueOrDefault(c.AuthorUserId, string.Empty),
            c.Category,
            c.Content,
            c.VisibleToParent,
            c.ParentAcknowledgedAt,
            c.CreatedAt)).ToList();
    }
}

public sealed record CreateContactBookEntryCommand(
    Guid ClassGroupId,
    Guid StudentId,
    ContactBookCategory Category,
    string Content,
    bool VisibleToParent = true) : IRequest<ContactBookEntryDto>;

internal sealed class CreateContactBookEntryCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateContactBookEntryCommand, ContactBookEntryDto>
{
    public async Task<ContactBookEntryDto> Handle(CreateContactBookEntryCommand request, CancellationToken cancellationToken)
    {
        var authorId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher && cls.TeacherId != authorId)
        {
            throw new ForbiddenException("Only the assigned class teacher or an Admin can write contact book entries.");
        }

        var entry = ContactBookEntry.Create(cls.Id, request.StudentId, authorId, request.Category, request.Content, request.VisibleToParent);
        dbContext.ContactBookEntries.Add(entry);

        var now = timeProvider.GetUtcNow();
        var notifyIds = new HashSet<Guid> { request.StudentId };
        if (request.VisibleToParent)
        {
            var parentIds = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => l.StudentId == request.StudentId)
                .Select(l => l.ParentId)
                .ToListAsync(cancellationToken);
            foreach (var pid in parentIds)
            {
                notifyIds.Add(pid);
            }
        }

        foreach (var uid in notifyIds)
        {
            dbContext.Notifications.Add(Notification.Create(
                uid,
                NotificationType.System,
                $"Sổ liên lạc mới ({cls.Name})",
                request.Content.Trim(),
                now));
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var names = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == request.StudentId || u.Id == authorId)
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return new ContactBookEntryDto(
            entry.Id,
            entry.ClassGroupId,
            entry.StudentId,
            names.GetValueOrDefault(entry.StudentId, string.Empty),
            entry.AuthorUserId,
            names.GetValueOrDefault(entry.AuthorUserId, string.Empty),
            entry.Category,
            entry.Content,
            entry.VisibleToParent,
            entry.ParentAcknowledgedAt,
            entry.CreatedAt);
    }
}

public sealed record AcknowledgeContactBookEntryCommand(Guid EntryId) : IRequest;

internal sealed class AcknowledgeContactBookEntryCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AcknowledgeContactBookEntryCommand>
{
    public async Task Handle(AcknowledgeContactBookEntryCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entry = await dbContext.ContactBookEntries
            .SingleOrDefaultAsync(c => c.Id == request.EntryId, cancellationToken)
            ?? throw NotFoundException.For<ContactBookEntry>(request.EntryId);

        if (currentUser.Role == UserRole.Student && entry.StudentId != userId)
        {
            throw new ForbiddenException("You can only acknowledge your own contact book entries.");
        }

        if (currentUser.Role == UserRole.Parent)
        {
            var linked = await dbContext.ParentStudentLinks
                .AnyAsync(l => l.ParentId == userId && l.StudentId == entry.StudentId, cancellationToken);
            if (!linked)
            {
                throw new ForbiddenException("You are not linked to this student.");
            }

            if (!entry.VisibleToParent)
            {
                throw new ForbiddenException("This contact book entry is not visible to parents.");
            }
        }

        entry.Acknowledge(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record GetStudentProfileSummaryQuery(Guid StudentId) : IRequest<StudentProfileSummaryDto>;

internal sealed class GetStudentProfileSummaryQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetStudentProfileSummaryQuery, StudentProfileSummaryDto>
{
    public async Task<StudentProfileSummaryDto> Handle(GetStudentProfileSummaryQuery request, CancellationToken cancellationToken)
    {
        var callerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Student && callerId != request.StudentId)
        {
            throw new ForbiddenException("You can only view your own student profile.");
        }

        var shareGrades = true;
        var shareAttendance = true;
        var shareSchedule = true;
        if (currentUser.Role == UserRole.Parent)
        {
            var link = await ParentScopeHelper.RequireLinkedChildAsync(dbContext, callerId, request.StudentId, cancellationToken);
            shareGrades = link.ShareGradesConsent;
            shareAttendance = link.ShareAttendanceConsent;
            shareSchedule = link.ShareScheduleConsent;
        }

        List<Guid>? teacherClassIds = null;
        List<Guid>? teacherExamIds = null;
        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessStudentAsync(dbContext, callerId, request.StudentId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view profiles of students enrolled in your classes.");
            }

            teacherClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, callerId, cancellationToken);
            teacherExamIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, callerId, teacherClassIds, cancellationToken);
        }

        var student = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == request.StudentId)
            .Select(u => new { u.Id, u.FullName, u.Email })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<User>(request.StudentId);

        List<StudentProfileClassDto> enrollments;
        if (!shareSchedule)
        {
            enrollments = [];
        }
        else
        {
            var enrollmentsQuery = dbContext.Enrollments
                .AsNoTracking()
                .Where(e => e.StudentId == student.Id);
            if (teacherClassIds is not null)
            {
                enrollmentsQuery = enrollmentsQuery.Where(e => teacherClassIds.Contains(e.ClassGroupId));
            }

            enrollments = await enrollmentsQuery
                .OrderByDescending(e => e.EnrolledAt)
                .Select(e => new StudentProfileClassDto(
                    e.Id,
                    e.ClassGroupId,
                    e.ClassGroup.Code,
                    e.ClassGroup.Name,
                    e.Status,
                    e.HoldUntil,
                    e.StatusReason,
                    e.EnrolledAt))
                .ToListAsync(cancellationToken);
        }

        int attended = 0;
        int totalSessions = 0;
        decimal rate = 0m;
        if (shareAttendance)
        {
            var attendanceQuery = dbContext.AttendanceRecords
                .AsNoTracking()
                .Where(a => a.StudentId == student.Id);
            if (teacherClassIds is not null)
            {
                attendanceQuery = attendanceQuery.Where(a => teacherClassIds.Contains(a.ClassSession.ClassGroupId));
            }

            var attendanceStatuses = await attendanceQuery
                .Select(a => a.Status)
                .ToListAsync(cancellationToken);

            totalSessions = attendanceStatuses.Count;
            attended = attendanceStatuses.Count(s => s is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused);
            rate = totalSessions == 0 ? 100m : Math.Round(attended / (decimal)totalSessions * 100m, 1, MidpointRounding.AwayFromZero);
        }

        List<StudentProfileAttemptDto> attempts;
        if (!shareGrades)
        {
            attempts = [];
        }
        else
        {
            var now = timeProvider.GetUtcNow();
            var isNonStaff = currentUser.Role is UserRole.Student or UserRole.Parent;
            var attemptsQuery = dbContext.ExamAttempts
                .AsNoTracking()
                .Where(a => a.StudentId == student.Id && a.Status != AttemptStatus.InProgress);
            if (isNonStaff)
            {
                attemptsQuery = attemptsQuery.Where(a =>
                    a.Exam.ResultsPublishedAt != null
                    || a.Exam.ResultPolicy == ResultVisibilityPolicy.Immediate
                    || (a.Exam.ResultPolicy == ResultVisibilityPolicy.AfterExamCloses
                        && (a.Exam.EndsAt == null || a.Exam.EndsAt <= now)));
            }

            if (teacherExamIds is not null)
            {
                attemptsQuery = attemptsQuery.Where(a => teacherExamIds.Contains(a.ExamId));
            }

            attempts = await attemptsQuery
                .OrderByDescending(a => a.SubmittedAt ?? a.CreatedAt)
                .Take(20)
                .Select(a => new StudentProfileAttemptDto(
                    a.Id,
                    a.ExamId,
                    a.Exam.Title,
                    a.Score ?? 0m,
                    a.MaxScore,
                    a.IsPassed ?? false,
                    a.SubmittedAt))
                .ToListAsync(cancellationToken);
        }

        var cbQuery = dbContext.ContactBookEntries
            .AsNoTracking()
            .Where(c => c.StudentId == student.Id && (currentUser.Role != UserRole.Parent || c.VisibleToParent));
        if (teacherClassIds is not null)
        {
            cbQuery = cbQuery.Where(c => teacherClassIds.Contains(c.ClassGroupId));
        }

        var cbEntries = await cbQuery
            .OrderByDescending(c => c.CreatedAt)
            .Take(20)
            .ToListAsync(cancellationToken);

        var authorIds = cbEntries.Select(c => c.AuthorUserId).Distinct().ToList();
        var authors = authorIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().Where(u => authorIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var cbDtos = cbEntries.Select(c => new ContactBookEntryDto(
            c.Id,
            c.ClassGroupId,
            c.StudentId,
            student.FullName,
            c.AuthorUserId,
            authors.GetValueOrDefault(c.AuthorUserId, string.Empty),
            c.Category,
            c.Content,
            c.VisibleToParent,
            c.ParentAcknowledgedAt,
            c.CreatedAt)).ToList();

        return new StudentProfileSummaryDto(
            student.Id,
            student.FullName,
            student.Email,
            attended,
            totalSessions,
            rate,
            enrollments,
            attempts,
            cbDtos);
    }
}
