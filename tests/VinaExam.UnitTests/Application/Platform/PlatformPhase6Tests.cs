using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformPhase6Tests
{
    [Fact]
    public void PartnerCommission_CalculatesRoundedAmount_AndValidatesRate()
    {
        var now = DateTimeOffset.UtcNow;
        var partner = PlatformPartner.Create("edu-partner", "Edu Partner VN", "partner@edu.vn", 12.5m, null, now);
        partner.Code.Should().Be("EDU-PARTNER");

        var commission = PartnerReferralCommission.Record(
            partner.Id, Guid.NewGuid(), "center-a", null, 1_990_000m, partner.CommissionPercent, "Pro annual", now);
        commission.CommissionAmountVnd.Should().Be(248_750m);
        commission.Status.Should().Be(PartnerCommissionStatus.Pending);

        commission.SetStatus(PartnerCommissionStatus.Paid, "Bank ref #123", now);
        commission.Status.Should().Be(PartnerCommissionStatus.Paid);
        commission.PaidAt.Should().Be(now);

        var badRate = () => PlatformPartner.Create("BAD", "Bad", "a@b.com", 65m, null, now);
        badRate.Should().Throw<DomainException>();
    }

    [Fact]
    public void CustomDomain_NormalizesHostname_AndBlocksPlatformHosts()
    {
        TenantCustomDomain.NormalizeHostname("https://Exam.Center.edu.vn/").Should().Be("exam.center.edu.vn");

        var blockVercel = () => TenantCustomDomain.NormalizeHostname("mycenter.vercel.app");
        blockVercel.Should().Throw<DomainException>();

        var blockRender = () => TenantCustomDomain.NormalizeHostname("api.onrender.com");
        blockRender.Should().Throw<DomainException>();

        var domain = TenantCustomDomain.Register(Guid.NewGuid(), "exam.center.edu.vn", "CloudflareForSaaS", DateTimeOffset.UtcNow);
        domain.VerificationToken.Should().StartWith("vinaexam-verify=");
        domain.Status.Should().Be(CustomDomainStatus.PendingVerification);
    }

    [Fact]
    public void SupportTicket_GeneratesTicketCode_AndTracksResolution()
    {
        var now = DateTimeOffset.UtcNow;
        var ticket = PlatformSupportTicket.Create(
            Guid.NewGuid(), "center-a", "Cannot export grades", "Technical", SupportTicketPriority.High, "admin@center.vn", now);

        ticket.TicketCode.Should().StartWith($"SUP-{now:yyyy}-");
        ticket.Status.Should().Be(SupportTicketStatus.Open);
        ticket.ResolvedAt.Should().BeNull();

        ticket.UpdateMeta(SupportTicketStatus.Resolved, SupportTicketPriority.High, "superadmin@vinaexam.vn", now.AddMinutes(15));
        ticket.ResolvedAt.Should().Be(now.AddMinutes(15));
    }

    [Fact]
    public void StatusIncident_TracksStateTransitions()
    {
        var now = DateTimeOffset.UtcNow;
        var inc = PlatformStatusIncident.Create("Elevated API latency", "Api", StatusIncidentSeverity.Minor, "Investigating", true, "superadmin@vinaexam.vn", now);
        inc.State.Should().Be(StatusIncidentState.Investigating);
        inc.ResolvedAt.Should().BeNull();

        inc.Update(StatusIncidentState.Resolved, "Mitigated", true, now.AddMinutes(20));
        inc.State.Should().Be(StatusIncidentState.Resolved);
        inc.ResolvedAt.Should().Be(now.AddMinutes(20));
    }
}
