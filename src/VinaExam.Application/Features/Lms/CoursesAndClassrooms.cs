using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.Lms;

public sealed record CourseDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    decimal TuitionFee,
    int TotalSessions);

public sealed record ClassroomDto(
    Guid Id,
    string Code,
    string Name,
    int Capacity,
    string? Location);

public sealed record GetCoursesQuery : IRequest<IReadOnlyList<CourseDto>>;

internal sealed class GetCoursesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetCoursesQuery, IReadOnlyList<CourseDto>>
{
    public async Task<IReadOnlyList<CourseDto>> Handle(GetCoursesQuery request, CancellationToken cancellationToken) =>
        await dbContext.Courses
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CourseDto(c.Id, c.Code, c.Name, c.Description, c.TuitionFee, c.TotalSessions))
            .ToListAsync(cancellationToken);
}

public sealed record CreateCourseCommand(
    string Code,
    string Name,
    decimal TuitionFee,
    int TotalSessions,
    string? Description) : IRequest<CourseDto>;

internal sealed class CreateCourseCommandValidator : AbstractValidator<CreateCourseCommand>
{
    public CreateCourseCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TuitionFee).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalSessions).InclusiveBetween(1, 500);
        RuleFor(x => x.Description).MaximumLength(1000);
    }
}

internal sealed class CreateCourseCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<CreateCourseCommand, CourseDto>
{
    public async Task<CourseDto> Handle(CreateCourseCommand request, CancellationToken cancellationToken)
    {
        var normalized = Course.NormalizeCode(request.Code);
        if (await dbContext.Courses.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(c => c.Code == normalized, cancellationToken))
        {
            throw new ConflictException($"Course with code '{normalized}' already exists.");
        }

        var course = Course.Create(request.Code, request.Name, request.TuitionFee, request.TotalSessions, request.Description);
        dbContext.Courses.Add(course);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CourseDto(course.Id, course.Code, course.Name, course.Description, course.TuitionFee, course.TotalSessions);
    }
}

public sealed record GetClassroomsQuery : IRequest<IReadOnlyList<ClassroomDto>>;

internal sealed class GetClassroomsQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetClassroomsQuery, IReadOnlyList<ClassroomDto>>
{
    public async Task<IReadOnlyList<ClassroomDto>> Handle(GetClassroomsQuery request, CancellationToken cancellationToken) =>
        await dbContext.Classrooms
            .AsNoTracking()
            .OrderBy(r => r.Code)
            .Select(r => new ClassroomDto(r.Id, r.Code, r.Name, r.Capacity, r.Location))
            .ToListAsync(cancellationToken);
}

public sealed record CreateClassroomCommand(
    string Code,
    string Name,
    int Capacity,
    string? Location) : IRequest<ClassroomDto>;

internal sealed class CreateClassroomCommandValidator : AbstractValidator<CreateClassroomCommand>
{
    public CreateClassroomCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 500);
        RuleFor(x => x.Location).MaximumLength(200);
    }
}

internal sealed class CreateClassroomCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<CreateClassroomCommand, ClassroomDto>
{
    public async Task<ClassroomDto> Handle(CreateClassroomCommand request, CancellationToken cancellationToken)
    {
        var normalized = request.Code.Trim().ToUpperInvariant();
        if (await dbContext.Classrooms.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(r => r.Code == normalized, cancellationToken))
        {
            throw new ConflictException($"Classroom with code '{normalized}' already exists.");
        }

        var room = Classroom.Create(request.Code, request.Name, request.Capacity, request.Location);
        dbContext.Classrooms.Add(room);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassroomDto(room.Id, room.Code, room.Name, room.Capacity, room.Location);
    }
}
