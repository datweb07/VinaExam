using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VinaExam.Application.Common.Pagination;
using VinaExam.Application.Features.AuditLogs;
using VinaExam.Application.Features.Auth;
using VinaExam.Application.Features.Users;
using VinaExam.Domain.Users;
using VinaExam.IntegrationTests.Infrastructure;

namespace VinaExam.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class AuthAndAuthorizationTests(ApiFactory factory)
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
    public async Task Login_WithSeededAdmin_ReturnsTokensAndAllowsMe()
    {
        var auth = await LoginAsync("admin@vinaexam.vn", "Admin@123");

        auth.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.RefreshToken.Should().NotBeNullOrWhiteSpace();
        auth.User.Role.Should().Be(UserRole.Admin);

        using var authed = CreateClient(auth.AccessToken);
        var me = await authed.GetFromJsonAsync<AuthUserDto>(new Uri("/api/v1/auth/me", UriKind.Relative), JsonOptions);

        me.Should().NotBeNull();
        me!.Email.Should().Be("admin@vinaexam.vn");
    }

    [Fact]
    public async Task Login_FromSeveralDevicesAtOnce_SucceedsOnEachOne()
    {
        var sessions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => LoginAsync("student@vinaexam.vn", "Student@123")));

        sessions.Select(s => s.RefreshToken).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401ProblemDetails()
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/login", UriKind.Relative),
            new LoginCommand("teacher@vinaexam.vn", "WrongPassword1"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReuseRevokesEntireFamily()
    {
        var initial = await LoginAsync("parent@vinaexam.vn", "Parent@123");
        using var client = CreateClient();

        // 1. Valid rotation succeeds.
        var rotateResponse = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/refresh", UriKind.Relative),
            new RefreshTokenCommand(initial.RefreshToken));
        rotateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = (await rotateResponse.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions))!;
        rotated.RefreshToken.Should().NotBe(initial.RefreshToken);

        // 2. Reusing the old (already rotated) refresh token fails with 401 and revokes the family.
        var reuseResponse = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/refresh", UriKind.Relative),
            new RefreshTokenCommand(initial.RefreshToken));
        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 3. The newly issued token in the same family is now also revoked.
        var revokedResponse = await client.PostAsJsonAsync(
            new Uri("/api/v1/auth/refresh", UriKind.Relative),
            new RefreshTokenCommand(rotated.RefreshToken));
        revokedResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Authorization_EnforcesRolesAndResourceOwnership()
    {
        var adminAuth = await LoginAsync("admin@vinaexam.vn", "Admin@123");
        var studentAuth = await LoginAsync("student@vinaexam.vn", "Student@123");

        using var anonymous = CreateClient();
        using var studentClient = CreateClient(studentAuth.AccessToken);
        using var adminClient = CreateClient(adminAuth.AccessToken);

        // Unauthenticated -> 401
        (await anonymous.GetAsync(new Uri("/api/v1/users", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Student -> Admin-only endpoints -> 403
        (await studentClient.GetAsync(new Uri("/api/v1/users", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await studentClient.GetAsync(new Uri("/api/v1/audit-logs", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Resource ownership: Student can view own profile, NOT Admin's profile
        (await studentClient.GetAsync(new Uri($"/api/v1/users/{studentAuth.User.Id}", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await studentClient.GetAsync(new Uri($"/api/v1/users/{adminAuth.User.Id}", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Admin can view any user and paginated audit logs
        (await adminClient.GetAsync(new Uri($"/api/v1/users/{studentAuth.User.Id}", UriKind.Relative)))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var users = await adminClient.GetFromJsonAsync<PagedResult<UserDto>>(
            new Uri("/api/v1/users?page=1&pageSize=10", UriKind.Relative),
            JsonOptions);
        users!.TotalCount.Should().BeGreaterThanOrEqualTo(4);

        var logs = await adminClient.GetFromJsonAsync<PagedResult<AuditLogDto>>(
            new Uri("/api/v1/audit-logs?page=1&pageSize=20", UriKind.Relative),
            JsonOptions);
        logs!.Items.Should().NotBeEmpty();
        logs.Items.Should().NotContain(l =>
            (l.NewValues ?? string.Empty).Contains("AQAAAA", StringComparison.Ordinal));
    }
}
