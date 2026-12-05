using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;

namespace VinaExam.UnitTests.Domain.Exams;

public sealed class ItemAnalysisAndAppealsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ItemAnalysisCalculator_DistinguishesHighAndLowDiscriminationQuestions()
    {
        var goodQ = Guid.NewGuid();
        var badQ = Guid.NewGuid();
        var a1 = Guid.NewGuid();
        var a2 = Guid.NewGuid();
        var a3 = Guid.NewGuid();
        var a4 = Guid.NewGuid();

        var records = new List<AttemptQuestionPerformance>
        {
            // High performers get goodQ right, low performers get goodQ wrong -> D = +1.0 (Good)
            new(a1, 10m, goodQ, true),
            new(a2, 8m, goodQ, true),
            new(a3, 3m, goodQ, false),
            new(a4, 1m, goodQ, false),

            // High performers get badQ wrong, low performers get badQ right -> D = -1.0 (ShouldReview)
            new(a1, 10m, badQ, false),
            new(a2, 8m, badQ, false),
            new(a3, 3m, badQ, true),
            new(a4, 1m, badQ, true),
        };

        var metrics = ItemAnalysisCalculator.Calculate(records).ToDictionary(m => m.QuestionId);

        metrics[goodQ].DifficultyIndex.Should().Be(0.50m);
        metrics[goodQ].DiscriminationIndex.Should().Be(1.00m);
        metrics[goodQ].ShouldReview.Should().BeFalse();
        metrics[goodQ].Recommendation.Should().Be("Good");

        metrics[badQ].DiscriminationIndex.Should().Be(-1.00m);
        metrics[badQ].ShouldReview.Should().BeTrue();
        metrics[badQ].Recommendation.Should().Be("LowDiscrimination");
    }

    [Fact]
    public void GradeAppeal_Resolve_CannotResolveTwice()
    {
        var appeal = GradeAppeal.Create(Guid.NewGuid(), Guid.NewGuid(), 6.5m, "Please recheck Q3");
        appeal.Status.Should().Be(AppealStatus.Pending);

        var teacherId = Guid.NewGuid();
        appeal.Resolve(approve: true, adjustedScore: 7.5m, teacherResponse: "Added 1 point", teacherId, Now);
        appeal.Status.Should().Be(AppealStatus.Approved);
        appeal.AdjustedScore.Should().Be(7.5m);

        var act = () => appeal.Resolve(false, null, "Changed mind", teacherId, Now.AddMinutes(1));
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SuspiciousEventWeights_AccumulateSuspicionScore()
    {
        ExamAttempt.GetEventWeight(SuspiciousEventType.ConcurrentSession).Should().Be(40);
        ExamAttempt.GetEventWeight(SuspiciousEventType.CopyPasteAttempt).Should().Be(20);
        ExamAttempt.GetEventWeight(SuspiciousEventType.TabSwitch).Should().Be(15);
    }

    [Fact]
    public void AttemptAnswer_ApplyManualGrade_ValidatesBounds()
    {
        var answer = AttemptAnswer.Create(Guid.NewGuid(), Guid.NewGuid(), [], Now, "My essay");
        var act = () => answer.ApplyManualGrade(12m, 10m, "Too high", Guid.NewGuid(), Now);
        act.Should().Throw<DomainException>();

        answer.ApplyManualGrade(8.5m, 10m, "Well argued", Guid.NewGuid(), Now);
        answer.EarnedPoints.Should().Be(8.5m);
        answer.RequiresManualGrading.Should().BeFalse();
        answer.TeacherComment.Should().Be("Well argued");
    }
}
