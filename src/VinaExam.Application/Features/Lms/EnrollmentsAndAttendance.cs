using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Questions;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record EnrollmentDto(
    Guid Id,
    Guid ClassGroupId,
    Guid StudentId,
    string StudentName,
    EnrollmentStatus Status,
    DateTimeOffset EnrolledAt);

public sealed record EnrollStudentCommand(Guid ClassGroupId, Guid StudentId) : IRequest<EnrollmentDto>;

internal sealed class EnrollStudentCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<EnrollStudentCommand, EnrollmentDto>
{
    public async Task<EnrollmentDto> Handle(EnrollStudentCommand request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var student = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken)
            ?? throw new NotFoundException($"Student '{request.StudentId}' was not found.");

        var alreadyEnrolled = await dbContext.Enrollments.AnyAsync(
            e => e.ClassGroupId == request.ClassGroupId && e.StudentId == request.StudentId && e.Status == EnrollmentStatus.Active,
            cancellationToken);
        if (alreadyEnrolled)
        {
            throw new ConflictException("Student is already enrolled in this class.");
        }

        var activeCount = await dbContext.Enrollments.CountAsync(
            e => e.ClassGroupId == request.ClassGroupId && e.Status == EnrollmentStatus.Active,
            cancellationToken);
        if (activeCount >= classGroup.MaxStudents)
        {
            throw new DomainException($"Class '{classGroup.Name}' is full ({classGroup.MaxStudents} students max).");
        }

        // Check student schedule conflict between target class sessions and student's other active classes.
        var targetSessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.ClassGroupId == request.ClassGroupId)
            .Select(s => new { s.StartsAt, s.EndsAt })
            .ToListAsync(cancellationToken);

        if (targetSessions.Count > 0)
        {
            var minStart = targetSessions.Min(s => s.StartsAt);
            var maxEnd = targetSessions.Max(s => s.EndsAt);

            var existingStudentSessions = await (
                from e in dbContext.Enrollments.AsNoTracking()
                join s in dbContext.ClassSessions.AsNoTracking() on e.ClassGroupId equals s.ClassGroupId
                where e.StudentId == request.StudentId
                    && e.Status == EnrollmentStatus.Active
                    && e.ClassGroupId != request.ClassGroupId
                    && s.StartsAt < maxEnd
                    && s.EndsAt > minStart
                select new { s.StartsAt, s.EndsAt, ClassName = s.ClassGroup.Name })
                .ToListAsync(cancellationToken);

            var conflicts = ScheduleConflictDetector.FindStudentConflicts(
                request.StudentId,
                targetSessions.Select(s => (new TimeInterval(s.StartsAt, s.EndsAt), classGroup.Name)).ToList(),
                existingStudentSessions.Select(s => (new TimeInterval(s.StartsAt, s.EndsAt), s.ClassName)).ToList());

            if (conflicts.Count > 0)
            {
                var first = conflicts[0];
                throw new ConflictException(
                    $"Student schedule conflict with class '{first.ExistingLabel}' " +
                    $"({first.ExistingInterval.StartsAt.ToString("u", CultureInfo.InvariantCulture)} - " +
                    $"{first.ExistingInterval.EndsAt.ToString("u", CultureInfo.InvariantCulture)}).");
            }
        }

        var enrollment = Enrollment.Create(request.ClassGroupId, request.StudentId, timeProvider.GetUtcNow());
        dbContext.Enrollments.Add(enrollment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new EnrollmentDto(
            enrollment.Id,
            enrollment.ClassGroupId,
            enrollment.StudentId,
            student.FullName,
            enrollment.Status,
            enrollment.EnrolledAt);
    }
}

public sealed record AttendanceItemInput(Guid StudentId, AttendanceStatus Status, string? Note);

public sealed record AttendanceRecordDto(
    Guid Id,
    Guid ClassSessionId,
    Guid StudentId,
    string StudentName,
    AttendanceStatus Status,
    string? Note,
    string? LateEditReason = null);

public sealed record RecordAttendanceCommand(
    Guid ClassSessionId,
    IReadOnlyList<AttendanceItemInput> Entries,
    string? LateEditReason = null) : IRequest<IReadOnlyList<AttendanceRecordDto>>;

internal sealed class RecordAttendanceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<RecordAttendanceCommand, IReadOnlyList<AttendanceRecordDto>>
{
    public async Task<IReadOnlyList<AttendanceRecordDto>> Handle(
        RecordAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canMark = session.TeacherId == teacherId
                || session.SubstituteTeacherId == teacherId
                || session.ClassGroup.TeacherId == teacherId;
            if (!canMark)
            {
                throw new ForbiddenException("You can only record attendance for sessions assigned to you.");
            }
        }

        var now = timeProvider.GetUtcNow();
        var tenantPolicy = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == session.TenantId)
            .Select(t => new { t.AttendanceEditWindowDays, t.NotifyParentsOnAbsence })
            .SingleOrDefaultAsync(cancellationToken);

        var windowDays = tenantPolicy?.AttendanceEditWindowDays ?? 7;
        var notifyParents = tenantPolicy?.NotifyParentsOnAbsence ?? true;
        var isEditLocked = session.IsAttendanceEditLocked(now, windowDays);

        if (currentUser.Role == UserRole.Teacher && isEditLocked && string.IsNullOrWhiteSpace(request.LateEditReason))
        {
            throw new DomainException(
                $"Attendance edit window ({windowDays} days) has expired. Provide a late-edit reason or ask an Admin to unlock this session.",
                ErrorCodes.AttendanceEditLocked);
        }

        var existingByStudent = await dbContext.AttendanceRecords
            .Where(a => a.ClassSessionId == request.ClassSessionId)
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);

        var newlyAbsentStudentIds = new List<Guid>();
        var effectiveLateReason = isEditLocked ? request.LateEditReason : null;

        foreach (var entry in request.Entries)
        {
            if (existingByStudent.TryGetValue(entry.StudentId, out var existing))
            {
                var wasAbsent = existing.Status == AttendanceStatus.Absent;
                existing.Update(entry.Status, entry.Note, effectiveLateReason);
                if (!wasAbsent && entry.Status == AttendanceStatus.Absent)
                {
                    newlyAbsentStudentIds.Add(entry.StudentId);
                }
            }
            else
            {
                var created = AttendanceRecord.Create(
                    request.ClassSessionId,
                    entry.StudentId,
                    entry.Status,
                    entry.Note,
                    effectiveLateReason);
                dbContext.AttendanceRecords.Add(created);
                existingByStudent[entry.StudentId] = created;
                if (entry.Status == AttendanceStatus.Absent)
                {
                    newlyAbsentStudentIds.Add(entry.StudentId);
                }
            }
        }

        if (notifyParents && newlyAbsentStudentIds.Count > 0)
        {
            var studentNames = await dbContext.Users
                .AsNoTracking()
                .IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => newlyAbsentStudentIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

            var parentLinks = await dbContext.ParentStudentLinks
                .AsNoTracking()
                .Where(l => newlyAbsentStudentIds.Contains(l.StudentId))
                .ToListAsync(cancellationToken);

            var sessionDateLabel = session.StartsAt.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);
            foreach (var link in parentLinks)
            {
                var studentName = studentNames.GetValueOrDefault(link.StudentId, "Học viên");
                dbContext.Notifications.Add(Notification.Create(
                    link.ParentId,
                    NotificationType.System,
                    $"Thông báo vắng mặt - {session.ClassGroup.Name}",
                    $"{studentName} được ghi nhận vắng mặt buổi học ngày {sessionDateLabel}.",
                    now,
                    "/parent"));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await (
            from a in dbContext.AttendanceRecords.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
            where a.ClassSessionId == request.ClassSessionId
            orderby u.FullName
            select new AttendanceRecordDto(a.Id, a.ClassSessionId, a.StudentId, u.FullName, a.Status, a.Note, a.LateEditReason))
            .ToListAsync(cancellationToken);
    }
}

public sealed record SessionAttendanceStudentRowDto(
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    AttendanceStatus? Status,
    string? Note,
    string? LateEditReason);

public sealed record SessionAttendanceSheetDto(
    Guid ClassSessionId,
    Guid ClassGroupId,
    string ClassName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle,
    bool IsEditLocked,
    int AttendanceEditWindowDays,
    DateTimeOffset? AttendanceUnlockedUntil,
    bool NotifyParentsOnAbsence,
    IReadOnlyList<SessionAttendanceStudentRowDto> Students);

public sealed record GetSessionAttendanceQuery(Guid ClassSessionId) : IRequest<SessionAttendanceSheetDto>;

internal sealed class GetSessionAttendanceQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<GetSessionAttendanceQuery, SessionAttendanceSheetDto>
{
    public async Task<SessionAttendanceSheetDto> Handle(GetSessionAttendanceQuery request, CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .AsNoTracking()
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canView = session.TeacherId == teacherId
                || session.SubstituteTeacherId == teacherId
                || session.ClassGroup.TeacherId == teacherId;
            if (!canView)
            {
                throw new ForbiddenException("You can only view attendance for sessions assigned to you.");
            }
        }

        var tenantPolicy = await dbContext.Tenants
            .AsNoTracking()
            .Where(t => t.Id == session.TenantId)
            .Select(t => new { t.AttendanceEditWindowDays, t.NotifyParentsOnAbsence })
            .SingleOrDefaultAsync(cancellationToken);

        var windowDays = tenantPolicy?.AttendanceEditWindowDays ?? 7;
        var notifyParents = tenantPolicy?.NotifyParentsOnAbsence ?? true;
        var now = timeProvider.GetUtcNow();

        var roster = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == session.ClassGroupId && e.Status == EnrollmentStatus.Active
            orderby u.FullName
            select new { e.StudentId, u.FullName, u.Email })
            .ToListAsync(cancellationToken);

        var records = await dbContext.AttendanceRecords
            .AsNoTracking()
            .Where(a => a.ClassSessionId == session.Id)
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);

        var rows = roster.Select(r =>
        {
            records.TryGetValue(r.StudentId, out var rec);
            return new SessionAttendanceStudentRowDto(
                r.StudentId,
                r.FullName,
                r.Email,
                rec?.Status,
                rec?.Note,
                rec?.LateEditReason);
        }).ToList();

        return new SessionAttendanceSheetDto(
            session.Id,
            session.ClassGroupId,
            session.ClassGroup.Name,
            session.StartsAt,
            session.EndsAt,
            session.TopicTitle,
            session.IsAttendanceEditLocked(now, windowDays),
            windowDays,
            session.AttendanceUnlockedUntil,
            notifyParents,
            rows);
    }
}

public sealed record ClassSessionAttendanceSummaryDto(
    Guid SessionId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle,
    ClassSessionStatus SessionStatus,
    int PresentCount,
    int AbsentCount,
    int LateCount,
    int ExcusedCount,
    int MarkedCount);

public sealed record StudentAttendanceRateDto(
    Guid StudentId,
    string StudentName,
    int PresentCount,
    int LateCount,
    int ExcusedCount,
    int AbsentCount,
    int TotalMarked,
    decimal AttendanceRatePercent);

public sealed record ClassAttendanceHistoryDto(
    Guid ClassGroupId,
    string ClassName,
    IReadOnlyList<ClassSessionAttendanceSummaryDto> Sessions,
    IReadOnlyList<StudentAttendanceRateDto> StudentRates);

public sealed record GetClassAttendanceHistoryQuery(Guid ClassGroupId) : IRequest<ClassAttendanceHistoryDto>;

internal sealed class GetClassAttendanceHistoryQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetClassAttendanceHistoryQuery, ClassAttendanceHistoryDto>
{
    public async Task<ClassAttendanceHistoryDto> Handle(GetClassAttendanceHistoryQuery request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view attendance history for your own classes.");
            }
        }

        var sessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.ClassGroupId == request.ClassGroupId)
            .OrderByDescending(s => s.StartsAt)
            .Select(s => new { s.Id, s.StartsAt, s.EndsAt, s.TopicTitle, s.Status })
            .ToListAsync(cancellationToken);

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var records = sessionIds.Count == 0
            ? []
            : await dbContext.AttendanceRecords
                .AsNoTracking()
                .Where(a => sessionIds.Contains(a.ClassSessionId))
                .Select(a => new { a.ClassSessionId, a.StudentId, a.Status })
                .ToListAsync(cancellationToken);

        var roster = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals u.Id
            where e.ClassGroupId == request.ClassGroupId && e.Status == EnrollmentStatus.Active
            orderby u.FullName
            select new { e.StudentId, u.FullName })
            .ToListAsync(cancellationToken);

        var bySession = records.GroupBy(r => r.ClassSessionId).ToDictionary(g => g.Key, g => g.ToList());
        var sessionSummaries = sessions.Select(s =>
        {
            var list = bySession.GetValueOrDefault(s.Id, []);
            return new ClassSessionAttendanceSummaryDto(
                s.Id,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
                s.Status,
                list.Count(x => x.Status == AttendanceStatus.Present),
                list.Count(x => x.Status == AttendanceStatus.Absent),
                list.Count(x => x.Status == AttendanceStatus.Late),
                list.Count(x => x.Status == AttendanceStatus.Excused),
                list.Count);
        }).ToList();

        var byStudent = records.GroupBy(r => r.StudentId).ToDictionary(g => g.Key, g => g.ToList());
        var studentRates = roster.Select(st =>
        {
            var list = byStudent.GetValueOrDefault(st.StudentId, []);
            var present = list.Count(x => x.Status == AttendanceStatus.Present);
            var late = list.Count(x => x.Status == AttendanceStatus.Late);
            var excused = list.Count(x => x.Status == AttendanceStatus.Excused);
            var absent = list.Count(x => x.Status == AttendanceStatus.Absent);
            var total = list.Count;
            var rate = total == 0
                ? 100m
                : Math.Round((present + late + excused) / (decimal)total * 100m, 1, MidpointRounding.AwayFromZero);
            return new StudentAttendanceRateDto(st.StudentId, st.FullName, present, late, excused, absent, total, rate);
        }).ToList();

        return new ClassAttendanceHistoryDto(classGroup.Id, classGroup.Name, sessionSummaries, studentRates);
    }
}

public sealed record UnlockSessionAttendanceCommand(Guid ClassSessionId, int Hours = 24) : IRequest<DateTimeOffset>;

internal sealed class UnlockSessionAttendanceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UnlockSessionAttendanceCommand, DateTimeOffset>
{
    public async Task<DateTimeOffset> Handle(UnlockSessionAttendanceCommand request, CancellationToken cancellationToken)
    {
        var adminId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var session = await dbContext.ClassSessions
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        var clampedHours = Math.Clamp(request.Hours, 1, 168);
        var until = timeProvider.GetUtcNow().AddHours(clampedHours);
        session.UnlockAttendance(adminId, until);
        await dbContext.SaveChangesAsync(cancellationToken);
        return until;
    }
}

public sealed record ProgressGradeDto(
    Guid Id,
    Guid ClassGroupId,
    Guid StudentId,
    string StudentName,
    string Title,
    decimal Score,
    decimal MaxScore,
    decimal Weight,
    string? Comment,
    DateTimeOffset GradedAt,
    bool IsExempt = false,
    Guid? GradeCategoryId = null);

public sealed record RecordProgressGradeCommand(
    Guid ClassGroupId,
    Guid StudentId,
    string Title,
    decimal Score,
    decimal MaxScore,
    decimal Weight,
    string? Comment) : IRequest<ProgressGradeDto>;

internal sealed class RecordProgressGradeCommandValidator : AbstractValidator<RecordProgressGradeCommand>
{
    public RecordProgressGradeCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.MaxScore).GreaterThan(0);
        RuleFor(x => x.Score).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Weight).GreaterThan(0);
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}

internal sealed class RecordProgressGradeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RecordProgressGradeCommand, ProgressGradeDto>
{
    public async Task<ProgressGradeDto> Handle(RecordProgressGradeCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(classGroup.TeacherId, currentUser);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == request.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<User>(request.StudentId);

        var grade = ProgressGrade.Create(
            request.ClassGroupId,
            request.StudentId,
            request.Title,
            request.Score,
            request.MaxScore,
            request.Weight,
            teacherId,
            timeProvider.GetUtcNow(),
            request.Comment);
        grade.SetCategory((await GradeCategories.ByColumnAsync(dbContext, request.ClassGroupId, cancellationToken)).TryGetValue(grade.Title, out var category) ? category : null);

        dbContext.ProgressGrades.Add(grade);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ProgressGradeDto(
            grade.Id,
            grade.ClassGroupId,
            grade.StudentId,
            studentName,
            grade.Title,
            grade.Score,
            grade.MaxScore,
            grade.Weight,
            grade.Comment,
            grade.GradedAt,
            grade.IsExempt,
            grade.GradeCategoryId);
    }
}

public sealed record GetClassProgressGradesQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ProgressGradeDto>>;

internal sealed class GetClassProgressGradesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetClassProgressGradesQuery, IReadOnlyList<ProgressGradeDto>>
{
    public async Task<IReadOnlyList<ProgressGradeDto>> Handle(GetClassProgressGradesQuery request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, request.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only view grades for your own classes.");
            }
        }

        return await (
            from g in dbContext.ProgressGrades.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on g.StudentId equals u.Id
            where g.ClassGroupId == request.ClassGroupId
            orderby g.GradedAt descending, u.FullName
            select new ProgressGradeDto(
                g.Id,
                g.ClassGroupId,
                g.StudentId,
                u.FullName,
                g.Title,
                g.Score,
                g.MaxScore,
                g.Weight,
                g.Comment,
                g.GradedAt,
                g.IsExempt,
                g.GradeCategoryId))
            .ToListAsync(cancellationToken);
    }
}

public sealed record UpdateProgressGradeCommand(
    Guid ClassGroupId,
    Guid GradeId,
    string Title,
    decimal Score,
    decimal MaxScore,
    decimal Weight,
    string? Comment) : IRequest<ProgressGradeDto>;

internal sealed class UpdateProgressGradeCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<UpdateProgressGradeCommand, ProgressGradeDto>
{
    public async Task<ProgressGradeDto> Handle(UpdateProgressGradeCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(classGroup.TeacherId, currentUser);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);

        var grade = await dbContext.ProgressGrades
            .SingleOrDefaultAsync(g => g.Id == request.GradeId && g.ClassGroupId == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ProgressGrade>(request.GradeId);

        grade.Update(request.Title, request.Score, request.MaxScore, request.Weight, teacherId, timeProvider.GetUtcNow(), request.Comment);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => u.Id == grade.StudentId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        return new ProgressGradeDto(
            grade.Id,
            grade.ClassGroupId,
            grade.StudentId,
            studentName,
            grade.Title,
            grade.Score,
            grade.MaxScore,
            grade.Weight,
            grade.Comment,
            grade.GradedAt,
            grade.IsExempt,
            grade.GradeCategoryId);
    }
}

public sealed record BatchProgressGradeItemInput(
    Guid StudentId,
    string Title,
    decimal Score,
    decimal MaxScore,
    decimal Weight,
    string? Comment = null);

public sealed record BatchRecordProgressGradesCommand(
    Guid ClassGroupId,
    IReadOnlyList<BatchProgressGradeItemInput> Entries) : IRequest<IReadOnlyList<ProgressGradeDto>>;

internal sealed class BatchRecordProgressGradesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<BatchRecordProgressGradesCommand, IReadOnlyList<ProgressGradeDto>>
{
    public async Task<IReadOnlyList<ProgressGradeDto>> Handle(
        BatchRecordProgressGradesCommand request,
        CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(classGroup.TeacherId, currentUser);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);

        if (request.Entries.Count == 0)
        {
            return [];
        }

        if (request.Entries.Count > 200)
        {
            throw new DomainException("A batch grade import cannot exceed 200 rows at once.");
        }

        var enrolledIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == request.ClassGroupId && e.Status != EnrollmentStatus.Waitlisted)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);
        var enrolledSet = new HashSet<Guid>(enrolledIds);

        var now = timeProvider.GetUtcNow();
        var created = new List<ProgressGrade>(request.Entries.Count);
        foreach (var item in request.Entries)
        {
            if (!enrolledSet.Contains(item.StudentId))
            {
                throw new DomainException($"Student '{item.StudentId}' is not enrolled in this class.");
            }

            created.Add(ProgressGrade.Create(
                request.ClassGroupId,
                item.StudentId,
                item.Title,
                item.Score,
                item.MaxScore,
                item.Weight,
                teacherId,
                now,
                item.Comment));
        }

        var categories = await GradeCategories.ByColumnAsync(dbContext, request.ClassGroupId, cancellationToken);
        foreach (var grade in created)
        {
            grade.SetCategory(categories.TryGetValue(grade.Title, out var category) ? category : null);
        }

        dbContext.ProgressGrades.AddRange(created);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentIds = created.Select(g => g.StudentId).Distinct().ToList();
        var names = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => studentIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        return created.Select(g => new ProgressGradeDto(
            g.Id,
            g.ClassGroupId,
            g.StudentId,
            names.GetValueOrDefault(g.StudentId, string.Empty),
            g.Title,
            g.Score,
            g.MaxScore,
            g.Weight,
            g.Comment,
            g.GradedAt,
            g.IsExempt,
            g.GradeCategoryId)).ToList();
    }
}
