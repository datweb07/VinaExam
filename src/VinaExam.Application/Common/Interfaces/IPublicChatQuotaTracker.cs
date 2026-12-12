namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Tracks UTC-day request budgets for the anonymous public landing chatbot:
/// both the per-IP daily cap and the global daily cost-protection cap.
/// </summary>
public interface IPublicChatQuotaTracker
{
    /// <summary>Attempts to reserve 1 slot for <paramref name="ipKey"/> in the current UTC day.</summary>
    bool TryConsumePerIpDaily(string ipKey, int dailyLimitPerIp, out int retryAfterSeconds);

    /// <summary>Attempts to reserve 1 slot from the global UTC-day budget.</summary>
    bool TryConsumeGlobalDaily(int globalDailyLimit);
}
