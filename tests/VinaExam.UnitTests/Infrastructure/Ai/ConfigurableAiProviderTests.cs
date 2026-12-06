using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;
using VinaExam.Infrastructure.Ai;

namespace VinaExam.UnitTests.Infrastructure.Ai;

public sealed class ConfigurableAiProviderTests
{
    [Fact]
    public async Task CompleteAsync_ThrowsHelpfulDomainException_WhenApiKeyIsMissing()
    {
        var opts = new StaticOptionsMonitor<AiOptions>(new AiOptions { ApiKey = "" });
        var provider = new ConfigurableAiProvider(
            new StubHttpClientFactory(new RecordingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK))),
            opts,
            NullLogger<ConfigurableAiProvider>.Instance);

        provider.IsConfigured.Should().BeFalse();

        var act = () => provider.CompleteAsync(new AiChatRequest("sys", "hi"));
        await act.Should().ThrowAsync<DomainException>()
            .WithMessage("*Ai__ApiKey*");
    }

    [Fact]
    public async Task CompleteAsync_OpenAiCompatible_SendsBearerAndOpenRouterHeaders_AndParsesUsage()
    {
        HttpRequestMessage? captured = null;
        string? capturedBody = null;

        var handler = new RecordingHandler((req, body) =>
        {
            captured = req;
            capturedBody = body;
            const string responseJson = """
                {
                  "model": "llama-3.3-70b-versatile",
                  "choices": [
                    { "message": { "role": "assistant", "content": "{\"ok\":true}" } }
                  ],
                  "usage": { "prompt_tokens": 42, "completion_tokens": 18 }
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json"),
            };
        });

        var opts = new StaticOptionsMonitor<AiOptions>(new AiOptions
        {
            Provider = "OpenAiCompatible",
            BaseUrl = "https://openrouter.ai/api/v1",
            ApiKey = "sk-or-test-key",
            Model = "llama-3.3-70b-versatile",
            SiteUrl = "https://vinaexam.vn",
            SiteName = "VinaExam",
        });

        var provider = new ConfigurableAiProvider(
            new StubHttpClientFactory(handler),
            opts,
            NullLogger<ConfigurableAiProvider>.Instance);

        var result = await provider.CompleteAsync(new AiChatRequest("Be concise", "Generate JSON", ExpectJson: true));

        captured.Should().NotBeNull();
        captured!.RequestUri!.ToString().Should().Be("https://openrouter.ai/api/v1/chat/completions");
        captured.Headers.Authorization!.Scheme.Should().Be("Bearer");
        captured.Headers.Authorization.Parameter.Should().Be("sk-or-test-key");
        captured.Headers.GetValues("HTTP-Referer").Should().Contain("https://vinaexam.vn");
        captured.Headers.GetValues("X-Title").Should().Contain("VinaExam");
        capturedBody.Should().Contain("\"response_format\":{\"type\":\"json_object\"}");

        result.Content.Should().Be("{\"ok\":true}");
        result.Model.Should().Be("llama-3.3-70b-versatile");
        result.PromptTokens.Should().Be(42);
        result.CompletionTokens.Should().Be(18);
    }

    [Fact]
    public async Task CompleteAsync_Gemini_SendsGoogApiKeyHeader_NotQueryString_AndParsesCandidates()
    {
        HttpRequestMessage? captured = null;
        string? capturedBody = null;

        var handler = new RecordingHandler((req, body) =>
        {
            captured = req;
            capturedBody = body;
            const string responseJson = """
                {
                  "candidates": [
                    { "content": { "parts": [ { "text": "Week 1: Focus on Grammar." } ] } }
                  ],
                  "usageMetadata": { "promptTokenCount": 30, "candidatesTokenCount": 55 }
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json"),
            };
        });

        var opts = new StaticOptionsMonitor<AiOptions>(new AiOptions
        {
            Provider = "Gemini",
            BaseUrl = "https://generativelanguage.googleapis.com/v1beta",
            ApiKey = "AIza-test-secret",
            Model = "gemini-2.5-flash",
        });

        var provider = new ConfigurableAiProvider(
            new StubHttpClientFactory(handler),
            opts,
            NullLogger<ConfigurableAiProvider>.Instance);

        var result = await provider.CompleteAsync(new AiChatRequest("Coach", "Build plan", ExpectJson: false));

        captured.Should().NotBeNull();
        captured!.RequestUri!.ToString().Should().Be("https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent");
        captured.RequestUri.Query.Should().BeEmpty("API key must never be placed in URL query strings");
        captured.Headers.GetValues("x-goog-api-key").Should().Contain("AIza-test-secret");
        capturedBody.Should().Contain("\"systemInstruction\"");

        result.Provider.Should().Be("Gemini");
        result.Model.Should().Be("gemini-2.5-flash");
        result.Content.Should().Be("Week 1: Focus on Grammar.");
        result.PromptTokens.Should().Be(30);
        result.CompletionTokens.Should().Be(55);
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class RecordingHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return responder(request, body);
        }
    }
}
