using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Platform;

internal static class PlatformMaintenanceChecker
{
    private sealed record CachedWindow(
        MaintenanceScope Scope,
        Guid? TenantId,
        string Message,
        DateTimeOffset? EstimatedEndsAt);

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

        var activeWindows = await cache.GetOrCreateAsync(
            CacheKeys.PlatformMaintenance,
            async ct => await dbContext.PlatformMaintenanceWindows
                .AsNoTracking()
                .Where(m => m.IsActive)
                .Select(m => new CachedWindow(m.Scope, m.TenantId, m.Message, m.EstimatedEndsAt))
                .ToListAsync(ct),
            TimeSpan.FromSeconds(15),
            cancellationToken);

        if (activeWindows.Count == 0)
        {
            return;
        }

        var matched = activeWindows.FirstOrDefault(w =>
            w.Scope == MaintenanceScope.Global
            || (w.Scope == MaintenanceScope.Tenant && tenantId.HasValue && w.TenantId == tenantId.Value));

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
