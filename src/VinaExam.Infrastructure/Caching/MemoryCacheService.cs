using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;

namespace VinaExam.Infrastructure.Caching;

/// <summary>
/// Dedicated bounded <see cref="MemoryCache"/> implementation of <see cref="ICacheService"/> with:
/// <list type="bullet">
///   <item>Isolated cache instance with explicit <see cref="CacheOptions.SizeLimit"/> (avoids colliding with framework caches that omit <c>Size</c>).</item>
///   <item>Striped per-key <see cref="SemaphoreSlim"/> single-flight locking (prevents cache stampedes without leaking lock objects).</item>
///   <item>Prefix tracking cleaned up automatically via post-eviction callbacks for O(k) namespace invalidation.</item>
/// </list>
/// </summary>
internal sealed class MemoryCacheService : ICacheService, IDisposable
{
    private const int StripeCount = 256;

    private readonly MemoryCache _memoryCache;
    private readonly IOptions<CacheOptions> _options;
    private readonly VinaExamMetrics _metrics;
    private readonly SemaphoreSlim[] _locks;
    private readonly ConcurrentDictionary<string, byte> _trackedKeys = new(StringComparer.Ordinal);

    public MemoryCacheService(
        IOptions<CacheOptions> options,
        VinaExamMetrics metrics)
    {
        _options = options;
        _metrics = metrics;
        _memoryCache = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = Math.Max(100, options.Value.SizeLimit),
        });
        _locks = new SemaphoreSlim[StripeCount];
        for (var i = 0; i < StripeCount; i++)
        {
            _locks[i] = new SemaphoreSlim(1, 1);
        }
    }

    public async Task<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(factory);

        if (!_options.Value.Enabled || ttl <= TimeSpan.Zero)
        {
            return await factory(cancellationToken);
        }

        if (_memoryCache.TryGetValue(key, out T? existing) && existing is not null)
        {
            _metrics.RecordCacheHit(ExtractMetricPrefix(key));
            return existing;
        }

        var stripe = GetLockForKey(key);
        await stripe.WaitAsync(cancellationToken);
        try
        {
            // Double-checked lookup after acquiring the stripe lock (single-flight stampede protection).
            if (_memoryCache.TryGetValue(key, out existing) && existing is not null)
            {
                _metrics.RecordCacheHit(ExtractMetricPrefix(key));
                return existing;
            }

            _metrics.RecordCacheMiss(ExtractMetricPrefix(key));
            var created = await factory(cancellationToken);

            // Avoid caching null values so negative lookups (e.g. newly signed-up tenants) resolve immediately.
            if (created is not null)
            {
                var entryOptions = new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ttl,
                    Size = 1,
                };
                entryOptions.RegisterPostEvictionCallback((evictedKey, _, _, _) =>
                {
                    if (evictedKey is string k)
                    {
                        _trackedKeys.TryRemove(k, out _);
                    }
                });

                _memoryCache.Set(key, created, entryOptions);
                _trackedKeys[key] = 0;
            }

            return created;
        }
        finally
        {
            stripe.Release();
        }
    }

    public bool TryGetValue<T>(string key, out T? value)
    {
        if (!_options.Value.Enabled || string.IsNullOrWhiteSpace(key))
        {
            value = default;
            return false;
        }

        if (_memoryCache.TryGetValue(key, out T? cached))
        {
            _metrics.RecordCacheHit(ExtractMetricPrefix(key));
            value = cached;
            return true;
        }

        value = default;
        return false;
    }

    public void Remove(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        _trackedKeys.TryRemove(key, out _);
        _memoryCache.Remove(key);
    }

    public void RemoveByPrefix(string prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix))
        {
            return;
        }

        foreach (var key in _trackedKeys.Keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal))
            {
                _trackedKeys.TryRemove(key, out _);
                _memoryCache.Remove(key);
            }
        }
    }

    private SemaphoreSlim GetLockForKey(string key)
    {
        var hash = (uint)StringComparer.Ordinal.GetHashCode(key);
        return _locks[hash % StripeCount];
    }

    private static string ExtractMetricPrefix(string key)
    {
        // Keep cardinality low (never include tenant GUID or entity GUID in metric tags).
        if (key.StartsWith("g:", StringComparison.Ordinal))
        {
            var secondColon = key.IndexOf(':', 2);
            return secondColon > 2 ? key[..secondColon] : key;
        }

        if (key.StartsWith("t:", StringComparison.Ordinal))
        {
            var secondColon = key.IndexOf(':', 2);
            if (secondColon > 2)
            {
                var thirdColon = key.IndexOf(':', secondColon + 1);
                var segment = thirdColon > secondColon
                    ? key[(secondColon + 1)..thirdColon]
                    : key[(secondColon + 1)..];
                return $"tenant:{segment}";
            }
        }

        return "other";
    }

    public void Dispose()
    {
        _memoryCache.Dispose();
        foreach (var semaphore in _locks)
        {
            semaphore.Dispose();
        }
    }
}
