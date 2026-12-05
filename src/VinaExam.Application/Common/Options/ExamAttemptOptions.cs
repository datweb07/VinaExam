using System.ComponentModel.DataAnnotations;

namespace VinaExam.Application.Common.Options;

/// <summary>Exam attempt runtime settings bound from the <c>ExamAttempt</c> section.</summary>
public sealed class ExamAttemptOptions
{
    public const string SectionName = "ExamAttempt";

    /// <summary>Network latency grace window after <c>ExpiresAt</c> before treating a submit as auto-submitted.</summary>
    [Range(0, 300)]
    public int GracePeriodSeconds { get; init; } = 30;

    /// <summary>Number of suspicious events (tab switch, fullscreen exit) that flags the attempt for teacher review.</summary>
    [Range(1, 100)]
    public int SuspiciousFlagThreshold { get; init; } = 3;

    /// <summary>How often the background worker scans for expired unsubmitted attempts.</summary>
    [Range(5, 3600)]
    public int AutoSubmitPollIntervalSeconds { get; init; } = 15;
}
