using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CourseContent;

public sealed record CourseTemplateDto(
    Guid Id, Guid CourseId, string CourseName, string Name, int Version, int SectionCount, int ItemCount, DateTimeOffset UpdatedAt);

public sealed record GetCourseTemplatesQuery : IRequest<IReadOnlyList<CourseTemplateDto>>;

internal sealed class GetCourseTemplatesQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<GetCourseTemplatesQuery, IReadOnlyList<CourseTemplateDto>>
{
    public async Task<IReadOnlyList<CourseTemplateDto>> Handle(GetCourseTemplatesQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from t in dbContext.CourseContentTemplates.AsNoTracking()
            join c in dbContext.Courses.AsNoTracking() on t.CourseId equals c.Id
            orderby c.Name
            select new { Template = t, CourseName = c.Name })
            .ToListAsync(cancellationToken);
        return rows.Select(r =>
        {
            var snapshot = CourseTemplates.Parse(r.Template.SnapshotJson);
            return new CourseTemplateDto(
                r.Template.Id,
                r.Template.CourseId,
                r.CourseName,
                r.Template.Name,
                r.Template.Version,
                snapshot.Sections.Count,
                snapshot.Sections.Sum(s => s.Items.Count),
                r.Template.UpdatedAt ?? r.Template.CreatedAt);
        }).ToList();
    }
}

internal static class CourseTemplates
{
    public static ContentSnapshot Parse(string json) =>
        JsonSerializer.Deserialize<ContentSnapshot>(json) ?? throw new DomainException("This template cannot be read.");
}

/// <summary>Stores the current page of a class as the standard content of its course (replacing the previous one).</summary>
public sealed record SaveCourseTemplateCommand(Guid ClassGroupId, string Name) : IRequest<Guid>;

internal sealed class SaveCourseTemplateCommandValidator : AbstractValidator<SaveCourseTemplateCommand>
{
    public SaveCourseTemplateCommandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
}

internal sealed class SaveCourseTemplateCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<SaveCourseTemplateCommand, Guid>
{
    public async Task<Guid> Handle(SaveCourseTemplateCommand request, CancellationToken cancellationToken)
    {
        await ClassContentEditor.EnsureCanEditAsync(dbContext, currentUser, request.ClassGroupId, cancellationToken);
        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, [request.ClassGroupId], cancellationToken);
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var snapshot = await ContentSnapshots.CaptureAsync(dbContext, course, onlySectionIds: null, cancellationToken);
        if (snapshot.Sections.Count == 0)
        {
            throw new DomainException("This class has no content to save as a template.");
        }

        var courseId = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId).Select(c => c.CourseId).SingleAsync(cancellationToken);
        var json = JsonSerializer.Serialize(snapshot);
        var template = await dbContext.CourseContentTemplates.SingleOrDefaultAsync(t => t.CourseId == courseId, cancellationToken);
        if (template is null)
        {
            template = CourseContentTemplate.Create(courseId, request.Name, json);
            dbContext.CourseContentTemplates.Add(template);
        }
        else if (currentUser.Role != UserRole.Admin && template.CreatedBy != currentUser.UserId)
        {
            throw new ForbiddenException("Only an administrator or the author can replace this course template.");
        }
        else
        {
            template.Replace(request.Name, json);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return template.Id;
    }
}

public enum TemplateChangeKind
{
    Add = 1,
    Update = 2,

    /// <summary>The teacher changed or removed it in this class, so the template leaves it alone.</summary>
    KeepTeacherVersion = 3,

    Unchanged = 4,
}

public sealed record TemplateChangeDto(string SectionTitle, string ItemTitle, ContentItemType Type, TemplateChangeKind Change);

/// <summary>With <paramref name="Apply"/> false this only reports what would change.</summary>
public sealed record ApplyCourseTemplateCommand(Guid ClassGroupId, Guid TemplateId, int Version, bool Apply)
    : IRequest<ApplyCourseTemplateResultDto>;

public sealed record ApplyCourseTemplateResultDto(int Version, bool Applied, IReadOnlyList<TemplateChangeDto> Changes);

internal sealed class ApplyCourseTemplateCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<ApplyCourseTemplateCommand, ApplyCourseTemplateResultDto>
{
    public async Task<ApplyCourseTemplateResultDto> Handle(ApplyCourseTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = await dbContext.CourseContentTemplates.AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TemplateId, cancellationToken)
            ?? throw NotFoundException.For<CourseContentTemplate>(request.TemplateId);
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        var group = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId).Select(c => new { c.CourseId, c.StartDate }).SingleAsync(cancellationToken);
        if (group.CourseId != template.CourseId)
        {
            throw new DomainException("This template belongs to another course.");
        }

        var snapshot = CourseTemplates.Parse(template.SnapshotJson);
        var course = await CourseContentState.LoadAsync(dbContext, request.ClassGroupId, cancellationToken);
        var currentHashes = (await ContentSnapshots.CaptureAsync(dbContext, course, null, cancellationToken)).Sections
            .SelectMany(s => s.Items)
            .GroupBy(i => i.Key)
            .ToDictionary(g => g.Key, g => g.First().ComputeHash());

        var changes = new List<TemplateChangeDto>();
        var toAdd = new List<SectionSnapshot>();
        var toUpdate = new List<(ClassContentItem Item, ItemSnapshot Source)>();
        foreach (var section in snapshot.Sections)
        {
            var newItems = new List<ItemSnapshot>();
            foreach (var source in section.Items)
            {
                // The class the template was saved from has no template keys: its own item IDs are the keys.
                var existing = editor.AllItems.Find(i => i.TemplateKey == source.Key || i.Id == source.Key);
                var change = Compare(existing, source);
                changes.Add(new TemplateChangeDto(section.Title, TitleOf(source), source.Type, change));
                if (change == TemplateChangeKind.Add)
                {
                    newItems.Add(source);
                }
                else if (change == TemplateChangeKind.Update)
                {
                    toUpdate.Add((existing!, source));
                }
            }

            var sectionExists = editor.AllSections.Exists(s => s.TemplateKey == section.Key || s.Id == section.Key);
            if (newItems.Count > 0 || !sectionExists)
            {
                toAdd.Add(section with { Items = newItems });
            }
        }

        if (!request.Apply)
        {
            return new ApplyCourseTemplateResultDto(editor.Layout.Version, false, changes);
        }

        var offset = ContentSnapshots.OffsetBetween(snapshot.AnchorDate, group.StartDate);
        await ContentSnapshots.MaterializeAsync(
            dbContext, editor, toAdd, offset, timeProvider.GetUtcNow(), recordTemplateKeys: true, position: null, cancellationToken);
        foreach (var (item, source) in toUpdate)
        {
            await UpdateAsync(item, source, cancellationToken);
        }

        editor.Layout.RecordTemplate(template.Id, template.Version);
        return new ApplyCourseTemplateResultDto(await editor.SaveAsync(cancellationToken), true, changes);

        TemplateChangeKind Compare(ClassContentItem? existing, ItemSnapshot source)
        {
            if (existing is null)
            {
                return TemplateChangeKind.Add;
            }

            if (existing.IsDeleted)
            {
                return TemplateChangeKind.KeepTeacherVersion;
            }

            var current = currentHashes.GetValueOrDefault(source.Key);
            if (current == source.ComputeHash())
            {
                return TemplateChangeKind.Unchanged;
            }

            return existing.TemplateHash is not null && current == existing.TemplateHash
                ? TemplateChangeKind.Update
                : TemplateChangeKind.KeepTeacherVersion;
        }
    }

    private static string TitleOf(ItemSnapshot item) =>
        item.Title ?? item.Material?.Title ?? item.Assignment?.Title ?? string.Empty;

    private async Task UpdateAsync(ClassContentItem item, ItemSnapshot source, CancellationToken cancellationToken)
    {
        switch (item.Type)
        {
            case ContentItemType.Material:
            {
                var material = await dbContext.LearningMaterials.SingleAsync(m => m.Id == item.ReferenceId, cancellationToken);
                var s = source.Material!;
                material.Update(
                    material.ChapterName, s.Title, s.Type, s.Url, s.Description, material.SortOrder, material.UnlockAt, s.AttachmentsJson);
                await ReplaceFilesAsync(FileOwnerType.Material, material.Id, source.FileIds, cancellationToken);
                break;
            }

            case ContentItemType.Assignment:
            {
                // Only wording and files: dates, scoring and limits may already be shaping student work.
                var assignment = await dbContext.Assignments.SingleAsync(a => a.Id == item.ReferenceId, cancellationToken);
                assignment.UpdateContent(source.Assignment!.Title, source.Assignment.Description, source.Assignment.AttachmentsJson);
                await ReplaceFilesAsync(FileOwnerType.Assignment, assignment.Id, source.FileIds, cancellationToken);
                break;
            }

            case ContentItemType.Page or ContentItemType.Label:
                item.UpdateOwnedContent(source.Title, source.Body);
                await ReplaceFilesAsync(FileOwnerType.ContentPage, item.Id, source.FileIds, cancellationToken);
                break;
        }

        item.RecordTemplate(source.Key, source.ComputeHash());
    }

    private async Task ReplaceFilesAsync(FileOwnerType type, Guid ownerId, List<Guid> fileIds, CancellationToken cancellationToken)
    {
        dbContext.FileAssetUsages.RemoveRange(await dbContext.FileAssetUsages
            .Where(u => u.OwnerType == type && u.OwnerId == ownerId).ToListAsync(cancellationToken));
        dbContext.FileAssetUsages.AddRange(fileIds.Select((id, index) => FileAssetUsage.Create(id, type, ownerId, index)));
    }
}
