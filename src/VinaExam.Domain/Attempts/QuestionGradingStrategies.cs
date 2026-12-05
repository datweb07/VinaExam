using System.Globalization;
using System.Text;
using System.Text.Json;
using VinaExam.Domain.Questions;

namespace VinaExam.Domain.Attempts;

public sealed record SubmittedAnswerPayload(
    IReadOnlySet<Guid>? SelectedOptionIds = null,
    string? TextAnswer = null);

public sealed record QuestionGradingOutcome(
    decimal EarnedPoints,
    bool IsCorrect,
    bool RequiresManualGrading = false);

/// <summary>
/// Strategy interface for grading a specific <see cref="QuestionType"/>.
/// Adding a new question type only requires implementing this interface and registering it.
/// </summary>
public interface IQuestionGradingStrategy
{
    QuestionType SupportedType { get; }

    QuestionGradingOutcome Grade(
        GradableQuestion question,
        SubmittedAnswerPayload answer,
        decimal wrongPenaltyRatio);
}

internal sealed class SingleChoiceGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.SingleChoice;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio)
    {
        var selected = answer.SelectedOptionIds;
        if (selected is null || selected.Count == 0 || question.CorrectOptionIds.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        var isExact = selected.Count == 1 && question.CorrectOptionIds.Contains(selected.First());
        if (isExact)
        {
            return new QuestionGradingOutcome(question.Points, true);
        }

        var penalty = wrongPenaltyRatio > 0m
            ? -Math.Round(question.Points * wrongPenaltyRatio, 2, MidpointRounding.AwayFromZero)
            : 0m;
        return new QuestionGradingOutcome(penalty, false);
    }
}

internal sealed class TrueFalseGradingStrategy : IQuestionGradingStrategy
{
    private readonly SingleChoiceGradingStrategy _inner = new();

    public QuestionType SupportedType => QuestionType.TrueFalse;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio) =>
        _inner.Grade(question, answer, wrongPenaltyRatio);
}

internal sealed class MultipleChoiceGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.MultipleChoice;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio)
    {
        var selected = answer.SelectedOptionIds;
        if (selected is null || selected.Count == 0 || question.CorrectOptionIds.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        var correctSelected = selected.Count(id => question.CorrectOptionIds.Contains(id));
        var wrongSelected = selected.Count - correctSelected;
        var netCorrect = correctSelected - wrongSelected;

        if (netCorrect <= 0)
        {
            var penalty = wrongPenaltyRatio > 0m
                ? -Math.Round(question.Points * wrongPenaltyRatio, 2, MidpointRounding.AwayFromZero)
                : 0m;
            return new QuestionGradingOutcome(penalty, false);
        }

        var isFullMatch = correctSelected == question.CorrectOptionIds.Count && wrongSelected == 0;
        if (isFullMatch)
        {
            return new QuestionGradingOutcome(question.Points, true);
        }

        var ratio = netCorrect / (decimal)question.CorrectOptionIds.Count;
        var earned = Math.Round(question.Points * ratio, 2, MidpointRounding.AwayFromZero);
        return new QuestionGradingOutcome(earned, false);
    }
}

internal sealed class FillInTheBlankGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.FillInTheBlank;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio)
    {
        if (string.IsNullOrWhiteSpace(answer.TextAnswer) || question.AcceptedAnswers is null || question.AcceptedAnswers.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        var studentNormalized = Normalize(answer.TextAnswer, question.CaseSensitive, question.AccentSensitive);
        var isMatch = question.AcceptedAnswers.Any(acc =>
            string.Equals(studentNormalized, Normalize(acc, question.CaseSensitive, question.AccentSensitive), StringComparison.Ordinal));

        if (isMatch)
        {
            return new QuestionGradingOutcome(question.Points, true);
        }

        var penalty = wrongPenaltyRatio > 0m
            ? -Math.Round(question.Points * wrongPenaltyRatio, 2, MidpointRounding.AwayFromZero)
            : 0m;
        return new QuestionGradingOutcome(penalty, false);
    }

    internal static string Normalize(string input, bool caseSensitive, bool accentSensitive)
    {
        var trimmed = input.Trim();
        if (!caseSensitive)
        {
            trimmed = trimmed.ToLowerInvariant();
        }

        if (!accentSensitive)
        {
            var decomposed = trimmed.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(ch == 'đ' ? 'd' : ch == 'Đ' ? 'D' : ch);
                }
            }

            trimmed = sb.ToString().Normalize(NormalizationForm.FormC);
        }

        return trimmed;
    }
}

internal sealed class MatchingGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.Matching;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio)
    {
        if (string.IsNullOrWhiteSpace(answer.TextAnswer) || question.ExpectedSequence is null || question.ExpectedSequence.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        // ExpectedSequence holds "Left => Right" pairs; TextAnswer is a JSON object { "Left": "Right" }.
        Dictionary<string, string>? submitted;
        try
        {
            submitted = JsonSerializer.Deserialize<Dictionary<string, string>>(answer.TextAnswer);
        }
        catch (JsonException)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        if (submitted is null || submitted.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        var totalPairs = 0;
        var matchedPairs = 0;
        foreach (var pair in question.ExpectedSequence)
        {
            var sepIdx = pair.IndexOf("=>", StringComparison.Ordinal);
            if (sepIdx <= 0)
            {
                continue;
            }

            totalPairs++;
            var left = pair[..sepIdx].Trim();
            var right = pair[(sepIdx + 2)..].Trim();
            if (submitted.TryGetValue(left, out var studentRight)
                && string.Equals(studentRight?.Trim(), right, StringComparison.OrdinalIgnoreCase))
            {
                matchedPairs++;
            }
        }

        if (totalPairs == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        if (matchedPairs == totalPairs)
        {
            return new QuestionGradingOutcome(question.Points, true);
        }

        var earned = Math.Round(question.Points * (matchedPairs / (decimal)totalPairs), 2, MidpointRounding.AwayFromZero);
        return new QuestionGradingOutcome(earned, false);
    }
}

internal sealed class OrderingGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.Ordering;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio)
    {
        if (string.IsNullOrWhiteSpace(answer.TextAnswer) || question.ExpectedSequence is null || question.ExpectedSequence.Count == 0)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        List<string>? submitted;
        try
        {
            submitted = JsonSerializer.Deserialize<List<string>>(answer.TextAnswer);
        }
        catch (JsonException)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        if (submitted is null || submitted.Count != question.ExpectedSequence.Count)
        {
            return new QuestionGradingOutcome(0m, false);
        }

        var exactPositions = 0;
        for (var i = 0; i < question.ExpectedSequence.Count; i++)
        {
            if (string.Equals(submitted[i]?.Trim(), question.ExpectedSequence[i].Trim(), StringComparison.OrdinalIgnoreCase))
            {
                exactPositions++;
            }
        }

        if (exactPositions == question.ExpectedSequence.Count)
        {
            return new QuestionGradingOutcome(question.Points, true);
        }

        var earned = Math.Round(question.Points * (exactPositions / (decimal)question.ExpectedSequence.Count), 2, MidpointRounding.AwayFromZero);
        return new QuestionGradingOutcome(earned, false);
    }
}

internal sealed class EssayGradingStrategy : IQuestionGradingStrategy
{
    public QuestionType SupportedType => QuestionType.Essay;

    public QuestionGradingOutcome Grade(GradableQuestion question, SubmittedAnswerPayload answer, decimal wrongPenaltyRatio) =>
        new(0m, false, RequiresManualGrading: true);
}
