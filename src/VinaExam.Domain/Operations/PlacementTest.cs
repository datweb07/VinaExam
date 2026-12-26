using VinaExam.Domain.Common;

namespace VinaExam.Domain.Operations;

/// <summary>
/// One entry test taken by a lead who has no account. Kept apart from exam attempts so it never reaches
/// student results, reports or gradebooks. The link holds a random token; only its hash is stored.
/// </summary>
public sealed class PlacementTest : Entity, ITenantEntity, IAuditableEntity
{
    public const int GraceSeconds = 60;

    private PlacementTest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid LeadId { get; private set; }

    public Guid ExamId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Last moment the test can be started.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? DeadlineAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>The questions, options and right answers as they were at the start.</summary>
    public string? PaperJson { get; private set; }

    public string? AnswersJson { get; private set; }

    public decimal? Score { get; private set; }

    public decimal? MaxScore { get; private set; }

    public bool HasUngradedAnswers { get; private set; }

    /// <summary>Changes on every write, so two tabs cannot both start or hand in the same test.</summary>
    public uint Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public decimal? Percent => MaxScore > 0m && Score is { } score ? Math.Round(score / MaxScore.Value * 100m, 1) : null;

    public static PlacementTest Create(Guid leadId, Guid examId, string tokenHash, DateTimeOffset expiresAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);
        return new PlacementTest { LeadId = leadId, ExamId = examId, TokenHash = tokenHash, ExpiresAt = expiresAt };
    }

    public bool CanStart(DateTimeOffset now) => RevokedAt is null && StartedAt is null && now <= ExpiresAt;

    public bool IsRunning(DateTimeOffset now) =>
        RevokedAt is null && StartedAt.HasValue && SubmittedAt is null && now <= DeadlineAt!.Value.AddSeconds(GraceSeconds);

    /// <summary>Time ran out before the lead handed the test in: what was saved still has to be graded.</summary>
    public bool NeedsClosing(DateTimeOffset now) =>
        RevokedAt is null && StartedAt.HasValue && SubmittedAt is null && now > DeadlineAt!.Value.AddSeconds(GraceSeconds);

    public void Start(string paperJson, int durationMinutes, DateTimeOffset now)
    {
        if (!CanStart(now))
        {
            throw new DomainException("This test link can no longer be used.");
        }

        PaperJson = paperJson;
        StartedAt = now;
        DeadlineAt = now.AddMinutes(durationMinutes);
    }

    public void SaveAnswers(string answersJson, DateTimeOffset now)
    {
        if (!IsRunning(now))
        {
            throw new DomainException("This test has already ended.");
        }

        AnswersJson = answersJson;
    }

    public void Finish(decimal score, decimal maxScore, bool hasUngradedAnswers, DateTimeOffset now)
    {
        if (StartedAt is null || SubmittedAt is not null)
        {
            throw new DomainException("This test has already ended.");
        }

        Score = score;
        MaxScore = maxScore;
        HasUngradedAnswers = hasUngradedAnswers;
        SubmittedAt = now;
    }

    public void Revoke(DateTimeOffset now)
    {
        if (SubmittedAt is not null)
        {
            throw new DomainException("This test has already ended.");
        }

        RevokedAt ??= now;
    }
}

/// <summary>From this percentage of an entry test upwards, suggest this course.</summary>
public sealed class PlacementBand : Entity, ITenantEntity
{
    private PlacementBand()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public int MinPercent { get; private set; }

    public Guid CourseId { get; private set; }

    public static PlacementBand Create(Guid examId, int minPercent, Guid courseId)
    {
        if (minPercent is < 0 or > 100)
        {
            throw new DomainException("The score range must be between 0 and 100 percent.");
        }

        return new PlacementBand { ExamId = examId, MinPercent = minPercent, CourseId = courseId };
    }

    /// <summary>The band with the highest starting point that the result reaches.</summary>
    public static PlacementBand? Match(IEnumerable<PlacementBand> bands, decimal percent) =>
        bands.Where(b => b.MinPercent <= percent).OrderByDescending(b => b.MinPercent).FirstOrDefault();
}
