namespace VinaExam.Domain.Exams;

public enum QuestionDifficultyAssessment
{
    InsufficientData = 0,
    TooHard = 1,
    Balanced = 2,
    TooEasy = 3,
}

public sealed record ScoreHistogramBucket(
    string Label,
    int MinPercentInclusive,
    int MaxPercentExclusive,
    int Count);

/// <summary>
/// Pure domain calculations for exam score statistics (median, histogram) and question difficulty flags.
/// </summary>
public static class ExamStatisticsCalculator
{
    public const decimal TooEasyThresholdPercent = 90m;
    public const decimal TooHardThresholdPercent = 25m;

    public static decimal ComputeMedian(IReadOnlyList<decimal> scores)
    {
        ArgumentNullException.ThrowIfNull(scores);
        if (scores.Count == 0)
        {
            return 0m;
        }

        var sorted = scores.OrderBy(s => s).ToArray();
        var mid = sorted.Length / 2;

        if (sorted.Length % 2 == 1)
        {
            return Math.Round(sorted[mid], 2, MidpointRounding.AwayFromZero);
        }

        return Math.Round((sorted[mid - 1] + sorted[mid]) / 2m, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Groups scores into percentage buckets (default 10 buckets: 0-10%, 10-20%, ..., 90-100%).
    /// Scores equal to 100% are placed into the last bucket.
    /// </summary>
    public static IReadOnlyList<ScoreHistogramBucket> BuildHistogram(
        IReadOnlyList<(decimal Score, decimal MaxScore)> entries,
        int bucketCount = 10)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (bucketCount <= 0 || 100 % bucketCount != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bucketCount), "Bucket count must divide 100 evenly (e.g. 5 or 10).");
        }

        var step = 100 / bucketCount;
        var counts = new int[bucketCount];

        foreach (var (score, maxScore) in entries)
        {
            var pct = maxScore <= 0m ? 0m : Math.Clamp(score / maxScore * 100m, 0m, 100m);
            var index = (int)Math.Floor(pct / step);
            if (index >= bucketCount)
            {
                index = bucketCount - 1; // 100% belongs in the top bucket (90-100%)
            }

            counts[index]++;
        }

        var buckets = new List<ScoreHistogramBucket>(bucketCount);
        for (var i = 0; i < bucketCount; i++)
        {
            var min = i * step;
            var max = (i + 1) * step;
            var label = $"{min}-{max}%";
            buckets.Add(new ScoreHistogramBucket(label, min, max, counts[i]));
        }

        return buckets;
    }

    public static QuestionDifficultyAssessment ClassifyQuestion(decimal correctRatePercent, int totalAppeared)
    {
        if (totalAppeared <= 0)
        {
            return QuestionDifficultyAssessment.InsufficientData;
        }

        if (correctRatePercent >= TooEasyThresholdPercent)
        {
            return QuestionDifficultyAssessment.TooEasy;
        }

        if (correctRatePercent <= TooHardThresholdPercent)
        {
            return QuestionDifficultyAssessment.TooHard;
        }

        return QuestionDifficultyAssessment.Balanced;
    }
}
