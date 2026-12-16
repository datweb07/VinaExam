using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;

namespace VinaExam.Application.Features.Notifications;

public sealed record NotificationQuietHoursDto(
    bool QuietHoursEnabled,
    string QuietHoursStart,
    string QuietHoursEnd,
    DateTimeOffset? UpdatedAt);

public sealed record GetNotificationQuietHoursQuery : IRequest<NotificationQuietHoursDto>;

internal sealed class GetNotificationQuietHoursQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetNotificationQuietHoursQuery, NotificationQuietHoursDto>
{
    public async Task<NotificationQuietHoursDto> Handle(
        GetNotificationQuietHoursQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");

        var existing = await dbContext.UserNotificationSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        return existing is null
            ? new NotificationQuietHoursDto(false, "22:00", "07:00", null)
            : new NotificationQuietHoursDto(
                existing.QuietHoursEnabled,
                existing.QuietHoursStart,
                existing.QuietHoursEnd,
                existing.UpdatedAt);
    }
}

public sealed record UpdateNotificationQuietHoursCommand(
    bool QuietHoursEnabled,
    string QuietHoursStart,
    string QuietHoursEnd) : IRequest<NotificationQuietHoursDto>;

internal sealed class UpdateNotificationQuietHoursCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<UpdateNotificationQuietHoursCommand, NotificationQuietHoursDto>
{
    public async Task<NotificationQuietHoursDto> Handle(
        UpdateNotificationQuietHoursCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var existing = await dbContext.UserNotificationSettings
            .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        if (existing is null)
        {
            existing = UserNotificationSetting.Create(
                userId,
                request.QuietHoursEnabled,
                request.QuietHoursStart,
                request.QuietHoursEnd,
                now);
            dbContext.UserNotificationSettings.Add(existing);
        }
        else
        {
            existing.Update(
                request.QuietHoursEnabled,
                request.QuietHoursStart,
                request.QuietHoursEnd,
                now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new NotificationQuietHoursDto(
            existing.QuietHoursEnabled,
            existing.QuietHoursStart,
            existing.QuietHoursEnd,
            existing.UpdatedAt);
    }
}

public sealed record MarkNotificationTypeReadCommand(NotificationType Type) : IRequest;

internal sealed class MarkNotificationTypeReadCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<MarkNotificationTypeReadCommand>
{
    public async Task Handle(MarkNotificationTypeReadCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");
        var now = timeProvider.GetUtcNow();

        var unread = await dbContext.Notifications
            .Where(n => n.UserId == userId && n.Type == request.Type && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count == 0)
        {
            return;
        }

        foreach (var item in unread)
        {
            item.MarkRead(now);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
