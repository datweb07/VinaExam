using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Exams;

public sealed record GeneratedExamOption(
    Guid OptionId,
    string Content,
    bool IsCorrect,
    int Order);

public sealed record GeneratedExamQuestion(
    Guid QuestionId,
    Guid TopicId,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    string? ImageUrl,
    decimal Points,
    int Order,
    IReadOnlyList<GeneratedExamOption> Options,
    Guid? PassageId = null);

public sealed record GeneratedExamPaper(
    int Seed,
    IReadOnlyList<GeneratedExamQuestion> Questions,
    decimal TotalPoints);

/// <summary>
/// Pure domain service that builds a reproducible randomized exam paper from matrix rules
/// and a question pool using Fisher-Yates shuffling seeded with an integer seed.
/// </summary>
public static class ExamPaperGenerator
{
    public static GeneratedExamPaper Generate(
        IReadOnlyList<ExamMatrixRule> matrixRules,
        IReadOnlyList<Question> questionPool,
        int seed,
        bool shuffleQuestions = true,
        bool shuffleOptions = true)
    {
        ArgumentNullException.ThrowIfNull(matrixRules);
        ArgumentNullException.ThrowIfNull(questionPool);

        if (matrixRules.Count == 0)
        {
            throw new DomainException("Cannot generate an exam paper without matrix rules.");
        }

        var duplicateKeys = matrixRules
            .GroupBy(r => (r.TopicId, r.Difficulty))
            .Where(g => g.Count() > 1)
            .ToList();
        if (duplicateKeys.Count > 0)
        {
            throw new DomainException("Exam matrix contains duplicate (Topic, Difficulty) rules.");
        }

        // Non-cryptographic seeded PRNG is intentional: storing `seed` lets us reproduce
        // the exact exam paper and option order for any student attempt.
#pragma warning disable CA5394
        var rng = new Random(seed);
#pragma warning restore CA5394

        // Sort rules deterministically so generation never depends on DB row order.
        var orderedRules = matrixRules
            .OrderBy(r => r.TopicId)
            .ThenBy(r => r.Difficulty)
            .ToList();

        var groupedPool = questionPool
            .GroupBy(q => (q.TopicId, q.Difficulty))
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(q => q.Id).ThenBy(q => q.Content, StringComparer.Ordinal).ToList());

        var selected = new List<(Question Question, decimal Points)>();
        var seenQuestionIds = new HashSet<Guid>();

        foreach (var rule in orderedRules)
        {
            var key = (rule.TopicId, rule.Difficulty);
            if (!groupedPool.TryGetValue(key, out var candidates) || candidates.Count < rule.QuestionCount)
            {
                var available = candidates?.Count ?? 0;
                throw new DomainException(
                    $"Insufficient questions for topic '{rule.TopicId}' and difficulty '{rule.Difficulty}': " +
                    $"required {rule.QuestionCount}, available {available}.");
            }

            // Copy before shuffling so caller's pool is never mutated.
            var bucket = candidates.ToList();
            ShuffleInPlace(bucket, rng);

            for (var i = 0; i < rule.QuestionCount; i++)
            {
                var q = bucket[i];
                if (q.Id != Guid.Empty && !seenQuestionIds.Add(q.Id))
                {
                    throw new DomainException($"Duplicate question '{q.Id}' detected in question pool.");
                }

                selected.Add((q, rule.PointsPerQuestion));
            }
        }

        if (shuffleQuestions)
        {
            // Keep questions belonging to the same reading/audio passage contiguous as a single shuffle block.
            var blocks = new List<List<(Question Question, decimal Points)>>();
            var passageBlocks = new Dictionary<Guid, List<(Question Question, decimal Points)>>();

            foreach (var item in selected)
            {
                if (item.Question.PassageId.HasValue)
                {
                    if (!passageBlocks.TryGetValue(item.Question.PassageId.Value, out var block))
                    {
                        block = [];
                        passageBlocks[item.Question.PassageId.Value] = block;
                        blocks.Add(block);
                    }

                    block.Add(item);
                }
                else
                {
                    blocks.Add([item]);
                }
            }

            ShuffleInPlace(blocks, rng);
            selected = blocks.SelectMany(b => b).ToList();
        }

        var generatedQuestions = new List<GeneratedExamQuestion>(selected.Count);
        for (var i = 0; i < selected.Count; i++)
        {
            var (question, points) = selected[i];
            var options = question.Options
                .OrderBy(o => o.DisplayOrder)
                .ThenBy(o => o.Id)
                .ToList();

            if (shuffleOptions)
            {
                ShuffleInPlace(options, rng);
            }

            var generatedOptions = options
                .Select((o, idx) => new GeneratedExamOption(o.Id, o.Content, o.IsCorrect, idx + 1))
                .ToList();

            generatedQuestions.Add(new GeneratedExamQuestion(
                question.Id,
                question.TopicId,
                question.Difficulty,
                question.Type,
                question.Content,
                question.ImageUrl,
                points,
                i + 1,
                generatedOptions,
                question.PassageId));
        }

        var totalPoints = generatedQuestions.Sum(q => q.Points);
        return new GeneratedExamPaper(seed, generatedQuestions, totalPoints);
    }

    private static void ShuffleInPlace<T>(List<T> items, Random rng)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
#pragma warning disable CA5394
            var j = rng.Next(i + 1);
#pragma warning restore CA5394
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
