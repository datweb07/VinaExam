using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Billing;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase0Tests(ApiFactory factory)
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
    public async Task StudentNavBadges_RequiresStudentRole_RejectsAnonymousAndOtherRoles()
    {
        using var anon = CreateClient();
        var anonRes = await anon.GetAsync(new Uri("/api/v1/students/me/nav-badges", UriKind.Relative));
        anonRes.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);
        var adminRes = await adminClient.GetAsync(new Uri("/api/v1/students/me/nav-badges", UriKind.Relative));
        adminRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        var teacherRes = await teacherClient.GetAsync(new Uri("/api/v1/students/me/nav-badges", UriKind.Relative));
        teacherRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var parentAuth = await LoginAsync("parent@vinaexam.vn", "Parent@123");
        using var parentClient = CreateClient(parentAuth.AccessToken);
        var parentRes = await parentClient.GetAsync(new Uri("/api/v1/students/me/nav-badges", UriKind.Relative));
        parentRes.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task StudentNavBadges_ScopesStrictlyToAuthenticatedStudent_NoCrossStudentLeakage()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var studentAEmail = $"sp0-a-{suffix}@vinaexam.vn";
        var studentBEmail = $"sp0-b-{suffix}@vinaexam.vn";

        var createARes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(studentAEmail, "Student Phase0 A", "Student@123", UserRole.Student));
        createARes.StatusCode.Should().Be(HttpStatusCode.Created);
        var studentA = (await createARes.Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        var createBRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(studentBEmail, "Student Phase0 B", "Student@123", UserRole.Student));
        createBRes.StatusCode.Should().Be(HttpStatusCode.Created);
        _ = (await createBRes.Content.ReadFromJsonAsync<UserDto>(JsonOptions))!;

        var authA = await LoginAsync(studentAEmail, "Student@123");
        var authB = await LoginAsync(studentBEmail, "Student@123");

        using var clientA = CreateClient(authA.AccessToken);
        using var clientB = CreateClient(authB.AccessToken);

        var beforeA = await clientA.GetFromJsonAsync<StudentNavBadgesDto>(
            new Uri("/api/v1/students/me/nav-badges", UriKind.Relative),
            JsonOptions);
        var beforeB = await clientB.GetFromJsonAsync<StudentNavBadgesDto>(
            new Uri("/api/v1/students/me/nav-badges", UriKind.Relative),
            JsonOptions);

        beforeA.Should().NotBeNull();
        beforeB.Should().NotBeNull();
        beforeA!.UnpaidInvoicesCount.Should().Be(0);
        beforeB!.UnpaidInvoicesCount.Should().Be(0);

        // Issue an unpaid invoice exclusively for Student A.
        var invoiceRes = await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/invoices", UriKind.Relative),
            new CreateInvoiceCommand(
                studentA.Id,
                null,
                "Phase 0 Tuition Isolation Test",
                1_500_000m,
                0m,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10))));
        invoiceRes.StatusCode.Should().Be(HttpStatusCode.Created);

        var afterA = await clientA.GetFromJsonAsync<StudentNavBadgesDto>(
            new Uri("/api/v1/students/me/nav-badges", UriKind.Relative),
            JsonOptions);
        var afterB = await clientB.GetFromJsonAsync<StudentNavBadgesDto>(
            new Uri("/api/v1/students/me/nav-badges", UriKind.Relative),
            JsonOptions);

        afterA!.UnpaidInvoicesCount.Should().Be(1);
        afterB!.UnpaidInvoicesCount.Should().Be(0);
    }
}
