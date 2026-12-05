using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.UnitTests.Domain.Exams;

public sealed class ExamPaperGeneratorTests
{
    private static readonly Guid SubjectId = Guid.NewGuid();
    private static readonly Guid TopicGrammar = Guid.NewGuid();
    private static readonly Guid TopicVocab = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();

    private static Question BuildQuestion(Guid topicId, Difficulty difficulty, string content) =>
        Question.Create(
            SubjectId,
            topicId,
            difficulty,
            QuestionType.SingleChoice,
            content,
            TeacherId,
            [
                new($"{content} - Opt A", true),
                new($"{content} - Opt B", false),
                new($"{content} - Opt C", false),
                new($"{content} - Opt D", false),
            ]);

    private static List<Question> BuildPool()
    {
        var pool = new List<Question>();
        for (var i = 1; i <= 5; i++)
        {
            pool.Add(BuildQuestion(TopicGrammar, Difficulty.Easy, $"Grammar Easy #{i}"));
            pool.Add(BuildQuestion(TopicGrammar, Difficulty.Medium, $"Grammar Medium #{i}"));
            pool.Add(BuildQuestion(TopicGrammar, Difficulty.Hard, $"Grammar Hard #{i}"));
            pool.Add(BuildQuestion(TopicVocab, Difficulty.Easy, $"Vocab Easy #{i}"));
            pool.Add(BuildQuestion(TopicVocab, Difficulty.Hard, $"Vocab Hard #{i}"));
        }

        return pool;
    }

    private static List<ExamMatrixRule> BuildRules() =>
    [
        ExamMatrixRule.Create(Guid.Empty, TopicGrammar, Difficulty.Easy, 3, 1.0m),
        ExamMatrixRule.Create(Guid.Empty, TopicGrammar, Difficulty.Medium, 2, 1.5m),
        ExamMatrixRule.Create(Guid.Empty, TopicVocab, Difficulty.Easy, 2, 1.0m),
        ExamMatrixRule.Create(Guid.Empty, TopicVocab, Difficulty.Hard, 1, 2.5m),
    ];

    [Fact]
    public void Generate_SelectsExactCountsPerTopicAndDifficulty_WithoutDuplicates()
    {
        var pool = BuildPool();
        var rules = BuildRules();

        var paper = ExamPaperGenerator.Generate(rules, pool, seed: 42);

        paper.Seed.Should().Be(42);
        paper.Questions.Should().HaveCount(8);
        paper.TotalPoints.Should().Be(3 * 1.0m + 2 * 1.5m + 2 * 1.0m + 1 * 2.5m);
        paper.Questions.Select(q => q.Content).Should().OnlyHaveUniqueItems();
        paper.Questions.Count(q => q.TopicId == TopicGrammar && q.Difficulty == Difficulty.Easy).Should().Be(3);
        paper.Questions.Count(q => q.TopicId == TopicGrammar && q.Difficulty == Difficulty.Medium).Should().Be(2);
        paper.Questions.Count(q => q.TopicId == TopicVocab && q.Difficulty == Difficulty.Easy).Should().Be(2);
        paper.Questions.Count(q => q.TopicId == TopicVocab && q.Difficulty == Difficulty.Hard).Should().Be(1);
    }

    [Fact]
    public void Generate_WithSameSeed_ProducesIdenticalPaperEvenIfInputPoolOrderDiffers()
    {
        var pool = BuildPool();
        var reversedPool = pool.AsEnumerable().Reverse().ToList();
        var rules = BuildRules();
        var reversedRules = rules.AsEnumerable().Reverse().ToList();

        var first = ExamPaperGenerator.Generate(rules, pool, seed: 2026);
        var second = ExamPaperGenerator.Generate(reversedRules, reversedPool, seed: 2026);

        first.Questions.Select(q => q.Content)
            .Should().Equal(second.Questions.Select(q => q.Content));

        for (var i = 0; i < first.Questions.Count; i++)
        {
            first.Questions[i].Options.Select(o => o.Content)
                .Should().Equal(second.Questions[i].Options.Select(o => o.Content));
        }
    }

    [Fact]
    public void Generate_WithDifferentSeeds_ProducesDifferentOrderOrSelection()
    {
        var pool = BuildPool();
        var rules = BuildRules();

        var paperA = ExamPaperGenerator.Generate(rules, pool, seed: 100);
        var paperB = ExamPaperGenerator.Generate(rules, pool, seed: 999);

        paperA.Questions.Select(q => q.Content)
            .Should().NotEqual(paperB.Questions.Select(q => q.Content));
    }

    [Fact]
    public void Generate_WhenPoolInsufficient_ThrowsClearDomainException()
    {
        var pool = BuildPool(); // only 5 Grammar Easy questions
        List<ExamMatrixRule> rules = [ExamMatrixRule.Create(Guid.Empty, TopicGrammar, Difficulty.Easy, 6, 1.0m)];

        var act = () => ExamPaperGenerator.Generate(rules, pool, seed: 1);

        act.Should().Throw<DomainException>()
            .WithMessage("*Insufficient questions*required 6, available 5*");
    }

    [Fact]
    public void Generate_WhenShuffleOptionsDisabled_PreservesOriginalOptionOrder()
    {
        var pool = BuildPool();
        List<ExamMatrixRule> rules = [ExamMatrixRule.Create(Guid.Empty, TopicGrammar, Difficulty.Easy, 2, 1.0m)];

        var paper = ExamPaperGenerator.Generate(rules, pool, seed: 77, shuffleQuestions: false, shuffleOptions: false);

        foreach (var q in paper.Questions)
        {
            q.Options.Select(o => o.Content).Should().Equal(
                $"{q.Content} - Opt A",
                $"{q.Content} - Opt B",
                $"{q.Content} - Opt C",
                $"{q.Content} - Opt D");
        }
    }
}
