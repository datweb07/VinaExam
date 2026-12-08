using System.Security.Cryptography;
using MediatR;
using Microsoft.EntityFrameworkCore;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Exams;

/// <summary>
/// Previews a generated exam paper for a given seed (or a newly generated seed if omitted).
/// Passing the same seed always reproduces the exact same questions and option ordering.
/// </summary>
public sealed record PreviewGeneratedExamQuery(Guid ExamId, int? Seed) : IRequest<GeneratedExamPaper>;

internal sealed class PreviewGeneratedExamQueryHandler(IAppDbContext dbContext)
    : IRequestHandler<PreviewGeneratedExamQuery, GeneratedExamPaper>
{
    public async Task<GeneratedExamPaper> Handle(PreviewGeneratedExamQuery request, CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .AsNoTracking()
            .Include(e => e.MatrixRules)
            .SingleOrDefaultAsync(e => e.Id == request.ExamId, cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var topicIds = exam.MatrixRules.Select(r => r.TopicId).Distinct().ToList();
        var pool = await dbContext.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .AsSplitQuery()
            .Where(q => q.SubjectId == exam.SubjectId
                && topicIds.Contains(q.TopicId)
                && q.ApprovalStatus == QuestionApprovalStatus.Approved)
            .ToListAsync(cancellationToken);

        var seed = request.Seed ?? RandomNumberGenerator.GetInt32(1, int.MaxValue);
        return ExamPaperGenerator.Generate(
            exam.MatrixRules.ToList(),
            pool,
            seed,
            exam.ShuffleQuestions,
            exam.ShuffleOptions);
    }
}
