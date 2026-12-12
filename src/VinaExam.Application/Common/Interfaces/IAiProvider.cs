namespace VinaExam.Application.Common.Interfaces;

public sealed record AiChatMessage(string Role, string Content);

public sealed record AiChatRequest(
    string SystemPrompt,
    string UserPrompt,
    bool ExpectJson = false,
    int? MaxTokens = null,
    double? Temperature = null,
    string? ModelOverride = null,
    int? TimeoutSecondsOverride = null,
    IReadOnlyList<AiChatMessage>? Messages = null);

public sealed record AiChatResponse(
    string Content,
    string Provider,
    string Model,
    int PromptTokens,
    int CompletionTokens);

/// <summary>
/// Real multi-provider AI wrapper abstraction backed by env-configured HTTP calls
/// (OpenRouter, Groq, OpenAI, Gemini, or any OpenAI-compatible endpoint).
/// </summary>
public interface IAiProvider
{
    bool IsConfigured { get; }

    string ActiveProvider { get; }

    string ActiveModel { get; }

    Task<AiChatResponse> CompleteAsync(AiChatRequest request, CancellationToken cancellationToken = default);
}
