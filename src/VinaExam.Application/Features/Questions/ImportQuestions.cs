using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Questions;

public sealed record ImportRowError(int RowNumber, string Message);

public sealed record ImportQuestionsResult(
    int ImportedCount,
    int FailedCount,
    IReadOnlyList<ImportRowError> Errors);

public sealed record ImportQuestionsCommand(
    Guid SubjectId,
    Stream FileStream,
    string FileName) : IRequest<ImportQuestionsResult>;

internal sealed class ImportQuestionsCommandHandler(
    IAppDbContext dbContext,
    IQuestionImportParser parser,
    ICurrentUser currentUser) : IRequestHandler<ImportQuestionsCommand, ImportQuestionsResult>
{
    public async Task<ImportQuestionsResult> Handle(ImportQuestionsCommand request, CancellationToken cancellationToken)
    {
        var teacherId = currentUser.UserId ?? throw new UnauthorizedException("Authentication is required.");

        var subjectExists = await dbContext.Subjects.AnyAsync(s => s.Id == request.SubjectId, cancellationToken);
        if (!subjectExists)
        {
            throw NotFoundException.For<Subject>(request.SubjectId);
        }

        var rows = await parser.ParseAsync(request.FileStream, request.FileName, cancellationToken);
        if (rows.Count == 0)
        {
            throw new DomainException("The import file does not contain any data rows.");
        }

        var topicsByName = (await dbContext.Topics
            .AsNoTracking()
            .Where(t => t.SubjectId == request.SubjectId)
            .Select(t => new { t.Id, t.Name })
            .ToListAsync(cancellationToken))
            .ToDictionary(t => t.Name.Trim(), t => t.Id, StringComparer.OrdinalIgnoreCase);

        var errors = new List<ImportRowError>();
        var questionsToAdd = new List<Question>(rows.Count);

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.TopicName) || !topicsByName.TryGetValue(row.TopicName.Trim(), out var topicId))
            {
                errors.Add(new ImportRowError(row.RowNumber, $"Unknown topic '{row.TopicName}'."));
                continue;
            }

            if (!Enum.TryParse<Difficulty>(row.Difficulty.Trim(), ignoreCase: true, out var difficulty))
            {
                errors.Add(new ImportRowError(row.RowNumber, $"Invalid difficulty '{row.Difficulty}' (expected Easy, Medium, or Hard)."));
                continue;
            }

            if (!Enum.TryParse<QuestionType>(row.Type.Trim(), ignoreCase: true, out var questionType))
            {
                errors.Add(new ImportRowError(row.RowNumber, $"Invalid question type '{row.Type}' (expected SingleChoice or MultipleChoice)."));
                continue;
            }

            if (string.IsNullOrWhiteSpace(row.Content))
            {
                errors.Add(new ImportRowError(row.RowNumber, "Question content is required."));
                continue;
            }

            var nonEmptyOptions = row.Options.Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
            if (nonEmptyOptions.Count < 2)
            {
                errors.Add(new ImportRowError(row.RowNumber, "At least 2 non-empty options are required."));
                continue;
            }

            if (!TryParseCorrectIndexes(row.CorrectAnswers, nonEmptyOptions.Count, out var correctIndexes, out var parseError))
            {
                errors.Add(new ImportRowError(row.RowNumber, parseError));
                continue;
            }

            var optionInputs = nonEmptyOptions
                .Select((text, index) => new QuestionOptionInput(text, correctIndexes.Contains(index)))
                .ToList();

            try
            {
                var question = Question.Create(
                    request.SubjectId,
                    topicId,
                    difficulty,
                    questionType,
                    row.Content,
                    teacherId,
                    optionInputs,
                    row.ImageUrl,
                    row.Explanation);
                questionsToAdd.Add(question);
            }
            catch (DomainException ex)
            {
                errors.Add(new ImportRowError(row.RowNumber, ex.Message));
            }
        }

        // Atomic import: if any row has an error, return the full report without partial writes.
        if (errors.Count > 0)
        {
            return new ImportQuestionsResult(0, errors.Count, errors);
        }

        dbContext.Questions.AddRange(questionsToAdd);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new ImportQuestionsResult(questionsToAdd.Count, 0, []);
    }

    /// <summary>
    /// Parses correct answer markers such as "A", "B,D", or "1,3" into 0-based option indexes.
    /// </summary>
    internal static bool TryParseCorrectIndexes(
        string raw,
        int optionCount,
        out HashSet<int> indexes,
        out string error)
    {
        indexes = [];
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "CorrectAnswers column is required (e.g. 'A' or 'A,C').";
            return false;
        }

        var parts = raw.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            int index;
            if (part.Length == 1 && char.IsAsciiLetter(part[0]))
            {
                index = char.ToUpperInvariant(part[0]) - 'A';
            }
            else if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var oneBased))
            {
                index = oneBased - 1;
            }
            else
            {
                error = $"Invalid correct answer marker '{part}'. Use A/B/C/D or 1/2/3/4.";
                return false;
            }

            if (index < 0 || index >= optionCount)
            {
                error = $"Correct answer '{part}' is out of range for {optionCount} options.";
                return false;
            }

            indexes.Add(index);
        }

        if (indexes.Count == 0)
        {
            error = "At least one correct answer must be specified.";
            return false;
        }

        return true;
    }
}
