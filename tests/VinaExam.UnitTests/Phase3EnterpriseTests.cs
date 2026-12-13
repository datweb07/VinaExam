using VinaExam.Domain.Common;
using VinaExam.Domain.Operations;

namespace VinaExam.UnitTests;

public sealed class Phase3EnterpriseTests
{
    [Fact]
    public void AdmissionLead_LifecycleAndConversion_EnforcesRules()
    {
        var lead = AdmissionLead.Create("Nguyen Minh", "0909123456", "minh@test.vn", "Facebook");
        lead.Status.Should().Be(LeadStatus.New);

        var lostWithoutReason = () => lead.UpdatePipeline(
            LeadStatus.Lost, null, null, null, null, null, null, null, null);
        lostWithoutReason.Should().Throw<DomainException>();

        var now = DateTimeOffset.UtcNow;
        var studentId = Guid.NewGuid();
        lead.MarkConverted(studentId, now);
        lead.Status.Should().Be(LeadStatus.Converted);
        lead.ConvertedStudentId.Should().Be(studentId);

        var mutateAfterConvert = () => lead.UpdatePipeline(
            LeadStatus.Contacted, null, null, null, null, null, null, null, null);
        mutateAfterConvert.Should().Throw<DomainException>();
    }

    [Fact]
    public void StaffPermissionSet_NormalizesDeduplicatesAndValidates()
    {
        var set = StaffPermissionSet.Create(
            "  Accountant ",
            "Kế toán",
            [StaffPermissions.FinanceInvoicesRead, "FINANCE.INVOICES.READ", StaffPermissions.FinancePayrollManage]);

        set.Code.Should().Be("accountant");
        set.GetPermissions().Should().BeEquivalentTo([
            StaffPermissions.FinanceInvoicesRead,
            StaffPermissions.FinancePayrollManage,
        ]);

        var emptyPerms = () => StaffPermissionSet.Create("bad", "Bad", []);
        emptyPerms.Should().Throw<DomainException>();
    }

    [Fact]
    public void Branch_CreateAndUpdate_NormalizesCode()
    {
        var branch = Branch.Create(" cs1 ", "Cơ sở Quận 1", "123 Lê Lợi", "028123456");
        branch.Code.Should().Be("CS1");
        branch.IsActive.Should().BeTrue();

        branch.Update("Cơ sở Q1 - Mới", "456 Nguyễn Huệ", null, null, false);
        branch.Name.Should().Be("Cơ sở Q1 - Mới");
        branch.IsActive.Should().BeFalse();
    }

    [Fact]
    public void RecurringBillingSchedule_AdvanceNextRun_HandlesMonthRolloverAndValidatesBounds()
    {
        var schedule = RecurringBillingSchedule.Create(
            Guid.NewGuid(),
            "Học phí tháng",
            1_500_000m,
            billingDayOfMonth: 28,
            dueDaysAfterIssue: 10,
            nextRunDate: new DateOnly(2026, 1, 28));

        var ranAt = new DateTimeOffset(2026, 1, 28, 8, 0, 0, TimeSpan.Zero);
        schedule.AdvanceNextRun(ranAt);
        schedule.LastRunAt.Should().Be(ranAt);
        schedule.NextRunDate.Should().Be(new DateOnly(2026, 2, 28));

        var invalidDay = () => RecurringBillingSchedule.Create(
            Guid.NewGuid(), "Bad", 100_000m, billingDayOfMonth: 31, dueDaysAfterIssue: 10, new DateOnly(2026, 1, 1));
        invalidDay.Should().Throw<DomainException>();
    }
}
