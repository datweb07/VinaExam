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

public sealed record LeaderboardEntryDto(
    int Rank,
    Guid AttemptId,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    decimal Score,
    decimal MaxScore,
    bool IsPassed,
    int DurationSeconds,
    DateTimeOffset? SubmittedAt,
    bool FlaggedForReview);

public sealed record ExamStatisticsDto(
    Guid ExamId,
    string ExamTitle,
    int TotalSubmittedAttempts,
    int PassedCount,
    decimal PassRatePercent,
    decimal MeanScore,
    decimal MedianScore,
    decimal MinScore,
    decimal MaxScore,
    int AverageDurationSeconds,
    int FlaggedForReviewCount,
    IReadOnlyList<ScoreHistogramBucket> Histogram,
    IReadOnlyList<LeaderboardEntryDto> Leaderboard);

public sealed record GetExamStatisticsQuery(Guid ExamId, int TopLeaderboard = 20)
    : IRequest<ExamStatisticsDto>;

internal sealed class GetExamStatisticsQueryHandler(
    IAppDbContext dbContext,
    ITenantContext tenantContext,
    ICacheService cache,
    IOptions<CacheOptions> cacheOptions,
    TimeProvider timeProvider)
    : IRequestHandler<GetExamStatisticsQuery, ExamStatisticsDto>
{
    public async Task<ExamStatisticsDto> Handle(GetExamStatisticsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.GetRequiredTenantId();
        var topLimit = Math.Clamp(request.TopLeaderboard, 1, 100);
        var cacheKey = CacheKeys.ClosedExamStatistics(tenantId, request.ExamId, topLimit);

        if (cache.TryGetValue<ExamStatisticsDto>(cacheKey, out var cached) && cached is not null)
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
                ct => ComputeStatisticsAsync(request.ExamId, exam.Title, topLimit, ct),
                TimeSpan.FromSeconds(cacheOptions.Value.ClosedExamStatsTtlSeconds),
                cancellationToken);
        }

        return await ComputeStatisticsAsync(request.ExamId, exam.Title, topLimit, cancellationToken);
    }

    private async Task<ExamStatisticsDto> ComputeStatisticsAsync(
        Guid examId,
        string examTitle,
        int topLimit,
        CancellationToken cancellationToken)
    {
        // Single flat SQL JOIN projection (no entity tracking, no N+1).
        var rows = await (
            from a in dbContext.ExamAttempts.AsNoTracking()
            join u in dbContext.Users.AsNoTracking().IncludeSoftDeletedForTenant(tenantContext) on a.StudentId equals u.Id
            where a.ExamId == examId && a.Status != AttemptStatus.InProgress
            select new
            {
                a.Id,
                a.StudentId,
                u.FullName,
                u.Email,
                Score = a.Score ?? 0m,
                a.MaxScore,
                IsPassed = a.IsPassed ?? false,
                a.FlaggedForReview,
                a.StartedAt,
                a.SubmittedAt,
            })
            .ToListAsync(cancellationToken);

        var total = rows.Count;
        if (total == 0)
        {
            return new ExamStatisticsDto(
                examId,
                examTitle,
                TotalSubmittedAttempts: 0,
                PassedCount: 0,
                PassRatePercent: 0m,
                MeanScore: 0m,
                MedianScore: 0m,
                MinScore: 0m,
                MaxScore: 0m,
                AverageDurationSeconds: 0,
                FlaggedForReviewCount: 0,
                Histogram: ExamStatisticsCalculator.BuildHistogram([]),
                Leaderboard: []);
        }

        var scores = rows.Select(r => r.Score).ToList();
        var passedCount = rows.Count(r => r.IsPassed);
        var passRate = Math.Round(passedCount * 100m / total, 2, MidpointRounding.AwayFromZero);
        var mean = Math.Round(scores.Average(), 2, MidpointRounding.AwayFromZero);
        var median = ExamStatisticsCalculator.ComputeMedian(scores);
        var min = scores.Min();
        var max = scores.Max();
        var flaggedCount = rows.Count(r => r.FlaggedForReview);

        var durations = rows
            .Select(r => r.SubmittedAt.HasValue
                ? Math.Max(0, (int)Math.Round((r.SubmittedAt.Value - r.StartedAt).TotalSeconds))
                : 0)
            .ToList();
        var avgDuration = (int)Math.Round(durations.Average());

        var histogram = ExamStatisticsCalculator.BuildHistogram(
            rows.Select(r => (r.Score, r.MaxScore)).ToList());

        var leaderboard = rows
            .Select((r, idx) => new { Row = r, DurationSeconds = durations[idx] })
            .OrderByDescending(x => x.Row.Score)
            .ThenBy(x => x.DurationSeconds)
            .ThenBy(x => x.Row.SubmittedAt)
            .Take(topLimit)
            .Select((x, idx) => new LeaderboardEntryDto(
                idx + 1,
                x.Row.Id,
                x.Row.StudentId,
                x.Row.FullName,
                x.Row.Email,
                x.Row.Score,
                x.Row.MaxScore,
                x.Row.IsPassed,
                x.DurationSeconds,
                x.Row.SubmittedAt,
                x.Row.FlaggedForReview))
            .ToList();

        return new ExamStatisticsDto(
            examId,
            examTitle,
            total,
            passedCount,
            passRate,
            mean,
            median,
            min,
            max,
            avgDuration,
            flaggedCount,
            histogram,
            leaderboard);
    }
}
