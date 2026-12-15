using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase2Tests(ApiFactory factory)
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

    [Theory]
    [InlineData("/api/v1/students/me/dashboard")]
    [InlineData("/api/v1/students/me/attempts")]
    [InlineData("/api/v1/students/me/progress")]
    [InlineData("/api/v1/students/me/grades")]
    [InlineData("/api/v1/students/me/attendance")]
    [InlineData("/api/v1/students/me/certificates")]
    public async Task StudentPortalPhase2Endpoints_RejectNonStudentRolesWith403(string route)
    {
        using var anon = CreateClient();
        var anonRes = await anon.GetAsync(new Uri(route, UriKind.Relative));
        anonRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        var adminRes = await adminClient.GetAsync(new Uri(route, UriKind.Relative));
        adminRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        var teacherRes = await teacherClient.GetAsync(new Uri(route, UriKind.Relative));
        teacherRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var parentAuth = await LoginAsync("parent@vinaexam.vn", "Parent@123");
        using var parentClient = CreateClient(parentAuth.AccessToken);
        var parentRes = await parentClient.GetAsync(new Uri(route, UriKind.Relative));
        parentRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task StudentPortalPhase2_FreshStudentReceivesEmptyPersonalData_NoCrossStudentLeakage()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"sp2-fresh-{suffix}@vinaexam.vn";
        var createRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(email, "Student@123", "Fresh Phase2 Student", UserRole.Student));
        createRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var auth = await LoginAsync(email, "Student@123");
        using var client = CreateClient(auth.AccessToken);

        var dashboard = await client.GetFromJsonAsync<StudentDashboardDto>(
            new Uri("/api/v1/students/me/dashboard", UriKind.Relative),
            JsonOptions);
        dashboard.Should().NotBeNull();
        dashboard!.Metrics.CompletedExamsCount.Should().Be(0);
        dashboard.Metrics.RecentAverageScore10.Should().BeNull();
        dashboard.Metrics.AttendanceRatePercent.Should().BeNull();
        dashboard.Classes.Should().BeEmpty();
        dashboard.RecentResults.Should().BeEmpty();

        var attempts = await client.GetFromJsonAsync<PagedResult<StudentAttemptHistoryItemDto>>(
            new Uri("/api/v1/students/me/attempts", UriKind.Relative),
            JsonOptions);
        attempts!.Items.Should().BeEmpty();

        var progress = await client.GetFromJsonAsync<StudentProgressDto>(
            new Uri("/api/v1/students/me/progress", UriKind.Relative),
            JsonOptions);
        progress!.Trend.Should().BeEmpty();
        progress.BySubject.Should().BeEmpty();
        progress.ByTopic.Should().BeEmpty();

        var grades = await client.GetFromJsonAsync<IReadOnlyList<StudentClassGradesDto>>(
            new Uri("/api/v1/students/me/grades", UriKind.Relative),
            JsonOptions);
        grades!.Should().BeEmpty();

        var attendance = await client.GetFromJsonAsync<StudentAttendanceOverviewDto>(
            new Uri("/api/v1/students/me/attendance", UriKind.Relative),
            JsonOptions);
        attendance!.TotalRecorded.Should().Be(0);

        var certs = await client.GetFromJsonAsync<IReadOnlyList<StudentCertificateDto>>(
            new Uri("/api/v1/students/me/certificates", UriKind.Relative),
            JsonOptions);
        certs!.Should().BeEmpty();
    }
}
