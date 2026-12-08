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

    /// <summary>
    /// Maximum Npgsql pooled connections per API instance (default 25 instead of Npgsql's 100
    /// so a single instance + 5 background workers never exhaust PostgreSQL/Supabase max_connections).
    /// Ignored when <c>Maximum Pool Size</c> is already set explicitly in the connection string.
    /// </summary>
    [Range(5, 100)]
    public int MaxPoolSize { get; init; } = 25;

    /// <summary>Seconds before idle pooled connections are returned to PostgreSQL/Supabase.</summary>
    [Range(10, 600)]
    public int ConnectionIdleLifetimeSeconds { get; init; } = 60;

    /// <summary>
    /// Enable when connecting through Supabase Supavisor Transaction Pooler (port 6543):
    /// forces <c>No Reset On Close=true</c> and <c>Max Auto Prepare=0</c>.
    /// </summary>
    public bool UseTransactionPooler { get; init; }
}
