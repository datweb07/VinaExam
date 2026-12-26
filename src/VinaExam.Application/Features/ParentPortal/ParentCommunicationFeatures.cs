using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Persistence;
using VinaExam.Application.Features.Files;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.ParentPortal;

// ---------------------------------------------------------------------------
// 1. Module 9: Aggregated Parent Contact Book (strictly VisibleToParent == true)
// ---------------------------------------------------------------------------

public sealed record ParentContactBookItemDto(
    Guid Id,
    Guid ClassGroupId,
    string ClassName,
    Guid StudentId,
    string StudentName,
    Guid AuthorUserId,
    string AuthorName,
    ContactBookCategory Category,
    string Content,
    DateTimeOffset? ParentAcknowledgedAt,
    DateTimeOffset CreatedAt);

public sealed record GetParentContactBookQuery(
    Guid? StudentId = null,
    Guid? ClassGroupId = null,
    bool UnacknowledgedOnly = false) : IRequest<IReadOnlyList<ParentContactBookItemDto>>;

internal sealed class GetParentContactBookQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentContactBookQuery, IReadOnlyList<ParentContactBookItemDto>>
{
    public async Task<IReadOnlyList<ParentContactBookItemDto>> Handle(
        GetParentContactBookQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var childIds = links.Select(l => l.StudentId).ToList();

        if (request.StudentId.HasValue)
        {
            if (!childIds.Contains(request.StudentId.Value))
            {
                throw new ForbiddenException("You are not linked to this student.");
            }

            childIds = [request.StudentId.Value];
        }

        if (childIds.Count == 0)
        {
            return [];
        }

        var query = from c in dbContext.ContactBookEntries.AsNoTracking()
                    join cls in dbContext.ClassGroups.AsNoTracking() on c.ClassGroupId equals cls.Id
                    join s in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.StudentId equals s.Id
                    join a in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.AuthorUserId equals a.Id
                    where childIds.Contains(c.StudentId) && c.VisibleToParent
                    select new
                    {
                        c.Id,
                        c.ClassGroupId,
                        ClassName = cls.Name,
                        c.StudentId,
                        StudentName = s.FullName,
                        c.AuthorUserId,
                        AuthorName = a.FullName,
                        c.Category,
                        c.Content,
                        c.ParentAcknowledgedAt,
                        c.CreatedAt,
                    };

        if (request.ClassGroupId.HasValue)
        {
            query = query.Where(x => x.ClassGroupId == request.ClassGroupId.Value);
        }

        if (request.UnacknowledgedOnly)
        {
            query = query.Where(x => x.ParentAcknowledgedAt == null);
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .Take(150)
            .Select(x => new ParentContactBookItemDto(
                x.Id,
                x.ClassGroupId,
                x.ClassName,
                x.StudentId,
                x.StudentName,
                x.AuthorUserId,
                x.AuthorName,
                x.Category,
                x.Content,
                x.ParentAcknowledgedAt,
                x.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}

// ---------------------------------------------------------------------------
// 2. Module 11: Parent–Teacher Two-Way Messaging (DB-backed + polling)
// ---------------------------------------------------------------------------

public sealed record ParentMessageRecipientDto(
    Guid TeacherUserId,
    string TeacherName,
    Guid StudentId,
    string StudentName,
    Guid? ClassGroupId,
    string? ClassName,
    string RoleLabel);

public sealed record GetParentMessageRecipientsQuery(Guid? StudentId = null)
    : IRequest<IReadOnlyList<ParentMessageRecipientDto>>;

internal sealed class GetParentMessageRecipientsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentMessageRecipientsQuery, IReadOnlyList<ParentMessageRecipientDto>>
{
    public async Task<IReadOnlyList<ParentMessageRecipientDto>> Handle(
        GetParentMessageRecipientsQuery request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var links = await ParentScopeHelper.GetLinkedChildrenAsync(dbContext, parentId, cancellationToken);
        var childIds = links.Select(l => l.StudentId).ToList();

        if (request.StudentId.HasValue)
        {
            if (!childIds.Contains(request.StudentId.Value))
            {
                throw new ForbiddenException("You are not linked to this student.");
            }

            childIds = [request.StudentId.Value];
        }

        if (childIds.Count == 0)
        {
            return [];
        }

        var classTeachers = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            join t in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on c.TeacherId equals t.Id
            join s in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on e.StudentId equals s.Id
            where childIds.Contains(e.StudentId)
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
            select new ParentMessageRecipientDto(
                t.Id,
                t.FullName,
                s.Id,
                s.FullName,
                c.Id,
                c.Name,
                "Teacher"))
            .ToListAsync(cancellationToken);

        return classTeachers
            .DistinctBy(x => (x.TeacherUserId, x.StudentId, x.ClassGroupId))
            .OrderBy(x => x.StudentName)
            .ThenBy(x => x.TeacherName)
            .ToList();
    }
}

public sealed record ParentThreadSummaryDto(
    Guid Id,
    Guid ParentUserId,
    string ParentName,
    Guid StudentId,
    string StudentName,
    Guid? ClassGroupId,
    string? ClassName,
    Guid TeacherUserId,
    string TeacherName,
    string Subject,
    ParentThreadStatus Status,
    DateTimeOffset LastMessageAt,
    int UnreadCount,
    DateTimeOffset CreatedAt);

public sealed record ParentThreadMessageDto(
    Guid Id,
    Guid ThreadId,
    Guid SenderUserId,
    string SenderName,
    UserRole SenderRole,
    string Body,
    DateTimeOffset SentAt,
    IReadOnlyList<FileAssetDto>? Files = null);

public sealed record ParentThreadDetailDto(
    ParentThreadSummaryDto Thread,
    IReadOnlyList<ParentThreadMessageDto> Messages);

public sealed record GetParentThreadsQuery(
    Guid? StudentId = null,
    ParentThreadStatus? Status = null) : IRequest<IReadOnlyList<ParentThreadSummaryDto>>;

internal sealed class GetParentThreadsQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentThreadsQuery, IReadOnlyList<ParentThreadSummaryDto>>
{
    public async Task<IReadOnlyList<ParentThreadSummaryDto>> Handle(
        GetParentThreadsQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Student)
        {
            throw new ForbiddenException("Students cannot access parent-teacher message threads.");
        }

        var query = dbContext.ParentTeacherThreads.AsNoTracking();
        if (currentUser.Role == UserRole.Parent)
        {
            query = query.Where(t => t.ParentUserId == userId);
        }
        else if (currentUser.Role == UserRole.Teacher)
        {
            query = query.Where(t => t.TeacherUserId == userId);
        }

        if (request.StudentId.HasValue)
        {
            query = query.Where(t => t.StudentId == request.StudentId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(t => t.Status == request.Status.Value);
        }

        var threads = await query
            .OrderByDescending(t => t.LastMessageAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        if (threads.Count == 0)
        {
            return [];
        }

        var userIds = threads.SelectMany(t => new[] { t.ParentUserId, t.StudentId, t.TeacherUserId }).Distinct().ToList();
        var users = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        var classIds = threads.Where(t => t.ClassGroupId.HasValue).Select(t => t.ClassGroupId!.Value).Distinct().ToList();
        var classes = classIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => classIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var isParent = currentUser.Role == UserRole.Parent;

        return threads.Select(t => new ParentThreadSummaryDto(
            t.Id,
            t.ParentUserId,
            users.GetValueOrDefault(t.ParentUserId, string.Empty),
            t.StudentId,
            users.GetValueOrDefault(t.StudentId, string.Empty),
            t.ClassGroupId,
            t.ClassGroupId.HasValue ? classes.GetValueOrDefault(t.ClassGroupId.Value) : null,
            t.TeacherUserId,
            users.GetValueOrDefault(t.TeacherUserId, string.Empty),
            t.Subject,
            t.Status,
            t.LastMessageAt,
            isParent ? t.ParentUnreadCount : t.TeacherUnreadCount,
            t.CreatedAt)).ToList();
    }
}

public sealed record GetParentThreadDetailQuery(Guid ThreadId) : IRequest<ParentThreadDetailDto>;

internal sealed class GetParentThreadDetailQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext) : IRequestHandler<GetParentThreadDetailQuery, ParentThreadDetailDto>
{
    public async Task<ParentThreadDetailDto> Handle(
        GetParentThreadDetailQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        if (currentUser.Role == UserRole.Student)
        {
            throw new ForbiddenException("Students cannot access parent-teacher message threads.");
        }

        var thread = await dbContext.ParentTeacherThreads
            .SingleOrDefaultAsync(t => t.Id == request.ThreadId, cancellationToken)
            ?? throw NotFoundException.For<ParentTeacherThread>(request.ThreadId);

        if (currentUser.Role == UserRole.Parent && thread.ParentUserId != userId)
        {
            throw new ForbiddenException("You can only view your own conversation threads.");
        }

        if (currentUser.Role == UserRole.Teacher && thread.TeacherUserId != userId)
        {
            throw new ForbiddenException("You can only view conversation threads assigned to you.");
        }

        // Clear caller's unread counter when viewing thread
        var unreadBefore = currentUser.Role == UserRole.Parent ? thread.ParentUnreadCount : thread.TeacherUnreadCount;
        if (unreadBefore > 0)
        {
            thread.MarkReadBy(currentUser.Role ?? UserRole.Parent);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var messages = await dbContext.ParentTeacherMessages
            .AsNoTracking()
            .Where(m => m.ThreadId == thread.Id)
            .OrderBy(m => m.SentAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        var userIds = messages.Select(m => m.SenderUserId)
            .Concat([thread.ParentUserId, thread.StudentId, thread.TeacherUserId])
            .Distinct()
            .ToList();

        var users = await dbContext.Users
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        string? className = null;
        if (thread.ClassGroupId.HasValue)
        {
            className = await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => c.Id == thread.ClassGroupId.Value)
                .Select(c => c.Name)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var summary = new ParentThreadSummaryDto(
            thread.Id,
            thread.ParentUserId,
            users.GetValueOrDefault(thread.ParentUserId, string.Empty),
            thread.StudentId,
            users.GetValueOrDefault(thread.StudentId, string.Empty),
            thread.ClassGroupId,
            className,
            thread.TeacherUserId,
            users.GetValueOrDefault(thread.TeacherUserId, string.Empty),
            thread.Subject,
            thread.Status,
            thread.LastMessageAt,
            0,
            thread.CreatedAt);

        var files = await dbContext.GetAttachedFilesAsync(FileOwnerType.ParentMessage, messages.Select(m => m.Id).ToList(), cancellationToken);
        var messageDtos = messages.Select(m => new ParentThreadMessageDto(
            m.Id,
            m.ThreadId,
            m.SenderUserId,
            users.GetValueOrDefault(m.SenderUserId, string.Empty),
            m.SenderRole,
            m.Body,
            m.SentAt,
            files[m.Id].ToList())).ToList();

        return new ParentThreadDetailDto(summary, messageDtos);
    }
}

public sealed record CreateParentThreadCommand(
    Guid StudentId,
    Guid TeacherUserId,
    Guid? ClassGroupId,
    string Subject,
    string Body,
    IReadOnlyList<Guid>? FileIds = null) : IRequest<ParentThreadSummaryDto>;

internal sealed class CreateParentThreadCommandValidator : AbstractValidator<CreateParentThreadCommand>
{
    public CreateParentThreadCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.TeacherUserId).NotEmpty();
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.FileIds).Must(f => f is null || f.Count <= 5).WithMessage("Attach at most 5 files.");
    }
}

internal sealed class CreateParentThreadCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets,
    TimeProvider timeProvider) : IRequestHandler<CreateParentThreadCommand, ParentThreadSummaryDto>
{
    public async Task<ParentThreadSummaryDto> Handle(
        CreateParentThreadCommand request,
        CancellationToken cancellationToken)
    {
        var parentId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        await ParentScopeHelper.RequireLinkedChildAsync(dbContext, parentId, request.StudentId, cancellationToken);

        // Verify recipient teacher actually teaches a class where this child is enrolled (or is Admin)
        var teacherTeachesChild = await (
            from e in dbContext.Enrollments.AsNoTracking()
            join c in dbContext.ClassGroups.AsNoTracking() on e.ClassGroupId equals c.Id
            where e.StudentId == request.StudentId
                && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.OnHold)
                && c.TeacherId == request.TeacherUserId
                && (!request.ClassGroupId.HasValue || c.Id == request.ClassGroupId.Value)
            select c.Id)
            .AnyAsync(cancellationToken);

        if (!teacherTeachesChild)
        {
            throw new ForbiddenException("You can only message teachers assigned to your linked child's classes.");
        }

        var now = timeProvider.GetUtcNow();
        var thread = ParentTeacherThread.Create(
            parentId,
            request.StudentId,
            request.TeacherUserId,
            request.ClassGroupId,
            request.Subject,
            now);

        dbContext.ParentTeacherThreads.Add(thread); // Assigns the id the first message refers to.

        var firstMessage = ParentTeacherMessage.Create(
            thread.Id,
            parentId,
            UserRole.Parent,
            request.Body,
            now);

        dbContext.ParentTeacherMessages.Add(firstMessage);
        await fileAssets.SetUsagesAsync(FileOwnerType.ParentMessage, firstMessage.Id, request.FileIds ?? [], cancellationToken);

        var names = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == parentId || u.Id == request.StudentId || u.Id == request.TeacherUserId)
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

        dbContext.Notifications.Add(Notification.Create(
            request.TeacherUserId,
            NotificationType.System,
            $"Tin nhắn mới từ phụ huynh: {thread.Subject}",
            $"{names.GetValueOrDefault(parentId, "Phụ huynh")} ({names.GetValueOrDefault(request.StudentId, string.Empty)}): {firstMessage.Body}",
            now,
            "/teacher/communications"));

        await dbContext.SaveChangesAsync(cancellationToken);

        string? className = null;
        if (thread.ClassGroupId.HasValue)
        {
            className = await dbContext.ClassGroups
                .AsNoTracking()
                .Where(c => c.Id == thread.ClassGroupId.Value)
                .Select(c => c.Name)
                .SingleOrDefaultAsync(cancellationToken);
        }

        return new ParentThreadSummaryDto(
            thread.Id,
            thread.ParentUserId,
            names.GetValueOrDefault(parentId, string.Empty),
            thread.StudentId,
            names.GetValueOrDefault(request.StudentId, string.Empty),
            thread.ClassGroupId,
            className,
            thread.TeacherUserId,
            names.GetValueOrDefault(request.TeacherUserId, string.Empty),
            thread.Subject,
            thread.Status,
            thread.LastMessageAt,
            0,
            thread.CreatedAt);
    }
}

public sealed record ReplyParentThreadCommand(Guid ThreadId, string Body, IReadOnlyList<Guid>? FileIds = null) : IRequest<ParentThreadMessageDto>;

internal sealed class ReplyParentThreadCommandValidator : AbstractValidator<ReplyParentThreadCommand>
{
    public ReplyParentThreadCommandValidator()
    {
        RuleFor(x => x.ThreadId).NotEmpty();
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
        RuleFor(x => x.FileIds).Must(f => f is null || f.Count <= 5).WithMessage("Attach at most 5 files.");
    }
}

internal sealed class ReplyParentThreadCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    IFileAssetStore fileAssets,
    TimeProvider timeProvider) : IRequestHandler<ReplyParentThreadCommand, ParentThreadMessageDto>
{
    public async Task<ParentThreadMessageDto> Handle(
        ReplyParentThreadCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var role = currentUser.Role ?? throw new UnauthorizedException("Authentication is required.");
        if (role == UserRole.Student)
        {
            throw new ForbiddenException("Students cannot reply to parent-teacher threads.");
        }

        var thread = await dbContext.ParentTeacherThreads
            .SingleOrDefaultAsync(t => t.Id == request.ThreadId, cancellationToken)
            ?? throw NotFoundException.For<ParentTeacherThread>(request.ThreadId);

        if (role == UserRole.Parent && thread.ParentUserId != userId)
        {
            throw new ForbiddenException("You can only reply to your own conversation threads.");
        }

        if (role == UserRole.Teacher && thread.TeacherUserId != userId)
        {
            throw new ForbiddenException("You can only reply to conversation threads assigned to you.");
        }

        var now = timeProvider.GetUtcNow();
        thread.RecordMessage(role, now);

        var message = ParentTeacherMessage.Create(thread.Id, userId, role, request.Body, now);
        dbContext.ParentTeacherMessages.Add(message);
        await fileAssets.SetUsagesAsync(FileOwnerType.ParentMessage, message.Id, request.FileIds ?? [], cancellationToken);

        var senderName = await dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .SingleAsync(cancellationToken);

        var recipientId = role == UserRole.Parent ? thread.TeacherUserId : thread.ParentUserId;
        var link = role == UserRole.Parent ? "/teacher/communications" : "/parent/messages";
        dbContext.Notifications.Add(Notification.Create(
            recipientId,
            NotificationType.System,
            $"Phản hồi mới: {thread.Subject}",
            $"{senderName}: {message.Body}",
            now,
            link));

        await dbContext.SaveChangesAsync(cancellationToken);

        return new ParentThreadMessageDto(
            message.Id,
            message.ThreadId,
            message.SenderUserId,
            senderName,
            message.SenderRole,
            message.Body,
            message.SentAt);
    }
}

public sealed record UpdateParentThreadStatusCommand(Guid ThreadId, ParentThreadStatus Status) : IRequest;

internal sealed class UpdateParentThreadStatusCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateParentThreadStatusCommand>
{
    public async Task Handle(UpdateParentThreadStatusCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var role = currentUser.Role ?? throw new UnauthorizedException("Authentication is required.");
        if (role == UserRole.Student)
        {
            throw new ForbiddenException("Students cannot update parent-teacher threads.");
        }

        var thread = await dbContext.ParentTeacherThreads
            .SingleOrDefaultAsync(t => t.Id == request.ThreadId, cancellationToken)
            ?? throw NotFoundException.For<ParentTeacherThread>(request.ThreadId);

        if (role == UserRole.Parent && thread.ParentUserId != userId)
        {
            throw new ForbiddenException("You can only update your own conversation threads.");
        }

        if (role == UserRole.Teacher && thread.TeacherUserId != userId)
        {
            throw new ForbiddenException("You can only update conversation threads assigned to you.");
        }

        thread.SetStatus(request.Status);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
