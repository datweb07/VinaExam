using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

public sealed record GradebookOptionsDto(int DropLowestAssignments, int DropLowestProgress, DateTimeOffset? LockedAt)
{
    public static GradebookOptionsDto From(GradebookWeightConfig? config) =>
        new(config?.DropLowestAssignments ?? 0, config?.DropLowestProgress ?? 0, config?.LockedAt);
}

internal static class GradebookLock
{
    public static async Task EnsureOpenAsync(IAppDbContext dbContext, Guid classGroupId, CancellationToken cancellationToken)
    {
        if (await dbContext.GradebookWeightConfigs.AnyAsync(w => w.ClassGroupId == classGroupId && w.LockedAt != null, cancellationToken))
        {
            throw new DomainException("The gradebook of this class is locked. Ask the center administrator to unlock it.");
        }
    }

    public static async Task<GradebookWeightConfig> GetOrAddAsync(IAppDbContext dbContext, Guid classGroupId, CancellationToken cancellationToken)
    {
        var config = await dbContext.GradebookWeightConfigs.SingleOrDefaultAsync(w => w.ClassGroupId == classGroupId, cancellationToken);
        if (config is null)
        {
            config = GradebookWeightConfig.Create(classGroupId, 10m, 30m, 40m, 20m);
            dbContext.GradebookWeightConfigs.Add(config);
        }

        return config;
    }

    public static async Task<Guid> EnsureOwnerAsync(IAppDbContext dbContext, ICurrentUser currentUser, Guid classGroupId, CancellationToken cancellationToken)
    {
        var teacherId = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == classGroupId).Select(c => (Guid?)c.TeacherId).SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(classGroupId);
        UpdateQuestionCommandHandler.EnsureOwnerOrAdmin(teacherId, currentUser);
        return currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
    }
}

public sealed record UpdateGradebookOptionsCommand(Guid ClassGroupId, int DropLowestAssignments, int DropLowestProgress) : IRequest<GradebookOptionsDto>;

internal sealed class UpdateGradebookOptionsCommandValidator : AbstractValidator<UpdateGradebookOptionsCommand>
{
    public UpdateGradebookOptionsCommandValidator()
    {
        RuleFor(x => x.DropLowestAssignments).InclusiveBetween(0, GradebookWeightConfig.MaxDropLowest);
        RuleFor(x => x.DropLowestProgress).InclusiveBetween(0, GradebookWeightConfig.MaxDropLowest);
    }
}

internal sealed class UpdateGradebookOptionsCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser)
    : IRequestHandler<UpdateGradebookOptionsCommand, GradebookOptionsDto>
{
    public async Task<GradebookOptionsDto> Handle(UpdateGradebookOptionsCommand request, CancellationToken cancellationToken)
    {
        await GradebookLock.EnsureOwnerAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);
        var config = await GradebookLock.GetOrAddAsync(dbContext, request.ClassGroupId, cancellationToken);
        config.SetDropLowest(request.DropLowestAssignments, request.DropLowestProgress);
        await dbContext.SaveChangesAsync(cancellationToken);
        return GradebookOptionsDto.From(config);
    }
}

/// <summary>The class teacher or an administrator locks the gradebook. Only an administrator can unlock it.</summary>
public sealed record SetGradebookLockCommand(Guid ClassGroupId, bool IsLocked) : IRequest<GradebookOptionsDto>;

internal sealed class SetGradebookLockCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<SetGradebookLockCommand, GradebookOptionsDto>
{
    public async Task<GradebookOptionsDto> Handle(SetGradebookLockCommand request, CancellationToken cancellationToken)
    {
        await GradebookLock.EnsureOwnerAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        if (!request.IsLocked && currentUser.Role != UserRole.Admin)
        {
            throw new ForbiddenException("Only an administrator can unlock a gradebook.");
        }

        var config = await GradebookLock.GetOrAddAsync(dbContext, request.ClassGroupId, cancellationToken);
        config.SetLocked(request.IsLocked ? config.LockedAt ?? timeProvider.GetUtcNow() : null);
        await dbContext.SaveChangesAsync(cancellationToken);
        return GradebookOptionsDto.From(config);
    }
}

// Score null and not exempt clears the cell.
public sealed record GradeCellInput(Guid? GradeId, Guid StudentId, string Title, decimal MaxScore, decimal Weight, decimal? Score, bool IsExempt);

/// <summary>Saves the cells changed directly in the grade table. All of them are saved, or none.</summary>
public sealed record SaveGradeCellsCommand(Guid ClassGroupId, IReadOnlyList<GradeCellInput> Cells) : IRequest;

internal sealed class SaveGradeCellsCommandValidator : AbstractValidator<SaveGradeCellsCommand>
{
    public SaveGradeCellsCommandValidator()
    {
        RuleFor(x => x.Cells).NotEmpty().Must(c => c is null || c.Count <= 500).WithMessage("At most 500 cells can be saved at once.");
        RuleForEach(x => x.Cells).ChildRules(cell =>
        {
            cell.RuleFor(c => c.StudentId).NotEmpty();
            cell.RuleFor(c => c.Title).NotEmpty().MaximumLength(200);
            cell.RuleFor(c => c.MaxScore).GreaterThan(0).LessThanOrEqualTo(1000);
            cell.RuleFor(c => c.Weight).GreaterThan(0).LessThanOrEqualTo(100);
            cell.RuleFor(c => c.Score).Must((c, score) => score is null || (score >= 0 && score <= c.MaxScore))
                .WithMessage(c => $"Score must be between 0 and {c.MaxScore}.");
        });
    }
}

internal sealed class SaveGradeCellsCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<SaveGradeCellsCommand>
{
    public async Task Handle(SaveGradeCellsCommand request, CancellationToken cancellationToken)
    {
        var actorId = await GradebookLock.EnsureOwnerAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);
        var studentIds = request.Cells.Select(c => c.StudentId).Distinct().ToList();
        var enrolled = await dbContext.Enrollments.AsNoTracking()
            .Where(e => e.ClassGroupId == request.ClassGroupId && e.Status != EnrollmentStatus.Waitlisted && studentIds.Contains(e.StudentId))
            .Select(e => e.StudentId).Distinct().ToListAsync(cancellationToken);
        if (enrolled.Count != studentIds.Count)
        {
            throw new DomainException("Some students are not enrolled in this class.");
        }

        var gradeIds = request.Cells.Where(c => c.GradeId.HasValue).Select(c => c.GradeId!.Value).ToList();
        var grades = await dbContext.ProgressGrades
            .Where(g => g.ClassGroupId == request.ClassGroupId && gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, cancellationToken);
        var categories = await GradeCategories.ByColumnAsync(dbContext, request.ClassGroupId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        foreach (var cell in request.Cells)
        {
            ProgressGrade? grade = null;
            if (cell.GradeId is { } id && (!grades.TryGetValue(id, out grade) || grade.StudentId != cell.StudentId))
            {
                throw NotFoundException.For<ProgressGrade>(id);
            }

            if (cell.Score is null && !cell.IsExempt)
            {
                if (grade is not null)
                {
                    dbContext.ProgressGrades.Remove(grade);
                }

                continue;
            }

            var score = cell.Score ?? 0m;
            if (grade is null)
            {
                grade = ProgressGrade.Create(request.ClassGroupId, cell.StudentId, cell.Title, score, cell.MaxScore, cell.Weight, actorId, now);
                grade.SetCategory(categories.TryGetValue(grade.Title, out var category) ? category : null);
                dbContext.ProgressGrades.Add(grade);
            }
            else
            {
                if (grade.Score != score)
                {
                    dbContext.GradeChangeLogs.Add(GradeChangeLog.Record(
                        nameof(ProgressGrade), grade.Id, grade.StudentId, grade.Score, score, cell.MaxScore, actorId, now, true, classGroupId: request.ClassGroupId));
                }

                grade.Update(cell.Title, score, cell.MaxScore, cell.Weight, actorId, now, grade.Comment);
            }

            grade.SetExempt(cell.IsExempt);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
