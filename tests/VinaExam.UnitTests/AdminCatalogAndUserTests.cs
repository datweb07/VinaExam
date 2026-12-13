using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests;

public sealed class AdminCatalogAndUserTests
{
    [Fact]
    public void Course_Update_UpdatesFieldsAndRejectsInvalidValues()
    {
        var course = Course.Create("ielts-01", "IELTS Foundation", 3_000_000m, 24, "Intro");
        course.Update("IELTS Intensive", 4_500_000m, 30, "Updated desc");

        course.Name.Should().Be("IELTS Intensive");
        course.TuitionFee.Should().Be(4_500_000m);
        course.TotalSessions.Should().Be(30);
        course.Description.Should().Be("Updated desc");

        var negFee = () => course.Update("Bad", -1m, 10, null);
        negFee.Should().Throw<DomainException>();

        var zeroSessions = () => course.Update("Bad", 1000m, 0, null);
        zeroSessions.Should().Throw<DomainException>();
    }

    [Fact]
    public void Classroom_Update_UpdatesFieldsAndRejectsZeroCapacity()
    {
        var room = Classroom.Create("r101", "Room 101", 25, "Floor 1");
        room.Update("Room 101A", 40, "Floor 2");

        room.Name.Should().Be("Room 101A");
        room.Capacity.Should().Be(40);
        room.Location.Should().Be("Floor 2");

        var invalid = () => room.Update("Room 101A", 0, null);
        invalid.Should().Throw<DomainException>();
    }

    [Fact]
    public void SubjectAndTopic_Update_TrimsAndPersists()
    {
        var subject = Subject.Create("math", "Mathematics", "Old");
        subject.Update("  Applied Math  ", "  New desc  ");
        subject.Name.Should().Be("Applied Math");
        subject.Description.Should().Be("New desc");

        var topic = Topic.Create(subject.Id, "Algebra", null);
        topic.Update("  Linear Algebra ", "Matrices");
        topic.Name.Should().Be("Linear Algebra");
        topic.Description.Should().Be("Matrices");
    }

    [Fact]
    public void User_AdminRecoveryAndLifecycle_WorksAsExpected()
    {
        var user = User.Create("student@test.vn", "Test Student", UserRole.Student);
        user.SetPendingTwoFactorSecret("encrypted-secret");
        user.EnableTwoFactor("[\"hash1\"]");
        user.TwoFactorEnabled.Should().BeTrue();

        user.DisableTwoFactor();
        user.TwoFactorEnabled.Should().BeFalse();
        user.TwoFactorSecretEncrypted.Should().BeNull();
        user.TwoFactorRecoveryCodesHashJson.Should().BeNull();

        user.UpdateProfile("  Renamed Student  ");
        user.FullName.Should().Be("Renamed Student");

        user.SetRole(UserRole.Teacher);
        user.Role.Should().Be(UserRole.Teacher);

        user.Suspend("Policy violation");
        user.IsActive.Should().BeFalse();
        user.Status.Should().Be(AccountStatus.Suspended);

        user.Unsuspend();
        user.IsActive.Should().BeTrue();
        user.Status.Should().Be(AccountStatus.Active);
    }

    [Fact]
    public void AdminErrorCodes_AreStableMachineReadableConstants()
    {
        ErrorCodes.LastAdminCannotBeModified.Should().Be("LAST_ADMIN_CANNOT_BE_MODIFIED");
        ErrorCodes.UserHasUnsettledAccounting.Should().Be("USER_HAS_UNSETTLED_ACCOUNTING");
    }
}
