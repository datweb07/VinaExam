using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Lms;

namespace VinaExam.Application.Features.CourseContent;

/// <summary>
/// Gives every existing material, assignment and class exam a place on the course page. Runs when a page is opened
/// and adds only what has no item yet, so repeating it never creates duplicates and items the teacher removed
/// (soft-deleted rows) never come back.
/// </summary>
internal static class ClassContentSynchronizer
{
    public const string AssignmentsSection = "Bài tập";
    public const string ExamsSection = "Kiểm tra";

    public static async Task EnsureSyncedAsync(
        IAppDbContext dbContext,
        ITenantContext tenantContext,
        IReadOnlyCollection<Guid> classIds,
        CancellationToken cancellationToken,
        Guid? exceptReferenceId = null)
    {
        // Loaded separately: IgnoreQueryFilters inside a subquery would switch the filters off for the whole query.
        var known = (await dbContext.ClassContentItems.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
            .Where(i => classIds.Contains(i.ClassGroupId) && i.ReferenceId != null)
            .Select(i => new { i.ClassGroupId, i.Type, ReferenceId = i.ReferenceId!.Value })
            .ToListAsync(cancellationToken))
            .Select(i => (i.ClassGroupId, i.Type, i.ReferenceId))
            .ToHashSet();

        var materials = await dbContext.LearningMaterials.AsNoTracking()
            .Where(m => classIds.Contains(m.ClassGroupId))
            .OrderBy(m => m.ChapterName).ThenBy(m => m.SortOrder).ThenBy(m => m.CreatedAt)
            .Select(m => new Pending(m.ClassGroupId, m.ChapterName, ContentItemType.Material, m.Id, m.IsArchived))
            .ToListAsync(cancellationToken);
        var assignments = await dbContext.Assignments.AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId))
            .OrderBy(a => a.DueAt).ThenBy(a => a.CreatedAt)
            .Select(a => new Pending(a.ClassGroupId, AssignmentsSection, ContentItemType.Assignment, a.Id, a.IsArchived))
            .ToListAsync(cancellationToken);
        var exams = (await (
            from c in dbContext.ClassGroups.AsNoTracking()
            from e in dbContext.Exams.AsNoTracking()
            where classIds.Contains(c.Id)
                && !e.IsTemplate
                && (e.AssignedClassGroupId == c.Id || dbContext.ExamAssignments.Any(a => a.ExamId == e.Id && a.ClassGroupId == c.Id))
            orderby e.StartsAt, e.CreatedAt
            select new { ClassId = c.Id, e.Id, e.IsArchived })
            .ToListAsync(cancellationToken))
            .Select(e => new Pending(e.ClassId, ExamsSection, ContentItemType.Exam, e.Id, e.IsArchived));

        var pending = materials.Concat(assignments).Concat(exams)
            .Where(p => p.ReferenceId != exceptReferenceId && !known.Contains((p.ClassId, p.Type, p.ReferenceId)))
            .ToList();
        var layouts = await dbContext.ClassContentLayouts.AsNoTracking()
            .Where(l => classIds.Contains(l.ClassGroupId))
            .Select(l => l.ClassGroupId)
            .ToListAsync(cancellationToken);
        var missingLayouts = classIds.Except(layouts).ToList();
        if (pending.Count == 0 && missingLayouts.Count == 0)
        {
            return;
        }

        dbContext.ClassContentLayouts.AddRange(missingLayouts.Select(ClassContentLayout.Create));

        var affected = pending.Select(p => p.ClassId).Distinct().ToList();
        var sections = await dbContext.ClassContentSections.AsNoTracking()
            .Where(s => affected.Contains(s.ClassGroupId))
            .ToListAsync(cancellationToken);
        var lastOrders = (await dbContext.ClassContentItems.AsNoTracking()
            .Where(i => affected.Contains(i.ClassGroupId))
            .GroupBy(i => i.SectionId)
            .Select(g => new { g.Key, Last = g.Max(i => i.SortOrder) })
            .ToListAsync(cancellationToken))
            .ToDictionary(x => x.Key, x => x.Last);

        foreach (var entry in pending)
        {
            var title = entry.SectionTitle.Length > ClassContentSection.MaxTitleLength
                ? entry.SectionTitle[..ClassContentSection.MaxTitleLength]
                : entry.SectionTitle;
            var section = sections.Find(s => s.ClassGroupId == entry.ClassId
                && string.Equals(s.Title, title, StringComparison.OrdinalIgnoreCase));
            if (section is null)
            {
                var order = sections.Where(s => s.ClassGroupId == entry.ClassId).Select(s => s.SortOrder + 1).DefaultIfEmpty(0).Max();
                section = ClassContentSection.Create(entry.ClassId, title, order);
                sections.Add(section);
                dbContext.ClassContentSections.Add(section);
            }

            var itemOrder = lastOrders.TryGetValue(section.Id, out var last) ? last + 1 : 0;
            lastOrders[section.Id] = itemOrder;
            dbContext.ClassContentItems.Add(ClassContentItem.CreateReference(
                entry.ClassId,
                section.Id,
                entry.Type,
                entry.ReferenceId,
                itemOrder,
                entry.IsArchived ? ContentVisibility.Hidden : ContentVisibility.Visible));
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (!cancellationToken.IsCancellationRequested)
        {
            // Another request synchronised the same class first; the unique indexes kept its rows, drop ours.
            dbContext.ClearChangeTracker();
        }
    }

    private sealed record Pending(Guid ClassId, string SectionTitle, ContentItemType Type, Guid ReferenceId, bool IsArchived);
}
