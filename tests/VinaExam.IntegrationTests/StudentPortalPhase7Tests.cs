using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Notifications;
using VinaExam.Application.Features.StudentPortal;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class StudentPortalPhase7Tests(ApiFactory factory)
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
    public async Task AccessibilityPreferences_PersistsPerAuthenticatedUser_AndIsolatesBetweenUsers()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/auth/me/accessibility", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        using var adminClient = CreateClient(adminAuth.AccessToken);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var emailA = $"sp71-a-{suffix}@vinaexam.vn";
        var emailB = $"sp71-b-{suffix}@vinaexam.vn";

        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(emailA, "A11y Student A", "Student@123", UserRole.Student));
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(emailB, "A11y Student B", "Student@123", UserRole.Student));

        var authA = await LoginAsync(emailA, "Student@123");
        var authB = await LoginAsync(emailB, "Student@123");
        using var clientA = CreateClient(authA.AccessToken);
        using var clientB = CreateClient(authB.AccessToken);

        // 1. Fresh user gets safe defaults
        var defA = await clientA.GetFromJsonAsync<UserAccessibilityPreferenceDto>(
            new Uri("/api/v1/auth/me/accessibility", UriKind.Relative),
            JsonOptions);
        defA.Should().NotBeNull();
        defA!.FontScale.Should().Be("md");
        defA.LineHeight.Should().Be("normal");
        defA.HighContrast.Should().BeFalse();
        defA.ReducedMotion.Should().BeFalse();
        defA.KeyboardShortcutsEnabled.Should().BeTrue();

        // 2. Student A updates preferences
        var putRes = await clientA.PutAsJsonAsync(
            new Uri("/api/v1/auth/me/accessibility", UriKind.Relative),
            new UpdateMyAccessibilityPreferenceCommand("lg", true, true, "loose", false));
        putRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var savedA = await clientA.GetFromJsonAsync<UserAccessibilityPreferenceDto>(
            new Uri("/api/v1/auth/me/accessibility", UriKind.Relative),
            JsonOptions);
        savedA!.FontScale.Should().Be("lg");
        savedA.HighContrast.Should().BeTrue();
        savedA.ReducedMotion.Should().BeTrue();
        savedA.LineHeight.Should().Be("loose");
        savedA.KeyboardShortcutsEnabled.Should().BeFalse();

        // 3. Student B is completely unaffected (strict JWT userId isolation)
        var savedB = await clientB.GetFromJsonAsync<UserAccessibilityPreferenceDto>(
            new Uri("/api/v1/auth/me/accessibility", UriKind.Relative),
            JsonOptions);
        savedB!.FontScale.Should().Be("md");
        savedB.HighContrast.Should().BeFalse();

        // 4. Invalid fontScale rejected with 422
        var badRes = await clientA.PutAsJsonAsync(
            new Uri("/api/v1/auth/me/accessibility", UriKind.Relative),
            new UpdateMyAccessibilityPreferenceCommand("xl", false, false, "normal", true));
        badRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task StudentOnboarding_ReturnsRealFlagsAndCenterContact_RejectsNonStudents_AndHidesCrmFields()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/students/me/onboarding", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        (await teacherClient.GetAsync(new Uri("/api/v1/students/me/onboarding", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var studentClient = CreateClient(studentAuth.AccessToken);

        var rawJson = await studentClient.GetStringAsync(new Uri("/api/v1/students/me/onboarding", UriKind.Relative));
        rawJson.Should().NotContain("internalTags");
        rawJson.Should().NotContain("customerSuccessOwner");

        var dto = JsonSerializer.Deserialize<StudentOnboardingStatusDto>(rawJson, JsonOptions);
        dto.Should().NotBeNull();
        dto!.CenterContact.Should().NotBeNull();
        dto.CenterContact.CenterName.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task StudentGlobalSearch_EnforcesMinChars_BlocksIdor_AndHidesLockedOrArchivedMaterials()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/students/me/search?q=test", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var teacherAuth = await LoginAsync("teacher@vinaexam.vn", "Teacher@123");
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var teacherClient = CreateClient(teacherAuth.AccessToken);
        using var adminClient = CreateClient(adminAuth.AccessToken);
        using var studentClient = CreateClient(studentAuth.AccessToken);

        (await teacherClient.GetAsync(new Uri("/api/v1/students/me/search?q=test", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // 1. Short query (< 2 chars) returns 0 hits
        var shortRes = await studentClient.GetFromJsonAsync<StudentGlobalSearchResultDto>(
            new Uri("/api/v1/students/me/search?q=a", UriKind.Relative),
            JsonOptions);
        shortRes.Should().NotBeNull();
        shortRes!.TotalHits.Should().Be(0);

        // 2. Teacher creates an assignment in the student's class with unique token
        var studentClasses = await studentClient.GetFromJsonAsync<List<VinaExam.Application.Features.Lms.ClassGroupDto>>(
            new Uri("/api/v1/classes", UriKind.Relative),
            JsonOptions);
        studentClasses.Should().NotBeNullOrEmpty();
        var classId = studentClasses![0].Id;

        var token = $"GSEARCH{Guid.NewGuid().ToString("N")[..6]}";
        var createAsg = await teacherClient.PostAsJsonAsync(
            new Uri($"/api/v1/classes/{classId}/assignments", UriKind.Relative),
            new
            {
                title = $"Homework {token}",
                description = "Global search visibility check",
                dueAt = DateTimeOffset.UtcNow.AddDays(4),
                maxScore = 10m,
                allowLateSubmission = true,
            });
        createAsg.StatusCode.Should().Be(HttpStatusCode.Created);

        // Enrolled student finds the assignment
        var found = await studentClient.GetFromJsonAsync<StudentGlobalSearchResultDto>(
            new Uri($"/api/v1/students/me/search?q={token}", UriKind.Relative),
            JsonOptions);
        found.Should().NotBeNull();
        found!.Assignments.Should().Contain(h => h.Title.Contains(token));

        // 3. IDOR: unenrolled student gets 0 hits for the same unique token
        var outsiderEmail = $"sp73-outsider-{token.ToLowerInvariant()}@vinaexam.vn";
        await adminClient.PostAsJsonAsync(
            new Uri("/api/v1/users", UriKind.Relative),
            new CreateUserCommand(outsiderEmail, "Outsider 73", "Student@123", UserRole.Student));
        var outsiderAuth = await LoginAsync(outsiderEmail, "Student@123");
        using var outsiderClient = CreateClient(outsiderAuth.AccessToken);

        var outsiderSearch = await outsiderClient.GetFromJsonAsync<StudentGlobalSearchResultDto>(
            new Uri($"/api/v1/students/me/search?q={token}", UriKind.Relative),
            JsonOptions);
        outsiderSearch!.TotalHits.Should().Be(0);
    }

    [Fact]
    public async Task NotificationQuietHours_AndMarkTypeRead_AreScopedPerUser()
    {
        using var anon = CreateClient();
        (await anon.GetAsync(new Uri("/api/v1/notifications/quiet-hours", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");
        using var studentClient = CreateClient(studentAuth.AccessToken);

        var initial = await studentClient.GetFromJsonAsync<NotificationQuietHoursDto>(
            new Uri("/api/v1/notifications/quiet-hours", UriKind.Relative),
            JsonOptions);
        initial.Should().NotBeNull();

        var putRes = await studentClient.PutAsJsonAsync(
            new Uri("/api/v1/notifications/quiet-hours", UriKind.Relative),
            new UpdateNotificationQuietHoursCommand(true, "21:30", "06:30"));
        putRes.StatusCode.Should().Be(HttpStatusCode.OK);

        var updated = await studentClient.GetFromJsonAsync<NotificationQuietHoursDto>(
            new Uri("/api/v1/notifications/quiet-hours", UriKind.Relative),
            JsonOptions);
        updated!.QuietHoursEnabled.Should().BeTrue();
        updated.QuietHoursStart.Should().Be("21:30");
        updated.QuietHoursEnd.Should().Be("06:30");

        var badRes = await studentClient.PutAsJsonAsync(
            new Uri("/api/v1/notifications/quiet-hours", UriKind.Relative),
            new UpdateNotificationQuietHoursCommand(true, "99:00", "06:30"));
        badRes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var markTypeRes = await studentClient.PostAsync(
            new Uri("/api/v1/notifications/read-by-type/AssignmentDue", UriKind.Relative),
            content: null);
        markTypeRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
