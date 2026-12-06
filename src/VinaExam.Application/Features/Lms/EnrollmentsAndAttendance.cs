using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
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
    string? Note);

public sealed record RecordAttendanceCommand(
    Guid ClassSessionId,
    IReadOnlyList<AttendanceItemInput> Entries) : IRequest<IReadOnlyList<AttendanceRecordDto>>;

internal sealed class RecordAttendanceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<RecordAttendanceCommand, IReadOnlyList<AttendanceRecordDto>>
{
    public async Task<IReadOnlyList<AttendanceRecordDto>> Handle(
        RecordAttendanceCommand request,
        CancellationToken cancellationToken)
    {
        var session = await dbContext.ClassSessions
            .Include(s => s.ClassGroup)
            .SingleOrDefaultAsync(s => s.Id == request.ClassSessionId, cancellationToken)
            ?? throw NotFoundException.For<ClassSession>(request.ClassSessionId);

        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(session.TeacherId, currentUser);

        var existingByStudent = await dbContext.AttendanceRecords
            .Where(a => a.ClassSessionId == request.ClassSessionId)
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);

        foreach (var entry in request.Entries)
        {
            if (existingByStudent.TryGetValue(entry.StudentId, out var existing))
            {
                existing.Update(entry.Status, entry.Note);
            }
            else
            {
                var created = AttendanceRecord.Create(request.ClassSessionId, entry.StudentId, entry.Status, entry.Note);
                dbContext.AttendanceRecords.Add(created);
                existingByStudent[entry.StudentId] = created;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return await (
            from a in dbContext.AttendanceRecords.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
            where a.ClassSessionId == request.ClassSessionId
            orderby u.FullName
            select new AttendanceRecordDto(a.Id, a.ClassSessionId, a.StudentId, u.FullName, a.Status, a.Note))
            .ToListAsync(cancellationToken);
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
    DateTimeOffset GradedAt);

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
            grade.GradedAt);
    }
}
