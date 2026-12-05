namespace VinaExam.Application.Common.Interfaces;

public sealed record ParsedQuestionRow(
    int RowNumber,
    string TopicName,
    string Difficulty,
    string Type,
    string Content,
    IReadOnlyList<string> Options,
    string CorrectAnswers,
    string? Explanation,
    string? ImageUrl);

/// <summary>Parses question bank import files (.xlsx or .csv) into raw rows for validation.</summary>
public interface IQuestionImportParser
{
    Task<IReadOnlyList<ParsedQuestionRow>> ParseAsync(
        Stream stream,
        string fileName,
        CancellationToken cancellationToken = default);
}
