namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Thin caching abstraction backed by bounded <c>IMemoryCache</c> with per-key single-flight
/// stampede protection. All tenant-scoped keys MUST be built via <see cref="Caching.CacheKeys"/>
/// so every key includes <c>TenantId</c> and prevents cross-tenant data leakage.
/// </summary>
public interface ICacheService
{
    Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);

    bool TryGetValue<T>(string key, out T? value);

    void Remove(string key);

    void RemoveByPrefix(string prefix);
}
