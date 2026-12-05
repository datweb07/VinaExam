using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Auditing;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;

namespace VinaExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Automatically stamps audit metadata (<see cref="IAuditableEntity"/>), converts physical deletes
/// into soft deletes (<see cref="ISoftDeletable"/>), and writes before/after snapshots to
/// <see cref="AuditLog"/> for sensitive entities (<see cref="IAuditLogged"/>).
/// </summary>
internal sealed class AuditableEntityInterceptor(
    ICurrentUser currentUser,
    TimeProvider timeProvider) : SaveChangesInterceptor
{
    private static readonly HashSet<string> SkippedAuditProperties =
    [
        nameof(IAuditableEntity.CreatedAt),
        nameof(IAuditableEntity.CreatedBy),
        nameof(IAuditableEntity.UpdatedAt),
        nameof(IAuditableEntity.UpdatedBy),
    ];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyConventions(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyConventions(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyConventions(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var userId = currentUser.UserId;
        var auditLogsToAdd = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditLog)
            {
                continue;
            }

            // Enforce append-only immutability of financial ledger entries at the persistence boundary.
            if (entry.Entity is LedgerEntry && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new DomainException("Financial ledger entries are immutable and cannot be modified or deleted.");
            }

            var isSoftDelete = false;
            if (entry is { State: EntityState.Deleted, Entity: ISoftDeletable })
            {
                entry.State = EntityState.Modified;
                entry.Property(nameof(ISoftDeletable.IsDeleted)).CurrentValue = true;
                entry.Property(nameof(ISoftDeletable.DeletedAt)).CurrentValue = now;
                isSoftDelete = true;
            }

            if (entry.Entity is IAuditableEntity)
            {
                if (entry.State == EntityState.Added)
                {
                    entry.Property(nameof(IAuditableEntity.CreatedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditableEntity.CreatedBy)).CurrentValue = userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Property(nameof(IAuditableEntity.UpdatedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditableEntity.UpdatedBy)).CurrentValue = userId;
                }
            }

            if (entry.Entity is IAuditLogged && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                var log = BuildAuditLog(entry, isSoftDelete, now);
                if (log is not null)
                {
                    auditLogsToAdd.Add(log);
                }
            }
        }

        if (auditLogsToAdd.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditLogsToAdd);
        }
    }

    private AuditLog? BuildAuditLog(EntityEntry entry, bool isSoftDelete, DateTimeOffset now)
    {
        var entityName = entry.Entity.GetType().Name;
        var entityId = entry.Properties
            .FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString() ?? string.Empty;

        var oldValues = new Dictionary<string, object?>();
        var newValues = new Dictionary<string, object?>();

        foreach (var property in entry.Properties)
        {
            var propName = property.Metadata.Name;
            if (SkippedAuditProperties.Contains(propName))
            {
                continue;
            }

            var isMasked = property.Metadata.PropertyInfo?.GetCustomAttribute<AuditMaskedAttribute>() is not null;

            switch (entry.State)
            {
                case EntityState.Added:
                    newValues[propName] = isMasked ? "***" : property.CurrentValue;
                    break;

                case EntityState.Deleted:
                    oldValues[propName] = isMasked ? "***" : property.OriginalValue;
                    break;

                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    oldValues[propName] = isMasked ? "***" : property.OriginalValue;
                    newValues[propName] = isMasked ? "***" : property.CurrentValue;
                    break;
            }
        }

        if (entry.State == EntityState.Modified && oldValues.Count == 0 && newValues.Count == 0)
        {
            return null;
        }

        var action = isSoftDelete
            ? "SoftDelete"
            : entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Deleted => "Delete",
                _ => "Update",
            };

        return AuditLog.Create(
            currentUser.UserId,
            currentUser.Email,
            action,
            entityName,
            entityId,
            oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
            newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
            currentUser.IpAddress,
            currentUser.UserAgent,
            currentUser.TraceId,
            now);
    }
}
