using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.Lms;

public sealed record GradeCategoryDto(Guid Id, string Name, decimal Weight, int DropLowest);

public sealed record GradeCategoryScoreDto(Guid CategoryId, decimal Score10);

public sealed record GradeCategoryInput(Guid? Id, string Name, decimal Weight, int DropLowest);

internal static class GradeCategories
{
    /// <summary>The group each existing grade column belongs to, so a new grade in that column joins the same group.</summary>
    public static async Task<Dictionary<string, Guid>> ByColumnAsync(IAppDbContext dbContext, Guid classGroupId, CancellationToken cancellationToken) =>
        (await dbContext.ProgressGrades.AsNoTracking()
            .Where(g => g.ClassGroupId == classGroupId && g.GradeCategoryId != null)
            .Select(g => new { g.Title, CategoryId = g.GradeCategoryId!.Value })
            .Distinct()
            .ToListAsync(cancellationToken))
        .GroupBy(g => g.Title, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.First().CategoryId, StringComparer.Ordinal);

    public static async Task<Dictionary<Guid, List<GradeCategory>>> ByClassAsync(IAppDbContext dbContext, IReadOnlyCollection<Guid> classIds, CancellationToken cancellationToken) =>
        (await dbContext.GradeCategories.AsNoTracking()
            .Where(c => classIds.Contains(c.ClassGroupId))
            .OrderBy(c => c.DisplayOrder)
            .ToListAsync(cancellationToken))
        .GroupBy(c => c.ClassGroupId)
        .ToDictionary(g => g.Key, g => g.ToList());

    public static List<GradeCategoryScoreDto> Score(
        IEnumerable<GradeCategory> categories, IReadOnlyCollection<(Guid? CategoryId, decimal Score10, decimal Weight)> grades) =>
        categories.Select(c => new GradeCategoryScoreDto(
            c.Id,
            GradebookCalculator.Average(grades.Where(g => g.CategoryId == c.Id).Select(g => (g.Score10, g.Weight)), c.DropLowest))).ToList();

    public static IEnumerable<(decimal Score10, decimal Weight)> Weighted(IEnumerable<GradeCategory> categories, IEnumerable<GradeCategoryScoreDto> scores) =>
        categories.Zip(scores, (category, score) => (score.Score10, category.Weight));
}

/// <summary>Saves the four built-in weights and the added groups together. A removed group gives its grades back to "other grades".</summary>
public sealed record SaveGradeGroupsCommand(
    Guid ClassGroupId,
    decimal AttendanceWeight,
    decimal AssignmentWeight,
    decimal ExamWeight,
    decimal ProgressWeight,
    IReadOnlyList<GradeCategoryInput> Categories) : IRequest;

internal sealed class SaveGradeGroupsCommandValidator : AbstractValidator<SaveGradeGroupsCommand>
{
    public SaveGradeGroupsCommandValidator()
    {
        RuleFor(x => x.Categories).NotNull()
            .Must(c => c is null || c.Count <= GradeCategory.MaxPerClass).WithMessage($"A class can have at most {GradeCategory.MaxPerClass} extra grade groups.")
            .Must(c => c is null || c.Select(x => x.Name?.Trim().ToUpperInvariant()).Distinct().Count() == c.Count).WithMessage("Two grade groups have the same name.");
        RuleForEach(x => x.Categories).ChildRules(c =>
        {
            c.RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
            c.RuleFor(x => x.Weight).InclusiveBetween(0, 100);
            c.RuleFor(x => x.DropLowest).InclusiveBetween(0, GradebookWeightConfig.MaxDropLowest);
        });
    }
}

internal sealed class SaveGradeGroupsCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser) : IRequestHandler<SaveGradeGroupsCommand>
{
    public async Task Handle(SaveGradeGroupsCommand request, CancellationToken cancellationToken)
    {
        await GradebookLock.EnsureOwnerAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);
        var existing = await dbContext.GradeCategories.Where(c => c.ClassGroupId == request.ClassGroupId).ToListAsync(cancellationToken);
        var kept = new HashSet<Guid>();
        for (var i = 0; i < request.Categories.Count; i++)
        {
            var input = request.Categories[i];
            if (input.Id is { } id)
            {
                var category = existing.SingleOrDefault(c => c.Id == id) ?? throw NotFoundException.For<GradeCategory>(id);
                category.Update(input.Name, input.Weight, input.DropLowest, i);
                kept.Add(id);
            }
            else
            {
                dbContext.GradeCategories.Add(GradeCategory.Create(request.ClassGroupId, input.Name, input.Weight, input.DropLowest, i));
            }
        }

        var removed = existing.Where(c => !kept.Contains(c.Id)).ToList();
        var removedIds = removed.Select(c => (Guid?)c.Id).ToList();
        foreach (var grade in await dbContext.ProgressGrades
            .Where(g => g.ClassGroupId == request.ClassGroupId && removedIds.Contains(g.GradeCategoryId)).ToListAsync(cancellationToken))
        {
            grade.SetCategory(null);
        }

        dbContext.GradeCategories.RemoveRange(removed);
        var config = await GradebookLock.GetOrAddAsync(dbContext, request.ClassGroupId, cancellationToken);
        config.Update(request.AttendanceWeight, request.AssignmentWeight, request.ExamWeight, request.ProgressWeight, request.Categories.Sum(c => c.Weight));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Moves every grade with this title to a group, or back to "other grades" when the group is empty.</summary>
public sealed record SetGradeColumnCategoryCommand(Guid ClassGroupId, string Title, Guid? CategoryId) : IRequest;

internal sealed class SetGradeColumnCategoryCommandValidator : AbstractValidator<SetGradeColumnCategoryCommand>
{
    public SetGradeColumnCategoryCommandValidator() => RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
}

internal sealed class SetGradeColumnCategoryCommandHandler(IAppDbContext dbContext, ICurrentUser currentUser) : IRequestHandler<SetGradeColumnCategoryCommand>
{
    public async Task Handle(SetGradeColumnCategoryCommand request, CancellationToken cancellationToken)
    {
        await GradebookLock.EnsureOwnerAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        await GradebookLock.EnsureOpenAsync(dbContext, request.ClassGroupId, cancellationToken);
        if (request.CategoryId is { } id
            && !await dbContext.GradeCategories.AnyAsync(c => c.Id == id && c.ClassGroupId == request.ClassGroupId, cancellationToken))
        {
            throw NotFoundException.For<GradeCategory>(id);
        }

        foreach (var grade in await dbContext.ProgressGrades
            .Where(g => g.ClassGroupId == request.ClassGroupId && g.Title == request.Title).ToListAsync(cancellationToken))
        {
            grade.SetCategory(request.CategoryId);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
