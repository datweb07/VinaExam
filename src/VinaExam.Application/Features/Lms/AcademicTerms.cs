using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.Lms;

public sealed record AcademicTermDto(
    Guid Id, string SchoolYear, string Name, DateOnly StartDate, DateOnly EndDate, int ClassCount, int LockedClassCount);

public sealed record GetAcademicTermsQuery : IRequest<IReadOnlyList<AcademicTermDto>>;

internal sealed class GetAcademicTermsQueryHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<GetAcademicTermsQuery, IReadOnlyList<AcademicTermDto>>
{
    public async Task<IReadOnlyList<AcademicTermDto>> Handle(GetAcademicTermsQuery request, CancellationToken cancellationToken)
    {
        var classes = dbContext.ClassGroups.AsNoTracking();
        if (currentUser.BranchScope is { } scope)
        {
            classes = classes.Where(c => c.BranchId != null && scope.Contains(c.BranchId.Value));
        }

        return await dbContext.AcademicTerms.AsNoTracking()
            .OrderByDescending(t => t.StartDate)
            .Select(t => new AcademicTermDto(
                t.Id, t.SchoolYear, t.Name, t.StartDate, t.EndDate,
                classes.Count(c => c.AcademicTermId == t.Id),
                classes.Count(c => c.AcademicTermId == t.Id
                    && dbContext.GradebookWeightConfigs.Any(w => w.ClassGroupId == c.Id && w.LockedAt != null))))
            .ToListAsync(cancellationToken);
    }
}

// Id empty: creates a new term.
public sealed record SaveAcademicTermCommand(Guid? Id, string SchoolYear, string Name, DateOnly StartDate, DateOnly EndDate) : IRequest<Guid>;

internal sealed class SaveAcademicTermCommandValidator : AbstractValidator<SaveAcademicTermCommand>
{
    public SaveAcademicTermCommandValidator()
    {
        RuleFor(x => x.SchoolYear).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate);
    }
}

internal sealed class SaveAcademicTermCommandHandler(IAppDbContext dbContext) : IRequestHandler<SaveAcademicTermCommand, Guid>
{
    public async Task<Guid> Handle(SaveAcademicTermCommand request, CancellationToken cancellationToken)
    {
        var (year, name) = (request.SchoolYear.Trim(), request.Name.Trim());
        if (await dbContext.AcademicTerms.AnyAsync(t => t.Id != request.Id && t.SchoolYear == year && t.Name == name, cancellationToken))
        {
            throw new ConflictException("This school year already has a term with that name.");
        }

        AcademicTerm term;
        if (request.Id is { } id)
        {
            term = await dbContext.AcademicTerms.SingleOrDefaultAsync(t => t.Id == id, cancellationToken) ?? throw NotFoundException.For<AcademicTerm>(id);
            term.Update(year, name, request.StartDate, request.EndDate);
        }
        else
        {
            term = AcademicTerm.Create(year, name, request.StartDate, request.EndDate);
            dbContext.AcademicTerms.Add(term);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return term.Id;
    }
}

public sealed record DeleteAcademicTermCommand(Guid Id) : IRequest;

internal sealed class DeleteAcademicTermCommandHandler(IAppDbContext dbContext, ITenantContext tenantContext) : IRequestHandler<DeleteAcademicTermCommand>
{
    public async Task Handle(DeleteAcademicTermCommand request, CancellationToken cancellationToken)
    {
        var term = await dbContext.AcademicTerms.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            ?? throw NotFoundException.For<AcademicTerm>(request.Id);
        if (await dbContext.ClassGroups.IncludeSoftDeletedForTenant(tenantContext).AnyAsync(c => c.AcademicTermId == term.Id, cancellationToken))
        {
            throw new ConflictException("This term still has classes. Move them to another term first.");
        }

        dbContext.AcademicTerms.Remove(term);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record SetClassTermCommand(Guid ClassGroupId, Guid? AcademicTermId) : IRequest;

internal sealed class SetClassTermCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser) : IRequestHandler<SetClassTermCommand>
{
    public async Task Handle(SetClassTermCommand request, CancellationToken cancellationToken)
    {
        var classGroup = await dbContext.ClassGroups.SingleOrDefaultAsync(c => c.Id == request.ClassGroupId, cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);
        currentUser.EnsureBranch(classGroup.BranchId);
        if (request.AcademicTermId is { } termId && !await dbContext.AcademicTerms.AnyAsync(t => t.Id == termId, cancellationToken))
        {
            throw NotFoundException.For<AcademicTerm>(termId);
        }

        classGroup.SetAcademicTerm(request.AcademicTermId);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Locks or unlocks the gradebooks of every class in a term at once.</summary>
public sealed record SetTermGradebookLockCommand(Guid AcademicTermId, bool IsLocked) : IRequest<int>;

internal sealed class SetTermGradebookLockCommandHandler(IAppDbContext dbContext, TimeProvider timeProvider)
    : IRequestHandler<SetTermGradebookLockCommand, int>
{
    public async Task<int> Handle(SetTermGradebookLockCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.AcademicTerms.AnyAsync(t => t.Id == request.AcademicTermId, cancellationToken))
        {
            throw NotFoundException.For<AcademicTerm>(request.AcademicTermId);
        }

        var classIds = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.AcademicTermId == request.AcademicTermId).Select(c => c.Id).ToListAsync(cancellationToken);
        var configs = await dbContext.GradebookWeightConfigs
            .Where(w => classIds.Contains(w.ClassGroupId)).ToDictionaryAsync(w => w.ClassGroupId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var changed = 0;
        foreach (var classId in classIds)
        {
            var config = configs.GetValueOrDefault(classId);
            if ((config?.LockedAt is not null) == request.IsLocked)
            {
                continue;
            }

            config ??= await GradebookLock.GetOrAddAsync(dbContext, classId, cancellationToken);
            config.SetLocked(request.IsLocked ? now : null);
            changed++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return changed;
    }
}
