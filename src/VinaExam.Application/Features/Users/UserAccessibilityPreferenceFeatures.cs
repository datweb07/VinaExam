using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Users;

public sealed record UserAccessibilityPreferenceDto(
    string FontScale,
    bool HighContrast,
    bool ReducedMotion,
    string LineHeight,
    bool KeyboardShortcutsEnabled,
    DateTimeOffset? UpdatedAt);

public sealed record GetMyAccessibilityPreferenceQuery : IRequest<UserAccessibilityPreferenceDto>;

internal sealed class GetMyAccessibilityPreferenceQueryHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<GetMyAccessibilityPreferenceQuery, UserAccessibilityPreferenceDto>
{
    public async Task<UserAccessibilityPreferenceDto> Handle(
        GetMyAccessibilityPreferenceQuery request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");

        var pref = await dbContext.UserAccessibilityPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        return pref is null
            ? new UserAccessibilityPreferenceDto("md", false, false, "normal", true, null)
            : new UserAccessibilityPreferenceDto(
                pref.FontScale,
                pref.HighContrast,
                pref.ReducedMotion,
                pref.LineHeight,
                pref.KeyboardShortcutsEnabled,
                pref.UpdatedAt ?? pref.CreatedAt);
    }
}

public sealed record UpdateMyAccessibilityPreferenceCommand(
    string FontScale,
    bool HighContrast,
    bool ReducedMotion,
    string LineHeight,
    bool KeyboardShortcutsEnabled) : IRequest<UserAccessibilityPreferenceDto>;

internal sealed class UpdateMyAccessibilityPreferenceCommandHandler(
    IAppDbContext dbContext,
    ICurrentUser currentUser) : IRequestHandler<UpdateMyAccessibilityPreferenceCommand, UserAccessibilityPreferenceDto>
{
    public async Task<UserAccessibilityPreferenceDto> Handle(
        UpdateMyAccessibilityPreferenceCommand request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId
            ?? throw new UnauthorizedException("Authentication is required.");

        var existing = await dbContext.UserAccessibilityPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (existing is null)
        {
            existing = UserAccessibilityPreference.Create(
                userId,
                request.FontScale,
                request.HighContrast,
                request.ReducedMotion,
                request.LineHeight,
                request.KeyboardShortcutsEnabled);
            dbContext.UserAccessibilityPreferences.Add(existing);
        }
        else
        {
            existing.Update(
                request.FontScale,
                request.HighContrast,
                request.ReducedMotion,
                request.LineHeight,
                request.KeyboardShortcutsEnabled);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return new UserAccessibilityPreferenceDto(
            existing.FontScale,
            existing.HighContrast,
            existing.ReducedMotion,
            existing.LineHeight,
            existing.KeyboardShortcutsEnabled,
            existing.UpdatedAt ?? existing.CreatedAt);
    }
}
