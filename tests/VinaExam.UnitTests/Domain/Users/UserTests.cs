using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain.Users;

public sealed class UserTests
{
    [Fact]
    public void Create_NormalizesEmailAndTrimsFields()
    {
        var user = User.Create("  Student@VinaExam.vn ", "  Nguyen Van A  ", UserRole.Student);

        user.Email.Should().Be("Student@VinaExam.vn");
        user.NormalizedEmail.Should().Be("STUDENT@VINAEXAM.VN");
        user.FullName.Should().Be("Nguyen Van A");
        user.Role.Should().Be(UserRole.Student);
        user.IsActive.Should().BeTrue();
    }

    [Fact]
    public void RecordFailedLogin_LocksAccountAfterMaxAttempts_AndUnlocksAfterDuration()
    {
        var user = User.Create("user@vinaexam.vn", "Test User", UserRole.Student);
        var now = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        for (var i = 0; i < User.MaxFailedLoginAttempts - 1; i++)
        {
            user.RecordFailedLogin(now);
            user.IsLockedOut(now).Should().BeFalse();
        }

        user.RecordFailedLogin(now);

        user.IsLockedOut(now).Should().BeTrue();
        user.IsLockedOut(now.Add(User.LockoutDuration).AddSeconds(-1)).Should().BeTrue();
        user.IsLockedOut(now.Add(User.LockoutDuration)).Should().BeFalse();
    }

    [Fact]
    public void RecordSuccessfulLogin_ResetsFailedAttemptsAndSetsTimestamp()
    {
        var user = User.Create("user@vinaexam.vn", "Test User", UserRole.Teacher);
        var now = new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        user.RecordFailedLogin(now);
        user.RecordFailedLogin(now);
        user.RecordSuccessfulLogin(now.AddMinutes(1));

        user.FailedLoginCount.Should().Be(0);
        user.LockoutEndAt.Should().BeNull();
        user.LastLoginAt.Should().Be(now.AddMinutes(1));
    }
}
