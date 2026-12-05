using System.Text;
using ClosedXML.Excel;
using VinaExam.Application.Features.Questions;
using VinaExam.Domain.Common;
using VinaExam.Infrastructure.Import;

namespace VinaExam.UnitTests.Infrastructure.Import;

public sealed class QuestionImportParserTests
{
    private readonly QuestionImportParser _parser = new();

    [Fact]
    public async Task ParseAsync_CsvWithQuotedCommas_ParsesRowsAccurately()
    {
        const string csv = """"
            Topic,Difficulty,Type,Content,OptionA,OptionB,OptionC,OptionD,CorrectAnswers,Explanation
            Grammar,Easy,SingleChoice,"Choose the right word, carefully","go","goes","going","gone",B,"Present simple, 3rd person"
            Vocabulary,Medium,MultipleChoice,"Pick synonyms of ""fast""",rapid,quick,slow,heavy,"A,B",
            """";

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        var rows = await _parser.ParseAsync(stream, "questions.csv");

        rows.Should().HaveCount(2);
        rows[0].RowNumber.Should().Be(2);
        rows[0].Content.Should().Be("Choose the right word, carefully");
        rows[0].Options.Should().Equal("go", "goes", "going", "gone");
        rows[0].CorrectAnswers.Should().Be("B");
        rows[0].Explanation.Should().Be("Present simple, 3rd person");

        rows[1].Content.Should().Be("Pick synonyms of \"fast\"");
        rows[1].CorrectAnswers.Should().Be("A,B");
    }

    [Fact]
    public async Task ParseAsync_ExcelWorkbook_ParsesRowsAccurately()
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Questions");
        string[] headers = ["Topic", "Difficulty", "Type", "Content", "OptionA", "OptionB", "OptionC", "CorrectAnswers"];
        for (var c = 0; c < headers.Length; c++)
        {
            ws.Cell(1, c + 1).Value = headers[c];
        }

        ws.Cell(2, 1).Value = "Grammar";
        ws.Cell(2, 2).Value = "Hard";
        ws.Cell(2, 3).Value = "SingleChoice";
        ws.Cell(2, 4).Value = "Hardly ___ the door when it rained.";
        ws.Cell(2, 5).Value = "I had opened";
        ws.Cell(2, 6).Value = "had I opened";
        ws.Cell(2, 7).Value = "I opened";
        ws.Cell(2, 8).Value = "B";

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;

        var rows = await _parser.ParseAsync(stream, "bank.xlsx");

        rows.Should().ContainSingle();
        rows[0].TopicName.Should().Be("Grammar");
        rows[0].Difficulty.Should().Be("Hard");
        rows[0].Options.Should().HaveCount(3);
        rows[0].CorrectAnswers.Should().Be("B");
    }

    [Fact]
    public async Task ParseAsync_UnsupportedExtension_ThrowsDomainException()
    {
        using var stream = new MemoryStream("abc"u8.ToArray());

        var act = () => _parser.ParseAsync(stream, "questions.txt");

        await act.Should().ThrowAsync<DomainException>().WithMessage("*Unsupported file format*");
    }

    [Theory]
    [InlineData("A", 4, "0")]
    [InlineData("a, c", 4, "0,2")]
    [InlineData("2;4", 4, "1,3")]
    public void TryParseCorrectIndexes_ValidInputs_ReturnsExpectedIndexes(string raw, int optionCount, string expectedCsv)
    {
        var expected = expectedCsv.Split(',').Select(int.Parse).ToArray();
        var ok = ImportQuestionsCommandHandler.TryParseCorrectIndexes(raw, optionCount, out var indexes, out var error);

        ok.Should().BeTrue(error);
        indexes.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void TryParseCorrectIndexes_OutOfRange_ReturnsFalse()
    {
        var ok = ImportQuestionsCommandHandler.TryParseCorrectIndexes("E", 4, out _, out var error);

        ok.Should().BeFalse();
        error.Should().Contain("out of range");
    }
}
