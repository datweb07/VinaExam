using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Attempts;

public sealed record GradableQuestion(
    Guid QuestionId,
    QuestionType Type,
    decimal Points,
    IReadOnlySet<Guid> CorrectOptionIds,
    IReadOnlyList<string>? AcceptedAnswers = null,
    bool CaseSensitive = false,
    bool AccentSensitive = false,
    IReadOnlyList<string>? ExpectedSequence = null);

public sealed record QuestionGradeResult(
    Guid QuestionId,
    decimal EarnedPoints,
    decimal MaxPoints,
    bool IsCorrect,
    bool RequiresManualGrading = false);

public sealed record GradingResult(
    decimal TotalScore,
    decimal MaxScore,
    IReadOnlyDictionary<Guid, QuestionGradeResult> PerQuestion,
    bool HasPendingManualGrading = false);

/// <summary>
/// Pure domain service for deterministic exam grading, delegating per-question scoring
/// to type-specific <see cref="IQuestionGradingStrategy"/> implementations.
/// </summary>
public static class ExamGrader
{
    private static readonly Dictionary<QuestionType, IQuestionGradingStrategy> Strategies =
        new IQuestionGradingStrategy[]
        {
            new SingleChoiceGradingStrategy(),
            new MultipleChoiceGradingStrategy(),
            new TrueFalseGradingStrategy(),
            new FillInTheBlankGradingStrategy(),
            new MatchingGradingStrategy(),
            new OrderingGradingStrategy(),
            new EssayGradingStrategy(),
        }.ToDictionary(s => s.SupportedType);

    /// <summary>Backward-compatible overload for option-only grading.</summary>
    public static GradingResult Grade(
        IReadOnlyList<GradableQuestion> questions,
        IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> selectedAnswers)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(selectedAnswers);

        var mapped = selectedAnswers.ToDictionary(
            kv => kv.Key,
            kv => new SubmittedAnswerPayload(kv.Value, null));

        return Grade(questions, mapped, wrongPenaltyRatio: 0m);
    }

    public static GradingResult Grade(
        IReadOnlyList<GradableQuestion> questions,
        IReadOnlyDictionary<Guid, SubmittedAnswerPayload> submittedAnswers,
        decimal wrongPenaltyRatio = 0m)
    {
        ArgumentNullException.ThrowIfNull(questions);
        ArgumentNullException.ThrowIfNull(submittedAnswers);

        var perQuestion = new Dictionary<Guid, QuestionGradeResult>(questions.Count);
        var totalScore = 0m;
        var maxScore = 0m;
        var hasPendingManual = false;

        foreach (var q in questions)
        {
            maxScore += q.Points;
            submittedAnswers.TryGetValue(q.QuestionId, out var answer);
            answer ??= new SubmittedAnswerPayload();

            var strategy = Strategies.TryGetValue(q.Type, out var found)
                ? found
                : Strategies[QuestionType.SingleChoice];

            var outcome = strategy.Grade(q, answer, wrongPenaltyRatio);
            totalScore += outcome.EarnedPoints;
            if (outcome.RequiresManualGrading)
            {
                hasPendingManual = true;
            }

            perQuestion[q.QuestionId] = new QuestionGradeResult(
                q.QuestionId,
                outcome.EarnedPoints,
                q.Points,
                outcome.IsCorrect,
                outcome.RequiresManualGrading);
        }

        // Never let negative marking push total exam score below 0.
        var clampedTotal = Math.Max(0m, totalScore);
        return new GradingResult(clampedTotal, maxScore, perQuestion, hasPendingManual);
    }
}
