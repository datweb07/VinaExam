using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using VinaExam.Application.Features.SystemInfo;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class SmokeTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task HealthLive_ReturnsHealthy()
    {
        var response = await _client.GetAsync(new Uri("/health/live", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
    }

    [Fact]
    public async Task HealthReady_WithRealPostgreSql_ReturnsHealthy()
    {
        var response = await _client.GetAsync(new Uri("/health/ready", UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        body.Should().Contain("\"database\"").And.Contain("Healthy");
    }

    [Fact]
    public async Task SystemInfo_V1_ReturnsServerTime()
    {
        var before = DateTimeOffset.UtcNow;

        var info = await _client.GetFromJsonAsync<SystemInfoResponse>(new Uri("/api/v1/system/info", UriKind.Relative));

        info.Should().NotBeNull();
        info!.Application.Should().Be("VinaExam");
        info.ServerTimeUtc.Should().BeOnOrAfter(before.AddSeconds(-1));
    }

    [Fact]
    public async Task UnknownRoute_ReturnsProblemDetails()
    {
        var response = await _client.GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        problem!.Status.Should().Be(404);
    }
}
