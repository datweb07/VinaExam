using VinaExam.Application.Features.Lms;
using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase6Tests
{
    [Fact]
    public void TeacherPrivateNote_IsStrictlyAuthorOwnedAndNeverExposedInStudentProfileDto()
    {
        var teacherId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var note = TeacherPrivateNote.Create(teacherId, studentId, "Needs extra geometry practice", tagsCsv: "support,math");

        note.AuthorTeacherId.Should().Be(teacherId);
        note.StudentId.Should().Be(studentId);
        note.Update("Improved after 1-on-1 review", "improved");
        note.Content.Should().Be("Improved after 1-on-1 review");

        // ADR-056 privacy assertion: StudentProfileSummaryDto (readable by Student/Parent/Admin) NEVER exposes PrivateNotes.
        var profileProps = typeof(StudentProfileSummaryDto).GetProperties().Select(p => p.Name).ToList();
        profileProps.Should().NotContain(n => n.Contains("PrivateNote", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ClassGroup_UpdateAtRiskThresholds_ValidatesBounds()
    {
        var cls = ClassGroup.Create(Guid.NewGuid(), "M10", "Math 10", Guid.NewGuid(), 25, new DateOnly(2026, 9, 1));
        cls.AtRiskAbsenceThreshold.Should().Be(3);
        cls.AtRiskMinScore10.Should().Be(5.0m);

        cls.UpdateAtRiskThresholds(2, 6.0m);
        cls.AtRiskAbsenceThreshold.Should().Be(2);
        cls.AtRiskMinScore10.Should().Be(6.0m);

        var badAbs = () => cls.UpdateAtRiskThresholds(0, 5m);
        badAbs.Should().Throw<DomainException>();

        var badScore = () => cls.UpdateAtRiskThresholds(3, 11m);
        badScore.Should().Throw<DomainException>();
    }

    [Fact]
    public void StudentReportCard_StartsAsDraftAndPublishesWithTimestamp()
    {
        var teacherId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        var card = StudentReportCard.CreateDraft(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Tháng 12/2026",
            9.5m,
            8.0m,
            8.5m,
            8.2m,
            8.55m,
            95.0m,
            teacherId,
            "Steady progress");

        card.Status.Should().Be(ReportCardStatus.Draft);
        card.PublishedAt.Should().BeNull();

        card.Publish(teacherId, now);
        card.Status.Should().Be(ReportCardStatus.Published);
        card.PublishedAt.Should().Be(now);
        card.PublishedByUserId.Should().Be(teacherId);
    }
}
