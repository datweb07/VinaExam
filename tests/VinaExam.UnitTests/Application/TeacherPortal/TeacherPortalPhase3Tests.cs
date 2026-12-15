using VinaExam.Domain.Common;
using VinaExam.Domain.Lms;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.TeacherPortal;

public sealed class TeacherPortalPhase3Tests
{
    [Fact]
    public void FeatureCatalog_IncludesGradingRubricsProFeature()
    {
        FeatureCatalog.IsValidKey("grading.rubrics").Should().BeTrue();
    }

    [Fact]
    public void GradingRubric_CreateUpdateAndClone_WorksAndEnforcesPositiveMaxPoints()
    {
        var teacherA = Guid.NewGuid();
        var teacherB = Guid.NewGuid();
        var criteria = "[{\"id\":\"c1\",\"title\":\"Content\",\"maxPoints\":10}]";

        var rubric = GradingRubric.Create("Essay Rubric", 10m, criteria, teacherA, isSharedWithTenant: true);
        rubric.IsSharedWithTenant.Should().BeTrue();

        var clone = rubric.CloneForTeacher(teacherB, "My Essay Rubric");
        clone.CreatedByTeacherId.Should().Be(teacherB);
        clone.IsSharedWithTenant.Should().BeFalse();
        clone.Title.Should().Be("My Essay Rubric");

        var invalid = () => GradingRubric.Create("Bad", 0m, criteria, teacherA);
        invalid.Should().Throw<DomainException>();
    }

    [Fact]
    public void Assignment_LatePenaltyAndReleasePolicy_BehaveAccurately()
    {
        var dueAt = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var assignment = Assignment.Create(
            Guid.NewGuid(),
            "Homework 1",
            dueAt,
            maxScore: 10m,
            allowLateSubmission: true,
            createdByTeacherId: Guid.NewGuid(),
            latePenaltyPercentPerDay: 10m,
            allowResubmission: false,
            gradeReleasePolicy: AssignmentGradeReleasePolicy.ManualBatch);

        // On time -> 0 penalty
        assignment.ComputeLatePenalty(dueAt.AddHours(-1), 8m).Should().Be(0m);
        // 1.5 days late -> 2 days -> 20% of 8 = 1.6
        assignment.ComputeLatePenalty(dueAt.AddHours(36), 8m).Should().Be(1.6m);
        // 15 days late -> capped at 100% -> 8.0
        assignment.ComputeLatePenalty(dueAt.AddDays(15), 8m).Should().Be(8m);

        // ManualBatch hidden until published
        assignment.AreGradesVisibleToStudent(dueAt.AddDays(1)).Should().BeFalse();
        assignment.PublishGrades(dueAt.AddDays(2));
        assignment.AreGradesVisibleToStudent(dueAt.AddDays(2)).Should().BeTrue();
    }

    [Fact]
    public void AssignmentSubmission_GradeWithLatePenaltyAndUnpublishedFlag_AppliesDeductionSafely()
    {
        var dueAt = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var sub = AssignmentSubmission.Submit(
            Guid.NewGuid(),
            Guid.NewGuid(),
            dueAt,
            allowLateSubmission: true,
            now: dueAt.AddDays(1),
            textContent: "My essay",
            fileUrl: null);

        sub.Grade(
            score: 8m,
            maxScore: 10m,
            feedback: "Good work",
            teacherId: Guid.NewGuid(),
            now: dueAt.AddDays(2),
            rubricScoresJson: "{\"c1\":8}",
            latePenaltyApplied: 0.8m,
            publishImmediately: false);

        sub.Score.Should().Be(7.2m);
        sub.LatePenaltyApplied.Should().Be(0.8m);
        sub.IsGradePublished.Should().BeFalse();

        sub.PublishGrade();
        sub.IsGradePublished.Should().BeTrue();
    }

    [Fact]
    public void CommentBankEntry_And_GradeChangeLog_CreateCleanly()
    {
        var teacherId = Guid.NewGuid();
        var comment = CommentBankEntry.Create("Clear thesis", "Strong argument structure.", teacherId, "Strength", "essay,logic", true);
        comment.UsageCount.Should().Be(0);
        comment.IncrementUsage();
        comment.UsageCount.Should().Be(1);

        var log = GradeChangeLog.Record(
            "AssignmentSubmission",
            Guid.NewGuid(),
            Guid.NewGuid(),
            oldScore: 7m,
            newScore: 8.5m,
            maxScore: 10m,
            changedByUserId: teacherId,
            changedAt: DateTimeOffset.UtcNow,
            wasPublishedAtChange: true,
            reason: "Re-evaluated criterion 2");

        log.OldScore.Should().Be(7m);
        log.NewScore.Should().Be(8.5m);
        log.WasPublishedAtChange.Should().BeTrue();
        log.Reason.Should().Be("Re-evaluated criterion 2");
    }
}
