using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.TeacherPortal;

// --- 1. Grading Rubrics (Pro: grading.rubrics) ---

public sealed record GradingRubricDto(
    Guid Id,
    string Title,
    string? Description,
    Guid? SubjectId,
    decimal MaxTotalPoints,
    string CriteriaJson,
    Guid CreatedByTeacherId,
    string CreatedByTeacherName,
    bool IsSharedWithTenant,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record GetGradingRubricsQuery(Guid? SubjectId = null) : IRequest<IReadOnlyList<GradingRubricDto>>;

internal sealed class GetGradingRubricsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetGradingRubricsQuery, IReadOnlyList<GradingRubricDto>>
{
    public async Task<IReadOnlyList<GradingRubricDto>> Handle(
        GetGradingRubricsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var query =
            from r in dbContext.GradingRubrics.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
                on r.CreatedByTeacherId equals u.Id into authorJoin
            from author in authorJoin.DefaultIfEmpty()
            where isAdmin || r.CreatedByTeacherId == userId || r.IsSharedWithTenant
            select new { Rubric = r, AuthorName = author != null ? author.FullName : string.Empty };

        if (request.SubjectId.HasValue)
        {
            query = query.Where(x => x.Rubric.SubjectId == request.SubjectId.Value);
        }

        return await query
            .OrderByDescending(x => x.Rubric.UpdatedAt ?? x.Rubric.CreatedAt)
            .Select(x => new GradingRubricDto(
                x.Rubric.Id,
                x.Rubric.Title,
                x.Rubric.Description,
                x.Rubric.SubjectId,
                x.Rubric.MaxTotalPoints,
                x.Rubric.CriteriaJson,
                x.Rubric.CreatedByTeacherId,
                x.AuthorName,
                x.Rubric.IsSharedWithTenant,
                x.Rubric.CreatedAt,
                x.Rubric.UpdatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateGradingRubricCommand(
    string Title,
    string? Description,
    Guid? SubjectId,
    decimal MaxTotalPoints,
    string CriteriaJson,
    bool IsSharedWithTenant) : IRequest<GradingRubricDto>;

internal sealed class CreateGradingRubricCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<CreateGradingRubricCommand, GradingRubricDto>
{
    public async Task<GradingRubricDto> Handle(CreateGradingRubricCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var entity = GradingRubric.Create(
            request.Title,
            request.MaxTotalPoints,
            request.CriteriaJson,
            teacherId,
            request.SubjectId,
            request.Description,
            request.IsSharedWithTenant);

        dbContext.GradingRubrics.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new GradingRubricDto(
            entity.Id,
            entity.Title,
            entity.Description,
            entity.SubjectId,
            entity.MaxTotalPoints,
            entity.CriteriaJson,
            entity.CreatedByTeacherId,
            currentUser.Email ?? string.Empty,
            entity.IsSharedWithTenant,
            entity.CreatedAt,
            entity.UpdatedAt);
    }
}

public sealed record UpdateGradingRubricCommand(
    Guid RubricId,
    string Title,
    string? Description,
    Guid? SubjectId,
    decimal MaxTotalPoints,
    string CriteriaJson,
    bool IsSharedWithTenant) : IRequest<GradingRubricDto>;

internal sealed class UpdateGradingRubricCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<UpdateGradingRubricCommand, GradingRubricDto>
{
    public async Task<GradingRubricDto> Handle(UpdateGradingRubricCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var entity = await dbContext.GradingRubrics
            .SingleOrDefaultAsync(r => r.Id == request.RubricId, cancellationToken)
            ?? throw NotFoundException.For<GradingRubric>(request.RubricId);

        if (currentUser.Role != UserRole.Admin && entity.CreatedByTeacherId != userId)
        {
            throw new ForbiddenException("You can only edit rubrics that you created.");
        }

        entity.Update(
            request.Title,
            request.MaxTotalPoints,
            request.CriteriaJson,
            request.SubjectId,
            request.Description,
            request.IsSharedWithTenant);

        await dbContext.SaveChangesAsync(cancellationToken);

        return new GradingRubricDto(
            entity.Id,
            entity.Title,
            entity.Description,
            entity.SubjectId,
            entity.MaxTotalPoints,
            entity.CriteriaJson,
            entity.CreatedByTeacherId,
            currentUser.Email ?? string.Empty,
            entity.IsSharedWithTenant,
            entity.CreatedAt,
            entity.UpdatedAt);
    }
}

public sealed record CloneGradingRubricCommand(Guid RubricId, string? NewTitle = null) : IRequest<GradingRubricDto>;

internal sealed class CloneGradingRubricCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<CloneGradingRubricCommand, GradingRubricDto>
{
    public async Task<GradingRubricDto> Handle(CloneGradingRubricCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var source = await dbContext.GradingRubrics
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == request.RubricId, cancellationToken)
            ?? throw NotFoundException.For<GradingRubric>(request.RubricId);

        if (currentUser.Role != UserRole.Admin && source.CreatedByTeacherId != userId && !source.IsSharedWithTenant)
        {
            throw new ForbiddenException("You do not have access to clone this rubric.");
        }

        var clone = source.CloneForTeacher(userId, request.NewTitle);
        dbContext.GradingRubrics.Add(clone);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new GradingRubricDto(
            clone.Id,
            clone.Title,
            clone.Description,
            clone.SubjectId,
            clone.MaxTotalPoints,
            clone.CriteriaJson,
            clone.CreatedByTeacherId,
            currentUser.Email ?? string.Empty,
            clone.IsSharedWithTenant,
            clone.CreatedAt,
            clone.UpdatedAt);
    }
}

public sealed record DeleteGradingRubricCommand(Guid RubricId) : IRequest;

internal sealed class DeleteGradingRubricCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<DeleteGradingRubricCommand>
{
    public async Task Handle(DeleteGradingRubricCommand request, CancellationToken cancellationToken)
    {
        await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var entity = await dbContext.GradingRubrics
            .SingleOrDefaultAsync(r => r.Id == request.RubricId, cancellationToken)
            ?? throw NotFoundException.For<GradingRubric>(request.RubricId);

        if (currentUser.Role != UserRole.Admin && entity.CreatedByTeacherId != userId)
        {
            throw new ForbiddenException("You can only delete rubrics that you created.");
        }

        dbContext.GradingRubrics.Remove(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 2. Comment Bank (Free: lms.core) ---

public sealed record CommentBankEntryDto(
    Guid Id,
    string Title,
    string Content,
    string Category,
    string? TagsCsv,
    Guid OwnerTeacherId,
    bool IsSharedWithTenant,
    int UsageCount,
    DateTimeOffset CreatedAt);

public sealed record GetCommentBankQuery(string? Search = null, string? Category = null)
    : IRequest<IReadOnlyList<CommentBankEntryDto>>;

internal sealed class GetCommentBankQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetCommentBankQuery, IReadOnlyList<CommentBankEntryDto>>
{
    public async Task<IReadOnlyList<CommentBankEntryDto>> Handle(
        GetCommentBankQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var isAdmin = currentUser.Role == UserRole.Admin;

        var query = dbContext.CommentBankEntries
            .AsNoTracking()
            .Where(c => isAdmin || c.OwnerTeacherId == userId || c.IsSharedWithTenant);

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var cat = request.Category.Trim();
            query = query.Where(c => c.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(c =>
                c.Title.ToLower().Contains(term)
                || c.Content.ToLower().Contains(term)
                || (c.TagsCsv != null && c.TagsCsv.ToLower().Contains(term)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        return await query
            .OrderByDescending(c => c.UsageCount)
            .ThenByDescending(c => c.CreatedAt)
            .Take(200)
            .Select(c => new CommentBankEntryDto(
                c.Id,
                c.Title,
                c.Content,
                c.Category,
                c.TagsCsv,
                c.OwnerTeacherId,
                c.IsSharedWithTenant,
                c.UsageCount,
                c.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateCommentBankEntryCommand(
    string Title,
    string Content,
    string? Category,
    string? TagsCsv,
    bool IsSharedWithTenant) : IRequest<CommentBankEntryDto>;

internal sealed class CreateCommentBankEntryCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateCommentBankEntryCommand, CommentBankEntryDto>
{
    public async Task<CommentBankEntryDto> Handle(CreateCommentBankEntryCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entry = CommentBankEntry.Create(
            request.Title,
            request.Content,
            userId,
            request.Category,
            request.TagsCsv,
            request.IsSharedWithTenant);

        dbContext.CommentBankEntries.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CommentBankEntryDto(
            entry.Id,
            entry.Title,
            entry.Content,
            entry.Category,
            entry.TagsCsv,
            entry.OwnerTeacherId,
            entry.IsSharedWithTenant,
            entry.UsageCount,
            entry.CreatedAt);
    }
}

public sealed record UpdateCommentBankEntryCommand(
    Guid EntryId,
    string Title,
    string Content,
    string? Category,
    string? TagsCsv,
    bool IsSharedWithTenant) : IRequest<CommentBankEntryDto>;

internal sealed class UpdateCommentBankEntryCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateCommentBankEntryCommand, CommentBankEntryDto>
{
    public async Task<CommentBankEntryDto> Handle(UpdateCommentBankEntryCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entry = await dbContext.CommentBankEntries
            .SingleOrDefaultAsync(c => c.Id == request.EntryId, cancellationToken)
            ?? throw NotFoundException.For<CommentBankEntry>(request.EntryId);

        if (currentUser.Role != UserRole.Admin && entry.OwnerTeacherId != userId)
        {
            throw new ForbiddenException("You can only edit comment bank entries that you created.");
        }

        entry.Update(request.Title, request.Content, request.Category, request.TagsCsv, request.IsSharedWithTenant);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new CommentBankEntryDto(
            entry.Id,
            entry.Title,
            entry.Content,
            entry.Category,
            entry.TagsCsv,
            entry.OwnerTeacherId,
            entry.IsSharedWithTenant,
            entry.UsageCount,
            entry.CreatedAt);
    }
}

public sealed record DeleteCommentBankEntryCommand(Guid EntryId) : IRequest;

internal sealed class DeleteCommentBankEntryCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<DeleteCommentBankEntryCommand>
{
    public async Task Handle(DeleteCommentBankEntryCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var entry = await dbContext.CommentBankEntries
            .SingleOrDefaultAsync(c => c.Id == request.EntryId, cancellationToken)
            ?? throw NotFoundException.For<CommentBankEntry>(request.EntryId);

        if (currentUser.Role != UserRole.Admin && entry.OwnerTeacherId != userId)
        {
            throw new ForbiddenException("You can only delete comment bank entries that you created.");
        }

        dbContext.CommentBankEntries.Remove(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// --- 3. Assignment Policy & Batch Grade Release ---

public sealed record UpdateAssignmentPolicyCommand(
    Guid AssignmentId,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    decimal LatePenaltyPercentPerDay,
    bool AllowResubmission,
    Guid? RubricId,
    AssignmentGradeReleasePolicy GradeReleasePolicy,
    DateTimeOffset? GradesPublishedAt) : IRequest;

internal sealed class UpdateAssignmentPolicyCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IEntitlementService entitlements) : IRequestHandler<UpdateAssignmentPolicyCommand>
{
    public async Task Handle(UpdateAssignmentPolicyCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var assignment = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, assignment.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only configure assignments in your own classes.");
            }
        }

        if (request.RubricId.HasValue)
        {
            await entitlements.EnsureFeatureAsync("grading.rubrics", cancellationToken);
            var rubricExists = await dbContext.GradingRubrics
                .AsNoTracking()
                .AnyAsync(r => r.Id == request.RubricId.Value, cancellationToken);
            if (!rubricExists)
            {
                throw NotFoundException.For<GradingRubric>(request.RubricId.Value);
            }
        }

        assignment.ConfigurePolicy(
            request.DueAt,
            request.MaxScore,
            request.AllowLateSubmission,
            request.LatePenaltyPercentPerDay,
            request.AllowResubmission,
            request.RubricId,
            request.GradeReleasePolicy,
            request.GradesPublishedAt);

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PublishAssignmentGradesResultDto(Guid AssignmentId, DateTimeOffset PublishedAt, int PublishedSubmissionsCount);

public sealed record PublishAssignmentGradesCommand(Guid AssignmentId) : IRequest<PublishAssignmentGradesResultDto>;

internal sealed class PublishAssignmentGradesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<PublishAssignmentGradesCommand, PublishAssignmentGradesResultDto>
{
    public async Task<PublishAssignmentGradesResultDto> Handle(
        PublishAssignmentGradesCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var assignment = await dbContext.Assignments
            .SingleOrDefaultAsync(a => a.Id == request.AssignmentId, cancellationToken)
            ?? throw NotFoundException.For<Assignment>(request.AssignmentId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, userId, assignment.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only publish grades for assignments in your own classes.");
            }
        }

        var now = timeProvider.GetUtcNow();
        assignment.PublishGrades(now);

        var unpublished = await dbContext.AssignmentSubmissions
            .Where(s => s.AssignmentId == assignment.Id && s.Status == AssignmentSubmissionStatus.Graded && !s.IsGradePublished)
            .ToListAsync(cancellationToken);

        foreach (var sub in unpublished)
        {
            sub.PublishGrade();
            dbContext.Notifications.Add(Notification.Create(
                sub.StudentId,
                NotificationType.GradePublished,
                $"Điểm bài tập đã công bố - {assignment.Title}",
                $"Bài tập '{assignment.Title}' đã được công bố điểm ({sub.Score}/{assignment.MaxScore}).",
                now,
                $"/student/assignments?assignment={assignment.Id}"));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return new PublishAssignmentGradesResultDto(assignment.Id, now, unpublished.Count);
    }
}

// --- 4. Grade Change Audit History ---

public sealed record GradeChangeLogDto(
    Guid Id,
    string TargetType,
    Guid TargetId,
    Guid StudentId,
    string StudentName,
    Guid? ClassGroupId,
    Guid? ExamId,
    decimal? OldScore,
    decimal NewScore,
    decimal MaxScore,
    string? Reason,
    Guid ChangedByUserId,
    string ChangedByName,
    bool WasPublishedAtChange,
    DateTimeOffset ChangedAt);

public sealed record GetGradeChangeLogsQuery(
    string? TargetType = null,
    Guid? TargetId = null,
    Guid? StudentId = null) : IRequest<IReadOnlyList<GradeChangeLogDto>>;

internal sealed class GetGradeChangeLogsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetGradeChangeLogsQuery, IReadOnlyList<GradeChangeLogDto>>
{
    public async Task<IReadOnlyList<GradeChangeLogDto>> Handle(
        GetGradeChangeLogsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var query = dbContext.GradeChangeLogs.AsNoTracking();

        if (currentUser.Role == UserRole.Teacher)
        {
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, userId, cancellationToken);
            var examIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, userId, classIds, cancellationToken);
            query = query.Where(g =>
                (g.ClassGroupId != null && classIds.Contains(g.ClassGroupId.Value))
                || (g.ExamId != null && examIds.Contains(g.ExamId.Value))
                || g.ChangedByUserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(request.TargetType))
        {
            var tt = request.TargetType.Trim();
            query = query.Where(g => g.TargetType == tt);
        }

        if (request.TargetId.HasValue)
        {
            query = query.Where(g => g.TargetId == request.TargetId.Value);
        }

        if (request.StudentId.HasValue)
        {
            query = query.Where(g => g.StudentId == request.StudentId.Value);
        }

        return await (
            from g in query
            join st in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on g.StudentId equals st.Id into stJoin
            from student in stJoin.DefaultIfEmpty()
            join ac in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on g.ChangedByUserId equals ac.Id into acJoin
            from actor in acJoin.DefaultIfEmpty()
            orderby g.ChangedAt descending
            select new GradeChangeLogDto(
                g.Id,
                g.TargetType,
                g.TargetId,
                g.StudentId,
                student != null ? student.FullName : string.Empty,
                g.ClassGroupId,
                g.ExamId,
                g.OldScore,
                g.NewScore,
                g.MaxScore,
                g.Reason,
                g.ChangedByUserId,
                actor != null ? actor.FullName : string.Empty,
                g.WasPublishedAtChange,
                g.ChangedAt))
            .Take(200)
            .ToListAsync(cancellationToken);
    }
}
