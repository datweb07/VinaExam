using VinaExam.Domain.Common;
using VinaExam.Domain.Exams;

namespace VinaExam.Domain.Attempts;

/// <summary>
/// A student's attempt at an <see cref="Exam"/>.
/// Server time (<see cref="StartedAt"/> / <see cref="ExpiresAt"/>) is the single source of truth.
/// </summary>
/// <remarks>
/// <see cref="ActiveSlot"/> enforces "at most one InProgress attempt per (ExamId, StudentId)"
/// via a provider-independent unique index: while <see cref="AttemptStatus.InProgress"/>,
/// <c>ActiveSlot == Guid.Empty</c>; upon submission it becomes <c>Id</c> so subsequent attempts
/// do not collide, without needing T-SQL-specific filtered indexes.
/// </remarks>
public sealed class ExamAttempt : Entity, ITenantEntity, IAuditableEntity
{
    private readonly List<AttemptQuestion> _questions = [];
    private readonly List<AttemptAnswer> _answers = [];
    private readonly List<SuspiciousActivityLog> _suspiciousActivities = [];

    private ExamAttempt()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid ExamId { get; private set; }

    public Exam Exam { get; private set; } = null!;

    public Guid StudentId { get; private set; }

    public int Seed { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public AttemptStatus Status { get; private set; }

    /// <summary>
    /// <see cref="Guid.Empty"/> while <see cref="AttemptStatus.InProgress"/>; set to <see cref="Entity.Id"/>
    /// once finalized so the unique index on (ExamId, StudentId, ActiveSlot) only blocks duplicate active attempts.
    /// </summary>
    public Guid ActiveSlot { get; private set; }

    public decimal? Score { get; private set; }

    public decimal MaxScore { get; private set; }

    public bool? IsPassed { get; private set; }

    public bool AutoSubmitted { get; private set; }

    public bool IsLateSubmission { get; private set; }

    public bool FlaggedForReview { get; private set; }

    public int SuspiciousEventCount { get; private set; }

    /// <summary>Weighted anti-cheat suspicion score computed from recorded suspicious events.</summary>
    public int SuspicionScore { get; private set; }

    public string? ReviewNotes { get; private set; }

    public Guid? ReviewedByTeacherId { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public DateTimeOffset? LastHeartbeatAt { get; private set; }

    public string? ActiveSessionToken { get; private set; }

    public string? LastClientIp { get; private set; }

    public string? LastUserAgent { get; private set; }

    public string? IncidentNotes { get; private set; }

    public decimal ScoreAdjustmentDelta { get; private set; }

    public string? ScoreAdjustmentReason { get; private set; }

    /// <summary>Public verification code printed on score certificates (<c>/verify/{code}</c>).</summary>
    public string? VerificationCode { get; private set; }

    /// <summary>Optimistic concurrency token mapped to PostgreSQL system column <c>xmin</c>.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<AttemptQuestion> Questions => _questions.AsReadOnly();

    public IReadOnlyCollection<AttemptAnswer> Answers => _answers.AsReadOnly();

    public IReadOnlyCollection<SuspiciousActivityLog> SuspiciousActivities => _suspiciousActivities.AsReadOnly();

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public bool IsFinished => Status != AttemptStatus.InProgress;

    public static ExamAttempt Start(
        Guid examId,
        Guid studentId,
        GeneratedExamPaper paper,
        DateTimeOffset startedAt,
        int durationMinutes,
        DateTimeOffset? effectiveExpiresAt = null,
        IReadOnlyDictionary<Guid, Guid>? questionVersionIds = null)
    {
        ArgumentNullException.ThrowIfNull(paper);
        if (durationMinutes <= 0)
        {
            throw new DomainException("Duration must be greater than zero.");
        }

        var expiresAt = effectiveExpiresAt ?? startedAt.AddMinutes(durationMinutes);
        var attempt = new ExamAttempt
        {
            ExamId = examId,
            StudentId = studentId,
            Seed = paper.Seed,
            StartedAt = startedAt,
            ExpiresAt = expiresAt,
            Status = AttemptStatus.InProgress,
            ActiveSlot = Guid.Empty,
            MaxScore = paper.TotalPoints,
        };

        foreach (var q in paper.Questions)
        {
            Guid? versionId = questionVersionIds is not null && questionVersionIds.TryGetValue(q.QuestionId, out var vid)
                ? vid
                : null;
            attempt._questions.Add(AttemptQuestion.Create(
                attempt.Id,
                q.QuestionId,
                q.Order,
                q.Points,
                q.Options.Select(o => o.OptionId).ToList(),
                versionId,
                q.SectionOrder));
        }

        return attempt;
    }

    public int GetRemainingSeconds(DateTimeOffset now)
    {
        if (IsFinished)
        {
            return 0;
        }

        var remaining = (ExpiresAt - now).TotalSeconds;
        return remaining <= 0 ? 0 : (int)Math.Ceiling(remaining);
    }

    public void CompleteGrading(
        decimal score,
        decimal maxScore,
        decimal passScore,
        DateTimeOffset submittedAt,
        bool autoSubmitted,
        bool isLateSubmission)
    {
        if (IsFinished)
        {
            return;
        }

        Score = score;
        MaxScore = maxScore;
        IsPassed = score >= passScore;
        SubmittedAt = submittedAt;
        AutoSubmitted = autoSubmitted;
        IsLateSubmission = isLateSubmission;
        Status = autoSubmitted ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted;
        ActiveSlot = Id == Guid.Empty ? Guid.NewGuid() : Id;
    }

    public void RecalculateScore(decimal newScore, decimal passScore)
    {
        if (newScore < 0m)
        {
            throw new DomainException("Score cannot be negative.");
        }

        Score = newScore;
        IsPassed = newScore >= passScore;
    }

    public void MarkReviewed(Guid teacherId, string? notes, DateTimeOffset now)
    {
        ReviewedByTeacherId = teacherId;
        ReviewNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        ReviewedAt = now;
    }

    public Guid? RecordHeartbeat(
        DateTimeOffset now,
        string? sessionToken,
        string? clientIp,
        string? userAgent,
        int flagThreshold)
    {
        LastHeartbeatAt = now;
        Guid? latestTriggeredLogId = null;

        var trimmedToken = string.IsNullOrWhiteSpace(sessionToken) ? null : sessionToken.Trim();
        if (trimmedToken is not null)
        {
            if (!string.IsNullOrWhiteSpace(ActiveSessionToken)
                && !string.Equals(ActiveSessionToken, trimmedToken, StringComparison.Ordinal))
            {
                var log = RecordSuspiciousActivity(
                    SuspiciousEventType.ConcurrentSession,
                    "Detected a second active exam session token on another tab or device.",
                    now,
                    flagThreshold);
                latestTriggeredLogId = log.Id;
            }

            ActiveSessionToken = trimmedToken.Length <= 64 ? trimmedToken : trimmedToken[..64];
        }

        var trimmedIp = string.IsNullOrWhiteSpace(clientIp) ? null : clientIp.Trim();
        if (trimmedIp is not null)
        {
            if (!string.IsNullOrWhiteSpace(LastClientIp)
                && !string.Equals(LastClientIp, trimmedIp, StringComparison.Ordinal))
            {
                var log = RecordSuspiciousActivity(
                    SuspiciousEventType.DeviceOrIpChanged,
                    $"Client IP changed during exam ({LastClientIp} -> {trimmedIp}).",
                    now,
                    flagThreshold);
                latestTriggeredLogId = log.Id;
            }

            LastClientIp = trimmedIp.Length <= 64 ? trimmedIp : trimmedIp[..64];
        }

        if (!string.IsNullOrWhiteSpace(userAgent))
        {
            var trimmedUa = userAgent.Trim();
            LastUserAgent = trimmedUa.Length <= 300 ? trimmedUa : trimmedUa[..300];
        }

        return latestTriggeredLogId;
    }

    public void ExtendTime(int deltaMinutes)
    {
        if (deltaMinutes <= 0)
        {
            throw new DomainException("Extra minutes must be greater than zero.");
        }

        if (IsFinished)
        {
            throw new DomainException("Cannot extend time on a finished attempt.");
        }

        ExpiresAt = ExpiresAt.AddMinutes(deltaMinutes);
    }

    public void Reopen(DateTimeOffset newExpiresAt)
    {
        if (!IsFinished)
        {
            throw new DomainException("Attempt is already in progress.");
        }

        Status = AttemptStatus.InProgress;
        ActiveSlot = Guid.Empty;
        SubmittedAt = null;
        AutoSubmitted = false;
        IsLateSubmission = false;
        if (newExpiresAt > ExpiresAt)
        {
            ExpiresAt = newExpiresAt;
        }
    }

    public void AppendIncidentNote(string note, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        var entry = $"[{now:yyyy-MM-dd HH:mm} UTC] {note.Trim()}";
        IncidentNotes = string.IsNullOrWhiteSpace(IncidentNotes)
            ? entry
            : $"{IncidentNotes}\n{entry}";
        if (IncidentNotes.Length > 2000)
        {
            IncidentNotes = IncidentNotes[^2000..];
        }
    }

    public void ApplyScoreAdjustment(decimal scoreDelta, string reason, decimal passScore)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (!IsFinished)
        {
            throw new DomainException("Cannot adjust score on an in-progress attempt.");
        }

        var current = Score ?? 0m;
        var adjusted = Math.Max(0m, current + scoreDelta);
        Score = adjusted;
        IsPassed = adjusted >= passScore;
        ScoreAdjustmentDelta += scoreDelta;
        ScoreAdjustmentReason = reason.Trim();
    }

    public string EnsureVerificationCode()
    {
        if (!string.IsNullOrWhiteSpace(VerificationCode))
        {
            return VerificationCode;
        }

        var raw = Guid.NewGuid().ToString("N").ToUpperInvariant()[..10];
        VerificationCode = $"VE-{raw[..5]}-{raw[5..]}";
        return VerificationCode;
    }

    public static int GetEventWeight(SuspiciousEventType eventType) =>
        eventType switch
        {
            SuspiciousEventType.ConcurrentSession => 40,
            SuspiciousEventType.DeviceOrIpChanged => 30,
            SuspiciousEventType.CopyPasteAttempt => 20,
            SuspiciousEventType.TabSwitch => 15,
            SuspiciousEventType.FullscreenExit => 15,
            SuspiciousEventType.WindowBlur => 10,
            SuspiciousEventType.RightClick => 5,
            SuspiciousEventType.WindowResize => 5,
            _ => 10,
        };

    public SuspiciousActivityLog RecordSuspiciousActivity(
        SuspiciousEventType eventType,
        string? details,
        DateTimeOffset occurredAt,
        int flagThreshold,
        string? snapshotDataUrl = null,
        string? captureMode = null)
    {
        var log = SuspiciousActivityLog.Create(Id, eventType, details, occurredAt, snapshotDataUrl, captureMode);
        _suspiciousActivities.Add(log);
        SuspiciousEventCount++;
        SuspicionScore += GetEventWeight(eventType);
        if (SuspiciousEventCount >= Math.Max(1, flagThreshold) || SuspicionScore >= 40)
        {
            FlaggedForReview = true;
        }

        return log;
    }
}
