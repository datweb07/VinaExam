using Npgsql;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// Refuses to start a <c>Development</c>/<c>Testing</c> host against a non-local PostgreSQL server, so a
/// copied production connection string can never be migrated, seeded or written to by a local run.
/// Production and other environments are not affected.
/// </summary>
public static class LocalDatabaseGuard
{
    private static readonly HashSet<string> GuardedEnvironments =
        new(StringComparer.OrdinalIgnoreCase) { "Development", "Testing" };

    private static readonly HashSet<string> LocalHosts =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "localhost",
            "127.0.0.1",
            "::1",
            "postgres",
            "host.docker.internal",
        };

    public static void EnsureLocalDatabase(string environmentName, string? connectionString)
    {
        if (!GuardedEnvironments.Contains(environmentName) || string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        string host;
        try
        {
            host = new NpgsqlConnectionStringBuilder(connectionString).Host ?? string.Empty;
        }
        catch (ArgumentException)
        {
            // Never echo the raw value: it may contain a password.
            throw new InvalidOperationException(
                $"The database connection string is not valid, so environment '{environmentName}' cannot verify that it is local.");
        }

        // Npgsql accepts a comma-separated failover list ("host1:5432,host2"); every entry must be local.
        var hosts = host.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts.Length == 0 || !hosts.All(h => LocalHosts.Contains(StripPort(h))))
        {
            throw new InvalidOperationException(
                $"Refusing to start: environment '{environmentName}' must use a local PostgreSQL host "
                + $"({string.Join(", ", LocalHosts)}), but the connection string points to '{host}'.");
        }
    }

    private static string StripPort(string host)
    {
        var trimmed = host.Trim('[', ']');
        if (trimmed.Count(c => c == ':') == 1)
        {
            return trimmed[..trimmed.IndexOf(':', StringComparison.Ordinal)];
        }

        var bracketEnd = trimmed.IndexOf("]:", StringComparison.Ordinal);
        return bracketEnd > 0 ? trimmed[..bracketEnd] : trimmed;
    }
}
