using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Persistence;

namespace VinaExam.UnitTests.Domain;

public sealed class UserPrivacyAndLockKeyTests
{
    [Fact]
    public void AnonymizeForPrivacy_ClearsPii_Disables2FA_AndSoftDeletesUser()
    {
        var user = User.Create("student@example.com", "Nguyen Van A", UserRole.Student);
        user.SetAvatarUrl("https://cdn.example.com/avatar.png");
        user.SetPendingTwoFactorSecret("encrypted-secret");
        user.EnableTwoFactor("[\"hash1\"]");

        var now = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
        user.AnonymizeForPrivacy(now);

        user.Email.Should().StartWith("deleted-").And.EndWith("@anonymized.vinaexam.local");
        user.FullName.Should().Be("Deleted User");
        user.AvatarUrl.Should().BeNull();
        user.IsActive.Should().BeFalse();
        user.Status.Should().Be(AccountStatus.Suspended);
        user.IsDeleted.Should().BeTrue();
        user.DeletedAt.Should().Be(now);
        user.TwoFactorEnabled.Should().BeFalse();
        user.TwoFactorSecretEncrypted.Should().BeNull();
        user.TwoFactorRecoveryCodesHashJson.Should().BeNull();
    }

    [Fact]
    public void PostgresAdvisoryLockService_ComputeDeterministicKey_IsStableAndDistinct()
    {
        var keyA1 = PostgresAdvisoryLockService.ComputeDeterministicKey("worker:auto-submit-expired-attempts");
        var keyA2 = PostgresAdvisoryLockService.ComputeDeterministicKey("worker:auto-submit-expired-attempts");
        var keyB = PostgresAdvisoryLockService.ComputeDeterministicKey("worker:exam-reminder-sweep");

        keyA1.Should().Be(keyA2);
        keyA1.Should().NotBe(keyB);
    }
}
