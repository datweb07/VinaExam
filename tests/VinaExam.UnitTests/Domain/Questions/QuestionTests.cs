using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain.Questions;

public sealed class QuestionTests
{
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid TopicId = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();

    [Fact]
    public void Create_SingleChoice_WithExactlyOneCorrectOption_Succeeds()
    {
        var q = Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "2 + 2 = ?",
            TeacherId,
            [new("3", false), new("4", true), new("5", false)]);

        q.Options.Should().HaveCount(3);
        q.Options.Single(o => o.IsCorrect).Content.Should().Be("4");
    }

    [Fact]
    public void Create_SingleChoice_WithTwoCorrectOptions_ThrowsDomainException()
    {
        var act = () => Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "Pick one",
            TeacherId,
            [new("A", true), new("B", true)]);

        act.Should().Throw<DomainException>().WithMessage("*exactly 1 correct*");
    }

    [Fact]
    public void Create_MultipleChoice_WithMultipleCorrectOptions_Succeeds()
    {
        var q = Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Medium,
            QuestionType.MultipleChoice,
            "Select primes",
            TeacherId,
            [new("2", true), new("3", true), new("4", false)]);

        q.Options.Count(o => o.IsCorrect).Should().Be(2);
    }

    [Fact]
    public void Create_WithFewerThanTwoOptions_ThrowsDomainException()
    {
        var act = () => Question.Create(
            SubjectId,
            TopicId,
            Difficulty.Easy,
            QuestionType.SingleChoice,
            "Only one option",
            TeacherId,
            [new("A", true)]);

        act.Should().Throw<DomainException>().WithMessage("*at least 2 options*");
    }
}
