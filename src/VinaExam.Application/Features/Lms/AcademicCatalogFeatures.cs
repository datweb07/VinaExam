using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

// --- Course Update / Soft Delete ---

public sealed record UpdateCourseCommand(
    Guid CourseId,
    string Name,
    decimal TuitionFee,
    int TotalSessions,
    string? Description) : IRequest<CourseDto>;

internal sealed class UpdateCourseCommandValidator : AbstractValidator<UpdateCourseCommand>
{
    public UpdateCourseCommandValidator()
    {
        RuleFor(x => x.CourseId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TuitionFee).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalSessions).InclusiveBetween(1, 500);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

internal sealed class UpdateCourseCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateCourseCommand, CourseDto>
{
    public async Task<CourseDto> Handle(UpdateCourseCommand request, CancellationToken cancellationToken)
    {
        var course = await dbContext.Courses
            .SingleOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken)
            ?? throw NotFoundException.For<Course>(request.CourseId);

        course.Update(request.Name, request.TuitionFee, request.TotalSessions, request.Description);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CourseDto(course.Id, course.Code, course.Name, course.Description, course.TuitionFee, course.TotalSessions);
    }
}

public sealed record DeleteCourseCommand(Guid CourseId) : IRequest;

internal sealed class DeleteCourseCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteCourseCommand>
{
    public async Task Handle(DeleteCourseCommand request, CancellationToken cancellationToken)
    {
        var course = await dbContext.Courses
            .SingleOrDefaultAsync(c => c.Id == request.CourseId, cancellationToken)
            ?? throw NotFoundException.For<Course>(request.CourseId);

        var hasActiveClasses = await dbContext.ClassGroups
            .AsNoTracking()
            .AnyAsync(c => c.CourseId == course.Id && c.IsActive && c.Status == ClassGroupStatus.Active, cancellationToken);
        if (hasActiveClasses)
        {
            throw new DomainException("Cannot delete a course that still has active open classes.");
        }

        dbContext.Courses.Remove(course);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Classroom Update / Soft Delete ---

public sealed record UpdateClassroomCommand(
    Guid ClassroomId,
    string Name,
    int Capacity,
    string? Location) : IRequest<ClassroomDto>;

internal sealed class UpdateClassroomCommandValidator : AbstractValidator<UpdateClassroomCommand>
{
    public UpdateClassroomCommandValidator()
    {
        RuleFor(x => x.ClassroomId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 500);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}

internal sealed class UpdateClassroomCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateClassroomCommand, ClassroomDto>
{
    public async Task<ClassroomDto> Handle(UpdateClassroomCommand request, CancellationToken cancellationToken)
    {
        var room = await dbContext.Classrooms
            .SingleOrDefaultAsync(r => r.Id == request.ClassroomId, cancellationToken)
            ?? throw NotFoundException.For<Classroom>(request.ClassroomId);

        room.Update(request.Name, request.Capacity, request.Location);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassroomDto(room.Id, room.Code, room.Name, room.Capacity, room.Location);
    }
}

public sealed record DeleteClassroomCommand(Guid ClassroomId) : IRequest;

internal sealed class DeleteClassroomCommandHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<DeleteClassroomCommand>
{
    public async Task Handle(DeleteClassroomCommand request, CancellationToken cancellationToken)
    {
        var room = await dbContext.Classrooms
            .SingleOrDefaultAsync(r => r.Id == request.ClassroomId, cancellationToken)
            ?? throw NotFoundException.For<Classroom>(request.ClassroomId);

        var now = timeProvider.GetUtcNow();
        var hasUpcoming = await dbContext.ClassSessions
            .AsNoTracking()
            .AnyAsync(
                s => s.ClassroomId == room.Id && s.StartsAt > now && s.Status != ClassSessionStatus.Cancelled,
                cancellationToken);
        if (hasUpcoming)
        {
            throw new DomainException("Cannot delete a classroom that has upcoming scheduled sessions.");
        }

        dbContext.Classrooms.Remove(room);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Subject & Topic Update / Soft Delete + Question Counts ---

public sealed record TopicCatalogItemDto(Guid Id, Guid SubjectId, string Name, string? Description, int QuestionCount);

public sealed record SubjectCatalogItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    int QuestionCount,
    IReadOnlyList<TopicCatalogItemDto> Topics);

public sealed record GetSubjectCatalogQuery : IRequest<IReadOnlyList<SubjectCatalogItemDto>>;

internal sealed class GetSubjectCatalogQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetSubjectCatalogQuery, IReadOnlyList<SubjectCatalogItemDto>>
{
    public async Task<IReadOnlyList<SubjectCatalogItemDto>> Handle(
        GetSubjectCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var subjects = await dbContext.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Code, s.Name, s.Description })
            .ToListAsync(cancellationToken);

        var topics = await dbContext.Topics
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new { t.Id, t.SubjectId, t.Name, t.Description })
            .ToListAsync(cancellationToken);

        var countsByTopic = await dbContext.Questions
            .AsNoTracking()
            .GroupBy(q => q.TopicId)
            .Select(g => new { TopicId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TopicId, x => x.Count, cancellationToken);

        var topicsBySubject = topics.GroupBy(t => t.SubjectId).ToDictionary(g => g.Key, g => g.ToList());

        return subjects.Select(s =>
        {
            var subTopics = topicsBySubject.GetValueOrDefault(s.Id) ?? [];
            var topicDtos = subTopics
                .Select(t => new TopicCatalogItemDto(t.Id, t.SubjectId, t.Name, t.Description, countsByTopic.GetValueOrDefault(t.Id)))
                .ToList();
            return new SubjectCatalogItemDto(
                s.Id,
                s.Code,
                s.Name,
                s.Description,
                topicDtos.Sum(t => t.QuestionCount),
                topicDtos);
        }).ToList();
    }
}

public sealed record UpdateSubjectCommand(Guid SubjectId, string Name, string? Description) : IRequest;

internal sealed class UpdateSubjectCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateSubjectCommand>
{
    public async Task Handle(UpdateSubjectCommand request, CancellationToken cancellationToken)
    {
        var subject = await dbContext.Subjects
            .SingleOrDefaultAsync(s => s.Id == request.SubjectId, cancellationToken)
            ?? throw NotFoundException.For<Subject>(request.SubjectId);

        subject.Update(request.Name, request.Description);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteSubjectCommand(Guid SubjectId) : IRequest;

internal sealed class DeleteSubjectCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteSubjectCommand>
{
    public async Task Handle(DeleteSubjectCommand request, CancellationToken cancellationToken)
    {
        var subject = await dbContext.Subjects
            .SingleOrDefaultAsync(s => s.Id == request.SubjectId, cancellationToken)
            ?? throw NotFoundException.For<Subject>(request.SubjectId);

        var hasQuestions = await dbContext.Questions
            .AsNoTracking()
            .AnyAsync(q => q.SubjectId == subject.Id, cancellationToken);
        if (hasQuestions)
        {
            throw new DomainException("Cannot delete a subject that still has questions in the question bank.");
        }

        dbContext.Subjects.Remove(subject);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record UpdateTopicCommand(Guid TopicId, string Name, string? Description) : IRequest;

internal sealed class UpdateTopicCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpdateTopicCommand>
{
    public async Task Handle(UpdateTopicCommand request, CancellationToken cancellationToken)
    {
        var topic = await dbContext.Topics
            .SingleOrDefaultAsync(t => t.Id == request.TopicId, cancellationToken)
            ?? throw NotFoundException.For<Topic>(request.TopicId);

        topic.Update(request.Name, request.Description);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record DeleteTopicCommand(Guid TopicId) : IRequest;

internal sealed class DeleteTopicCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteTopicCommand>
{
    public async Task Handle(DeleteTopicCommand request, CancellationToken cancellationToken)
    {
        var topic = await dbContext.Topics
            .SingleOrDefaultAsync(t => t.Id == request.TopicId, cancellationToken)
            ?? throw NotFoundException.For<Topic>(request.TopicId);

        var hasQuestions = await dbContext.Questions
            .AsNoTracking()
            .AnyAsync(q => q.TopicId == topic.Id, cancellationToken);
        if (hasQuestions)
        {
            throw new DomainException("Cannot delete a topic that still has questions.");
        }

        dbContext.Topics.Remove(topic);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- Teacher Workload Summary ---

public sealed record TeacherWorkloadItemDto(
    Guid TeacherId,
    string FullName,
    string Email,
    int ActiveClassCount,
    int ActiveStudentCount,
    int UpcomingSessionsNext30Days,
    int SessionsThisMonth);

public sealed record GetTeacherWorkloadQuery : IRequest<IReadOnlyList<TeacherWorkloadItemDto>>;

internal sealed class GetTeacherWorkloadQueryHandler(
    IAppDbContext dbContext,
    TimeProvider timeProvider) : IRequestHandler<GetTeacherWorkloadQuery, IReadOnlyList<TeacherWorkloadItemDto>>
{
    public async Task<IReadOnlyList<TeacherWorkloadItemDto>> Handle(
        GetTeacherWorkloadQuery request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var next30 = now.AddDays(30);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var monthEnd = monthStart.AddMonths(1);

        var teachers = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Teacher && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName, u.Email })
            .ToListAsync(cancellationToken);

        var activeClasses = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.IsActive && c.Status == ClassGroupStatus.Active)
            .Select(c => new
            {
                c.Id,
                c.TeacherId,
                Students = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
            })
            .ToListAsync(cancellationToken);

        var sessions = await dbContext.ClassSessions
            .AsNoTracking()
            .Where(s => s.Status != ClassSessionStatus.Cancelled &&
                        ((s.StartsAt >= now && s.StartsAt <= next30) || (s.StartsAt >= monthStart && s.StartsAt < monthEnd)))
            .Select(s => new
            {
                EffectiveTeacherId = s.SubstituteTeacherId ?? s.ClassGroup.TeacherId,
                s.StartsAt,
            })
            .ToListAsync(cancellationToken);

        return teachers.Select(t =>
        {
            var myClasses = activeClasses.Where(c => c.TeacherId == t.Id).ToList();
            var upcoming = sessions.Count(s => s.EffectiveTeacherId == t.Id && s.StartsAt >= now && s.StartsAt <= next30);
            var thisMonth = sessions.Count(s => s.EffectiveTeacherId == t.Id && s.StartsAt >= monthStart && s.StartsAt < monthEnd);
            return new TeacherWorkloadItemDto(
                t.Id,
                t.FullName,
                t.Email,
                myClasses.Count,
                myClasses.Sum(c => c.Students),
                upcoming,
                thisMonth);
        }).ToList();
    }
}
