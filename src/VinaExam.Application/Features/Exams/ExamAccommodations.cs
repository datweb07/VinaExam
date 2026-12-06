using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Exams;

public sealed record GetExamAccommodationsQuery(Guid ExamId) : IRequest<IReadOnlyList<ExamAccommodationDto>>;

internal sealed class GetExamAccommodationsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<GetExamAccommodationsQuery, IReadOnlyList<ExamAccommodationDto>>
{
    public async Task<IReadOnlyList<ExamAccommodationDto>> Handle(
        GetExamAccommodationsQuery request,
        CancellationToken cancellationToken) =>
        await (
            from a in dbContext.ExamAccommodations.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
            where a.ExamId == request.ExamId
            orderby u.FullName
            select new ExamAccommodationDto(
                a.Id,
                a.ExamId,
                a.StudentId,
                u.FullName,
                u.Email,
                a.ExtraMinutes,
                a.ExtraAttempts,
                a.Reason))
            .ToListAsync(cancellationToken);
}

public sealed record UpsertExamAccommodationCommand(
    Guid ExamId,
    Guid StudentId,
    int ExtraMinutes,
    int ExtraAttempts,
    string? Reason) : IRequest<ExamAccommodationDto>;

internal sealed class UpsertExamAccommodationCommandValidator : AbstractValidator<UpsertExamAccommodationCommand>
{
    public UpsertExamAccommodationCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.ExtraMinutes).InclusiveBetween(0, 240);
        RuleFor(x => x.ExtraAttempts).InclusiveBetween(0, 20);
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

internal sealed class UpsertExamAccommodationCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<UpsertExamAccommodationCommand, ExamAccommodationDto>
{
    public async Task<ExamAccommodationDto> Handle(
        UpsertExamAccommodationCommand request,
        CancellationToken cancellationToken)
    {
        var examExists = await dbContext.Exams.AnyAsync(e => e.Id == request.ExamId, cancellationToken);
        if (!examExists)
        {
            throw NotFoundException.For<Exam>(request.ExamId);
        }

        var student = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == request.StudentId && u.Role == UserRole.Student, cancellationToken)
            ?? throw new NotFoundException($"Student '{request.StudentId}' was not found.");

        var existing = await dbContext.ExamAccommodations
            .SingleOrDefaultAsync(a => a.ExamId == request.ExamId && a.StudentId == request.StudentId, cancellationToken);

        if (existing is not null)
        {
            existing.Update(request.ExtraMinutes, request.ExtraAttempts, request.Reason);
        }
        else
        {
            existing = ExamAccommodation.Create(
                request.ExamId,
                request.StudentId,
                request.ExtraMinutes,
                request.ExtraAttempts,
                request.Reason);
            dbContext.ExamAccommodations.Add(existing);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ExamAccommodationDto(
            existing.Id,
            existing.ExamId,
            existing.StudentId,
            student.FullName,
            student.Email,
            existing.ExtraMinutes,
            existing.ExtraAttempts,
            existing.Reason);
    }
}

public sealed record DeleteExamAccommodationCommand(Guid ExamId, Guid StudentId) : IRequest;

internal sealed class DeleteExamAccommodationCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<DeleteExamAccommodationCommand>
{
    public async Task Handle(DeleteExamAccommodationCommand request, CancellationToken cancellationToken)
    {
        var existing = await dbContext.ExamAccommodations
            .SingleOrDefaultAsync(a => a.ExamId == request.ExamId && a.StudentId == request.StudentId, cancellationToken)
            ?? throw new NotFoundException("Exam accommodation was not found.");

        dbContext.ExamAccommodations.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
