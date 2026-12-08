using Microsoft.Extensions.Time.Testing;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain.Exams;

public sealed class ExamResultVisibilityTests
{
    private static Exam BuildExam(ResultVisibilityPolicy policy, DateTimeOffset? endsAt = null, bool showCorrectAnswers = true)
    {
        var startsAt = endsAt?.AddHours(-2);
        return Exam.Create(
            subjectId: Guid.NewGuid(),
            title: "Visibility Policy Test Exam",
            durationMinutes: 30,
            passScore: 1m,
            createdByTeacherId: Guid.NewGuid(),
            matrixRules: [new(Guid.NewGuid(), Difficulty.Easy, 1, 2m)],
            startsAt: startsAt,
            endsAt: endsAt,
            resultPolicy: policy,
            showCorrectAnswers: showCorrectAnswers);
    }

    [Fact]
    public void ImmediatePolicy_IsAlwaysVisible_BeforeDuringAndAfterWindow()
    {
        var endsAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(endsAt.AddMinutes(-30));
        var exam = BuildExam(ResultVisibilityPolicy.Immediate, endsAt);

        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeTrue();
        clock.Advance(TimeSpan.FromHours(1));
        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeTrue();
    }

    [Fact]
    public void HiddenPolicy_IsNeverVisibleToStudents_EvenAfterExamCloses()
    {
        var endsAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(endsAt.AddMinutes(-30));
        var exam = BuildExam(ResultVisibilityPolicy.Hidden, endsAt);

        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeFalse();
        clock.Advance(TimeSpan.FromDays(7));
        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeFalse();
    }

    [Fact]
    public void AfterExamClosesPolicy_HidesBeforeEndsAt_AndRevealsAtAndAfterEndsAt()
    {
        var endsAt = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(endsAt.AddSeconds(-1));
        var exam = BuildExam(ResultVisibilityPolicy.AfterExamCloses, endsAt);

        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeFalse();

        clock.Advance(TimeSpan.FromSeconds(1));
        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeTrue();

        clock.Advance(TimeSpan.FromMinutes(15));
        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeTrue();
    }

    [Fact]
    public void AfterExamClosesPolicy_WithNoEndsAt_IsImmediatelyVisible()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
        var exam = BuildExam(ResultVisibilityPolicy.AfterExamCloses, endsAt: null);

        exam.AreResultsVisibleToStudent(clock.GetUtcNow()).Should().BeTrue();
    }
}
