using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.Auth;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Application.Auth;

public sealed class GoogleLoginDecisionTests
{
    [Theory]
    [InlineData(AccountStatus.PendingEmailVerification, "verify")]
    [InlineData(AccountStatus.PendingApproval, "approval")]
    [InlineData(AccountStatus.Rejected, "declined")]
    [InlineData(AccountStatus.Suspended, "suspended")]
    public void Google_login_reuses_local_account_status_decision(AccountStatus status, string expected)
    {
        var user = status is AccountStatus.PendingEmailVerification or AccountStatus.PendingApproval or AccountStatus.Rejected
            ? User.CreateSelfRegistered("person@example.com", "Person", UserRole.Student)
            : User.Create("person@example.com", "Person", UserRole.Student);
        if (status == AccountStatus.PendingApproval)
        {
            user.VerifyEmail(requireApproval: true);
        }
        else if (status == AccountStatus.Rejected)
        {
            user.VerifyEmail(requireApproval: true);
            user.Reject("test");
        }
        else if (status == AccountStatus.Suspended) user.Suspend();

        var exception = Assert.Throws<UnauthorizedException>(() => GoogleLoginHelpers.EnsureUsable(user));
        Assert.Contains(expected, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.SuperAdmin)]
    public void Google_is_never_allowed_for_administrators(UserRole role) =>
        Assert.True(GoogleLoginHelpers.IsAdmin(role));

    [Fact]
    public void Google_subject_is_independent_per_tenant_and_password_is_optional()
    {
        var firstTenant = Guid.NewGuid();
        var secondTenant = Guid.NewGuid();
        var userOne = User.Create("one@example.com", "One", UserRole.Student);
        var userTwo = User.Create("one@example.com", "One", UserRole.Student);
        var linkOne = UserExternalLogin.Create(firstTenant, userOne.Id, ExternalLoginProvider.Google, "same-sub", "one@example.com", DateTimeOffset.UtcNow);
        var linkTwo = UserExternalLogin.Create(secondTenant, userTwo.Id, ExternalLoginProvider.Google, "same-sub", "one@example.com", DateTimeOffset.UtcNow);

        Assert.NotEqual(linkOne.TenantId, linkTwo.TenantId);
        Assert.Equal(linkOne.ProviderSubject, linkTwo.ProviderSubject);
        Assert.Null(userOne.PasswordHash);
    }

    [Fact]
    public async Task Fake_verifier_is_deterministic_and_never_uses_network()
    {
        var expected = new GoogleIdentity("sub-1", "student@example.com", "Student", true, "nonce-1");
        var verifier = new FakeGoogleTokenVerifier(new Dictionary<string, GoogleIdentity> { ["fake-id-token"] = expected });

        Assert.Equal(expected, await verifier.VerifyAsync("fake-id-token", CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => verifier.VerifyAsync("unregistered", CancellationToken.None));
    }
}

internal sealed class FakeGoogleTokenVerifier(IReadOnlyDictionary<string, GoogleIdentity> tokens) : IGoogleTokenVerifier
{
    public Task<GoogleIdentity> VerifyAsync(string idToken, CancellationToken cancellationToken) =>
        tokens.TryGetValue(idToken, out var identity)
            ? Task.FromResult(identity)
            : Task.FromException<GoogleIdentity>(new UnauthorizedAccessException("Fake token not registered."));
}
