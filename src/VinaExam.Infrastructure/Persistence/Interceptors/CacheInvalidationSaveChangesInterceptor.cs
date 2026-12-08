using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Billing;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Tenancy;

namespace VinaExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Post-commit EF Core interceptor that automatically invalidates in-memory cache entries
/// whenever <see cref="Tenant"/>, <see cref="Plan"/>, <see cref="Subject"/>, <see cref="Topic"/>,
/// <see cref="Invoice"/>, or <see cref="LedgerEntry"/> rows are persisted.
/// Guarantees zero stale reads even when entities are mutated from background workers,
/// new handlers, or direct DbContext operations — and only flushes after commit succeeds.
/// </summary>
internal sealed class CacheInvalidationSaveChangesInterceptor(ICacheService cache) : SaveChangesInterceptor
{
    private readonly List<Action> _pendingInvalidations = [];

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        CaptureInvalidations(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CaptureInvalidations(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        FlushInvalidations();
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        FlushInvalidations();
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pendingInvalidations.Clear();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pendingInvalidations.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void CaptureInvalidations(DbContext? context)
    {
        _pendingInvalidations.Clear();
        if (context is null)
        {
            return;
        }

        var invalidatePlans = false;
        HashSet<(Guid TenantId, string? Slug)>? tenants = null;
        HashSet<Guid>? subjectTenants = null;
        HashSet<Guid>? financialTenants = null;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            switch (entry.Entity)
            {
                case Tenant tenant:
                    tenants ??= [];
                    tenants.Add((tenant.Id, tenant.Slug));
                    var originalSlug = entry.State == EntityState.Modified
                        ? entry.Property(nameof(Tenant.Slug)).OriginalValue as string
                        : null;
                    if (!string.IsNullOrWhiteSpace(originalSlug)
                        && !string.Equals(originalSlug, tenant.Slug, StringComparison.OrdinalIgnoreCase))
                    {
                        tenants.Add((tenant.Id, originalSlug));
                    }

                    break;

                case Plan:
                    invalidatePlans = true;
                    break;

                case Subject subject when subject.TenantId != Guid.Empty:
                    subjectTenants ??= [];
                    subjectTenants.Add(subject.TenantId);
                    break;

                case Topic topic when topic.TenantId != Guid.Empty:
                    subjectTenants ??= [];
                    subjectTenants.Add(topic.TenantId);
                    break;

                case Invoice invoice when invoice.TenantId != Guid.Empty:
                    financialTenants ??= [];
                    financialTenants.Add(invoice.TenantId);
                    break;

                case LedgerEntry ledger when ledger.TenantId != Guid.Empty:
                    financialTenants ??= [];
                    financialTenants.Add(ledger.TenantId);
                    break;
            }
        }

        if (invalidatePlans)
        {
            _pendingInvalidations.Add(() => cache.Remove(CacheKeys.PublicPlans));
        }

        if (tenants is not null)
        {
            foreach (var (tenantId, slug) in tenants)
            {
                _pendingInvalidations.Add(() => cache.InvalidateTenantMetadata(tenantId, slug));
            }
        }

        if (subjectTenants is not null)
        {
            foreach (var tenantId in subjectTenants)
            {
                _pendingInvalidations.Add(() => cache.InvalidateTenantSubjects(tenantId));
            }
        }

        if (financialTenants is not null)
        {
            foreach (var tenantId in financialTenants)
            {
                _pendingInvalidations.Add(() => cache.InvalidateTenantFinancialSummary(tenantId));
            }
        }
    }

    private void FlushInvalidations()
    {
        if (_pendingInvalidations.Count == 0)
        {
            return;
        }

        foreach (var invalidate in _pendingInvalidations)
        {
            invalidate();
        }

        _pendingInvalidations.Clear();
    }
}
