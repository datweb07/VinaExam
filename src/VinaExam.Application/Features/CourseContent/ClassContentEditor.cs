using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.CourseContent;

/// <summary>
/// Tracked course layout for one change: checks permission and version, keeps orders contiguous and bumps the
/// version on save. Every structural command goes through it, so none can forget the conflict check.
/// </summary>
internal sealed class ClassContentEditor
{
    private readonly IAppDbContext _dbContext;
    private readonly HashSet<Guid> _removedIds = [];

    private ClassContentEditor(IAppDbContext dbContext, Guid userId, bool isAdmin, Guid classId)
    {
        _dbContext = dbContext;
        UserId = userId;
        IsAdmin = isAdmin;
        ClassGroupId = classId;
    }

    public Guid UserId { get; }

    public bool IsAdmin { get; }

    public Guid ClassGroupId { get; }

    public ClassContentLayout Layout { get; private set; } = null!;

    /// <summary>Live and removed rows; removed ones are needed to restore them.</summary>
    public List<ClassContentSection> AllSections { get; private set; } = [];

    public List<ClassContentItem> AllItems { get; private set; } = [];

    public IEnumerable<ClassContentSection> Sections => AllSections.Where(s => IsLive(s.Id, s.IsDeleted)).OrderBy(s => s.SortOrder);

    public IEnumerable<ClassContentItem> Items => AllItems.Where(i => IsLive(i.Id, i.IsDeleted)).OrderBy(i => i.SortOrder);

    public static async Task EnsureCanEditAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        Guid classId,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (!await dbContext.ClassGroups.AnyAsync(c => c.Id == classId, cancellationToken))
        {
            throw NotFoundException.For<ClassGroup>(classId);
        }

        if (currentUser.Role is not (UserRole.Teacher or UserRole.Admin)
            || !await TeacherScopeHelper.HasClassPermissionAsync(
                dbContext, userId, currentUser.Role == UserRole.Admin, classId, ClassTaCapability.ManageMaterials, cancellationToken))
        {
            throw new ForbiddenException("You cannot change the content of this class.");
        }
    }

    // version: The version the change was based on; null skips the check (server-side copies only).
    public static async Task<ClassContentEditor> LoadAsync(
        IAppDbContext dbContext,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        Guid classId,
        int? version,
        CancellationToken cancellationToken,
        Guid? exceptReferenceId = null)
    {
        await EnsureCanEditAsync(dbContext, currentUser, classId, cancellationToken);
        await ClassContentSynchronizer.EnsureSyncedAsync(dbContext, tenantContext, [classId], cancellationToken, exceptReferenceId);

        var editor = new ClassContentEditor(dbContext, currentUser.UserId!.Value, currentUser.Role == UserRole.Admin, classId)
        {
            Layout = await dbContext.ClassContentLayouts.SingleAsync(l => l.ClassGroupId == classId, cancellationToken),
            AllSections = await dbContext.ClassContentSections.IncludeSoftDeletedForTenant(tenantContext)
                .Where(s => s.ClassGroupId == classId).ToListAsync(cancellationToken),
            AllItems = await dbContext.ClassContentItems.IncludeSoftDeletedForTenant(tenantContext)
                .Where(i => i.ClassGroupId == classId).ToListAsync(cancellationToken),
        };
        if (version.HasValue)
        {
            editor.Layout.EnsureVersion(version.Value);
        }

        return editor;
    }

    public ClassContentSection GetSection(Guid id) =>
        Sections.FirstOrDefault(s => s.Id == id) ?? throw NotFoundException.For<ClassContentSection>(id);

    public ClassContentItem GetItem(Guid id) =>
        Items.FirstOrDefault(i => i.Id == id) ?? throw NotFoundException.For<ClassContentItem>(id);

    public void RestoreSection(ClassContentSection section)
    {
        section.MoveTo(Sections.Select(s => s.SortOrder + 1).DefaultIfEmpty(0).Max());
        _dbContext.RestoreSoftDeleted(section);
    }

    public ClassContentSection AddSection(ClassContentSection section, int? position = null)
    {
        var live = Sections.ToList();
        live.Insert(Math.Clamp(position ?? live.Count, 0, live.Count), section);
        AllSections.Add(section);
        _dbContext.ClassContentSections.Add(section);
        for (var i = 0; i < live.Count; i++)
        {
            live[i].MoveTo(i);
        }

        return section;
    }

    public ClassContentItem AddItem(ClassContentItem item)
    {
        AllItems.Add(item);
        _dbContext.ClassContentItems.Add(item);
        return item;
    }

    public int NextOrder(Guid sectionId) =>
        Items.Where(i => i.SectionId == sectionId).Select(i => i.SortOrder + 1).DefaultIfEmpty(0).Max();

    /// <summary>Hiding goes to the record as well, so the flat lists and the course page always agree.</summary>
    public async Task SetVisibilityAsync(
        IReadOnlyCollection<ClassContentItem> items,
        ContentVisibility visibility,
        CancellationToken cancellationToken)
    {
        foreach (var item in items)
        {
            item.SetVisibility(visibility);
        }

        if (visibility != ContentVisibility.Hidden)
        {
            await SetReferencesArchivedAsync(items, archived: false, cancellationToken);
        }
    }

    public async Task SetReferencesArchivedAsync(
        IReadOnlyCollection<ClassContentItem> items,
        bool archived,
        CancellationToken cancellationToken)
    {
        var materialIds = items.Where(i => i.Type == ContentItemType.Material).Select(i => i.ReferenceId).ToList();
        if (materialIds.Count > 0)
        {
            foreach (var material in await _dbContext.LearningMaterials
                .Where(m => materialIds.Contains(m.Id) && m.IsArchived != archived).ToListAsync(cancellationToken))
            {
                material.SetArchived(archived);
            }
        }

        var assignmentIds = items.Where(i => i.Type == ContentItemType.Assignment).Select(i => i.ReferenceId).ToList();
        if (assignmentIds.Count > 0)
        {
            foreach (var assignment in await _dbContext.Assignments
                .Where(a => assignmentIds.Contains(a.Id) && a.IsArchived != archived).ToListAsync(cancellationToken))
            {
                assignment.SetArchived(archived);
            }
        }
    }

    /// <summary>
    /// Takes items off the page. Submissions, attempts and scores are never touched: a material, or an assignment
    /// nobody has handed in, is also archived so it does not linger in the flat lists; anything with student work stays.
    /// </summary>
    public async Task RemoveItemsAsync(IReadOnlyCollection<ClassContentItem> items, CancellationToken cancellationToken)
    {
        var assignmentIds = items.Where(i => i.Type == ContentItemType.Assignment).Select(i => i.ReferenceId!.Value).ToList();
        var withWork = assignmentIds.Count == 0
            ? []
            : (await _dbContext.AssignmentSubmissions.AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId))
                .Select(s => s.AssignmentId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet();

        var alreadyArchived = (await _dbContext.LearningMaterials.AsNoTracking()
            .Where(m => m.ClassGroupId == ClassGroupId && m.IsArchived).Select(m => m.Id).ToListAsync(cancellationToken))
            .Concat(await _dbContext.Assignments.AsNoTracking()
                .Where(a => a.ClassGroupId == ClassGroupId && a.IsArchived).Select(a => a.Id).ToListAsync(cancellationToken))
            .ToHashSet();

        var toArchive = items
            .Where(i => i.Type == ContentItemType.Material
                || (i.Type == ContentItemType.Assignment && !withWork.Contains(i.ReferenceId!.Value)))
            .ToList();
        await SetReferencesArchivedAsync(toArchive, archived: true, cancellationToken);
        foreach (var item in items)
        {
            item.MarkRemoval(toArchive.Contains(item) && !alreadyArchived.Contains(item.ReferenceId!.Value));
            _removedIds.Add(item.Id);
            _dbContext.ClassContentItems.Remove(item); // Soft-deleted by AuditableEntityInterceptor.
        }
    }

    public async Task RemoveSectionAsync(ClassContentSection section, CancellationToken cancellationToken)
    {
        await RemoveItemsAsync(Items.Where(i => i.SectionId == section.Id).ToList(), cancellationToken);
        _removedIds.Add(section.Id);
        _dbContext.ClassContentSections.Remove(section);
    }

    private bool IsLive(Guid id, bool isDeleted) => !isDeleted && !_removedIds.Contains(id);

    public async Task RestoreItemsAsync(IReadOnlyCollection<ClassContentItem> items, CancellationToken cancellationToken)
    {
        await SetReferencesArchivedAsync(items.Where(i => i.ArchivedReferenceOnRemoval).ToList(), archived: false, cancellationToken);
        foreach (var item in items)
        {
            if (Sections.All(s => s.Id != item.SectionId))
            {
                var target = Sections.FirstOrDefault() ?? AddSection(ClassContentSection.Create(ClassGroupId, "Nội dung", 0));
                item.MoveTo(target.Id, NextOrder(target.Id), item.Indent);
            }

            item.MarkRemoval(false);
            _dbContext.RestoreSoftDeleted(item);
        }
    }

    public async Task<int> SaveAsync(CancellationToken cancellationToken)
    {
        // Contiguous orders per section: no gaps or duplicates whatever the change was.
        foreach (var group in Items.GroupBy(i => i.SectionId))
        {
            var order = 0;
            foreach (var item in group.OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAt == default ? DateTimeOffset.MaxValue : i.CreatedAt).ToList())
            {
                item.MoveTo(item.SectionId, order++, item.Indent);
            }
        }

        Layout.Bump();
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Layout.Version;
    }
}
