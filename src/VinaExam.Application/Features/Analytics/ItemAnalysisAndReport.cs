using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Caching;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Application.Common.Persistence;
using VinaExam.Domain.Attempts;
using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;

namespace VinaExam.Application.Features.Analytics;

public sealed record ItemAnalysisRowDto(
    Guid QuestionId,
    string TopicName,
    string Content,
    int SampleSize,
    decimal DifficultyIndex,
    decimal DiscriminationIndex,
    bool ShouldReview,
    string Recommendation);

public sealed record ExamItemAnalysisDto(
    Guid ExamId,
    string ExamTitle,
    int TotalAttempts,
    IReadOnlyList<ItemAnalysisRowDto> Items);

public sealed record GetExamItemAnalysisQuery(Guid ExamId) : IRequest<ExamItemAnalysisDto>;

internal sealed class GetExamItemAnalysisQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions,
    TimeProvider timeProvider)
    : IRequestHandler<GetExamItemAnalysisQuery, ExamItemAnalysisDto>
{
    public async Task<ExamItemAnalysisDto> Handle(GetExamItemAnalysisQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var cacheKey = CacheKeys.ClosedExamItemAnalysis(tenantId, request.ExamId);

        if (cache.TryGetValue<ExamItemAnalysisDto>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var exam = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.Id == request.ExamId)
            .Select(e => new { e.Id, e.Title, e.EndsAt })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var isClosed = exam.EndsAt.HasValue && exam.EndsAt.Value <= timeProvider.GetUtcNow();
        if (isClosed)
        {
            return await cache.GetOrCreateAsync(
                cacheKey,
                ct => ComputeItemAnalysisAsync(exam.Id, exam.Title, ct),
                TimeSpan.FromSeconds(cacheOptions.Value.ClosedExamStatsTtlSeconds),
                cancellationToken);
        }

        return await ComputeItemAnalysisAsync(exam.Id, exam.Title, cancellationToken);
    }

    private async Task<ExamItemAnalysisDto> ComputeItemAnalysisAsync(
        Guid examId,
        string examTitle,
        CancellationToken cancellationToken)
    {
        // Query 1: lightweight numeric/boolean performance rows (avoid repeating 4KB Question.Content per attempt).
        var rows = await (
            from att in dbContext.ExamAttempts.AsNoTracking()
            join aq in dbContext.AttemptQuestions.AsNoTracking() on att.Id equals aq.AttemptId
            join ans in dbContext.AttemptAnswers.AsNoTracking()
                on new { aq.AttemptId, aq.QuestionId } equals new { ans.AttemptId, ans.QuestionId } into ansGroup
            from ans in ansGroup.DefaultIfEmpty()
            where att.ExamId == examId && att.Status != AttemptStatus.InProgress
            select new
            {
                att.Id,
                Score = att.Score ?? 0m,
                aq.QuestionId,
                IsCorrect = ans != null && ans.IsCorrect == true,
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return new ExamItemAnalysisDto(examId, examTitle, 0, []);
        }

        var performance = rows
            .Select(r => new AttemptQuestionPerformance(r.Id, r.Score, r.QuestionId, r.IsCorrect))
            .ToList();

        var metrics = ItemAnalysisCalculator.Calculate(performance);
        var distinctQuestionIds = metrics.Select(m => m.QuestionId).Distinct().ToList();

        // Query 2: fetch distinct question metadata ONCE instead of repeating Content across all student rows.
        var metaByQuestion = await dbContext.Questions
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(q => distinctQuestionIds.Contains(q.Id))
            .Select(q => new
            {
                q.Id,
                TopicName = q.Topic.Name,
                q.Content,
            })
            .ToDictionaryAsync(q => q.Id, cancellationToken);

        var dtoItems = metrics
            .OrderByDescending(m => m.ShouldReview)
            .ThenBy(m => m.DiscriminationIndex)
            .Where(m => metaByQuestion.ContainsKey(m.QuestionId))
            .Select(m =>
            {
                var meta = metaByQuestion[m.QuestionId];
                return new ItemAnalysisRowDto(
                    m.QuestionId,
                    meta.TopicName,
                    meta.Content,
                    m.SampleSize,
                    m.DifficultyIndex,
                    m.DiscriminationIndex,
                    m.ShouldReview,
                    m.Recommendation);
            })
            .ToList();

        var totalAttempts = rows.Select(r => r.Id).Distinct().Count();
        return new ExamItemAnalysisDto(examId, examTitle, totalAttempts, dtoItems);
    }
}

public sealed record ExportExamReportCsvQuery(Guid ExamId) : IRequest<(string FileName, byte[] Content)>;

internal sealed class ExportExamReportCsvQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext)
    : IRequestHandler<ExportExamReportCsvQuery, (string FileName, byte[] Content)>
{
    public async Task<(string FileName, byte[] Content)> Handle(
        ExportExamReportCsvQuery request,
        CancellationToken cancellationToken)
    {
        var exam = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.Id == request.ExamId)
            .Select(e => new { e.Id, e.Title })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var attempts = await (
            from att in dbContext.ExamAttempts.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on att.StudentId equals u.Id
            where att.ExamId == request.ExamId && att.Status != AttemptStatus.InProgress
            orderby att.Score descending, att.SubmittedAt
            select new
            {
                u.FullName,
                u.Email,
                Score = att.Score ?? 0m,
                att.MaxScore,
                IsPassed = att.IsPassed ?? false,
                att.SuspiciousEventCount,
                att.SuspicionScore,
                att.FlaggedForReview,
                att.SubmittedAt,
            })
            .ToListAsync(cancellationToken);

        var sb = new StringBuilder();
        sb.AppendLine("StudentName,Email,Score,MaxScore,Passed,SuspiciousEvents,SuspicionScore,Flagged,SubmittedAtUtc");
        foreach (var row in attempts)
        {
            sb.AppendLine(string.Join(',',
                CsvEscape(row.FullName),
                CsvEscape(row.Email),
                row.Score.ToString(CultureInfo.InvariantCulture),
                row.MaxScore.ToString(CultureInfo.InvariantCulture),
                row.IsPassed ? "Yes" : "No",
                row.SuspiciousEventCount.ToString(CultureInfo.InvariantCulture),
                row.SuspicionScore.ToString(CultureInfo.InvariantCulture),
                row.FlaggedForReview ? "Yes" : "No",
                row.SubmittedAt?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty));
        }

        var safeName = $"exam-report-{exam.Id:N}.csv";
        return (safeName, Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray());
    }

    private static string CsvEscape(string value) =>
        value.Contains(',', StringComparison.Ordinal) || value.Contains('"', StringComparison.Ordinal)
            ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : value;
}
