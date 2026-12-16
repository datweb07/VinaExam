using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase8Tests
{
    [Fact]
    public void QrAttendanceTokenHelper_RoundTripAndTamperDetection_Works()
    {
        var tenantId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(90);
        var salt = QrAttendanceTokenHelper.GenerateSalt();

        var token = QrAttendanceTokenHelper.GenerateToken(tenantId, sessionId, expiresAt, salt);

        QrAttendanceTokenHelper.TryParsePayload(
            token,
            out var parsedTenantId,
            out var parsedSessionId,
            out var parsedExpiresAt,
            out var payloadB64,
            out var sigB64).Should().BeTrue();

        parsedTenantId.Should().Be(tenantId);
        parsedSessionId.Should().Be(sessionId);
        parsedExpiresAt.ToUnixTimeSeconds().Should().Be(expiresAt.ToUnixTimeSeconds());

        QrAttendanceTokenHelper.VerifySignature(payloadB64, sigB64, salt).Should().BeTrue();

        // Tampered signature must fail
        QrAttendanceTokenHelper.VerifySignature(payloadB64, sigB64 + "x", salt).Should().BeFalse();

        // Rotated salt (revocation) must invalidate old tokens
        var newSalt = QrAttendanceTokenHelper.GenerateSalt();
        QrAttendanceTokenHelper.VerifySignature(payloadB64, sigB64, newSalt).Should().BeFalse();
    }

    [Fact]
    public void ClassTeachingAssistant_GranularPermissions_UpdateCorrectly()
    {
        var ta = ClassTeachingAssistant.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            canTakeAttendance: true,
            canGradeAssignments: false,
            canManageMaterials: true,
            canViewRoster: true,
            canModerateDiscussions: false,
            canEditGradebook: false);

        ta.IsActive.Should().BeTrue();
        ta.CanTakeAttendance.Should().BeTrue();
        ta.CanEditGradebook.Should().BeFalse();

        ta.UpdatePermissions(true, true, true, true, true, false, isActive: true);
        ta.CanGradeAssignments.Should().BeTrue();
        ta.CanEditGradebook.Should().BeFalse();

        ta.Deactivate();
        ta.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ConferenceSlot_PreventsDoubleBookingAndSupportsReleaseAndComplete()
    {
        var start = DateTimeOffset.UtcNow.AddDays(1);
        var slot = ConferenceSlot.Create(Guid.NewGuid(), start, start.AddMinutes(30), Guid.NewGuid(), "https://meet.google.com/abc");
        slot.Status.Should().Be(ConferenceSlotStatus.Open);

        var parent1 = Guid.NewGuid();
        var student1 = Guid.NewGuid();
        slot.Book(parent1, student1, DateTimeOffset.UtcNow, "Hỏi về tiến độ IELTS");
        slot.Status.Should().Be(ConferenceSlotStatus.Booked);
        slot.BookedByParentUserId.Should().Be(parent1);

        var actDoubleBook = () => slot.Book(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
        actDoubleBook.Should().Throw<DomainException>();

        slot.ReleaseBooking();
        slot.Status.Should().Be(ConferenceSlotStatus.Open);
        slot.BookedByParentUserId.Should().BeNull();

        slot.Book(parent1, student1, DateTimeOffset.UtcNow);
        slot.Complete("Đã thống nhất kế hoạch ôn tập.");
        slot.Status.Should().Be(ConferenceSlotStatus.Completed);
        slot.TeacherSummary.Should().Contain("ôn tập");
    }

    [Fact]
    public void ClassSession_ConfigureOnlineMeeting_EnforcesJoinWindowBounds()
    {
        var start = DateTimeOffset.UtcNow.AddHours(2);
        var session = ClassSession.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), start, start.AddHours(1));

        session.ConfigureOnlineMeeting("https://zoom.us/j/123456", "Zoom", autoAttendanceOnJoin: true, joinWindowMinutesBefore: 20);
        session.OnlineMeetingUrl.Should().Be("https://zoom.us/j/123456");
        session.OnlineMeetingProvider.Should().Be("Zoom");
        session.AutoAttendanceOnJoin.Should().BeTrue();
        session.JoinWindowMinutesBefore.Should().Be(20);

        var actInvalid = () => session.ConfigureOnlineMeeting("https://zoom.us/j/123456", "Zoom", true, 200);
        actInvalid.Should().Throw<DomainException>();
    }

    [Fact]
    public void LearningOutcomeAndMapping_EnforcesCodeNormalizationAndWeightBounds()
    {
        var outcome = LearningOutcome.Create(Guid.NewGuid(), " clo-1 ", "Đọc hiểu học thuật", "Mô tả", 1);
        outcome.Code.Should().Be("CLO-1");

        var mapping = LearningOutcomeMapping.Create(outcome.Id, LearningOutcomeTargetType.Question, Guid.NewGuid(), 2.5m);
        mapping.Weight.Should().Be(2.5m);

        var actBadWeight = () => LearningOutcomeMapping.Create(outcome.Id, LearningOutcomeTargetType.Assignment, Guid.NewGuid(), 0m);
        actBadWeight.Should().Throw<DomainException>();
    }

    [Fact]
    public void FeatureCatalog_IncludesPhase8ProFeatureKeys()
    {
        FeatureCatalog.IsValidKey("lms.teaching_assistants").Should().BeTrue();
        FeatureCatalog.IsValidKey("analytics.clo_mapping").Should().BeTrue();
    }
}
