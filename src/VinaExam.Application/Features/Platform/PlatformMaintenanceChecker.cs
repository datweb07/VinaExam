using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

public sealed record ActiveMaintenanceWindowCacheItem(
    MaintenanceScope Scope,
    Guid? TenantId,
    string Message,
    DateTimeOffset? EstimatedEndsAt);

public static class PlatformMaintenanceChecker
{
    public static Task<List<ActiveMaintenanceWindowCacheItem>> GetActiveWindowsAsync(
        IAppDbContext dbContext,
        ICacheService cache,
        CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            CacheKeys.PlatformMaintenance,
            async ct => await dbContext.PlatformMaintenanceWindows
                .AsNoTracking()
                .Where(m => m.IsActive)
                .Select(m => new ActiveMaintenanceWindowCacheItem(m.Scope, m.TenantId, m.Message, m.EstimatedEndsAt))
                .ToListAsync(ct),
            TimeSpan.FromSeconds(15),
            cancellationToken);

    public static ActiveMaintenanceWindowCacheItem? FindMatchingWindow(
        IReadOnlyList<ActiveMaintenanceWindowCacheItem> activeWindows,
        Guid? tenantId)
    {
        if (activeWindows.Count == 0)
        {
            return null;
        }

        return activeWindows.FirstOrDefault(w =>
            w.Scope == MaintenanceScope.Global
            || (w.Scope == MaintenanceScope.Tenant && tenantId.HasValue && w.TenantId == tenantId.Value));
    }

    public static async Task EnsureNotUnderMaintenanceAsync(
        IAppDbContext dbContext,
        ICacheService cache,
        UserRole role,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        if (role == UserRole.SuperAdmin)
        {
            return;
        }

        var activeWindows = await GetActiveWindowsAsync(dbContext, cache, cancellationToken);
        var matched = FindMatchingWindow(activeWindows, tenantId);

        if (matched is not null)
        {
            var etaHint = matched.EstimatedEndsAt.HasValue
                ? $" (Dự kiến hoàn tất: {matched.EstimatedEndsAt.Value.ToLocalTime():HH:mm dd/MM/yyyy})"
                : string.Empty;
            throw new ServiceUnavailableException(
                $"Hệ thống đang trong thời gian bảo trì: {matched.Message}{etaHint}",
                ErrorCodes.PlatformMaintenanceActive);
        }
    }
}
