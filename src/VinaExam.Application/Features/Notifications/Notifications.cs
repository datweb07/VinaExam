using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Pagination;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Notifications;

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    string? LinkUrl,
    bool IsRead,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt);

public sealed record NotificationFeedResponse(
    int UnreadCount,
    PagedResult<NotificationDto> Page);

public sealed record NotificationPreferenceDto(
    NotificationType Type,
    bool InAppEnabled,
    bool EmailEnabled);

public sealed record GetMyNotificationsQuery : PagedRequest, IRequest<NotificationFeedResponse>
{
    public bool UnreadOnly { get; init; }
}

internal sealed class GetMyNotificationsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser) : IRequestHandler<GetMyNotificationsQuery, NotificationFeedResponse>
{
    public async Task<NotificationFeedResponse> Handle(GetMyNotificationsQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin reading own personal notifications (strictly filtered by UserId)")
            : null;

        var baseQuery = dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        var unreadCount = await baseQuery.CountAsync(n => !n.IsRead, cancellationToken);

        var filtered = request.UnreadOnly ? baseQuery.Where(n => !n.IsRead) : baseQuery;

        if (string.IsNullOrWhiteSpace(request.SortBy)
            && KeysetCursor.TryDecode(request.Cursor, out var cursorTs, out var cursorId))
        {
            var pageSize = request.NormalizedPageSize;
            var batch = await filtered
                .Where(n => n.CreatedAt < cursorTs || (n.CreatedAt == cursorTs && n.Id.CompareTo(cursorId) < 0))
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.Id)
                .Take(pageSize + 1)
                .Select(n => new NotificationDto(
                    n.Id,
                    n.Type,
                    n.Title,
                    n.Message,
                    n.LinkUrl,
                    n.IsRead,
                    n.ReadAt,
                    n.CreatedAt))
                .ToListAsync(cancellationToken);

            var hasNext = batch.Count > pageSize;
            if (hasNext)
            {
                batch.RemoveAt(batch.Count - 1);
            }

            var nextCursor = hasNext && batch.Count > 0
                ? KeysetCursor.Encode(batch[^1].CreatedAt, batch[^1].Id)
                : null;

            return new NotificationFeedResponse(
                unreadCount,
                new PagedResult<NotificationDto>(batch, request.NormalizedPage, pageSize, TotalCount: -1, nextCursor));
        }

        var isDefaultDesc = string.IsNullOrWhiteSpace(request.SortBy);
        var ordered = (request.SortBy?.ToUpperInvariant(), request.SortDesc) switch
        {
            ("TYPE", false) => filtered.OrderBy(n => n.Type).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id),
            ("TYPE", true) => filtered.OrderByDescending(n => n.Type).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id),
            ("ISREAD", false) => filtered.OrderBy(n => n.IsRead).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id),
            ("ISREAD", true) => filtered.OrderByDescending(n => n.IsRead).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id),
            ("CREATEDAT", false) => filtered.OrderBy(n => n.CreatedAt).ThenBy(n => n.Id),
            _ => filtered.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id),
        };

        var projected = ordered.Select(n => new NotificationDto(
            n.Id,
            n.Type,
            n.Title,
            n.Message,
            n.LinkUrl,
            n.IsRead,
            n.ReadAt,
            n.CreatedAt));

        var paged = isDefaultDesc
            ? await projected.ToPagedResultWithCursorAsync(
                request.NormalizedPage,
                request.NormalizedPageSize,
                item => (item.CreatedAt, item.Id),
                cancellationToken)
            : await projected.ToPagedResultAsync(request.NormalizedPage, request.NormalizedPageSize, cancellationToken);

        return new NotificationFeedResponse(unreadCount, paged);
    }
}

public sealed record MarkNotificationReadCommand(Guid NotificationId) : IRequest;

internal sealed class MarkNotificationReadCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<MarkNotificationReadCommand>
{
    public async Task Handle(MarkNotificationReadCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin marking own notification read (strictly filtered by UserId)")
            : null;
        var notification = await dbContext.Notifications
            .SingleOrDefaultAsync(n => n.Id == request.NotificationId && n.UserId == userId, cancellationToken)
            ?? throw NotFoundException.For<Notification>(request.NotificationId);

        notification.MarkRead(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed record MarkAllNotificationsReadCommand : IRequest;

internal sealed class MarkAllNotificationsReadCommandHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<MarkAllNotificationsReadCommand>
{
    public async Task Handle(MarkAllNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        using var superAdminBypass = currentUser.Role == UserRole.SuperAdmin && !currentUser.TenantId.HasValue
            ? tenantContext.BeginBypassScope("SuperAdmin marking all own notifications read (strictly filtered by UserId)")
            : null;
        var now = timeProvider.GetUtcNow();

        // Single bulk SQL UPDATE instead of loading every unread notification into the change tracker.
        await dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.IsRead, true)
                    .SetProperty(n => n.ReadAt, now),
                cancellationToken);
    }
}

public sealed record GetNotificationPreferencesQuery : IRequest<IReadOnlyList<NotificationPreferenceDto>>;

internal sealed class GetNotificationPreferencesQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetNotificationPreferencesQuery, IReadOnlyList<NotificationPreferenceDto>>
{
    public async Task<IReadOnlyList<NotificationPreferenceDto>> Handle(
        GetNotificationPreferencesQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var saved = await dbContext.NotificationPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.Type, cancellationToken);

        return Enum.GetValues<NotificationType>()
            .Select(type => saved.TryGetValue(type, out var pref)
                ? new NotificationPreferenceDto(type, pref.InAppEnabled, pref.EmailEnabled)
                : new NotificationPreferenceDto(type, true, true))
            .ToList();
    }
}

public sealed record UpdateNotificationPreferencesCommand(
    IReadOnlyList<NotificationPreferenceDto> Preferences) : IRequest<IReadOnlyList<NotificationPreferenceDto>>;

internal sealed class UpdateNotificationPreferencesCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<UpdateNotificationPreferencesCommand, IReadOnlyList<NotificationPreferenceDto>>
{
    public async Task<IReadOnlyList<NotificationPreferenceDto>> Handle(
        UpdateNotificationPreferencesCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var existing = await dbContext.NotificationPreferences
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.Type, cancellationToken);

        foreach (var input in request.Preferences)
        {
            if (existing.TryGetValue(input.Type, out var pref))
            {
                pref.Update(input.InAppEnabled, input.EmailEnabled, now);
            }
            else
            {
                var created = NotificationPreference.Create(userId, input.Type, input.InAppEnabled, input.EmailEnabled, now);
                dbContext.NotificationPreferences.Add(created);
                existing[input.Type] = created;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return Enum.GetValues<NotificationType>()
            .Select(type => existing.TryGetValue(type, out var pref)
                ? new NotificationPreferenceDto(type, pref.InAppEnabled, pref.EmailEnabled)
                : new NotificationPreferenceDto(type, true, true))
            .ToList();
    }
}
