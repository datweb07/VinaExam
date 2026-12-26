using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Features.TeacherPortal;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;
using VinaExam.Domain.Users;

namespace VinaExam.Application.Features.Exams;

public sealed record PrintedExamFile(string FileName, byte[] Content);

/// <summary>Printable question sheets for a paper test, one per version, followed by one answer key per version.</summary>
// Seed: The same seed always prints the same papers.
public sealed record PrintExamPaperQuery(Guid ExamId, int Versions = 1, int Seed = 1) : IRequest<PrintedExamFile>;

internal sealed class PrintExamPaperQueryValidator : AbstractValidator<PrintExamPaperQuery>
{
    public PrintExamPaperQueryValidator()
    {
        RuleFor(x => x.Versions).InclusiveBetween(1, 8);
        RuleFor(x => x.Seed).InclusiveBetween(1, 1_000_000);
    }
}

internal sealed class PrintExamPaperQueryHandler(
    ISender sender,
    IAppDbContext dbContext,
    ICurrentUser currentUser,
    ITenantContext tenantContext,
    IPdfDocumentGenerator pdf) : IRequestHandler<PrintExamPaperQuery, PrintedExamFile>
{
    public async Task<PrintedExamFile> Handle(PrintExamPaperQuery request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams.AsNoTracking()
            .Where(e => e.Id == request.ExamId)
            .Select(e => new { e.Title, e.DurationMinutes, Subject = e.Subject.Name })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);
        if (currentUser.Role == UserRole.Teacher)
        {
            var teacherId = currentUser.UserId ?? Guid.Empty;
            var classIds = await TeacherScopeHelper.GetAccessibleClassIdsAsync(dbContext, teacherId, cancellationToken);
            var examIds = await TeacherScopeHelper.GetAccessibleExamIdsAsync(dbContext, teacherId, classIds, cancellationToken);
            if (!examIds.Contains(request.ExamId))
            {
                throw new ForbiddenException("You can only print exams you are responsible for.");
            }
        }

        var papers = new List<GeneratedExamPaper>();
        for (var i = 0; i < request.Versions; i++)
        {
            papers.Add(await sender.Send(new PreviewGeneratedExamQuery(request.ExamId, request.Seed + (i * 7919)), cancellationToken));
        }

        // The generator may shuffle options, which loses the right sequence of matching and ordering questions.
        var questionIds = papers.SelectMany(p => p.Questions).Select(q => q.QuestionId).Distinct().ToList();
        var stored = await dbContext.Questions.AsNoTracking().Include(q => q.Options)
            .Where(q => questionIds.Contains(q.Id)).ToDictionaryAsync(q => q.Id, cancellationToken);
        var passageIds = papers.SelectMany(p => p.Questions).Where(q => q.PassageId.HasValue).Select(q => q.PassageId!.Value).Distinct().ToList();
        var passages = await dbContext.QuestionPassages.AsNoTracking()
            .Where(p => passageIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => new { p.Title, p.Content }, cancellationToken);
        var tenantId = tenantContext.GetRequiredTenantId();
        var tenant = await dbContext.Tenants.AsNoTracking()
            .Where(t => t.Id == tenantId).Select(t => t.Name).SingleAsync(cancellationToken);

        var versions = papers.Select((paper, index) =>
        {
            Guid? lastPassage = null;
            int? lastSection = null;
            var questions = paper.Questions.Select(q =>
            {
                var passage = q.PassageId is { } id && id != lastPassage && passages.TryGetValue(id, out var p) ? $"{p.Title}\n{p.Content}" : null;
                lastPassage = q.PassageId;
                var (choices, items, lines, answer) = Lay(q, stored[q.QuestionId], paper.Seed);
                var section = q.SectionOrder != lastSection ? q.SectionTitle : null;
                lastSection = q.SectionOrder;
                return new PaperQuestionModel(q.Order, q.Content, q.Points, passage, q.ImageUrl is not null, choices, items, lines, answer, section);
            }).ToList();
            return new PaperVersionModel((101 + index).ToString(System.Globalization.CultureInfo.InvariantCulture), paper.TotalPoints, questions);
        }).ToList();

        var bytes = pdf.GenerateExamPaperPdf(new ExamPaperDocumentModel(tenant, exam.Title, exam.Subject, exam.DurationMinutes, versions));
        return new PrintedExamFile($"exam-{request.ExamId:N}.pdf", bytes);
    }

    /// <summary>Lettered choices, right-hand or shuffled items, blank lines to write on, and the answer for the key.</summary>
    private static (IReadOnlyList<string> Choices, IReadOnlyList<string> Items, int Lines, string Answer) Lay(
        GeneratedExamQuestion question, Question stored, int seed)
    {
        var inOrder = stored.Options.OrderBy(o => o.DisplayOrder).Select(o => o.Content.Trim()).Where(c => c.Length > 0).ToList();
        switch (question.Type)
        {
            case QuestionType.Matching:
            {
                var pairs = inOrder.Select(c => c.Split("=>", 2)).Where(p => p.Length == 2).Select(p => (Left: p[0].Trim(), Right: p[1].Trim())).ToList();
                var rights = Shuffle(pairs.Select(p => p.Right).ToList(), seed + question.Order);
                return (rights, pairs.Select((p, i) => $"{i + 1}. {p.Left}").ToList(), 1,
                    string.Join(", ", pairs.Select((p, i) => $"{i + 1}-{Letter(rights.IndexOf(p.Right))}")));
            }

            case QuestionType.Ordering:
            {
                var shuffled = Shuffle(inOrder, seed + question.Order);
                return (shuffled, [], 1, string.Join(" → ", inOrder.Select(c => Letter(shuffled.IndexOf(c)))));
            }

            case QuestionType.FillInTheBlank:
                return ([], [], 1, string.Join(" / ", inOrder));

            case QuestionType.Essay:
                return ([], [], 8, string.Empty);

            default:
            {
                var options = question.Options.OrderBy(o => o.Order).ToList();
                return (options.Select(o => o.Content).ToList(), [], 0,
                    string.Join(", ", options.Select((o, i) => (o, i)).Where(x => x.o.IsCorrect).Select(x => Letter(x.i))));
            }
        }
    }

    private static string Letter(int index) => ((char)('A' + index)).ToString();

    private static List<string> Shuffle(List<string> source, int seed)
    {
        var copy = new List<string>(source);
#pragma warning disable CA5394 // Reproducible printing, not security.
        var rng = new Random(seed);
        for (var i = copy.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
#pragma warning restore CA5394
        return copy;
    }
}
