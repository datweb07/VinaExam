using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

public sealed record ContentChangeDto(int Version, Guid? Id = null, int Skipped = 0);

internal static class ContentRules
{
    public static readonly string[] LinkSchemes = ["https://", "http://"];

    public static bool IsSafeLink(string? url) =>
        url is not null
        && (FileAssetUrls.TryParse(url).HasValue
            || (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"));
}

// --- Sections ---

public sealed record SaveContentSectionCommand(
    Guid ClassGroupId,
    int Version,
    Guid? SectionId,
    string Title,
    string? Description,
    bool IsHidden,
    DateTimeOffset? AvailableFrom,
    int? Position = null) : IRequest<ContentChangeDto>;

internal sealed class SaveContentSectionCommandValidator : AbstractValidator<SaveContentSectionCommand>
{
    public SaveContentSectionCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(ClassContentSection.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Position).GreaterThanOrEqualTo(0);
    }
}

internal sealed class SaveContentSectionCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<SaveContentSectionCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(SaveContentSectionCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        ClassContentSection section;
        if (request.SectionId is Guid id)
        {
            section = editor.GetSection(id);
            section.Update(request.Title, request.Description, request.IsHidden, request.AvailableFrom);
        }
        else
        {
            section = editor.AddSection(
                ClassContentSection.Create(
                    request.ClassGroupId, request.Title, 0, request.Description, request.IsHidden, request.AvailableFrom),
                request.Position);
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), section.Id);
    }
}

public enum ContentBulkAction
{
    Hide = 1,
    Show = 2,
    Remove = 3,
    Restore = 4,
    Move = 5,
    Duplicate = 6,
}

public sealed record BulkContentCommand(
    Guid ClassGroupId,
    int Version,
    ContentBulkAction Action,
    IReadOnlyList<Guid> SectionIds,
    IReadOnlyList<Guid> ItemIds,
    Guid? TargetSectionId = null) : IRequest<ContentChangeDto>;

internal sealed class BulkContentCommandValidator : AbstractValidator<BulkContentCommand>
{
    public BulkContentCommandValidator()
    {
        RuleFor(x => x.Action).IsInEnum();
        RuleFor(x => x).Must(x => x.SectionIds.Count + x.ItemIds.Count is > 0 and <= 500)
            .WithMessage("Select between 1 and 500 entries.");
        RuleFor(x => x.TargetSectionId).NotEmpty().When(x => x.Action == ContentBulkAction.Move);
    }
}

internal sealed class BulkContentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<BulkContentCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(BulkContentCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        Guid? createdId = null;
        var skipped = 0;

        if (request.Action == ContentBulkAction.Restore)
        {
            var sections = editor.AllSections.Where(s => s.IsDeleted && request.SectionIds.Contains(s.Id)).OrderBy(s => s.SortOrder).ToList();

            // Items removed together with the section come back with it; ones removed earlier stay removed.
            var items = editor.AllItems
                .Where(i => i.IsDeleted
                    && (request.ItemIds.Contains(i.Id)
                        || sections.Any(s => s.Id == i.SectionId && s.DeletedAt == i.DeletedAt)))
                .ToList();
            sections.ForEach(editor.RestoreSection);
            await editor.RestoreItemsAsync(items, cancellationToken);
            return new ContentChangeDto(await editor.SaveAsync(cancellationToken));
        }

        var selectedSections = request.SectionIds.Select(editor.GetSection).ToList();
        var selectedItems = request.ItemIds.Select(editor.GetItem).ToList();
        switch (request.Action)
        {
            case ContentBulkAction.Hide:
            case ContentBulkAction.Show:
                var hide = request.Action == ContentBulkAction.Hide;
                selectedSections.ForEach(s => s.SetHidden(hide));
                await editor.SetVisibilityAsync(
                    selectedItems, hide ? ContentVisibility.Hidden : ContentVisibility.Visible, cancellationToken);
                break;

            case ContentBulkAction.Remove:
                await editor.RemoveItemsAsync(selectedItems, cancellationToken);
                foreach (var section in selectedSections)
                {
                    await editor.RemoveSectionAsync(section, cancellationToken);
                }

                break;

            case ContentBulkAction.Move:
                var target = editor.GetSection(request.TargetSectionId!.Value);
                foreach (var item in selectedItems.OrderBy(i => i.SortOrder))
                {
                    item.MoveTo(target.Id, editor.NextOrder(target.Id), item.Indent);
                }

                break;

            case ContentBulkAction.Duplicate:
                (createdId, skipped) = await DuplicateAsync(editor, selectedSections, cancellationToken);
                break;
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), createdId, skipped);
    }

    private async Task<(Guid? Id, int Skipped)> DuplicateAsync(
        ClassContentEditor editor, List<ClassContentSection> sections, CancellationToken cancellationToken)
    {
        var course = await CourseContentState.LoadAsync(dbContext, editor.ClassGroupId, cancellationToken);
        Guid? firstId = null;
        var skipped = 0;
        foreach (var source in sections)
        {
            var snapshot = await ContentSnapshots.CaptureAsync(dbContext, course, new HashSet<Guid> { source.Id }, cancellationToken);
            var copyTitle = source.Title + " (2)";
            var copy = snapshot.Sections[0] with
            {
                Title = copyTitle.Length > ClassContentSection.MaxTitleLength ? source.Title : copyTitle,
                IsHidden = true, // Lets the teacher adjust the copy before the class sees it.
            };
            var position = editor.Sections.ToList().FindIndex(s => s.Id == source.Id) + 1;
            var result = await ContentSnapshots.MaterializeAsync(
                dbContext, editor, [copy], TimeSpan.Zero, timeProvider.GetUtcNow(), recordTemplateKeys: false, position, cancellationToken);
            skipped += result.Skipped + course.Items.Count(i => i.SectionId == source.Id) - copy.Items.Count;
            firstId ??= editor.Sections.ElementAt(position).Id;
        }

        return (firstId, skipped);
    }
}

// --- Order ---

public sealed record ContentOrderItem(Guid Id, int Indent = 0);

public sealed record ContentOrderSection(Guid Id, IReadOnlyList<ContentOrderItem> Items);

public sealed record ReorderContentCommand(Guid ClassGroupId, int Version, IReadOnlyList<ContentOrderSection> Sections)
    : IRequest<ContentChangeDto>;

internal sealed class ReorderContentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<ReorderContentCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(ReorderContentCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);

        // The whole layout must be listed exactly once, so a stale or partial request can never drop an item.
        var itemIds = request.Sections.SelectMany(s => s.Items).Select(i => i.Id).ToList();
        if (!SameSet(request.Sections.Select(s => s.Id).ToList(), editor.Sections.Select(s => s.Id).ToList())
            || !SameSet(itemIds, editor.Items.Select(i => i.Id).ToList()))
        {
            throw new ConflictException(
                "The course content was changed by someone else. Reload to see the latest version, then try again.",
                ErrorCodes.ConcurrencyConflict);
        }

        var itemById = editor.Items.ToDictionary(i => i.Id);
        for (var s = 0; s < request.Sections.Count; s++)
        {
            var section = request.Sections[s];
            editor.GetSection(section.Id).MoveTo(s);
            for (var i = 0; i < section.Items.Count; i++)
            {
                itemById[section.Items[i].Id].MoveTo(section.Id, i, section.Items[i].Indent);
            }
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken));
    }

    private static bool SameSet(List<Guid> requested, List<Guid> actual) =>
        requested.Count == actual.Count && requested.ToHashSet().SetEquals(actual);
}

// --- Items ---

public sealed record ContentMaterialInput(
    string Title,
    MaterialType Type,
    string? Url,
    string? Description,
    IReadOnlyList<Guid>? FileIds = null);

public sealed record AddContentItemCommand(
    Guid ClassGroupId,
    int Version,
    Guid SectionId,
    ContentItemType Type,
    Guid? ReferenceId = null,
    string? Title = null,
    string? Body = null,
    ContentMaterialInput? Material = null,
    ContentVisibility Visibility = ContentVisibility.Visible,
    int? Position = null) : IRequest<ContentChangeDto>;

internal sealed class AddContentItemCommandValidator : AbstractValidator<AddContentItemCommand>
{
    public AddContentItemCommandValidator()
    {
        RuleFor(x => x.SectionId).NotEmpty();
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.Title).MaximumLength(ClassContentItem.MaxTitleLength);
        RuleFor(x => x.Body).MaximumLength(200_000);
        RuleFor(x => x.Material!).SetValidator(new ContentMaterialInputValidator()).When(x => x.Material is not null);
        RuleFor(x => x).Must(x => x.ReferenceId.HasValue || x.Material is not null)
            .When(x => !ClassContentItem.OwnsContent(x.Type))
            .WithMessage("Choose existing content or enter new content.");
    }
}

internal sealed class ContentMaterialInputValidator : AbstractValidator<ContentMaterialInput>
{
    public ContentMaterialInputValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(250);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.Url).MaximumLength(1000);
        RuleFor(x => x.Url).Must(ContentRules.IsSafeLink)
            .When(x => x.FileIds is not { Count: > 0 })
            .WithMessage("Enter a full web address starting with https://.");
        RuleFor(x => x.FileIds).Must(f => f is null || f.Count <= 20).WithMessage("At most 20 files can be attached.");
    }
}

internal sealed class AddContentItemCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IRichTextSanitizer sanitizer,
    IFileAssetStore fileAssets,
    TimeProvider timeProvider) : IRequestHandler<AddContentItemCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(AddContentItemCommand request, CancellationToken cancellationToken)
    {
        // The automatic step skips the record being placed here, so it does not leave an empty "Bài tập" section behind.
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken, request.ReferenceId);
        var section = editor.GetSection(request.SectionId);
        var item = await CreateOrFindAsync(editor, section, request, cancellationToken);
        if (request.Position is int position)
        {
            var siblings = editor.Items.Where(i => i.SectionId == section.Id && i.Id != item.Id).ToList();
            siblings.Insert(Math.Clamp(position, 0, siblings.Count), item);
            for (var i = 0; i < siblings.Count; i++)
            {
                siblings[i].MoveTo(section.Id, i, siblings[i].Indent);
            }
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), item.Id);
    }

    private async Task<ClassContentItem> CreateOrFindAsync(
        ClassContentEditor editor,
        ClassContentSection section,
        AddContentItemCommand request,
        CancellationToken cancellationToken)
    {
        var order = editor.NextOrder(section.Id);
        if (ClassContentItem.OwnsContent(request.Type))
        {
            return editor.AddItem(ClassContentItem.CreateOwned(
                editor.ClassGroupId, section.Id, request.Type, request.Title, sanitizer.Sanitize(request.Body), order, request.Visibility));
        }

        if (request.Type == ContentItemType.Material && request.Material is { } input)
        {
            var url = input.FileIds is { Count: > 0 } files ? FileAssetUrls.ContentUrl(files[0]) : input.Url!;
            var material = LearningMaterial.Create(
                editor.ClassGroupId, section.Title, input.Title, input.Type, url, editor.UserId, input.Description, order);
            dbContext.LearningMaterials.Add(material);
            await fileAssets.SetUsagesAsync(FileOwnerType.Material, material.Id, input.FileIds ?? [], cancellationToken);
            return editor.AddItem(ClassContentItem.CreateReference(
                editor.ClassGroupId, section.Id, request.Type, material.Id, order, request.Visibility));
        }

        var referenceId = request.ReferenceId!.Value;
        await EnsureReferenceUsableAsync(editor, request.Type, referenceId, cancellationToken);
        var existing = editor.AllItems.Find(i => i.Type == request.Type && i.ReferenceId == referenceId && !i.IsDeleted)
            ?? editor.AllItems.Find(i => i.Type == request.Type && i.ReferenceId == referenceId);
        if (existing is null)
        {
            return editor.AddItem(ClassContentItem.CreateReference(
                editor.ClassGroupId, section.Id, request.Type, referenceId, order, request.Visibility));
        }

        existing.MoveTo(section.Id, order, 0);
        if (existing.IsDeleted)
        {
            await editor.RestoreItemsAsync([existing], cancellationToken);
        }

        await editor.SetVisibilityAsync([existing], request.Visibility, cancellationToken);
        return existing;
    }

    private async Task EnsureReferenceUsableAsync(
        ClassContentEditor editor, ContentItemType type, Guid id, CancellationToken cancellationToken)
    {
        var classId = editor.ClassGroupId;
        var found = type switch
        {
            ContentItemType.Material => await dbContext.LearningMaterials.AnyAsync(m => m.Id == id && m.ClassGroupId == classId, cancellationToken),
            ContentItemType.Assignment => await dbContext.Assignments.AnyAsync(a => a.Id == id && a.ClassGroupId == classId, cancellationToken),
            ContentItemType.OnlineSession => await dbContext.ClassSessions.AnyAsync(s => s.Id == id && s.ClassGroupId == classId, cancellationToken),
            ContentItemType.DiscussionTopic => await dbContext.ClassDiscussionPosts.AnyAsync(
                d => d.Id == id && d.ClassGroupId == classId && d.ParentPostId == null, cancellationToken),
            ContentItemType.Exam => await EnsureExamAssignedAsync(editor, id, cancellationToken),
            _ => false,
        };
        if (!found)
        {
            throw new NotFoundException($"The selected content '{id}' was not found in this class.");
        }
    }

    private async Task<bool> EnsureExamAssignedAsync(ClassContentEditor editor, Guid examId, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams.AsNoTracking()
            .Where(e => e.Id == examId && !e.IsTemplate)
            .Select(e => new
            {
                e.CreatedByTeacherId,
                IsAssigned = e.AssignedClassGroupId == editor.ClassGroupId
                    || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.ClassGroupId == editor.ClassGroupId),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (exam is null || (!exam.IsAssigned && !editor.IsAdmin && exam.CreatedByTeacherId != editor.UserId))
        {
            return false;
        }

        if (!exam.IsAssigned)
        {
            dbContext.ExamAssignments.Add(ExamAssignment.ForClass(examId, editor.ClassGroupId, editor.UserId, timeProvider.GetUtcNow()));
        }

        return true;
    }
}

public sealed record ContentPrerequisiteInput(Guid? RequiredItemId, Guid? RequiredSectionId, decimal? MinScore);

public sealed record UpdateContentItemCommand(
    Guid ClassGroupId,
    int Version,
    Guid ItemId,
    ContentVisibility Visibility,
    DateTimeOffset? AvailableFrom,
    DateTimeOffset? AvailableUntil,
    ContentCompletionRule CompletionRule,
    decimal? CompletionMinScore,
    Guid? RestrictedToStudyGroupId,
    IReadOnlyList<ContentPrerequisiteInput> Prerequisites,
    string? Title = null,
    string? Body = null,
    ContentMaterialInput? Material = null) : IRequest<ContentChangeDto>;

internal sealed class UpdateContentItemCommandValidator : AbstractValidator<UpdateContentItemCommand>
{
    public UpdateContentItemCommandValidator()
    {
        RuleFor(x => x.Visibility).IsInEnum();
        RuleFor(x => x.CompletionRule).IsInEnum();
        RuleFor(x => x.Title).MaximumLength(ClassContentItem.MaxTitleLength);
        RuleFor(x => x.Body).MaximumLength(200_000);
        RuleFor(x => x.Prerequisites).NotNull().Must(p => p.Count <= 20).WithMessage("At most 20 conditions are allowed.");
        RuleFor(x => x.Material!).SetValidator(new ContentMaterialInputValidator()).When(x => x.Material is not null);
    }
}

internal sealed class UpdateContentItemCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IRichTextSanitizer sanitizer,
    IFileAssetStore fileAssets) : IRequestHandler<UpdateContentItemCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(UpdateContentItemCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        var item = editor.GetItem(request.ItemId);

        if (request.RestrictedToStudyGroupId is Guid groupId
            && !await dbContext.ClassStudyGroups.AnyAsync(g => g.Id == groupId && g.ClassGroupId == editor.ClassGroupId, cancellationToken))
        {
            throw NotFoundException.For<ClassStudyGroup>(groupId);
        }

        item.Configure(
            request.Visibility,
            request.AvailableFrom,
            request.AvailableUntil,
            request.CompletionRule,
            request.CompletionMinScore,
            request.RestrictedToStudyGroupId);
        await editor.SetVisibilityAsync([item], request.Visibility, cancellationToken);

        if (ClassContentItem.OwnsContent(item.Type) && (request.Title is not null || request.Body is not null))
        {
            item.UpdateOwnedContent(request.Title ?? item.Title, request.Body is null ? item.Body : sanitizer.Sanitize(request.Body));
        }
        else if (item.Type == ContentItemType.Material)
        {
            var material = await dbContext.LearningMaterials.SingleAsync(m => m.Id == item.ReferenceId, cancellationToken);
            var input = request.Material
                ?? new ContentMaterialInput(material.Title, material.Type, material.Url, material.Description);
            var url = input.FileIds is { Count: > 0 } files ? FileAssetUrls.ContentUrl(files[0]) : input.Url!;

            // The opening time lives on the item from now on (the page shows the material's own time until then).
            material.Update(
                material.ChapterName, input.Title, input.Type, url, input.Description, material.SortOrder, null, material.AttachmentsJson);
            if (request.Material is not null)
            {
                await fileAssets.SetUsagesAsync(FileOwnerType.Material, material.Id, input.FileIds ?? [], cancellationToken);
            }
        }

        await SetPrerequisitesAsync(editor, item, request.Prerequisites, cancellationToken);
        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), item.Id);
    }

    private async Task SetPrerequisitesAsync(
        ClassContentEditor editor,
        ClassContentItem item,
        IReadOnlyList<ContentPrerequisiteInput> inputs,
        CancellationToken cancellationToken)
    {
        var all = await dbContext.ContentItemPrerequisites
            .Where(p => p.ClassGroupId == editor.ClassGroupId)
            .ToListAsync(cancellationToken);
        var created = inputs
            .DistinctBy(i => (i.RequiredItemId, i.RequiredSectionId))
            .Select(i =>
            {
                if (i.RequiredItemId is Guid requiredItem)
                {
                    editor.GetItem(requiredItem);
                }

                if (i.RequiredSectionId is Guid requiredSection)
                {
                    editor.GetSection(requiredSection);
                }

                return ContentItemPrerequisite.Create(editor.ClassGroupId, item.Id, i.RequiredItemId, i.RequiredSectionId, i.MinScore);
            })
            .ToList();
        var others = all.Where(p => p.ItemId != item.Id).ToList();
        if (CourseAccessEvaluator.HasCycle(editor.Items.ToList(), [.. others, .. created]))
        {
            throw new DomainException(
                "These conditions wait for each other, so nobody could ever open the content. Remove one of them.",
                ErrorCodes.PrerequisiteCycle);
        }

        dbContext.ContentItemPrerequisites.RemoveRange(all.Where(p => p.ItemId == item.Id));
        dbContext.ContentItemPrerequisites.AddRange(created);
    }
}

// --- Dates, copies ---

public sealed record ShiftContentDatesCommand(Guid ClassGroupId, int Version, int Days) : IRequest<ContentChangeDto>;

internal sealed class ShiftContentDatesCommandValidator : AbstractValidator<ShiftContentDatesCommand>
{
    public ShiftContentDatesCommandValidator() =>
        RuleFor(x => x.Days).InclusiveBetween(-730, 730).NotEqual(0);
}

internal sealed class ShiftContentDatesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<ShiftContentDatesCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(ShiftContentDatesCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        var offset = TimeSpan.FromDays(request.Days);
        foreach (var section in editor.Sections)
        {
            section.ShiftDates(offset);
        }

        foreach (var item in editor.Items)
        {
            item.ShiftDates(offset);
        }

        foreach (var material in await dbContext.LearningMaterials
            .Where(m => m.ClassGroupId == editor.ClassGroupId && m.UnlockAt != null).ToListAsync(cancellationToken))
        {
            material.ShiftDates(offset);
        }

        foreach (var assignment in await dbContext.Assignments
            .Where(a => a.ClassGroupId == editor.ClassGroupId).ToListAsync(cancellationToken))
        {
            assignment.ShiftDates(offset);
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken));
    }
}

/// <summary>Copies sections (or the whole page) from another class, moving dates by the difference in start dates.</summary>
public sealed record CopyContentCommand(
    Guid TargetClassGroupId,
    int Version,
    Guid SourceClassGroupId,
    IReadOnlyList<Guid>? SectionIds = null) : IRequest<ContentChangeDto>;

internal sealed class CopyContentCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<CopyContentCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(CopyContentCommand request, CancellationToken cancellationToken)
    {
        if (request.SourceClassGroupId == request.TargetClassGroupId)
        {
            throw new DomainException("Source and target classes must be different.");
        }

        await ClassContentEditor.EnsureCanEditAsync(dbContext, currentUser, request.SourceClassGroupId, cancellationToken);
        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, [request.SourceClassGroupId], cancellationToken);
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.TargetClassGroupId, request.Version, cancellationToken);
        var source = await CourseContentState.LoadAsync(dbContext, request.SourceClassGroupId, cancellationToken);
        var only = request.SectionIds is { Count: > 0 } ids ? ids.ToHashSet() : null;
        var snapshot = await ContentSnapshots.CaptureAsync(dbContext, source, only, cancellationToken);
        var start = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == request.TargetClassGroupId).Select(c => c.StartDate).SingleAsync(cancellationToken);
        var result = await ContentSnapshots.MaterializeAsync(
            dbContext,
            editor,
            snapshot.Sections,
            ContentSnapshots.OffsetBetween(snapshot.AnchorDate, start),
            timeProvider.GetUtcNow(),
            recordTemplateKeys: false,
            position: null,
            cancellationToken);
        var notPortable = source.Items.Count(i => only is null || only.Contains(i.SectionId)) - snapshot.Sections.Sum(s => s.Items.Count);
        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), Skipped: result.Skipped + notPortable);
    }
}

/// <summary>One section per lesson of the class lesson plan, with the material and assignment linked there (T10).</summary>
public sealed record CreateSectionsFromLessonPlanCommand(Guid ClassGroupId, int Version) : IRequest<ContentChangeDto>;

internal sealed class CreateSectionsFromLessonPlanCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<CreateSectionsFromLessonPlanCommand, ContentChangeDto>
{
    public async Task<ContentChangeDto> Handle(CreateSectionsFromLessonPlanCommand request, CancellationToken cancellationToken)
    {
        var editor = await ClassContentEditor.LoadAsync(
            dbContext, currentUser, tenantContext, request.ClassGroupId, request.Version, cancellationToken);
        var plan = await dbContext.LessonPlanItems.AsNoTracking()
            .Where(p => p.ClassGroupId == request.ClassGroupId)
            .OrderBy(p => p.OrderIndex).ThenBy(p => p.SessionNumber)
            .ToListAsync(cancellationToken);
        if (plan.Count == 0)
        {
            throw new DomainException("This class has no lesson plan yet.");
        }

        var skipped = 0;
        foreach (var lesson in plan)
        {
            if (editor.AllSections.Exists(s => s.LessonPlanItemId == lesson.Id))
            {
                skipped++;
                continue;
            }

            var section = editor.AddSection(ClassContentSection.Create(
                editor.ClassGroupId,
                lesson.Title.Length > ClassContentSection.MaxTitleLength ? lesson.Title[..ClassContentSection.MaxTitleLength] : lesson.Title,
                0,
                lesson.Objectives is { Length: > 2000 } objectives ? objectives[..2000] : lesson.Objectives,
                lessonPlanItemId: lesson.Id));
            foreach (var referenceId in new[] { lesson.LinkedMaterialId, lesson.LinkedAssignmentId })
            {
                if (editor.Items.FirstOrDefault(i => referenceId.HasValue && i.ReferenceId == referenceId) is { } linked)
                {
                    linked.MoveTo(section.Id, editor.NextOrder(section.Id), 0);
                }
            }
        }

        return new ContentChangeDto(await editor.SaveAsync(cancellationToken), Skipped: skipped);
    }
}
