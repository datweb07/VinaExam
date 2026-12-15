using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Lms;

// ---------------------------------------------------------------------------
// 1. Aggregated Assignments Across All Student Classes
// ---------------------------------------------------------------------------

public sealed record StudentAssignmentItemDto(
    Guid AssignmentId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    decimal MaxScore,
    bool AllowLateSubmission,
    string SubmissionStatus,
    DateTimeOffset? SubmittedAt,
    decimal? Score,
    string? Feedback,
    string? MyTextContent,
    string? MyFileUrl,
    bool CanSubmitOrResubmit);

public sealed record GetStudentAllAssignmentsQuery(
    Guid? ClassGroupId = null,
    string? Status = null) : IRequest<IReadOnlyList<StudentAssignmentItemDto>>;

internal sealed class GetStudentAllAssignmentsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<GetStudentAllAssignmentsQuery, IReadOnlyList<StudentAssignmentItemDto>>
{
    public async Task<IReadOnlyList<StudentAssignmentItemDto>> Handle(
        GetStudentAllAssignmentsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var now = timeProvider.GetUtcNow();

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var classIds = request.ClassGroupId.HasValue
            ? classes.Where(c => c.Id == request.ClassGroupId.Value).Select(c => c.Id).ToList()
            : classes.Select(c => c.Id).ToList();

        if (classIds.Count == 0)
        {
            return [];
        }

        var classById = classes.ToDictionary(c => c.Id);

        var assignments = await dbContext.Assignments
            .AsNoTracking()
            .Where(a => classIds.Contains(a.ClassGroupId))
            .OrderBy(a => a.DueAt)
            .ToListAsync(cancellationToken);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = assignmentIds.Count == 0
            ? new Dictionary<Guid, AssignmentSubmission>()
            : await dbContext.AssignmentSubmissions
                .AsNoTracking()
                .Where(s => s.StudentId == studentId && assignmentIds.Contains(s.AssignmentId))
                .ToDictionaryAsync(s => s.AssignmentId, cancellationToken);

        var items = assignments.Select(a =>
        {
            var cls = classById[a.ClassGroupId];
            submissions.TryGetValue(a.Id, out var sub);
            var status = sub is null ? "NotSubmitted" : sub.Status.ToString();
            var isPastDue = now > a.DueAt;
            var canSubmit = (sub is null || sub.Status != AssignmentSubmissionStatus.Graded)
                && (!isPastDue || a.AllowLateSubmission);

            return new StudentAssignmentItemDto(
                a.Id,
                a.ClassGroupId,
                cls.Code,
                cls.Name,
                a.Title,
                a.Description,
                a.DueAt,
                a.MaxScore,
                a.AllowLateSubmission,
                status,
                sub?.SubmittedAt,
                sub?.Score,
                sub?.Feedback,
                sub?.TextContent,
                sub?.FileUrl,
                canSubmit);
        }).ToList();

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            items = items
                .Where(i => string.Equals(i.SubmissionStatus, request.Status.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return items;
    }
}

// ---------------------------------------------------------------------------
// 2. Aggregated Learning Materials + Personal Completion & Favorites
// ---------------------------------------------------------------------------

public sealed record StudentMaterialItemDto(
    Guid MaterialId,
    Guid ClassGroupId,
    string ClassCode,
    string ClassName,
    string ChapterName,
    string Title,
    MaterialType Type,
    string Url,
    string? Description,
    DateTimeOffset CreatedAt,
    bool IsCompleted,
    bool IsFavorite);

public sealed record GetStudentAllMaterialsQuery(
    Guid? ClassGroupId = null,
    MaterialType? Type = null,
    bool? FavoritesOnly = null,
    string? Search = null) : IRequest<IReadOnlyList<StudentMaterialItemDto>>;

internal sealed class GetStudentAllMaterialsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetStudentAllMaterialsQuery, IReadOnlyList<StudentMaterialItemDto>>
{
    public async Task<IReadOnlyList<StudentMaterialItemDto>> Handle(
        GetStudentAllMaterialsQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var classes = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == studentId && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new { c.Id, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var classIds = request.ClassGroupId.HasValue
            ? classes.Where(c => c.Id == request.ClassGroupId.Value).Select(c => c.Id).ToList()
            : classes.Select(c => c.Id).ToList();

        if (classIds.Count == 0)
        {
            return [];
        }

        var classById = classes.ToDictionary(c => c.Id);

        var query = dbContext.LearningMaterials
            .AsNoTracking()
            .Where(m => classIds.Contains(m.ClassGroupId));

        if (request.Type.HasValue)
        {
            query = query.Where(m => m.Type == request.Type.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
#pragma warning disable CA1304, CA1311, CA1862
            query = query.Where(m => m.Title.ToLower().Contains(term) || m.ChapterName.ToLower().Contains(term));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var materials = await query
            .OrderBy(m => m.ChapterName)
            .ThenByDescending(m => m.CreatedAt)
            .ToListAsync(cancellationToken);

        var matIds = materials.Select(m => m.Id).ToList();
        var progressByMat = matIds.Count == 0
            ? new Dictionary<Guid, StudentMaterialProgress>()
            : await dbContext.StudentMaterialProgresses
                .AsNoTracking()
                .Where(p => p.StudentId == studentId && matIds.Contains(p.LearningMaterialId))
                .ToDictionaryAsync(p => p.LearningMaterialId, cancellationToken);

        var list = materials.Select(m =>
        {
            var cls = classById[m.ClassGroupId];
            progressByMat.TryGetValue(m.Id, out var prog);
            return new StudentMaterialItemDto(
                m.Id,
                m.ClassGroupId,
                cls.Code,
                cls.Name,
                m.ChapterName,
                m.Title,
                m.Type,
                m.Url,
                m.Description,
                m.CreatedAt,
                prog?.IsCompleted ?? false,
                prog?.IsFavorite ?? false);
        }).ToList();

        if (request.FavoritesOnly == true)
        {
            list = list.Where(x => x.IsFavorite).ToList();
        }

        return list;
    }
}

public sealed record UpdateStudentMaterialProgressCommand(
    Guid LearningMaterialId,
    bool IsCompleted,
    bool IsFavorite) : IRequest;

internal sealed class UpdateStudentMaterialProgressCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateStudentMaterialProgressCommand>
{
    public async Task Handle(UpdateStudentMaterialProgressCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var mat = await dbContext.LearningMaterials
            .AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == request.LearningMaterialId, cancellationToken)
            ?? throw NotFoundException.For<LearningMaterial>(request.LearningMaterialId);

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e =>
                e.StudentId == studentId
                && e.ClassGroupId == mat.ClassGroupId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You are not enrolled in this class.");
        }

        var now = timeProvider.GetUtcNow();
        var existing = await dbContext.StudentMaterialProgresses
            .SingleOrDefaultAsync(
                p => p.StudentId == studentId && p.LearningMaterialId == request.LearningMaterialId,
                cancellationToken);

        if (existing is null)
        {
            dbContext.StudentMaterialProgresses.Add(StudentMaterialProgress.Create(
                studentId,
                request.LearningMaterialId,
                request.IsCompleted,
                request.IsFavorite,
                now));
        }
        else
        {
            existing.Update(request.IsCompleted, request.IsFavorite, now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 3. Class Q&A Discussions (Moderated, Reportable, No Sensitive PII)
// ---------------------------------------------------------------------------

public sealed record ClassDiscussionPostDto(
    Guid Id,
    Guid ClassGroupId,
    Guid? ParentPostId,
    string AuthorDisplayName,
    string AuthorRole,
    string? Title,
    string Content,
    bool IsHiddenByModerator,
    int ReportCount,
    DateTimeOffset CreatedAt);

public sealed record GetClassDiscussionsQuery(Guid ClassGroupId) : IRequest<IReadOnlyList<ClassDiscussionPostDto>>;

internal sealed class GetClassDiscussionsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetClassDiscussionsQuery, IReadOnlyList<ClassDiscussionPostDto>>
{
    public async Task<IReadOnlyList<ClassDiscussionPostDto>> Handle(
        GetClassDiscussionsQuery request,
        CancellationToken cancellationToken)
    {
        var isStaff = currentUser.Role is UserRole.Admin or UserRole.Teacher;
        if (currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(e =>
                    e.StudentId == studentId
                    && e.ClassGroupId == request.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You do not have access to this class discussion.");
            }
        }

        var query = dbContext.ClassDiscussionPosts
            .AsNoTracking()
            .Where(p => p.ClassGroupId == request.ClassGroupId);

        if (!isStaff)
        {
            query = query.Where(p => !p.IsHiddenByModerator);
        }

        return await query
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .Select(p => new ClassDiscussionPostDto(
                p.Id,
                p.ClassGroupId,
                p.ParentPostId,
                p.AuthorDisplayName,
                p.AuthorRole,
                p.Title,
                p.Content,
                p.IsHiddenByModerator,
                p.ReportCount,
                p.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record CreateClassDiscussionPostCommand(
    Guid ClassGroupId,
    string? Title,
    string Content,
    Guid? ParentPostId = null) : IRequest<ClassDiscussionPostDto>;

internal sealed class CreateClassDiscussionPostCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateClassDiscussionPostCommand, ClassDiscussionPostDto>
{
    public async Task<ClassDiscussionPostDto> Handle(
        CreateClassDiscussionPostCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        if (currentUser.Role == UserRole.Student)
        {
            var enrolled = await dbContext.Enrollments
                .AsNoTracking()
                .AnyAsync(e =>
                    e.StudentId == userId
                    && e.ClassGroupId == request.ClassGroupId
                    && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                    cancellationToken);
            if (!enrolled)
            {
                throw new ForbiddenException("You must be enrolled in this class to post.");
            }
        }

        var author = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Role })
            .SingleAsync(cancellationToken);

        var post = ClassDiscussionPost.Create(
            request.ClassGroupId,
            userId,
            author.FullName,
            author.Role.ToString(),
            request.Content,
            request.Title,
            request.ParentPostId);

        dbContext.ClassDiscussionPosts.Add(post);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ClassDiscussionPostDto(
            post.Id,
            post.ClassGroupId,
            post.ParentPostId,
            post.AuthorDisplayName,
            post.AuthorRole,
            post.Title,
            post.Content,
            post.IsHiddenByModerator,
            post.ReportCount,
            post.CreatedAt);
    }
}

public sealed record ReportDiscussionPostCommand(Guid PostId) : IRequest;

internal sealed class ReportDiscussionPostCommandHandler(IAppDbContext dbContext)
    : IRequestHandler<ReportDiscussionPostCommand>
{
    public async Task Handle(ReportDiscussionPostCommand request, CancellationToken cancellationToken)
    {
        var post = await dbContext.ClassDiscussionPosts
            .SingleOrDefaultAsync(p => p.Id == request.PostId, cancellationToken)
            ?? throw NotFoundException.For<ClassDiscussionPost>(request.PostId);

        post.Report();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record ModerateDiscussionPostCommand(Guid PostId, bool Hide, string? Note) : IRequest;

internal sealed class ModerateDiscussionPostCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser)
    : IRequestHandler<ModerateDiscussionPostCommand>
{
    public async Task Handle(ModerateDiscussionPostCommand request, CancellationToken cancellationToken)
    {
        var post = await dbContext.ClassDiscussionPosts
            .SingleOrDefaultAsync(p => p.Id == request.PostId, cancellationToken)
            ?? throw NotFoundException.For<ClassDiscussionPost>(request.PostId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, teacherId, post.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only moderate discussions in your own classes.");
            }
        }

        post.Moderate(request.Hide, request.Note);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 4. Leave / Reschedule Requests (Student Submit + Teacher/Admin Resolve)
// ---------------------------------------------------------------------------

public sealed record StudentLeaveRequestDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    Guid? ClassSessionId,
    Guid StudentId,
    string StudentName,
    string Reason,
    string? AttachmentUrl,
    string? MakeupPreference,
    StudentRequestStatus Status,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record CreateStudentLeaveRequestCommand(
    Guid ClassGroupId,
    Guid? ClassSessionId,
    string Reason,
    string? AttachmentUrl,
    string? MakeupPreference) : IRequest<StudentLeaveRequestDto>;

internal sealed class CreateStudentLeaveRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateStudentLeaveRequestCommand, StudentLeaveRequestDto>
{
    public async Task<StudentLeaveRequestDto> Handle(
        CreateStudentLeaveRequestCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var cls = await dbContext.ClassGroups
            .AsNoTracking()
            .Where(c => c.Id == request.ClassGroupId)
            .Select(c => new { c.Id, c.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<ClassGroup>(request.ClassGroupId);

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e =>
                e.StudentId == studentId
                && e.ClassGroupId == request.ClassGroupId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold),
                cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You are not enrolled in this class.");
        }

        var entity = StudentLeaveRequest.Create(
            request.ClassGroupId,
            studentId,
            request.Reason,
            request.ClassSessionId,
            request.AttachmentUrl,
            request.MakeupPreference);

        dbContext.StudentLeaveRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new StudentLeaveRequestDto(
            entity.Id,
            entity.ClassGroupId,
            cls.Name,
            entity.ClassSessionId,
            entity.StudentId,
            studentName,
            entity.Reason,
            entity.AttachmentUrl,
            entity.MakeupPreference,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}

public sealed record GetStudentLeaveRequestsQuery(bool MyOnly = true, StudentRequestStatus? Status = null)
    : IRequest<IReadOnlyList<StudentLeaveRequestDto>>;

internal sealed class GetStudentLeaveRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetStudentLeaveRequestsQuery, IReadOnlyList<StudentLeaveRequestDto>>
{
    public async Task<IReadOnlyList<StudentLeaveRequestDto>> Handle(
        GetStudentLeaveRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query = from r in dbContext.StudentLeaveRequests.AsNoTracking()
                    join c in dbContext.ClassGroups.AsNoTracking() on r.ClassGroupId equals c.Id
                    join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on r.StudentId equals u.Id
                    select new { r, ClassName = c.Name, StudentName = u.FullName };

        if (request.MyOnly || currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(x => x.r.StudentId == studentId);
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var accessibleClassIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            query = query.Where(x => accessibleClassIds.Contains(x.r.ClassGroupId));
        }

        if (request.Status.HasValue)
        {
            query = query.Where(x => x.r.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(x => x.r.CreatedAt)
            .Take(100)
            .Select(x => new StudentLeaveRequestDto(
                x.r.Id,
                x.r.ClassGroupId,
                x.ClassName,
                x.r.ClassSessionId,
                x.r.StudentId,
                x.StudentName,
                x.r.Reason,
                x.r.AttachmentUrl,
                x.r.MakeupPreference,
                x.r.Status,
                x.r.ReviewNote,
                x.r.CreatedAt,
                x.r.ReviewedAt))
            .ToListAsync(cancellationToken);
    }
}

public sealed record ResolveStudentLeaveRequestCommand(Guid RequestId, bool Approve, string? ReviewNote) : IRequest;

internal sealed class ResolveStudentLeaveRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ResolveStudentLeaveRequestCommand>
{
    public async Task Handle(ResolveStudentLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var entity = await dbContext.StudentLeaveRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<StudentLeaveRequest>(request.RequestId);

        if (currentUser.Role == UserRole.Teacher)
        {
            var canAccess = await TeacherScopeHelper.CanAccessClassAsync(dbContext, reviewerId, entity.ClassGroupId, cancellationToken);
            if (!canAccess)
            {
                throw new ForbiddenException("You can only resolve leave requests for your own classes.");
            }
        }

        entity.Resolve(request.Approve, reviewerId, request.ReviewNote, now);

        dbContext.Notifications.Add(Notification.Create(
            entity.StudentId,
            NotificationType.System,
            request.Approve ? "Yêu cầu xin nghỉ đã được duyệt" : "Yêu cầu xin nghỉ bị từ chối",
            string.IsNullOrWhiteSpace(request.ReviewNote)
                ? (request.Approve ? "Giáo viên/trung tâm đã chấp thuận yêu cầu xin nghỉ của bạn." : "Yêu cầu xin nghỉ của bạn chưa được chấp thuận.")
                : request.ReviewNote,
            now,
            "/classes/workspace"));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 5. Self-Service Open Class Catalog & Enrollment / Hold / Transfer Requests
// ---------------------------------------------------------------------------

public sealed record OpenClassCatalogItemDto(
    Guid ClassGroupId,
    string Code,
    string Name,
    string CourseName,
    string TeacherName,
    int MaxStudents,
    int ActiveStudentCount,
    int AvailableSeats,
    DateOnly StartDate,
    DateOnly? EndDate,
    string? MyEnrollmentStatus);

public sealed record GetOpenClassesCatalogQuery : IRequest<IReadOnlyList<OpenClassCatalogItemDto>>;

internal sealed class GetOpenClassesCatalogQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetOpenClassesCatalogQuery, IReadOnlyList<OpenClassCatalogItemDto>>
{
    public async Task<IReadOnlyList<OpenClassCatalogItemDto>> Handle(
        GetOpenClassesCatalogQuery request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var myEnrollments = await dbContext.Enrollments
            .AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .ToDictionaryAsync(e => e.ClassGroupId, e => e.Status.ToString(), cancellationToken);

        var classes = await (
            from c in dbContext.ClassGroups.AsNoTracking()
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
            where c.IsActive
            orderby c.StartDate descending
            select new
            {
                c.Id,
                c.Code,
                c.Name,
                CourseName = c.Course.Name,
                TeacherName = t.FullName,
                c.MaxStudents,
                ActiveCount = c.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                c.StartDate,
                c.EndDate,
            })
            .Take(100)
            .ToListAsync(cancellationToken);

        return classes.Select(c => new OpenClassCatalogItemDto(
            c.Id,
            c.Code,
            c.Name,
            c.CourseName,
            c.TeacherName,
            c.MaxStudents,
            c.ActiveCount,
            Math.Max(0, c.MaxStudents - c.ActiveCount),
            c.StartDate,
            c.EndDate,
            myEnrollments.GetValueOrDefault(c.Id))).ToList();
    }
}

public sealed record StudentEnrollmentRequestDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    EnrollmentRequestType RequestType,
    Guid? TargetClassGroupId,
    string? TargetClassName,
    Guid? FromClassGroupId,
    string? FromClassName,
    string? Reason,
    StudentRequestStatus Status,
    string? ReviewNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt);

public sealed record CreateStudentEnrollmentRequestCommand(
    EnrollmentRequestType RequestType,
    Guid? TargetClassGroupId,
    Guid? FromClassGroupId,
    string? Reason) : IRequest<StudentEnrollmentRequestDto>;

internal sealed class CreateStudentEnrollmentRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<CreateStudentEnrollmentRequestCommand, StudentEnrollmentRequestDto>
{
    public async Task<StudentEnrollmentRequestDto> Handle(
        CreateStudentEnrollmentRequestCommand request,
        CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");

        var entity = StudentEnrollmentRequest.Create(
            studentId,
            request.RequestType,
            request.TargetClassGroupId,
            request.FromClassGroupId,
            request.Reason);

        dbContext.StudentEnrollmentRequests.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);

        var studentName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == studentId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        return new StudentEnrollmentRequestDto(
            entity.Id,
            entity.StudentId,
            studentName,
            entity.RequestType,
            entity.TargetClassGroupId,
            null,
            entity.FromClassGroupId,
            null,
            entity.Reason,
            entity.Status,
            entity.ReviewNote,
            entity.CreatedAt,
            entity.ReviewedAt);
    }
}

public sealed record GetStudentEnrollmentRequestsQuery(bool MyOnly = true, StudentRequestStatus? Status = null)
    : IRequest<IReadOnlyList<StudentEnrollmentRequestDto>>;

internal sealed class GetStudentEnrollmentRequestsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext)
    : IRequestHandler<GetStudentEnrollmentRequestsQuery, IReadOnlyList<StudentEnrollmentRequestDto>>
{
    public async Task<IReadOnlyList<StudentEnrollmentRequestDto>> Handle(
        GetStudentEnrollmentRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StudentEnrollmentRequests.AsNoTracking();
        if (request.MyOnly || currentUser.Role == UserRole.Student)
        {
            var studentId = currentUser.UserId ?? Guid.Empty;
            query = query.Where(r => r.StudentId == studentId);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(r => r.Status == request.Status.Value);
        }

        var rows = await query.OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var userIds = rows.Select(r => r.StudentId).Distinct().ToList();
        var classIds = rows
            .SelectMany(r => new[] { r.TargetClassGroupId, r.FromClassGroupId })
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var users = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext)
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var classes = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups.AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return rows.Select(r => new StudentEnrollmentRequestDto(
            r.Id,
            r.StudentId,
            users.GetValueOrDefault(r.StudentId, string.Empty),
            r.RequestType,
            r.TargetClassGroupId,
            r.TargetClassGroupId.HasValue ? classes.GetValueOrDefault(r.TargetClassGroupId.Value) : null,
            r.FromClassGroupId,
            r.FromClassGroupId.HasValue ? classes.GetValueOrDefault(r.FromClassGroupId.Value) : null,
            r.Reason,
            r.Status,
            r.ReviewNote,
            r.CreatedAt,
            r.ReviewedAt)).ToList();
    }
}

public sealed record ResolveStudentEnrollmentRequestCommand(Guid RequestId, bool Approve, string? ReviewNote) : IRequest;

internal sealed class ResolveStudentEnrollmentRequestCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<ResolveStudentEnrollmentRequestCommand>
{
    public async Task Handle(ResolveStudentEnrollmentRequestCommand request, CancellationToken cancellationToken)
    {
        var reviewerId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var entity = await dbContext.StudentEnrollmentRequests
            .SingleOrDefaultAsync(r => r.Id == request.RequestId, cancellationToken)
            ?? throw NotFoundException.For<StudentEnrollmentRequest>(request.RequestId);

        entity.Resolve(request.Approve, reviewerId, request.ReviewNote, now);

        dbContext.Notifications.Add(Notification.Create(
            entity.StudentId,
            NotificationType.System,
            request.Approve ? "Yêu cầu ghi danh/lớp học đã được duyệt" : "Yêu cầu ghi danh/lớp học bị từ chối",
            string.IsNullOrWhiteSpace(request.ReviewNote)
                ? (request.Approve ? "Trung tâm đã duyệt yêu cầu của bạn." : "Yêu cầu của bạn chưa được chấp thuận.")
                : request.ReviewNote,
            now,
            "/classes/workspace"));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 6. Anonymous Class Feedback Survey
// ---------------------------------------------------------------------------

public sealed record SubmitClassFeedbackSurveyCommand(Guid ClassGroupId, int Rating, string? Comment) : IRequest;

internal sealed class SubmitClassFeedbackSurveyCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : IRequestHandler<SubmitClassFeedbackSurveyCommand>
{
    public async Task Handle(SubmitClassFeedbackSurveyCommand request, CancellationToken cancellationToken)
    {
        var studentId = currentUser.UserId
            ?? throw new UnauthorizedException("Authenticated student identity is required.");
        var tenantId = tenantContext.GetRequiredTenantId();

        var enrolled = await dbContext.Enrollments
            .AsNoTracking()
            .AnyAsync(e => e.StudentId == studentId && e.ClassGroupId == request.ClassGroupId, cancellationToken);
        if (!enrolled)
        {
            throw new ForbiddenException("You must be enrolled in this class to submit feedback.");
        }

        var hash = ClassFeedbackSurvey.ComputeAnonymousHash(tenantId, request.ClassGroupId, studentId);
        var already = await dbContext.ClassFeedbackSurveys
            .AnyAsync(s => s.ClassGroupId == request.ClassGroupId && s.StudentHash == hash, cancellationToken);
        if (already)
        {
            throw new ConflictException("You have already submitted anonymous feedback for this class.");
        }

        dbContext.ClassFeedbackSurveys.Add(ClassFeedbackSurvey.Create(
            tenantId,
            request.ClassGroupId,
            studentId,
            request.Rating,
            request.Comment,
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
