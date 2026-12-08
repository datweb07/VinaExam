using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Automatically stamps <c>TenantId</c> onto newly added <see cref="ITenantEntity"/> and
/// <see cref="IOptionalTenantEntity"/> rows, and blocks accidental cross-tenant writes at the persistence boundary.
/// Registered after <see cref="AuditableEntityInterceptor"/> so generated audit logs inherit the resolved tenant.
/// </summary>
internal sealed class TenantSaveChangesInterceptor(ITenantContext tenantContext) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyTenancy(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyTenancy(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyTenancy(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var currentTenantId = tenantContext.CurrentTenantId;
        var isBypassed = tenantContext.IsBypassed;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is ITenantEntity tenantEntity)
            {
                var prop = entry.Property(nameof(ITenantEntity.TenantId));
                if (entry.State == EntityState.Added)
                {
                    if (tenantEntity.TenantId == Guid.Empty)
                    {
                        var resolved = currentTenantId
                            ?? throw new InvalidOperationException(
                                $"Cannot persist {entry.Entity.GetType().Name} without a resolved TenantId.");
                        prop.CurrentValue = resolved;
                    }
                    else if (currentTenantId.HasValue && !isBypassed && tenantEntity.TenantId != currentTenantId.Value)
                    {
                        throw new ForbiddenException("Cross-tenant write attempt was blocked.");
                    }
                }
                else if (entry.State is EntityState.Modified or EntityState.Deleted)
                {
                    if (currentTenantId.HasValue && !isBypassed)
                    {
                        var originalTenantId = (Guid)(prop.OriginalValue ?? Guid.Empty);
                        var newTenantId = (Guid)(prop.CurrentValue ?? Guid.Empty);
                        if (originalTenantId != currentTenantId.Value || newTenantId != currentTenantId.Value)
                        {
                            throw new ForbiddenException("Cross-tenant mutation attempt was blocked.");
                        }
                    }
                }
            }
            else if (entry.Entity is IOptionalTenantEntity optionalEntity)
            {
                var prop = entry.Property(nameof(IOptionalTenantEntity.TenantId));
                if (entry.State == EntityState.Added)
                {
                    var isSuperAdminUser = entry.Entity is User u && u.Role == UserRole.SuperAdmin;
                    if (!isSuperAdminUser && optionalEntity.TenantId is null && currentTenantId.HasValue)
                    {
                        prop.CurrentValue = currentTenantId.Value;
                    }
                    else if (currentTenantId.HasValue && !isBypassed && optionalEntity.TenantId.HasValue
                        && optionalEntity.TenantId.Value != currentTenantId.Value)
                    {
                        throw new ForbiddenException("Cross-tenant write attempt was blocked.");
                    }
                }
                else if (entry.State is EntityState.Modified or EntityState.Deleted)
                {
                    if (currentTenantId.HasValue && !isBypassed)
                    {
                        var originalTenantId = (Guid?)prop.OriginalValue;
                        var newTenantId = (Guid?)prop.CurrentValue;
                        if (originalTenantId != currentTenantId.Value || newTenantId != currentTenantId.Value)
                        {
                            throw new ForbiddenException("Cross-tenant mutation attempt was blocked.");
                        }
                    }
                }
            }
        }
    }
}
