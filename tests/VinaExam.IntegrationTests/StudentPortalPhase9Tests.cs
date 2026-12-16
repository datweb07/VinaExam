using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase9Tests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private HttpClient CreateClient(string? bearerToken = null)
    {
        var client = factory.CreateClient();
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        return client;
    }

    private async Task<AuthResponse> LoginAsync(string email, string password)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        return payload!;
    }

    [Theory]
    [InlineData("GET", "/api/v1/students/me/extension-requests")]
    [InlineData("GET", "/api/v1/students/me/parent-consents")]
    [InlineData("GET", "/api/v1/students/me/google-calendar/status")]
    [InlineData("GET", "/api/v1/students/me/learning-outcome-goals")]
    [InlineData("GET", "/api/v1/teachers/me/extension-requests")]
    public async Task Phase9_Endpoints_Reject_Unauthenticated_Requests(string method, string path)
    {
        using var client = CreateClient();
        using var req = new HttpRequestMessage(new HttpMethod(method), path);
        using var res = await client.SendAsync(req);
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/v1/students/me/extension-requests")]
    [InlineData("/api/v1/students/me/parent-consents")]
    [InlineData("/api/v1/students/me/google-calendar/status")]
    [InlineData("/api/v1/students/me/learning-outcome-goals")]
    public async Task Phase9_StudentEndpoints_Reject_Teacher_With_403(string path)
    {
        var teacher = await LoginAsync("teacher@vinaexam.local", "Teacher123!");
        using var client = CreateClient(teacher.AccessToken);
        using var res = await client.GetAsync(path);
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Phase9_TeacherExtensionQueue_Rejects_Student_With_403()
    {
        var student = await LoginAsync("student@vinaexam.local", "Student123!");
        using var client = CreateClient(student.AccessToken);
        using var res = await client.GetAsync("/api/v1/teachers/me/extension-requests");
        res.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
