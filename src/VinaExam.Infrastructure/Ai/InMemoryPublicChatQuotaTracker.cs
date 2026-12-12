using System.Collections.Concurrent;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Ai;

/// <summary>
/// Thread-safe in-memory UTC-day counter for anonymous public chatbot budgets
/// (per-IP daily cap and global daily cost ceiling). Automatically resets when the UTC date rolls over.
/// </summary>
internal sealed class InMemoryPublicChatQuotaTracker(TimeProvider timeProvider) : IPublicChatQuotaTracker
{
    private readonly object _dayLock = new();
    private DateOnly _currentUtcDay = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
    private int _globalCount;
    private ConcurrentDictionary<string, int> _perIpCounts = new(StringComparer.Ordinal);

    public bool TryConsumePerIpDaily(string ipKey, int dailyLimitPerIp, out int retryAfterSeconds)
    {
        EnsureCurrentDay();
        var count = _perIpCounts.AddOrUpdate(ipKey, 1, static (_, existing) => existing + 1);
        if (count <= dailyLimitPerIp)
        {
            retryAfterSeconds = 0;
            return true;
        }

        // Roll back rejected increment so counts stay accurate.
        _perIpCounts.AddOrUpdate(ipKey, 0, static (_, existing) => Math.Max(0, existing - 1));
        retryAfterSeconds = SecondsUntilNextUtcDay();
        return false;
    }

    public bool TryConsumeGlobalDaily(int globalDailyLimit)
    {
        EnsureCurrentDay();
        lock (_dayLock)
        {
            if (_globalCount >= globalDailyLimit)
            {
                return false;
            }

            _globalCount++;
            return true;
        }
    }

    private void EnsureCurrentDay()
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        if (today == _currentUtcDay)
        {
            return;
        }

        lock (_dayLock)
        {
            if (today == _currentUtcDay)
            {
                return;
            }

            _currentUtcDay = today;
            _globalCount = 0;
            _perIpCounts = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        }
    }

    private int SecondsUntilNextUtcDay()
    {
        var now = timeProvider.GetUtcNow();
        var nextDay = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(1);
        return Math.Max(60, (int)Math.Ceiling((nextDay - now).TotalSeconds));
    }
}
