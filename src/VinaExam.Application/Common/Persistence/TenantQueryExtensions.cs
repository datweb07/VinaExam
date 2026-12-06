using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;

namespace VinaExam.Application.Common.Persistence;

/// <summary>
/// Safe query extensions for reading soft-deleted records WITHOUT bypassing tenant isolation.
/// Every tenant-scoped handler must use these helpers instead of calling raw <c>IgnoreQueryFilters()</c>.
/// </summary>
public static class TenantQueryExtensions
{
    public static IQueryable<T> IncludeSoftDeletedForTenant<T>(
        this IQueryable<T> query,
        ITenantContext tenantContext)
        where T : class, ITenantEntity, ISoftDeletable
    {
        ArgumentNullException.ThrowIfNull(tenantContext);
        if (tenantContext.IsBypassed)
        {
            return query.IgnoreQueryFilters();
        }

        var tenantId = tenantContext.GetRequiredTenantId();
        return query.IgnoreQueryFilters().Where(e => e.TenantId == tenantId);
    }

    public static IQueryable<T> IncludeSoftDeletedForTenant<T>(
        this IQueryable<T> query,
        ITenantContext tenantContext,
        bool includePlatformRows = false)
        where T : class, IOptionalTenantEntity, ISoftDeletable
    {
        ArgumentNullException.ThrowIfNull(tenantContext);
        if (tenantContext.IsBypassed)
        {
            return query.IgnoreQueryFilters();
        }

        var tenantId = tenantContext.CurrentTenantId;
        if (!tenantId.HasValue)
        {
            return includePlatformRows
                ? query.IgnoreQueryFilters().Where(e => e.TenantId == null)
                : query.IgnoreQueryFilters().Where(_ => false);
        }

        return query.IgnoreQueryFilters().Where(e => e.TenantId == tenantId.Value);
    }
}
