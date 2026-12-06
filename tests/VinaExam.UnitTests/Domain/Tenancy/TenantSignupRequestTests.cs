using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Domain.Tenancy;

public sealed class TenantSignupRequestTests
{
    [Fact]
    public void StateMachine_VerifyThenApprove_TransitionsCleanly()
    {
        var now = DateTimeOffset.UtcNow;
        var req = TenantSignupRequest.Create(
            "Bright Future",
            "LanguageCenter",
            150,
            "HCMC",
            "https://bright.vn",
            "bright-future",
            "Nguyen Van A",
            "a@bright.vn",
            "0909123456",
            null,
            "v1.0",
            "hash-1",
            now);

        req.Status.Should().Be(TenantSignupStatus.PendingEmailVerification);
        req.ReferenceCode.Should().StartWith("TSR-");

        req.VerifyEmail(now.AddHours(1));
        req.Status.Should().Be(TenantSignupStatus.PendingApproval);

        var tenantId = Guid.NewGuid();
        req.Approve(tenantId, TenantPlanType.Trial, Guid.NewGuid(), now.AddHours(2));
        req.Status.Should().Be(TenantSignupStatus.Approved);
        req.ApprovedTenantId.Should().Be(tenantId);
        req.ApprovedPlanType.Should().Be(TenantPlanType.Trial);

        var approveAgain = () => req.Approve(Guid.NewGuid(), TenantPlanType.Standard, null, now.AddHours(3));
        approveAgain.Should().Throw<DomainException>();
    }

    [Fact]
    public void VerifyEmail_AfterExpiry_MarksExpiredAndThrows()
    {
        var now = DateTimeOffset.UtcNow;
        var req = TenantSignupRequest.Create(
            "Late Center", "School", 50, "Hanoi", null, "late-center", "Bob", "bob@late.vn", "0909000111", null, "v1.0", "hash-2", now);

        var act = () => req.VerifyEmail(now.AddHours(25));
        act.Should().Throw<DomainException>();
        req.Status.Should().Be(TenantSignupStatus.Expired);
    }

    [Fact]
    public void ResendVerification_EnforcesMaxCap()
    {
        var now = DateTimeOffset.UtcNow;
        var req = TenantSignupRequest.Create(
            "Cap Center", "School", 50, "Hanoi", null, "cap-center", "Bob", "bob@cap.vn", "0909000111", null, "v1.0", "hash-0", now);

        for (var i = 1; i <= TenantSignupRequest.MaxVerificationResends; i++)
        {
            req.RefreshVerificationToken($"hash-{i}", now.AddMinutes(i));
        }

        var fourth = () => req.RefreshVerificationToken("hash-4", now.AddMinutes(10));
        fourth.Should().Throw<DomainException>();
    }

    [Fact]
    public void Reject_RequiresNonEmptyReason()
    {
        var now = DateTimeOffset.UtcNow;
        var req = TenantSignupRequest.Create(
            "Reject Center", "Other", 20, "Danang", null, "reject-center", "Jane", "jane@rej.vn", "0909000222", null, "v1.0", "hash-3", now);
        req.VerifyEmail(now.AddMinutes(5));

        var emptyReason = () => req.Reject("  ", null, now.AddMinutes(10));
        emptyReason.Should().Throw<ArgumentException>();

        req.Reject("Incomplete verification info", Guid.NewGuid(), now.AddMinutes(10));
        req.Status.Should().Be(TenantSignupStatus.Rejected);
        req.RejectionReason.Should().Be("Incomplete verification info");
    }
}
