using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Lms;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase1Tests(ApiFactory factory)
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

    [Fact]
    public async Task StudentClassesAndSessions_AreStrictlyScopedToOwnEnrollments()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var unenrolledEmail = $"sp1-unenrolled-{suffix}@vinaexam.vn";
        var createRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(unenrolledEmail, "Unenrolled Student", "Student@123", UserRole.Student));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var studentAuth = await LoginAsync(unenrolledEmail, "Student@123");
        using var studentClient = CreateClient(studentAuth.AccessToken);

        var classes = await studentClient.GetFromJsonAsync<IReadOnlyList<ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        classes.Should().NotBeNull();
        classes!.Should().BeEmpty();

        var sessions = await studentClient.GetFromJsonAsync<IReadOnlyList<ClassSessionDto>>(
            new Uri("/api/v1/sessions", UriKind.Relative),
            JsonOptions);
        sessions.Should().NotBeNull();
        sessions!.Should().BeEmpty();
    }
}
