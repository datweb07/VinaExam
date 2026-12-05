using VinaExam.Domain.Common;
using VinaExam.Domain.Notifications;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain.Notifications;

public sealed class NotificationAndResetTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Notification_Create_And_MarkRead_IsIdempotent()
    {
        var userId = Guid.NewGuid();
        var notification = Notification.Create(
            userId,
            NotificationType.PaymentSucceeded,
            " Payment received ",
            " Invoice VEX123 paid ",
            Now,
            " /vi/student/invoices ");

        notification.UserId.Should().Be(userId);
        notification.Title.Should().Be("Payment received");
        notification.Message.Should().Be("Invoice VEX123 paid");
        notification.LinkUrl.Should().Be("/vi/student/invoices");
        notification.IsRead.Should().BeFalse();
        notification.ReadAt.Should().BeNull();

        var readAt = Now.AddMinutes(5);
        notification.MarkRead(readAt);
        notification.IsRead.Should().BeTrue();
        notification.ReadAt.Should().Be(readAt);

        // Calling MarkRead again must preserve the original ReadAt timestamp.
        notification.MarkRead(readAt.AddMinutes(10));
        notification.ReadAt.Should().Be(readAt);
    }

    [Fact]
    public void OutboxMessage_TracksFailures_And_ClearsErrorWhenProcessed()
    {
        var msg = OutboxMessage.Create("SendEmail", "{\"to\":\"a@b.com\"}", Now);
        msg.ProcessedAt.Should().BeNull();
        msg.Attempts.Should().Be(0);

        msg.RecordFailure("SMTP timeout");
        msg.Attempts.Should().Be(1);
        msg.LastError.Should().Be("SMTP timeout");

        msg.MarkProcessed(Now.AddSeconds(30));
        msg.ProcessedAt.Should().Be(Now.AddSeconds(30));
        msg.LastError.Should().BeNull();
    }

    [Fact]
    public void PasswordResetToken_IsActive_ChecksExpiryAndUsage()
    {
        var userId = Guid.NewGuid();
        var token = PasswordResetToken.Create(userId, "abc123hash", Now, Now.AddMinutes(30));

        token.IsActive(Now.AddMinutes(15)).Should().BeTrue();
        token.IsActive(Now.AddMinutes(30)).Should().BeFalse();

        token.MarkUsed(Now.AddMinutes(5));
        token.IsActive(Now.AddMinutes(10)).Should().BeFalse();
    }

    [Fact]
    public void PasswordResetToken_Create_ThrowsWhenExpiryNotInFuture()
    {
        var act = () => PasswordResetToken.Create(Guid.NewGuid(), "hash", Now, Now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void User_SetAvatarUrl_TrimsOrClearsValue()
    {
        var user = User.Create("student@vinaexam.vn", "Student A", UserRole.Student);
        user.AvatarUrl.Should().BeNull();

        user.SetAvatarUrl("  https://cdn.example.com/a.png  ");
        user.AvatarUrl.Should().Be("https://cdn.example.com/a.png");

        user.SetAvatarUrl("   ");
        user.AvatarUrl.Should().BeNull();
    }
}
