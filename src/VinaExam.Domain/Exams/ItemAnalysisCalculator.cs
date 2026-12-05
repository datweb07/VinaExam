namespace VinaExam.Domain.Exams;

public sealed record AttemptQuestionPerformance(
    Guid AttemptId,
    decimal AttemptTotalScore,
    Guid QuestionId,
    bool IsCorrect);

public sealed record ItemAnalysisMetric(
    Guid QuestionId,
    int SampleSize,
    decimal DifficultyIndex,
    decimal DiscriminationIndex,
    bool ShouldReview,
    string Recommendation);

/// <summary>
/// Pure domain calculator for psychometric Item Analysis:
/// - Difficulty Index (p): proportion of students answering correctly (0.00 to 1.00).
/// - Discrimination Index (D): p(upper 27%) - p(lower 27%) (-1.00 to 1.00).
/// Flags items for review when D &lt; 0.15, p &lt; 0.25 (too hard), or p &gt; 0.90 (too easy).
/// </summary>
public static class ItemAnalysisCalculator
{
    public static IReadOnlyList<ItemAnalysisMetric> Calculate(
        IReadOnlyList<AttemptQuestionPerformance> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count == 0)
        {
            return [];
        }

        // Rank distinct attempts from highest score to lowest score.
        var rankedAttempts = records
            .GroupBy(r => r.AttemptId)
            .Select(g => new { AttemptId = g.Key, TotalScore = g.First().AttemptTotalScore })
            .OrderByDescending(a => a.TotalScore)
            .ThenBy(a => a.AttemptId)
            .ToList();

        var groupSize = Math.Max(1, (int)Math.Ceiling(rankedAttempts.Count * 0.27));
        var upperIds = rankedAttempts.Take(groupSize).Select(a => a.AttemptId).ToHashSet();
        var lowerIds = rankedAttempts.TakeLast(groupSize).Select(a => a.AttemptId).ToHashSet();

        var results = new List<ItemAnalysisMetric>();
        foreach (var qGroup in records.GroupBy(r => r.QuestionId))
        {
            var items = qGroup.ToList();
            var sampleSize = items.Count;
            var p = Math.Round(items.Count(i => i.IsCorrect) / (decimal)sampleSize, 2, MidpointRounding.AwayFromZero);

            var upperItems = items.Where(i => upperIds.Contains(i.AttemptId)).ToList();
            var lowerItems = items.Where(i => lowerIds.Contains(i.AttemptId)).ToList();

            var pUpper = upperItems.Count > 0 ? upperItems.Count(i => i.IsCorrect) / (decimal)upperItems.Count : 0m;
            var pLower = lowerItems.Count > 0 ? lowerItems.Count(i => i.IsCorrect) / (decimal)lowerItems.Count : 0m;
            var d = rankedAttempts.Count >= 4
                ? Math.Round(pUpper - pLower, 2, MidpointRounding.AwayFromZero)
                : 0m;

            var shouldReview = sampleSize >= 4 && (d < 0.15m || p < 0.25m || p > 0.90m);
            var recommendation = sampleSize < 4
                ? "InsufficientData"
                : d < 0.15m
                    ? "LowDiscrimination"
                    : p < 0.25m
                        ? "TooHard"
                        : p > 0.90m
                            ? "TooEasy"
                            : "Good";

            results.Add(new ItemAnalysisMetric(qGroup.Key, sampleSize, p, d, shouldReview, recommendation));
        }

        return results;
    }
}
