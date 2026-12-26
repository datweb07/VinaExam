using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Exams;

public sealed record ExamSectionDto(int Order, string Title, string? Instructions);

public sealed record ExamFixedQuestionDto(
    Guid QuestionId, string Content, QuestionType Type, string TopicName, Difficulty Difficulty, decimal Points, int? SectionOrder, bool IsApproved);

public sealed record ExamRuleSectionDto(Guid TopicId, Difficulty Difficulty, int? SectionOrder);

public sealed record ExamStructureDto(
    IReadOnlyList<ExamSectionDto> Sections, IReadOnlyList<ExamFixedQuestionDto> FixedQuestions, IReadOnlyList<ExamRuleSectionDto> Rules);

/// <summary>The parts and hand-picked questions of an exam. For staff only: it shows question content before the exam.</summary>
public sealed record GetExamStructureQuery(Guid ExamId) : IRequest<ExamStructureDto>;

internal sealed class GetExamStructureQueryHandler(IAppDbContext dbContext) : IRequestHandler<GetExamStructureQuery, ExamStructureDto>
{
    public async Task<ExamStructureDto> Handle(GetExamStructureQuery request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Exams.AnyAsync(e => e.Id == request.ExamId, cancellationToken))
        {
            throw NotFoundException.For<Exam>(request.ExamId);
        }

        var sections = await dbContext.ExamSections.AsNoTracking()
            .Where(s => s.ExamId == request.ExamId).OrderBy(s => s.DisplayOrder)
            .Select(s => new ExamSectionDto(s.DisplayOrder, s.Title, s.Instructions)).ToListAsync(cancellationToken);
        var questions = await (
            from f in dbContext.ExamFixedQuestions.AsNoTracking()
            join q in dbContext.Questions.AsNoTracking() on f.QuestionId equals q.Id
            join t in dbContext.Topics.AsNoTracking() on q.TopicId equals t.Id
            where f.ExamId == request.ExamId
            orderby f.DisplayOrder
            select new ExamFixedQuestionDto(
                q.Id, q.Content, q.Type, t.Name, q.Difficulty, f.Points, f.SectionOrder, q.ApprovalStatus == QuestionApprovalStatus.Approved))
            .ToListAsync(cancellationToken);
        var rules = await dbContext.ExamMatrixRules.AsNoTracking()
            .Where(r => r.ExamId == request.ExamId)
            .Select(r => new ExamRuleSectionDto(r.TopicId, r.Difficulty, r.SectionOrder)).ToListAsync(cancellationToken);
        return new ExamStructureDto(sections, questions, rules);
    }
}

internal static class ExamPool
{
    /// <summary>Approved questions an exam can use: those picked by hand and those its matrix may draw.</summary>
    public static async Task<List<Question>> LoadAsync(IAppDbContext dbContext, Exam exam, CancellationToken cancellationToken)
    {
        var topicIds = exam.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var fixedIds = exam.FixedQuestions.Select(q => q.QuestionId).ToList();
        return await dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .AsSplitQuery()
            .Where(q => q.SubjectId == exam.SubjectId
                && (topicIds.Contains(q.TopicId) || fixedIds.Contains(q.Id))
                && q.ApprovalStatus == QuestionApprovalStatus.Approved)
            .ToListAsync(cancellationToken);
    }

    public static GeneratedExamPaper Generate(Exam exam, IReadOnlyList<Question> pool, int seed) =>
        ExamPaperGenerator.Generate(
            exam.MatrixRules.ToList(), pool, seed, exam.ShuffleQuestions, exam.ShuffleOptions,
            exam.FixedQuestions.ToList(), exam.Sections.ToList());

    /// <summary>Hand-picked questions never count towards what the matrix can still draw.</summary>
    public static async Task<(int UnusableFixedQuestions, List<(ExamMatrixRule Rule, int Available)> ShortRules)> CheckSupplyAsync(
        IAppDbContext dbContext, Exam exam, CancellationToken cancellationToken)
    {
        var topicIds = exam.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var fixedIds = exam.FixedQuestions.Select(q => q.QuestionId).ToList();
        var approved = dbContext.Questions.AsNoTracking()
            .Where(q => q.SubjectId == exam.SubjectId && q.ApprovalStatus == QuestionApprovalStatus.Approved);
        var counts = (await approved
                .Where(q => topicIds.Contains(q.TopicId) && !fixedIds.Contains(q.Id))
                .GroupBy(q => new { q.TopicId, q.Difficulty })
                .Select(g => new { g.Key.TopicId, g.Key.Difficulty, Count = g.Count() })
                .ToListAsync(cancellationToken))
            .ToDictionary(x => (x.TopicId, x.Difficulty), x => x.Count);
        var usable = fixedIds.Count == 0 ? 0 : await approved.CountAsync(q => fixedIds.Contains(q.Id), cancellationToken);
        return (fixedIds.Count - usable, exam.MatrixRules
            .Select(r => (Rule: r, Available: counts.GetValueOrDefault((r.TopicId, r.Difficulty))))
            .Where(x => x.Available < x.Rule.QuestionCount)
            .ToList());
    }

    public static async Task EnsureFixedQuestionsAsync(
        IAppDbContext dbContext, Guid subjectId, IReadOnlyCollection<Guid> questionIds, CancellationToken cancellationToken)
    {
        var ids = questionIds.Distinct().ToList();
        if (ids.Count > 0 && await dbContext.Questions.CountAsync(q => q.SubjectId == subjectId && ids.Contains(q.Id), cancellationToken) != ids.Count)
        {
            throw new NotFoundException("A picked question does not belong to the subject of this exam.");
        }
    }
}

internal static class ExamStructureValidation
{
    public static void Sections<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, IEnumerable<ExamSectionInput>?>> sections) =>
        validator.RuleForEach(sections!).ChildRules(s =>
        {
            s.RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
            s.RuleFor(x => x.Instructions).MaximumLength(2000);
        });

    public static void FixedQuestions<T>(AbstractValidator<T> validator, System.Linq.Expressions.Expression<Func<T, IEnumerable<ExamFixedQuestionInput>?>> questions) =>
        validator.RuleForEach(questions!).ChildRules(q =>
        {
            q.RuleFor(x => x.QuestionId).NotEmpty();
            q.RuleFor(x => x.Points).GreaterThan(0).LessThanOrEqualTo(1000);
        });
}
