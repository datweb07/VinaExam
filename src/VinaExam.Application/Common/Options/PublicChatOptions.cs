using System.ComponentModel.DataAnnotations;

namespace VinaExam.Application.Common.Options;

/// <summary>
/// Controls availability, cost ceiling, and runtime limits for the public landing AI assistant
/// (<c>POST /api/v1/public/assistant/chat</c>).
/// </summary>
public sealed class PublicChatOptions
{
    public const string SectionName = "PublicChat";

    /// <summary>Kill-switch for the public landing chatbot. When false, returns HTTP 503.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Global maximum number of public chatbot completions allowed per UTC day across all visitors.</summary>
    [Range(1, 100000)]
    public int DailyRequestLimit { get; init; } = 500;

    /// <summary>Maximum completion tokens per public chat turn (capped at 400 to control cost and keep replies concise).</summary>
    [Range(64, 400)]
    public int MaxTokens { get; init; } = 380;

    /// <summary>HTTP timeout in seconds for public chatbot upstream calls (capped at 20s).</summary>
    [Range(5, 20)]
    public int TimeoutSeconds { get; init; } = 20;
}
