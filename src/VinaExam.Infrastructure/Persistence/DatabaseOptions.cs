using System.ComponentModel.DataAnnotations;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// Database behaviour settings, bound from the <c>Database</c> configuration section.
/// The connection string itself comes from <c>ConnectionStrings:Database</c>
/// (env var <c>ConnectionStrings__Database</c>).
/// </summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Apply pending EF Core migrations when the app starts. Only enabled in Development;
    /// production runs migrations as a separate, explicit deployment step.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; init; }

    /// <summary>Seed demo users and sample data on startup. Only enabled in Development.</summary>
    public bool SeedDevData { get; init; }

    /// <summary>Log SQL parameter values. Never enable outside Development.</summary>
    public bool EnableSensitiveDataLogging { get; init; }

    /// <summary>Transient-fault retries (network blips, failover).</summary>
    [Range(0, 10)]
    public int MaxRetryCount { get; init; } = 5;

    [Range(5, 600)]
    public int CommandTimeoutSeconds { get; init; } = 30;
}
