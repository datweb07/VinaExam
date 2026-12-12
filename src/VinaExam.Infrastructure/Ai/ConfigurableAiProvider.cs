using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;

namespace VinaExam.Infrastructure.Ai;

/// <summary>
/// Real multi-provider HTTP AI wrapper controlled purely via environment variables (<c>Ai__*</c>).
/// Supports:
/// <list type="bullet">
///   <item><c>OpenAiCompatible</c>: OpenRouter, Groq, OpenAI, DeepSeek, Together, Mistral, Ollama, vLLM.</item>
///   <item><c>Gemini</c>: Google Gemini REST API (<c>models/{model}:generateContent</c> with <c>x-goog-api-key</c> header).</item>
/// </list>
/// Uses <see cref="IOptionsMonitor{TOptions}"/> so model/key/provider changes are picked up dynamically.
/// </summary>
internal sealed partial class ConfigurableAiProvider(
    IHttpClientFactory httpClientFactory,
    IOptionsMonitor<AiOptions> optionsMonitor,
    ILogger<ConfigurableAiProvider> logger) : IAiProvider
{
    public const string HttpClientName = "AiProvider";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(optionsMonitor.CurrentValue.ApiKey)
        && !string.IsNullOrWhiteSpace(optionsMonitor.CurrentValue.Model);

    public string ActiveProvider =>
        string.IsNullOrWhiteSpace(optionsMonitor.CurrentValue.Provider)
            ? "OpenAiCompatible"
            : optionsMonitor.CurrentValue.Provider.Trim();

    public string ActiveModel => optionsMonitor.CurrentValue.Model.Trim();

    public async Task<AiChatResponse> CompleteAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        var opts = optionsMonitor.CurrentValue;
        if (string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            throw new DomainException(
                "AI provider is not configured. Please set Ai__ApiKey, Ai__BaseUrl, and Ai__Model environment variables (supports OpenRouter, Groq, Gemini, OpenAI).");
        }

        var effectiveModel = !string.IsNullOrWhiteSpace(request.ModelOverride)
            ? request.ModelOverride.Trim()
            : opts.Model.Trim();

        if (string.IsNullOrWhiteSpace(effectiveModel))
        {
            throw new DomainException("AI model name is not configured. Please set the Ai__Model environment variable.");
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        var timeoutSeconds = request.TimeoutSecondsOverride ?? opts.TimeoutSeconds;
        client.Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 180));

        return string.Equals(opts.Provider, "Gemini", StringComparison.OrdinalIgnoreCase)
            ? await CompleteGeminiAsync(client, opts, effectiveModel, request, cancellationToken)
            : await CompleteOpenAiCompatibleAsync(client, opts, effectiveModel, request, cancellationToken);
    }

    private async Task<AiChatResponse> CompleteOpenAiCompatibleAsync(
        HttpClient client,
        AiOptions opts,
        string effectiveModel,
        AiChatRequest request,
        CancellationToken cancellationToken)
    {
        var baseUrl = (string.IsNullOrWhiteSpace(opts.BaseUrl) ? "https://openrouter.ai/api/v1" : opts.BaseUrl).TrimEnd('/');
        var endpoint = baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? baseUrl
            : $"{baseUrl}/chat/completions";

        var openAiMessages = new List<object>
        {
            new { role = "system", content = request.SystemPrompt },
        };

        if (request.Messages is { Count: > 0 })
        {
            foreach (var msg in request.Messages)
            {
                openAiMessages.Add(new { role = msg.Role, content = msg.Content });
            }
        }
        else
        {
            openAiMessages.Add(new { role = "user", content = request.UserPrompt });
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = effectiveModel,
            ["messages"] = openAiMessages,
            ["temperature"] = request.Temperature ?? opts.Temperature,
            ["max_tokens"] = request.MaxTokens ?? opts.MaxTokens,
        };

        if (request.ExpectJson)
        {
            payload["response_format"] = new { type = "json_object" };
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, SerializerOptions), Encoding.UTF8, "application/json"),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", opts.ApiKey.Trim());

        // Optional OpenRouter attribution headers (ignored harmlessly by Groq/OpenAI).
        if (!string.IsNullOrWhiteSpace(opts.SiteUrl))
        {
            httpRequest.Headers.TryAddWithoutValidation("HTTP-Referer", opts.SiteUrl.Trim());
        }

        if (!string.IsNullOrWhiteSpace(opts.SiteName))
        {
            httpRequest.Headers.TryAddWithoutValidation("X-Title", opts.SiteName.Trim());
        }

        using var response = await client.SendAsync(httpRequest, cancellationToken);
        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            LogUpstreamError(logger, ActiveProvider, effectiveModel, (int)response.StatusCode);
            throw new DomainException(
                $"Upstream AI provider ({ActiveProvider}) returned HTTP {(int)response.StatusCode}. Please verify Ai__ApiKey, Ai__BaseUrl, and Ai__Model.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;

        string? content = null;
        if (root.TryGetProperty("choices", out var choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0)
        {
            var first = choices[0];
            if (first.TryGetProperty("message", out var msg)
                && msg.TryGetProperty("content", out var contentEl))
            {
                content = contentEl.GetString();
            }
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException($"AI provider ({ActiveProvider}) returned an empty completion.");
        }

        var promptTokens = 0;
        var completionTokens = 0;
        if (root.TryGetProperty("usage", out var usage))
        {
            if (usage.TryGetProperty("prompt_tokens", out var pt) && pt.TryGetInt32(out var ptVal))
            {
                promptTokens = ptVal;
            }

            if (usage.TryGetProperty("completion_tokens", out var ct) && ct.TryGetInt32(out var ctVal))
            {
                completionTokens = ctVal;
            }
        }

        var resolvedModel = root.TryGetProperty("model", out var modelEl) && !string.IsNullOrWhiteSpace(modelEl.GetString())
            ? modelEl.GetString()!
            : effectiveModel;

        return new AiChatResponse(content.Trim(), ActiveProvider, resolvedModel, promptTokens, completionTokens);
    }

    private async Task<AiChatResponse> CompleteGeminiAsync(
        HttpClient client,
        AiOptions opts,
        string effectiveModel,
        AiChatRequest request,
        CancellationToken cancellationToken)
    {
        var baseUrl = (string.IsNullOrWhiteSpace(opts.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : opts.BaseUrl).TrimEnd('/');
        var model = effectiveModel;
        var endpoint = $"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent";

        var generationConfig = new Dictionary<string, object?>
        {
            ["temperature"] = request.Temperature ?? opts.Temperature,
            ["maxOutputTokens"] = request.MaxTokens ?? opts.MaxTokens,
        };
        if (request.ExpectJson)
        {
            generationConfig["responseMimeType"] = "application/json";
        }

        var contents = request.Messages is { Count: > 0 }
            ? request.Messages.Select(msg => new
            {
                role = string.Equals(msg.Role, "assistant", StringComparison.OrdinalIgnoreCase) ? "model" : "user",
                parts = new[] { new { text = msg.Content } },
            }).ToArray()
            : new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = request.UserPrompt } },
                },
            };

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = request.SystemPrompt } },
            },
            contents,
            generationConfig,
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, SerializerOptions), Encoding.UTF8, "application/json"),
        };
        // Pass Gemini key in header (never in URL query string) so it never leaks into HTTP access logs.
        httpRequest.Headers.TryAddWithoutValidation("x-goog-api-key", opts.ApiKey.Trim());

        using var response = await client.SendAsync(httpRequest, cancellationToken);
        var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            LogUpstreamError(logger, "Gemini", model, (int)response.StatusCode);
            throw new DomainException(
                $"Upstream Gemini API returned HTTP {(int)response.StatusCode}. Please verify Ai__ApiKey and Ai__Model.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;

        string? content = null;
        if (root.TryGetProperty("candidates", out var candidates)
            && candidates.ValueKind == JsonValueKind.Array
            && candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var contentObj)
                && contentObj.TryGetProperty("parts", out var parts)
                && parts.ValueKind == JsonValueKind.Array
                && parts.GetArrayLength() > 0
                && parts[0].TryGetProperty("text", out var textEl))
            {
                content = textEl.GetString();
            }
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new DomainException("Gemini API returned an empty completion.");
        }

        var promptTokens = 0;
        var completionTokens = 0;
        if (root.TryGetProperty("usageMetadata", out var usage))
        {
            if (usage.TryGetProperty("promptTokenCount", out var pt) && pt.TryGetInt32(out var ptVal))
            {
                promptTokens = ptVal;
            }

            if (usage.TryGetProperty("candidatesTokenCount", out var ct) && ct.TryGetInt32(out var ctVal))
            {
                completionTokens = ctVal;
            }
        }

        return new AiChatResponse(content.Trim(), "Gemini", model, promptTokens, completionTokens);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI provider {Provider} (model {Model}) failed with HTTP {StatusCode}")]
    private static partial void LogUpstreamError(ILogger logger, string provider, string model, int statusCode);
}
