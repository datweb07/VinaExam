namespace VinaExam.Application.Common.Options;

/// <summary>
/// Dynamic environment-driven configuration for the real AI provider wrapper.
/// Switch providers, API keys, base URLs, and models purely via environment variables:
/// <list type="bullet">
///   <item>OpenRouter: <c>Ai__Provider=OpenAiCompatible</c>, <c>Ai__BaseUrl=https://openrouter.ai/api/v1</c>, <c>Ai__Model=meta-llama/llama-3.3-70b-instruct:free</c></item>
///   <item>Groq: <c>Ai__Provider=OpenAiCompatible</c>, <c>Ai__BaseUrl=https://api.groq.com/openai/v1</c>, <c>Ai__Model=llama-3.3-70b-versatile</c></item>
///   <item>Google Gemini: <c>Ai__Provider=Gemini</c>, <c>Ai__BaseUrl=https://generativelanguage.googleapis.com/v1beta</c>, <c>Ai__Model=gemini-2.5-flash</c></item>
///   <item>OpenAI: <c>Ai__Provider=OpenAiCompatible</c>, <c>Ai__BaseUrl=https://api.openai.com/v1</c>, <c>Ai__Model=gpt-4o-mini</c></item>
/// </list>
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary><c>OpenAiCompatible</c> (OpenRouter, Groq, OpenAI, DeepSeek, Ollama...) or <c>Gemini</c>.</summary>
    public string Provider { get; init; } = "OpenAiCompatible";

    /// <summary>API base URL without trailing slash (e.g. <c>https://openrouter.ai/api/v1</c>).</summary>
    public string BaseUrl { get; init; } = "https://openrouter.ai/api/v1";

    /// <summary>Secret API key injected via env var <c>Ai__ApiKey</c>. Never hardcode in source control.</summary>
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>Target model ID (e.g. <c>llama-3.3-70b-versatile</c>, <c>gemini-2.5-flash</c>, <c>gpt-4o-mini</c>).</summary>
    public string Model { get; init; } = "meta-llama/llama-3.3-70b-instruct:free";

    /// <summary>Optional cheaper/free model ID used exclusively by the public landing chatbot. Falls back to <see cref="Model"/>.</summary>
    public string PublicModel { get; init; } = string.Empty;

    public int TimeoutSeconds { get; init; } = 45;

    public int MaxTokens { get; init; } = 2048;

    public double Temperature { get; init; } = 0.4;

    /// <summary>Optional site URL sent as <c>HTTP-Referer</c> for OpenRouter attribution.</summary>
    public string SiteUrl { get; init; } = string.Empty;

    /// <summary>Optional app title sent as <c>X-Title</c> for OpenRouter attribution.</summary>
    public string SiteName { get; init; } = "VinaExam";
}
