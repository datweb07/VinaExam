using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain.Users;

public sealed class AccountStatusAndBackoffTests
{
    [Fact]
    public void CreateSelfRegistered_BlocksAdminAndSuperAdmin()
    {
        var actAdmin = () => User.CreateSelfRegistered("a@test.vn", "Admin", UserRole.Admin);
        var actSuper = () => User.CreateSelfRegistered("s@test.vn", "Super", UserRole.SuperAdmin);

        actAdmin.Should().Throw<DomainException>();
        actSuper.Should().Throw<DomainException>();
    }

    [Fact]
    public void AccountStatus_StateMachine_TransitionsCleanly()
    {
        var user = User.CreateSelfRegistered("stu@test.vn", "Student A", UserRole.Student);
        user.Status.Should().Be(AccountStatus.PendingEmailVerification);
        user.IsActive.Should().BeFalse();

        var afterVerify = user.VerifyEmail(requireApproval: true);
        afterVerify.Should().Be(AccountStatus.PendingApproval);
        user.IsActive.Should().BeFalse();

        user.Approve();
        user.Status.Should().Be(AccountStatus.Active);
        user.IsActive.Should().BeTrue();

        user.Suspend("Violation");
        user.Status.Should().Be(AccountStatus.Suspended);
        user.IsActive.Should().BeFalse();

        user.Unsuspend();
        user.Status.Should().Be(AccountStatus.Active);
        user.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Reject_RequiresNonEmptyReason()
    {
        var user = User.CreateSelfRegistered("stu2@test.vn", "Student B", UserRole.Student);
        user.VerifyEmail(requireApproval: true);

        var actEmpty = () => user.Reject("   ");
        actEmpty.Should().Throw<ArgumentException>();

        user.Reject("Not enrolled in center");
        user.Status.Should().Be(AccountStatus.Rejected);
        user.RejectionReason.Should().Be("Not enrolled in center");
    }

    [Fact]
    public void OutboxMessage_ExponentialBackoff_SchedulesIncreasingNextRetryAt()
    {
        var now = DateTimeOffset.UtcNow;
        var msg = OutboxMessage.Create("SendEmail", "{}", now);

        msg.RecordFailure("SMTP timeout", now);
        msg.Attempts.Should().Be(1);
        msg.NextRetryAt.Should().Be(now.AddSeconds(30));

        msg.RecordFailure("SMTP timeout", now);
        msg.Attempts.Should().Be(2);
        msg.NextRetryAt.Should().Be(now.AddSeconds(120));

        msg.ResetForRetry();
        msg.Attempts.Should().Be(0);
        msg.NextRetryAt.Should().BeNull();
        msg.LastError.Should().BeNull();
    }
}
