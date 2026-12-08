using VinaExam.Domain.Billing;
using VinaExam.Domain.Common;
using VinaExam.Domain.Users;

namespace VinaExam.UnitTests.Domain;

public sealed class Phase24FinanceAndSecurityTests
{
    [Fact]
    public void DiscountCoupon_CalculatesPercentWithCapAndEnforcesLimits()
    {
        var now = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
        var coupon = DiscountCoupon.Create(
            "earlybird",
            "Early Bird 20%",
            DiscountType.Percent,
            value: 20m,
            maxDiscountAmount: 500_000m,
            minOrderAmount: 1_000_000m,
            maxRedemptions: 1,
            validFrom: now.AddDays(-1),
            validTo: now.AddDays(5));

        coupon.Code.Should().Be("EARLYBIRD");

        // 20% of 4,000,000 = 800,000 -> capped at 500,000.
        coupon.CalculateDiscount(4_000_000m, 4_000_000m, now).Should().Be(500_000m);

        // Never exceeds remaining balance.
        coupon.CalculateDiscount(4_000_000m, 300_000m, now).Should().Be(300_000m);

        // Once redeemed, further redemption throws.
        coupon.RecordRedemption();
        var act = () => coupon.CalculateDiscount(4_000_000m, 4_000_000m, now);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void TotpAuthenticator_GeneratesVerifiesAndSupportsClockDrift()
    {
        var secret = TotpAuthenticator.GenerateBase32Secret();
        var now = new DateTimeOffset(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

        var code = TotpAuthenticator.ComputeCode(secret, now);
        code.Should().HaveLength(6);
        code.All(char.IsAsciiDigit).Should().BeTrue();

        TotpAuthenticator.VerifyCode(secret, code, now).Should().BeTrue();
        TotpAuthenticator.VerifyCode(secret, code, now.AddSeconds(30)).Should().BeTrue("±1 step drift allowed");
        TotpAuthenticator.VerifyCode(secret, code, now.AddSeconds(90)).Should().BeFalse("beyond ±1 step drift rejected");
        TotpAuthenticator.VerifyCode(secret, "000000", now).Should().BeFalse();

        var uri = TotpAuthenticator.BuildOtpAuthUri("VinaExam", "admin@vinaexam.vn", secret);
        uri.Should().StartWith("otpauth://totp/VinaExam:admin%40vinaexam.vn?secret=");

        var recovery = TotpAuthenticator.GenerateRecoveryCodes(8);
        recovery.Should().HaveCount(8);
        TotpAuthenticator.HashRecoveryCode(recovery[0]).Should().Be(TotpAuthenticator.HashRecoveryCode(recovery[0].ToLowerInvariant()));
    }
}
