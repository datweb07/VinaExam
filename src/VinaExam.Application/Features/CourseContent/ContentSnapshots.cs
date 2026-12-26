using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

/// <summary>Portable copy of a course layout, used to duplicate sections, copy between classes and store templates.</summary>
internal sealed record ContentSnapshot(DateOnly AnchorDate, List<SectionSnapshot> Sections);

internal sealed record SectionSnapshot(
    Guid Key,
    string Title,
    string? Description,
    bool IsHidden,
    DateTimeOffset? AvailableFrom,
    List<ItemSnapshot> Items);

internal sealed record ItemSnapshot(
    Guid Key,
    ContentItemType Type,
    string? Title,
    string? Body,
    int Indent,
    ContentVisibility Visibility,
    DateTimeOffset? AvailableFrom,
    DateTimeOffset? AvailableUntil,
    ContentCompletionRule CompletionRule,
    decimal? CompletionMinScore,
    MaterialSnapshot? Material,
    AssignmentSnapshot? Assignment,
    Guid? ExamId,
    List<Guid> FileIds,
    List<PrerequisiteSnapshot> Prerequisites)
{
    /// <summary>
    /// Identifies what the item says, ignoring dates and visibility: those are expected to differ between classes,
    /// so changing them does not count as "edited by the teacher".
    /// </summary>
    public string ComputeHash()
    {
        var content = this with
        {
            Key = Guid.Empty,
            AvailableFrom = null,
            AvailableUntil = null,
            Visibility = ContentVisibility.Visible,
            Indent = 0,
            Prerequisites = [],
            Material = Material is null ? null : Material with { UnlockAt = null },
            Assignment = Assignment is null ? null : Assignment with { DueAt = default, OpensAt = null, CutoffAt = null, IsDraft = false },
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(content))));
    }
}

internal sealed record MaterialSnapshot(
    string Title, MaterialType Type, string Url, string? Description, DateTimeOffset? UnlockAt, string? AttachmentsJson);

internal sealed record AssignmentSnapshot(
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    decimal LatePenaltyPercentPerDay,
    bool AllowResubmission,
    Guid? RubricId,
    AssignmentGradeReleasePolicy GradeReleasePolicy,
    bool IsGroupAssignment,
    string? AttachmentsJson,
    bool IsDraft,
    DateTimeOffset? OpensAt,
    DateTimeOffset? CutoffAt,
    AssignmentSubmissionKinds Kinds,
    string? AllowedFileExtensions,
    int MaxFiles,
    int MaxSubmissions)
{
    // An assignment for selected students has no audience in another class: it starts as a draft there.
    public static AssignmentSnapshot From(Assignment a) => new(
        a.Title, a.Description, a.DueAt, a.MaxScore, a.AllowLateSubmission, a.LatePenaltyPercentPerDay,
        a.AllowResubmission, a.RubricId, a.GradeReleasePolicy, a.IsGroupAssignment, a.AttachmentsJson,
        a.IsDraft || a.OnlyForOverrides,
        a.OpensAt, a.CutoffAt, a.AllowedSubmissionKinds, a.AllowedFileExtensions, a.MaxFiles, a.MaxSubmissions);
}

internal sealed record PrerequisiteSnapshot(Guid? RequiredItemKey, Guid? RequiredSectionKey, decimal? MinScore);

internal sealed record MaterializeResult(int Sections, int Items, int Skipped);

internal static class ContentSnapshots
{
    /// <summary>Sessions, discussion topics, study groups and per-student exceptions belong to one class and are left out.</summary>
    public static async Task<ContentSnapshot> CaptureAsync(
        IAppDbContext dbContext,
        CourseContentState course,
        IReadOnlySet<Guid>? onlySectionIds,
        CancellationToken cancellationToken)
    {
        var anchor = await dbContext.ClassGroups.AsNoTracking()
            .Where(c => c.Id == course.ClassGroupId).Select(c => c.StartDate).SingleAsync(cancellationToken);
        var ownerIds = course.Items.Select(i => i.ReferenceId ?? i.Id).ToList();
        FileOwnerType[] ownerTypes = [FileOwnerType.Material, FileOwnerType.Assignment, FileOwnerType.ContentPage];
        var files = (await dbContext.FileAssetUsages.AsNoTracking()
            .Where(u => ownerTypes.Contains(u.OwnerType) && ownerIds.Contains(u.OwnerId))
            .OrderBy(u => u.SortOrder)
            .Select(u => new { u.OwnerId, u.FileAssetId })
            .ToListAsync(cancellationToken))
            .ToLookup(u => u.OwnerId, u => u.FileAssetId);

        Guid KeyOfItem(ClassContentItem item) => item.TemplateKey ?? item.Id;
        Guid KeyOfSection(ClassContentSection section) => section.TemplateKey ?? section.Id;
        var itemById = course.Items.ToDictionary(i => i.Id);
        var sectionById = course.Sections.ToDictionary(s => s.Id);

        var sections = course.Sections
            .Where(s => onlySectionIds is null || onlySectionIds.Contains(s.Id))
            .Select(s => new SectionSnapshot(
                KeyOfSection(s),
                s.Title,
                s.Description,
                s.IsHidden,
                s.AvailableFrom,
                course.Items.Where(i => i.SectionId == s.Id).Select(CaptureItem).OfType<ItemSnapshot>().ToList()))
            .ToList();
        return new ContentSnapshot(anchor, sections);

        ItemSnapshot? CaptureItem(ClassContentItem item)
        {
            MaterialSnapshot? material = null;
            AssignmentSnapshot? assignment = null;
            var isArchived = false;
            switch (item.Type)
            {
                case ContentItemType.Material when course.Materials.TryGetValue(item.ReferenceId!.Value, out var m):
                    isArchived = m.IsArchived;
                    material = new MaterialSnapshot(m.Title, m.Type, m.Url, m.Description, m.UnlockAt, m.AttachmentsJson);
                    break;
                case ContentItemType.Assignment when course.Assignments.TryGetValue(item.ReferenceId!.Value, out var a):
                    isArchived = a.IsArchived;
                    assignment = AssignmentSnapshot.From(a);
                    break;
                case ContentItemType.Exam when course.Exams.ContainsKey(item.ReferenceId!.Value):
                case ContentItemType.Page:
                case ContentItemType.Label:
                    break;
                default:
                    return null;
            }

            return new ItemSnapshot(
                KeyOfItem(item),
                item.Type,
                item.Title,
                item.Body,
                item.Indent,
                isArchived ? ContentVisibility.Hidden : item.Visibility,
                item.AvailableFrom,
                item.AvailableUntil,
                item.CompletionRule,
                item.CompletionMinScore,
                material,
                assignment,
                item.Type == ContentItemType.Exam ? item.ReferenceId : null,
                files[item.ReferenceId ?? item.Id].ToList(),
                course.Prerequisites
                    .Where(p => p.ItemId == item.Id)
                    .Select(p => new PrerequisiteSnapshot(
                        p.RequiredItemId is Guid ri && itemById.TryGetValue(ri, out var r) ? KeyOfItem(r) : null,
                        p.RequiredSectionId is Guid rs && sectionById.TryGetValue(rs, out var q) ? KeyOfSection(q) : null,
                        p.MinScore))
                    .Where(p => p.RequiredItemKey.HasValue || p.RequiredSectionKey.HasValue)
                    .ToList());
        }
    }

    /// <summary>
    /// Writes snapshot sections into a class through <paramref name="editor"/>. All dates move by
    /// <paramref name="offset"/>, so content that opened in week 3 opens in week 3 again instead of immediately (B9).
    /// </summary>
    public static async Task<MaterializeResult> MaterializeAsync(
        IAppDbContext dbContext,
        ClassContentEditor editor,
        IReadOnlyList<SectionSnapshot> sections,
        TimeSpan offset,
        DateTimeOffset now,
        bool recordTemplateKeys,
        int? position,
        CancellationToken cancellationToken)
    {
        var itemIds = new Dictionary<Guid, Guid>();
        var sectionIds = new Dictionary<Guid, Guid>();
        var pendingRules = new List<(Guid ItemId, PrerequisiteSnapshot Rule)>();
        var assignedExamIds = (await dbContext.Exams.AsNoTracking()
            .Where(e => e.AssignedClassGroupId == editor.ClassGroupId
                || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.ClassGroupId == editor.ClassGroupId))
            .Select(e => e.Id)
            .ToListAsync(cancellationToken)).ToHashSet();
        var examIds = sections.SelectMany(s => s.Items).Where(i => i.ExamId.HasValue).Select(i => i.ExamId!.Value).ToList();
        var existingExams = (await dbContext.Exams.AsNoTracking()
            .Where(e => examIds.Contains(e.Id)).Select(e => e.Id).ToListAsync(cancellationToken)).ToHashSet();
        var added = 0;
        var skipped = 0;

        foreach (var source in sections)
        {
            var section = editor.Sections.FirstOrDefault(s => recordTemplateKeys && s.TemplateKey == source.Key)
                ?? editor.AddSection(
                    ClassContentSection.Create(
                        editor.ClassGroupId,
                        source.Title,
                        0,
                        source.Description,
                        source.IsHidden,
                        source.AvailableFrom?.Add(offset),
                        templateKey: recordTemplateKeys ? source.Key : null),
                    position++);
            sectionIds[source.Key] = section.Id;

            foreach (var item in source.Items)
            {
                var order = editor.NextOrder(section.Id);
                var key = recordTemplateKeys ? item.Key : (Guid?)null;
                ClassContentItem? created;
                switch (item.Type)
                {
                    case ContentItemType.Material:
                    {
                        var material = CreateMaterial(editor, section.Title, item, offset);
                        dbContext.LearningMaterials.Add(material);
                        AddUsages(dbContext, FileOwnerType.Material, material.Id, item.FileIds);
                        created = ClassContentItem.CreateReference(
                            editor.ClassGroupId, section.Id, item.Type, material.Id, order, item.Visibility, key);
                        break;
                    }

                    case ContentItemType.Assignment:
                    {
                        var assignment = CreateAssignment(editor.ClassGroupId, editor.UserId, item.Assignment!, offset, now);
                        dbContext.Assignments.Add(assignment);
                        AddUsages(dbContext, FileOwnerType.Assignment, assignment.Id, item.FileIds);
                        created = ClassContentItem.CreateReference(
                            editor.ClassGroupId, section.Id, item.Type, assignment.Id, order, item.Visibility, key);
                        break;
                    }

                    case ContentItemType.Exam:
                    {
                        var examId = item.ExamId!.Value;
                        if (!existingExams.Contains(examId)
                            || editor.AllItems.Exists(i => i.Type == ContentItemType.Exam && i.ReferenceId == examId))
                        {
                            skipped++; // Deleted since, or already on this course page.
                            continue;
                        }

                        if (assignedExamIds.Add(examId))
                        {
                            dbContext.ExamAssignments.Add(ExamAssignment.ForClass(examId, editor.ClassGroupId, editor.UserId, now));
                        }

                        created = ClassContentItem.CreateReference(
                            editor.ClassGroupId, section.Id, item.Type, examId, order, item.Visibility, key);
                        break;
                    }

                    default:
                        created = ClassContentItem.CreateOwned(
                            editor.ClassGroupId, section.Id, item.Type, item.Title, item.Body, order, item.Visibility, key);
                        AddUsages(dbContext, FileOwnerType.ContentPage, created.Id, item.FileIds);
                        break;
                }

                created.Configure(
                    item.Visibility,
                    item.AvailableFrom?.Add(offset),
                    item.AvailableUntil?.Add(offset),
                    item.CompletionRule,
                    item.CompletionMinScore,
                    restrictedToStudyGroupId: null);
                created.MoveTo(section.Id, order, item.Indent);
                if (recordTemplateKeys)
                {
                    created.RecordTemplate(item.Key, item.ComputeHash());
                }

                editor.AddItem(created);
                itemIds[item.Key] = created.Id;
                pendingRules.AddRange(item.Prerequisites.Select(p => (created.Id, p)));
                added++;
            }
        }

        foreach (var (itemId, rule) in pendingRules)
        {
            Guid? requiredItem = rule.RequiredItemKey is Guid ik ? itemIds.GetValueOrDefault(ik) : null;
            Guid? requiredSection = rule.RequiredSectionKey is Guid sk ? sectionIds.GetValueOrDefault(sk) : null;
            if ((requiredItem ?? requiredSection ?? Guid.Empty) != Guid.Empty)
            {
                dbContext.ContentItemPrerequisites.Add(ContentItemPrerequisite.Create(
                    editor.ClassGroupId,
                    itemId,
                    requiredItem == Guid.Empty ? null : requiredItem,
                    requiredSection == Guid.Empty ? null : requiredSection,
                    rule.MinScore));
            }
        }

        return new MaterializeResult(sections.Count, added, skipped);
    }

    public static TimeSpan OffsetBetween(DateOnly from, DateOnly to) => TimeSpan.FromDays(to.DayNumber - from.DayNumber);

    private static LearningMaterial CreateMaterial(ClassContentEditor editor, string chapter, ItemSnapshot item, TimeSpan offset)
    {
        var source = item.Material!;
        return LearningMaterial.Create(
            editor.ClassGroupId,
            chapter,
            source.Title,
            source.Type,
            source.Url,
            editor.UserId,
            source.Description,
            unlockAt: source.UnlockAt?.Add(offset),
            attachmentsJson: source.AttachmentsJson);
    }

    public static Assignment CreateAssignment(
        Guid classGroupId, Guid teacherId, AssignmentSnapshot source, TimeSpan offset, DateTimeOffset now)
    {
        var dueAt = source.DueAt.Add(offset);
        var opensAt = source.OpensAt?.Add(offset);
        var cutoffAt = source.CutoffAt?.Add(offset);
        if (dueAt <= now)
        {
            // Never hand a class an assignment that is already overdue.
            dueAt = now.AddDays(7);
            opensAt = null;
            cutoffAt = null;
        }

        var assignment = Assignment.Create(
            classGroupId,
            source.Title,
            dueAt,
            source.MaxScore,
            source.AllowLateSubmission,
            teacherId,
            source.Description,
            source.LatePenaltyPercentPerDay,
            source.AllowResubmission,
            source.RubricId,
            source.GradeReleasePolicy);
        assignment.SetGroupAssignment(source.IsGroupAssignment);
        assignment.UpdateContent(source.Title, source.Description, source.AttachmentsJson);
        assignment.ConfigureSubmission(
            source.IsDraft,
            opensAt,
            cutoffAt,
            source.Kinds,
            source.AllowedFileExtensions?.Split(','),
            source.MaxFiles,
            source.MaxSubmissions,
            onlyForOverrides: false);
        return assignment;
    }

    public static void AddUsages(IAppDbContext dbContext, FileOwnerType type, Guid ownerId, IReadOnlyList<Guid> fileIds)
    {
        for (var i = 0; i < fileIds.Count; i++)
        {
            dbContext.FileAssetUsages.Add(FileAssetUsage.Create(fileIds[i], type, ownerId, i));
        }
    }
}
