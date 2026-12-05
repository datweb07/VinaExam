using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Attempts;

public sealed record GradableQuestion(
    Guid QuestionId,
    QuestionType Type,
    decimal Points,
    IReadOnlySet<Guid> CorrectOptionIds);

public sealed record QuestionGradeResult(
    Guid QuestionId,
    decimal EarnedPoints,
    decimal MaxPoints,
    bool IsCorrect);

public sealed record GradingResult(
    decimal TotalScore,
    decimal MaxScore,
    IReadOnlyDictionary<Guid, QuestionGradeResult> PerQuestion);

/// <summary>
/// Pure domain service for deterministic exam grading, including partial credit for multiple-choice questions.
/// </summary>
public static class ExamGrader
{
    /// <summary>
    /// Grades all questions in an attempt:
    /// - SingleChoice: full points iff the single selected option is the correct option.
    /// - MultipleChoice (partial credit): <c>netCorrect = correctSelected - wrongSelected</c>;
    ///   if <c>netCorrect &lt;= 0</c> then 0; otherwise <c>points * (netCorrect / totalCorrect)</c> rounded to 2 decimals.
    ///   This awards partial credit for partial knowledge while preventing guessing all options.
    /// </summary>
    public static GradingResult Grade(
        IReadOnlyList<GradableQuestion> questions,
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> selectedAnswers)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(selectedAnswers);

        var perQuestion = new Dictionary<Guid, QuestionGradeResult>(questions.Count);
        var totalScore = 0m;
        var maxScore = 0m;

        foreach (var q in questions)
        {
            maxScore += q.Points;
            selectedAnswers.TryGetValue(q.QuestionId, out var selected);
            var (earned, isCorrect) = GradeQuestion(q, selected);
            totalScore += earned;
            perQuestion[q.QuestionId] = new QuestionGradeResult(q.QuestionId, earned, q.Points, isCorrect);
        }

        return new GradingResult(totalScore, maxScore, perQuestion);
    }

    private static (decimal Earned, bool IsCorrect) GradeQuestion(
        GradableQuestion question,
        IReadOnlySet<Guid>? selected)
    {
        if (selected is null || selected.Count == 0 || question.CorrectOptionIds.Count == 0)
        {
            return (0m, false);
        }

        if (question.Type == QuestionType.SingleChoice)
        {
            var isExact = selected.Count == 1 && question.CorrectOptionIds.Contains(selected.First());
            return isExact ? (question.Points, true) : (0m, false);
        }

        // MultipleChoice with partial credit and wrong-answer penalty.
        var correctSelected = selected.Count(id => question.CorrectOptionIds.Contains(id));
        var wrongSelected = selected.Count - correctSelected;
        var netCorrect = correctSelected - wrongSelected;

        if (netCorrect <= 0)
        {
            return (0m, false);
        }

        var isFullMatch = correctSelected == question.CorrectOptionIds.Count && wrongSelected == 0;
        if (isFullMatch)
        {
            return (question.Points, true);
        }

        var ratio = netCorrect / (decimal)question.CorrectOptionIds.Count;
        var earned = Math.Round(question.Points * ratio, 2, MidpointRounding.AwayFromZero);
        return (earned, false);
    }
}
