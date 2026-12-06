using VinaExam.Domain.Common;
using VinaExam.Domain.Onboarding;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain.Onboarding;

public sealed class OnboardingEntitiesTests
{
    [Fact]
    public void TenantInvitation_RejectsSuperAdminRole()
    {
        var now = DateTimeOffset.UtcNow;
        var act = () => TenantInvitation.Create("x@test.vn", "X", UserRole.SuperAdmin, "hash", now, now.AddDays(1), null);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void TenantInvitation_AcceptAndRevoke_EnforcesOneTimeLifecycle()
    {
        var now = DateTimeOffset.UtcNow;
        var invite = TenantInvitation.Create("a@test.vn", "Alice", UserRole.Student, "hash1", now, now.AddDays(7), null);
        invite.IsActive(now).Should().BeTrue();

        invite.MarkAccepted(now.AddMinutes(5));
        invite.IsActive(now.AddMinutes(6)).Should().BeFalse();

        var acceptAgain = () => invite.MarkAccepted(now.AddMinutes(10));
        acceptAgain.Should().Throw<DomainException>();

        var revokeAccepted = () => invite.Revoke(now.AddMinutes(10));
        revokeAccepted.Should().Throw<DomainException>();
    }

    [Fact]
    public void ClassJoinCode_RespectsMaxUsesAndRevocation()
    {
        var now = DateTimeOffset.UtcNow;
        var code = ClassJoinCode.Create(Guid.NewGuid(), now, now.AddDays(7), maxUses: 2);
        code.Code.Should().HaveLength(8);
        code.CanUse(now).Should().BeTrue();

        code.Redeem(now);
        code.Redeem(now);
        code.UsedCount.Should().Be(2);
        code.CanUse(now).Should().BeFalse();

        var thirdRedeem = () => code.Redeem(now);
        thirdRedeem.Should().Throw<DomainException>();

        var revocable = ClassJoinCode.Create(Guid.NewGuid(), now, now.AddDays(7), maxUses: 10);
        revocable.Revoke();
        revocable.CanUse(now).Should().BeFalse();
    }

    [Fact]
    public void ParentLinkCode_IsStrictlyOneTime()
    {
        var now = DateTimeOffset.UtcNow;
        var code = ParentLinkCode.Create(Guid.NewGuid(), now, now.AddDays(7));
        code.IsActive(now).Should().BeTrue();

        code.MarkUsed(Guid.NewGuid(), now.AddMinutes(1));
        code.IsActive(now.AddMinutes(2)).Should().BeFalse();

        var secondUse = () => code.MarkUsed(Guid.NewGuid(), now.AddMinutes(3));
        secondUse.Should().Throw<DomainException>();
    }
}
