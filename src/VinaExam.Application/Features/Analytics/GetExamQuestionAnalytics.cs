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
using VinaExam.Domain.Questions;

namespace VinaExam.Application.Features.Analytics;

public sealed record QuestionAnalyticsItemDto(
    Guid QuestionId,
    string TopicName,
    Difficulty Difficulty,
    QuestionType Type,
    string Content,
    int TimesAppeared,
    int TimesAnswered,
    int CorrectCount,
    decimal CorrectRatePercent,
    decimal AverageEarnedPoints,
    decimal MaxPoints,
    QuestionDifficultyAssessment Assessment);

public sealed record ExamQuestionAnalyticsDto(
    Guid ExamId,
    string ExamTitle,
    int TotalSubmittedAttempts,
    IReadOnlyList<QuestionAnalyticsItemDto> Questions);

public sealed record GetExamQuestionAnalyticsQuery(Guid ExamId) : IRequest<ExamQuestionAnalyticsDto>;

internal sealed class GetExamQuestionAnalyticsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions,
    TimeProvider timeProvider)
    : IRequestHandler<GetExamQuestionAnalyticsQuery, ExamQuestionAnalyticsDto>
{
    public async Task<ExamQuestionAnalyticsDto> Handle(
        GetExamQuestionAnalyticsQuery request,
        CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var cacheKey = CacheKeys.ClosedExamQuestionAnalytics(tenantId, request.ExamId);

        if (cache.TryGetValue<ExamQuestionAnalyticsDto>(cacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var exam = await dbContext.Exams
            .AsNoTracking()
            .Where(e => e.Id == request.ExamId)
            .Select(e => new { e.Title, e.EndsAt })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw NotFoundException.For<Exam>(request.ExamId);

        var isClosed = exam.EndsAt.HasValue && exam.EndsAt.Value <= timeProvider.GetUtcNow();
        if (isClosed)
        {
            return await cache.GetOrCreateAsync(
                cacheKey,
                ct => ComputeAnalyticsAsync(request.ExamId, exam.Title, ct),
                TimeSpan.FromSeconds(cacheOptions.Value.ClosedExamStatsTtlSeconds),
                cancellationToken);
        }

        return await ComputeAnalyticsAsync(request.ExamId, exam.Title, cancellationToken);
    }

    private async Task<ExamQuestionAnalyticsDto> ComputeAnalyticsAsync(
        Guid examId,
        string examTitle,
        CancellationToken cancellationToken)
    {
        var finishedAttempts = dbContext.ExamAttempts
            .AsNoTracking()
            .Where(a => a.ExamId == examId && a.Status != AttemptStatus.InProgress);

        var totalSubmitted = await finishedAttempts.CountAsync(cancellationToken);
        if (totalSubmitted == 0)
        {
            return new ExamQuestionAnalyticsDto(examId, examTitle, 0, []);
        }

        // SQL GroupBy #1: how many finished attempts included each question.
        var appearanceStats = await (
            from aq in dbContext.AttemptQuestions.AsNoTracking()
            join a in finishedAttempts on aq.AttemptId equals a.Id
            group aq by aq.QuestionId
            into g
            select new
            {
                QuestionId = g.Key,
                TimesAppeared = g.Count(),
                MaxPoints = g.Max(x => x.Points),
            })
            .ToListAsync(cancellationToken);

        // SQL GroupBy #2: answer accuracy & average earned points per question.
        var answerStats = await (
            from ans in dbContext.AttemptAnswers.AsNoTracking()
            join a in finishedAttempts on ans.AttemptId equals a.Id
            group ans by ans.QuestionId
            into g
            select new
            {
                QuestionId = g.Key,
                TimesAnswered = g.Count(),
                CorrectCount = g.Count(x => x.IsCorrect == true),
                TotalEarned = g.Sum(x => x.EarnedPoints ?? 0m),
            })
            .ToDictionaryAsync(x => x.QuestionId, cancellationToken);

        var questionIds = appearanceStats.Select(x => x.QuestionId).ToList();

        // SQL Query #3: question metadata in a single batch (no N+1).
        var questionMetadata = await dbContext.Questions
            .AsNoTracking()
            .IncludeSoftDeletedForTenant(tenantContext)
            .Where(q => questionIds.Contains(q.Id))
            .Select(q => new
            {
                q.Id,
                TopicName = q.Topic.Name,
                q.Difficulty,
                q.Type,
                q.Content,
            })
            .ToDictionaryAsync(q => q.Id, cancellationToken);

        var items = appearanceStats
            .Where(a => questionMetadata.ContainsKey(a.QuestionId))
            .Select(a =>
            {
                var meta = questionMetadata[a.QuestionId];
                answerStats.TryGetValue(a.QuestionId, out var ans);

                var timesAnswered = ans?.TimesAnswered ?? 0;
                var correctCount = ans?.CorrectCount ?? 0;
                var totalEarned = ans?.TotalEarned ?? 0m;

                var correctRate = a.TimesAppeared == 0
                    ? 0m
                    : Math.Round(correctCount * 100m / a.TimesAppeared, 2, MidpointRounding.AwayFromZero);
                var avgEarned = a.TimesAppeared == 0
                    ? 0m
                    : Math.Round(totalEarned / a.TimesAppeared, 2, MidpointRounding.AwayFromZero);
                var assessment = ExamStatisticsCalculator.ClassifyQuestion(correctRate, a.TimesAppeared);

                return new QuestionAnalyticsItemDto(
                    a.QuestionId,
                    meta.TopicName,
                    meta.Difficulty,
                    meta.Type,
                    meta.Content,
                    a.TimesAppeared,
                    timesAnswered,
                    correctCount,
                    correctRate,
                    avgEarned,
                    a.MaxPoints,
                    assessment);
            })
            .OrderBy(i => i.CorrectRatePercent)
            .ThenBy(i => i.TopicName, StringComparer.Ordinal)
            .ToList();

        return new ExamQuestionAnalyticsDto(examId, examTitle, totalSubmitted, items);
    }
}
