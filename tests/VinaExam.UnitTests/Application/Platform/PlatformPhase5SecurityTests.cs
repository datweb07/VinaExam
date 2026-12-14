using Microsoft.AspNetCore.Http;
using VinaExam.Api.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformPhase5SecurityTests
{
    [Theory]
    [InlineData("/api/v1/platform/tenants", true)]
    [InlineData("/api/v1/auth/change-password", true)]
    [InlineData("/api/v1/auth/2fa/disable", true)]
    [InlineData("/api/v1/tenants/settings/payment", true)]
    [InlineData("/api/v1/tenants/export-data", true)]
    [InlineData("/api/v1/privacy/anonymize", true)]
    [InlineData("/api/v1/users/123/role", true)]
    [InlineData("/api/v1/classes", false)]
    [InlineData("/api/v1/exams", false)]
    public void SupportAccessMiddleware_PermanentlyBlocksSensitiveEndpoints(string path, bool expectedForbidden)
    {
        SupportAccessEnforcementMiddleware
            .IsPermanentlyForbiddenDuringImpersonation(new PathString(path))
            .Should().Be(expectedForbidden);
    }

    [Fact]
    public void AuditChain_VerifiesIntactChain_AndDetectsTampering()
    {
        var t0 = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        var e1 = PlatformAuditChainEntry.Append(1, "SupportAccessStarted", "superadmin@vinaexam.vn", "SupportAccessSession", "s1", "{}", PlatformAuditChainEntry.GenesisHash, t0);
        var e2 = PlatformAuditChainEntry.Append(2, "LegalHoldEnabled", "superadmin@vinaexam.vn", "Tenant", "t1", "{}", e1.EntryHash, t0.AddMinutes(1));
        var e3 = PlatformAuditChainEntry.Append(3, "PlatformAdminCreated", "superadmin@vinaexam.vn", "User", "u2", "{}", e2.EntryHash, t0.AddMinutes(2));

        PlatformAuditChainEntry.VerifyChain([e1, e2, e3], out var brokenOk).Should().BeTrue();
        brokenOk.Should().BeNull();

        // Tamper with sequence 2 by passing a broken previousHash
        var tampered = PlatformAuditChainEntry.Append(2, "LegalHoldEnabled", "superadmin@vinaexam.vn", "Tenant", "t1", "{}", "deadbeef", t0.AddMinutes(1));
        PlatformAuditChainEntry.VerifyChain([e1, tampered, e3], out var brokenSeq).Should().BeFalse();
        brokenSeq.Should().Be(2);
    }

    [Fact]
    public void SupportAccessSession_DefaultsToReadOnly_AndClampsDurationTo30Minutes()
    {
        var now = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var session = SupportAccessSession.Start(
            Guid.NewGuid(),
            "superadmin@vinaexam.vn",
            Guid.NewGuid(),
            "default",
            Guid.NewGuid(),
            "admin@vinaexam.vn",
            "Investigating grading issue",
            "TICKET-1042",
            durationMinutes: 120,
            now);

        session.IsReadOnly.Should().BeTrue();
        session.ExpiresAt.Should().Be(now.AddMinutes(SupportAccessSession.MaxSessionMinutes));
        session.IsActiveAt(now.AddMinutes(10)).Should().BeTrue();
        session.IsActiveAt(now.AddMinutes(31)).Should().BeFalse();

        session.Revoke("Done", now.AddMinutes(5));
        session.IsActiveAt(now.AddMinutes(6)).Should().BeFalse();
    }
}
