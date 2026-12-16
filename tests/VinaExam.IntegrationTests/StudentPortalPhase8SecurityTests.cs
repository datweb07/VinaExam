using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase8SecurityTests(ApiFactory factory)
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
        var response = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand(email, password));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
    }

    /// <summary>
    /// Phase 8 comprehensive security matrix: EVERY /api/v1/students/me/* GET endpoint
    /// must return 401 for anonymous callers and 403 for Admin, Teacher, and Parent roles.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/students/me/nav-badges")]
    [InlineData("/api/v1/students/me/dashboard")]
    [InlineData("/api/v1/students/me/onboarding")]
    [InlineData("/api/v1/students/me/search?q=test")]
    [InlineData("/api/v1/students/me/attempts")]
    [InlineData("/api/v1/students/me/progress")]
    [InlineData("/api/v1/students/me/grades")]
    [InlineData("/api/v1/students/me/attendance")]
    [InlineData("/api/v1/students/me/certificates")]
    [InlineData("/api/v1/students/me/report-cards")]
    [InlineData("/api/v1/students/me/learning-outcomes")]
    [InlineData("/api/v1/students/me/study-groups")]
    [InlineData("/api/v1/students/me/homework")]
    [InlineData("/api/v1/students/me/assignments")]
    [InlineData("/api/v1/students/me/materials")]
    [InlineData("/api/v1/students/me/practice/sessions")]
    [InlineData("/api/v1/students/me/mistakes")]
    [InlineData("/api/v1/students/me/leave-requests")]
    [InlineData("/api/v1/students/me/open-classes")]
    [InlineData("/api/v1/students/me/enrollment-requests")]
    public async Task AllStudentMeEndpoints_Enforce401AnonAnd403NonStudentRoles(string route)
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri(route, UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        (await adminClient.GetAsync(new Uri(route, UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        (await teacherClient.GetAsync(new Uri(route, UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var parentAuth = await LoginAsync("parent@vinaexam.vn", "Parent@123");
        using var parentClient = CreateClient(parentAuth.AccessToken);
        (await parentClient.GetAsync(new Uri(route, UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
