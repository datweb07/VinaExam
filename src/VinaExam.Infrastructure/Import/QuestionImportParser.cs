using System.Text;
using ClosedXML.Excel;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;

namespace VinaExam.Infrastructure.Import;

/// <summary>
/// Parses bulk question import files (.xlsx via ClosedXML or .csv).
/// Expected header columns:
/// <c>Topic, Difficulty, Type, Content, OptionA, OptionB, OptionC, OptionD, CorrectAnswers, Explanation, ImageUrl</c>.
/// </summary>
internal sealed class QuestionImportParser : IQuestionImportParser
{
    public async Task<IReadOnlyList<ParsedQuestionRow>> ParseAsync(
        Stream stream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var extension = Path.GetExtension(fileName).ToUpperInvariant();
        return extension switch
        {
            ".CSV" => await ParseCsvAsync(stream, cancellationToken),
            ".XLSX" => ParseExcel(stream),
            _ => throw new DomainException($"Unsupported file format '{extension}'. Only .xlsx and .csv are supported."),
        };
    }

    private static List<ParsedQuestionRow> ParseExcel(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new DomainException("The Excel workbook contains no worksheets.");

        var range = sheet.RangeUsed();
        if (range is null)
        {
            return [];
        }

        var rows = new List<ParsedQuestionRow>();
        var headerRow = range.FirstRow();
        var colMap = BuildColumnMap(headerRow.Cells().Select((c, idx) => (Name: c.GetString(), Index: idx)));

        foreach (var row in range.RowsUsed().Skip(1))
        {
            var values = Enumerable.Range(1, headerRow.CellCount())
                .Select(i => row.Cell(i).GetString())
                .ToList();

            if (values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(MapRow(row.RowNumber(), values, colMap));
        }

        return rows;
    }

    private static async Task<IReadOnlyList<ParsedQuestionRow>> ParseCsvAsync(
        Stream stream,
        CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var headerLine = await reader.ReadLineAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            return [];
        }

        var headers = SplitCsvLine(headerLine);
        var colMap = BuildColumnMap(headers.Select((name, idx) => (Name: name, Index: idx)));

        var rows = new List<ParsedQuestionRow>();
        var rowNumber = 1;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            rowNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var values = SplitCsvLine(line);
            rows.Add(MapRow(rowNumber, values, colMap));
        }

        return rows;
    }

    private static Dictionary<string, int> BuildColumnMap(IEnumerable<(string Name, int Index)> headers)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, index) in headers)
        {
            var normalized = name.Trim().Replace(" ", string.Empty, StringComparison.Ordinal);
            if (!string.IsNullOrEmpty(normalized))
            {
                map.TryAdd(normalized, index);
            }
        }

        string[] required = ["Topic", "Difficulty", "Type", "Content", "OptionA", "OptionB", "CorrectAnswers"];
        var missing = required.Where(r => !map.ContainsKey(r)).ToList();
        if (missing.Count > 0)
        {
            throw new DomainException($"Import file is missing required header column(s): {string.Join(", ", missing)}.");
        }

        return map;
    }

    private static ParsedQuestionRow MapRow(int rowNumber, IReadOnlyList<string> values, Dictionary<string, int> colMap)
    {
        string Get(string col) =>
            colMap.TryGetValue(col, out var idx) && idx < values.Count ? values[idx].Trim() : string.Empty;

        var options = new List<string>();
        foreach (var optCol in new[] { "OptionA", "OptionB", "OptionC", "OptionD", "OptionE", "OptionF" })
        {
            var val = Get(optCol);
            if (!string.IsNullOrWhiteSpace(val))
            {
                options.Add(val);
            }
        }

        var explanation = Get("Explanation");
        var imageUrl = Get("ImageUrl");

        return new ParsedQuestionRow(
            rowNumber,
            Get("Topic"),
            Get("Difficulty"),
            Get("Type"),
            Get("Content"),
            options,
            Get("CorrectAnswers"),
            string.IsNullOrWhiteSpace(explanation) ? null : explanation,
            string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl);
    }

    internal static List<string> SplitCsvLine(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        result.Add(current.ToString());
        return result;
    }
}
