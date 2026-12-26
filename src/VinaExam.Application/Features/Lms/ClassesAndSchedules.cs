using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.ParentPortal;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record ClassGroupDto(
    Guid Id,
    Guid CourseId,
    string CourseName,
    string Code,
    string Name,
    Guid TeacherId,
    string TeacherName,
    int MaxStudents,
    int ActiveStudentCount,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsActive,
    Guid? BranchId = null,
    Guid? AcademicTermId = null);

public sealed record ClassSessionDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    Guid ClassroomId,
    string ClassroomName,
    Guid TeacherId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string? TopicTitle,
    string? TeacherName = null,
    ClassSessionStatus Status = ClassSessionStatus.Scheduled,
    bool IsMakeup = false,
    bool HasSubstituteTeacher = false,
    string? CancelReason = null);

public sealed record GetClassesQuery(Guid? CourseId, Guid? TeacherId, Guid? StudentId = null, Guid? AcademicTermId = null) : IRequest<IReadOnlyList<ClassGroupDto>>;

internal sealed class GetClassesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetClassesQuery, IReadOnlyList<ClassGroupDto>>
{
    public async Task<IReadOnlyList<ClassGroupDto>> Handle(GetClassesQuery request, CancellationToken cancellationToken)
    {
        var query = from c in dbContext.ClassGroups.AsNoTracking()
                    join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
                    select new { Class = c, TeacherName = t.FullName, CourseName = c.Course.Name };

        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolledClassIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(e =>
                    e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
                .Select(e => e.ClassGroupId)
                .ToListAsync(cancellationToken);

            query = query.Where(x => enrolledClassIds.Contains(x.Class.Id));
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            query = query.Where(x => accessibleClassIds.Contains(x.Class.Id));
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var parentId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await ParentScopeHelper.GetAccessibleClassIdsAsync(
                dbContext,
                parentId,
                request.StudentId,
                requireScheduleConsent: true,
                includeCompleted: false,
                cancellationToken);
            query = query.Where(x => accessibleClassIds.Contains(x.Class.Id));
        }

        if (currentUser.BranchScope is { } branches)
        {
            query = query.Where(x => branches.Contains(x.Class.BranchId!.Value));
        }

        if (request.CourseId.HasValue)
        {
            query = query.Where(x => x.Class.CourseId == request.CourseId.Value);
        }

        if (request.AcademicTermId.HasValue)
        {
            query = query.Where(x => x.Class.AcademicTermId == request.AcademicTermId.Value);
        }

        if (request.TeacherId.HasValue && currentUser.Role != UserRole.Teacher)
        {
            query = query.Where(x => x.Class.TeacherId == request.TeacherId.Value);
        }

        return await query
            .OrderByDescending(x => x.Class.StartDate)
            .Select(x => new ClassGroupDto(
                x.Class.Id,
                x.Class.CourseId,
                x.CourseName,
                x.Class.Code,
                x.Class.Name,
                x.Class.TeacherId,
                x.TeacherName,
                x.Class.MaxStudents,
                x.Class.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                x.Class.StartDate,
                x.Class.EndDate,
                x.Class.IsActive,
                x.Class.BranchId,
                x.Class.AcademicTermId))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateClassGroupCommand(
    Guid CourseId,
    string Code,
    string Name,
    Guid TeacherId,
    int MaxStudents,
    DateOnly StartDate,
    DateOnly? EndDate,
    Guid? AcademicTermId = null) : IRequest<ClassGroupDto>;

internal sealed class CreateClassGroupCommandValidator : AbstractValidator<CreateClassGroupCommand>
{
    public CreateClassGroupCommandValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TeacherId).NotEmpty();
        RuleFor(x => x.MaxStudents).InclusiveBetween(1, 200);
    }
}

internal sealed class CreateClassGroupCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<CreateClassGroupCommand, ClassGroupDto>
{
    public async Task<ClassGroupDto> Handle(CreateClassGroupCommand request, CancellationToken cancellationToken)
    {
        var course = await dbContext.Courses.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken)
            ?? throw NotFoundException.For<Course>(request.CourseId);

        var teacher = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.TeacherId && u.Role == UserRole.Teacher, cancellationToken)
            ?? throw new NotFoundException($"Teacher '{request.TeacherId}' was not found.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.ClassGroups.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(c => c.Code == normalizedCode, cancellationToken))
        {
            throw new ConflictException($"Class with code '{normalizedCode}' already exists.");
        }

        var classGroup = ClassGroup.Create(
            request.CourseId,
            request.Code,
            request.Name,
            request.TeacherId,
            request.MaxStudents,
            request.StartDate,
            request.EndDate);

        if (request.AcademicTermId is { } termId)
        {
            if (!await dbContext.AcademicTerms.AnyAsync(t => t.Id == termId, cancellationToken))
            {
                throw NotFoundException.For<AcademicTerm>(termId);
            }

            classGroup.SetAcademicTerm(termId);
        }

        dbContext.ClassGroups.Add(classGroup);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassGroupDto(
            classGroup.Id,
            classGroup.CourseId,
            course.Name,
            classGroup.Code,
            classGroup.Name,
            classGroup.TeacherId,
            teacher.FullName,
            classGroup.MaxStudents,
            0,
            classGroup.StartDate,
            classGroup.EndDate,
            classGroup.IsActive,
            classGroup.BranchId,
            classGroup.AcademicTermId);
    }
}

public sealed record ScheduleClassSessionCommand(
    Guid ClassGroupId,
    Guid ClassroomId,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    Guid? SubstituteTeacherId = null,
    string? TopicTitle = null) : IRequest<ClassSessionDto>;

internal sealed class ScheduleClassSessionCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<ScheduleClassSessionCommand, ClassSessionDto>
{
    public async Task<ClassSessionDto> Handle(ScheduleClassSessionCommand request, CancellationToken cancellationToken)
    {
        var interval = new TimeInterval(request.StartsAt, request.EndsAt);
        var created = await SessionSchedulingHelper.ScheduleIntervalsAsync(
            dbContext,
            request.ClassGroupId,
            request.ClassroomId,
            request.SubstituteTeacherId,
            [interval],
            request.TopicTitle,
            cancellationToken);
        return created[0];
    }
}

public sealed record ScheduleRecurringSessionsCommand(
    Guid ClassGroupId,
    Guid ClassroomId,
    DateOnly FirstDate,
    TimeOnly StartTime,
    int DurationMinutes,
    int UtcOffsetMinutes,
    IReadOnlyList<DayOfWeek> DaysOfWeek,
    int TotalSessions,
    Guid? SubstituteTeacherId = null,
    string? TopicTitlePrefix = null) : IRequest<IReadOnlyList<ClassSessionDto>>;

internal sealed class ScheduleRecurringSessionsCommandValidator : AbstractValidator<ScheduleRecurringSessionsCommand>
{
    public ScheduleRecurringSessionsCommandValidator()
    {
        RuleFor(x => x.ClassGroupId).NotEmpty();
        RuleFor(x => x.ClassroomId).NotEmpty();
        RuleFor(x => x.DurationMinutes).InclusiveBetween(15, 720);
        RuleFor(x => x.UtcOffsetMinutes).InclusiveBetween(-720, 840);
        RuleFor(x => x.DaysOfWeek).NotEmpty();
        RuleFor(x => x.TotalSessions).InclusiveBetween(1, 200);
    }
}

internal sealed class ScheduleRecurringSessionsCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<ScheduleRecurringSessionsCommand, IReadOnlyList<ClassSessionDto>>
{
    public async Task<IReadOnlyList<ClassSessionDto>> Handle(
        ScheduleRecurringSessionsCommand request,
        CancellationToken cancellationToken)
    {
        var holidays = await dbContext.TenantHolidays
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var offset = TimeSpan.FromMinutes(request.UtcOffsetMinutes);
        var duration = TimeSpan.FromMinutes(request.DurationMinutes);
        var allowedDays = request.DaysOfWeek.ToHashSet();

        // Generate recurring sessions while automatically skipping tenant holidays.
        var intervals = new List<TimeInterval>(request.TotalSessions);
        var cursor = request.FirstDate;
        var guardDays = 0;
        while (intervals.Count < request.TotalSessions && guardDays < 366 * 3)
        {
            if (allowedDays.Contains(cursor.DayOfWeek) && !holidays.Any(h => h.Matches(cursor)))
            {
                var localStart = new DateTimeOffset(cursor.ToDateTime(request.StartTime), offset);
                intervals.Add(new TimeInterval(localStart.ToUniversalTime(), localStart.Add(duration).ToUniversalTime()));
            }

            cursor = cursor.AddDays(1);
            guardDays++;
        }

        if (intervals.Count < request.TotalSessions)
        {
            throw new DomainException("Unable to generate the requested number of non-holiday recurring sessions.");
        }

        return await SessionSchedulingHelper.ScheduleIntervalsAsync(
            dbContext,
            request.ClassGroupId,
            request.ClassroomId,
            request.SubstituteTeacherId,
            intervals,
            request.TopicTitlePrefix,
            cancellationToken);
    }
}

public sealed record GetClassSessionsQuery(
    Guid? ClassGroupId,
    Guid? ClassroomId,
    Guid? TeacherId,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    Guid? StudentId = null) : IRequest<IReadOnlyList<ClassSessionDto>>;

internal sealed class GetClassSessionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetClassSessionsQuery, IReadOnlyList<ClassSessionDto>>
{
    public async Task<IReadOnlyList<ClassSessionDto>> Handle(GetClassSessionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ClassSessions.AsNoTracking();

        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolledClassIds = await dbContext.Enrollments
                .AsNoTracking()
                .Where(e =>
                    e.StudentId == studentId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold))
                .Select(e => e.ClassGroupId)
                .ToListAsync(cancellationToken);

            query = query.Where(s => enrolledClassIds.Contains(s.ClassGroupId));
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(s => s.TeacherId == teacherId || s.SubstituteTeacherId == teacherId);
        }
        else if (currentUser.Role == UserRole.Parent)
        {
            var parentId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await ParentScopeHelper.GetAccessibleClassIdsAsync(
                dbContext,
                parentId,
                request.StudentId,
                requireScheduleConsent: true,
                includeCompleted: false,
                cancellationToken);
            query = query.Where(s => accessibleClassIds.Contains(s.ClassGroupId));
        }

        if (currentUser.BranchScope is { } branches)
        {
            query = query.Where(s => branches.Contains(s.ClassGroup.BranchId!.Value));
        }

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(s => s.ClassGroupId == request.ClassGroupId.Value);
        }

        if (request.ClassroomId.HasValue)
        {
            query = query.Where(s => s.ClassroomId == request.ClassroomId.Value);
        }

        if (request.TeacherId.HasValue && currentUser.Role != UserRole.Teacher)
        {
            query = query.Where(s => s.TeacherId == request.TeacherId.Value);
        }

        if (request.FromUtc.HasValue)
        {
            query = query.Where(s => s.EndsAt > request.FromUtc.Value);
        }

        if (request.ToUtc.HasValue)
        {
            query = query.Where(s => s.StartsAt < request.ToUtc.Value);
        }

        return await (
            from s in query
            join teacher in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
                on (s.SubstituteTeacherId ?? s.TeacherId) equals teacher.Id into teacherJoin
            from t in teacherJoin.DefaultIfEmpty()
            orderby s.StartsAt
            select new ClassSessionDto(
                s.Id,
                s.ClassGroupId,
                s.ClassGroup.Name,
                s.ClassroomId,
                s.Classroom.Name,
                s.SubstituteTeacherId ?? s.TeacherId,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle,
                t != null ? t.FullName : null,
                s.Status,
                s.IsMakeup,
                s.SubstituteTeacherId != null,
                s.CancelReason))
            .ToListAsync(cancellationToken);
    }
}

internal static class SessionSchedulingHelper
{
    public static async Task<IReadOnlyList<ClassSessionDto>> ScheduleIntervalsAsync(
        IAppDbContext dbContext,
        Guid classGroupId,
        Guid classroomId,
        Guid? substituteTeacherId,
        IReadOnlyList<TimeInterval> intervals,
        string? topicPrefix,
        CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == classGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(classGroupId);

        var classroom = await dbContext.Classrooms
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == classroomId, cancellationToken)
            ?? throw NotFoundException.For<Classroom>(classroomId);

        var teacherId = substituteTeacherId ?? classGroup.TeacherId;
        var minStart = intervals.Min(i => i.StartsAt);
        var maxEnd = intervals.Max(i => i.EndsAt);

        // 1. Load existing non-cancelled sessions in the bounding window for the same room OR teacher.
        var existingRoomOrTeacher = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.Status != ClassSessionStatus.Cancelled
                && (s.ClassroomId == classroomId || s.TeacherId == teacherId)
                && s.StartsAt < maxEnd
                && s.EndsAt > minStart)
            .Select(s => new
            {
                s.Id,
                s.ClassroomId,
                s.TeacherId,
                s.StartsAt,
                s.EndsAt,
                ClassName = s.ClassGroup.Name,
            })
            .ToListAsync(cancellationToken);

        var proposedSlots = intervals
            .Select((interval, idx) => new ScheduledSlot(
                null,
                classroomId,
                teacherId,
                interval,
                $"{classGroup.Name} (#{idx + 1})"))
            .ToList();

        var existingSlots = existingRoomOrTeacher
            .Select(s => new ScheduledSlot(s.Id, s.ClassroomId, s.TeacherId, new TimeInterval(s.StartsAt, s.EndsAt), s.ClassName))
            .ToList();

        var conflicts = ScheduleConflictDetector.FindRoomAndTeacherConflicts(proposedSlots, existingSlots);
        if (conflicts.Count > 0)
        {
            var first = conflicts[0];
            throw new ConflictException(
                $"{first.ConflictType} schedule conflict with '{first.ExistingLabel}' " +
                $"({first.ExistingInterval.StartsAt.ToString("u", CultureInfo.InvariantCulture)} - " +
                $"{first.ExistingInterval.EndsAt.ToString("u", CultureInfo.InvariantCulture)}).");
        }

        // 2. Also check enrolled students in this class for conflicts with their other classes.
        var enrolledStudentIds = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.ClassGroupId == classGroupId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(cancellationToken);

        if (enrolledStudentIds.Count > 0)
        {
            var otherStudentSessions = await (
                from e in dbContext.Enrollments.AsNoTracking()
                join s in dbContext.ClassSessions.AsNoTracking() on e.ClassGroupId equals s.ClassGroupId
                where enrolledStudentIds.Contains(e.StudentId)
                    && e.Status == EnrollmentStatus.Active
                    && e.ClassGroupId != classGroupId
                    && s.StartsAt < maxEnd
                    && s.EndsAt > minStart
                select new { e.StudentId, s.StartsAt, s.EndsAt, ClassName = s.ClassGroup.Name })
                .ToListAsync(cancellationToken);

            var proposedTuples = intervals.Select(i => (i, classGroup.Name)).ToList();
            foreach (var group in otherStudentSessions.GroupBy(x => x.StudentId))
            {
                var studentConflicts = ScheduleConflictDetector.FindStudentConflicts(
                    group.Key,
                    proposedTuples,
                    group.Select(x => (new TimeInterval(x.StartsAt, x.EndsAt), x.ClassName)).ToList());

                if (studentConflicts.Count > 0)
                {
                    var first = studentConflicts[0];
                    throw new ConflictException(
                        $"Student '{group.Key}' has a schedule conflict with '{first.ExistingLabel}' " +
                        $"({first.ExistingInterval.StartsAt.ToString("u", CultureInfo.InvariantCulture)} - " +
                        $"{first.ExistingInterval.EndsAt.ToString("u", CultureInfo.InvariantCulture)}).");
                }
            }
        }

        var entities = new List<ClassSession>(intervals.Count);
        for (var i = 0; i < intervals.Count; i++)
        {
            var title = string.IsNullOrWhiteSpace(topicPrefix)
                ? null
                : intervals.Count == 1 ? topicPrefix : $"{topicPrefix} #{i + 1}";

            entities.Add(ClassSession.Create(
                classGroupId,
                classroomId,
                teacherId,
                intervals[i].StartsAt,
                intervals[i].EndsAt,
                title));
        }

        dbContext.ClassSessions.AddRange(entities);
        await dbContext.SaveChangesAsync(cancellationToken);

        return entities
            .Select(s => new ClassSessionDto(
                s.Id,
                s.ClassGroupId,
                classGroup.Name,
                s.ClassroomId,
                classroom.Name,
                s.TeacherId,
                s.StartsAt,
                s.EndsAt,
                s.TopicTitle))
            .ToList();
    }
}
