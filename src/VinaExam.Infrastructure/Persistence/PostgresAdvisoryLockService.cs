using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using VinaExam.Application.Common.Interfaces;

namespace VinaExam.Infrastructure.Persistence;

/// <summary>
/// Multi-instance lock service using PostgreSQL <c>pg_try_advisory_lock(bigint)</c>.
/// Safe against crashes: if an API instance dies unexpectedly, PostgreSQL automatically releases
/// the session advisory lock as soon as the TCP connection closes.
/// </summary>
internal sealed partial class PostgresAdvisoryLockService(
    IConfiguration configuration,
    ILogger<PostgresAdvisoryLockService> logger) : IDistributedLockService
{
    public async Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(lockName);

        var connectionString = configuration.GetConnectionString("Database");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        var key = ComputeDeterministicKey(lockName);
        var connection = new NpgsqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);

            await using var cmd = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
            cmd.Parameters.AddWithValue("key", key);
            var acquired = (bool)(await cmd.ExecuteScalarAsync(cancellationToken) ?? false);

            if (!acquired)
            {
                await connection.DisposeAsync();
                return null;
            }

            return new AdvisoryLockHandle(connection, key, lockName, logger);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Deterministic 64-bit FNV-1a hash so the same lock name produces the exact same PostgreSQL
    /// <c>bigint</c> key across processes, containers, and restarts.
    /// </summary>
    internal static long ComputeDeterministicKey(string lockName)
    {
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        var hash = offsetBasis;
        foreach (var b in Encoding.UTF8.GetBytes(lockName))
        {
            hash ^= b;
            hash *= prime;
        }

        return unchecked((long)hash);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Failed to explicitly release advisory lock '{LockName}' (connection close will release it).")]
    private static partial void LogUnlockFailure(ILogger logger, string lockName, Exception ex);

    private sealed class AdvisoryLockHandle(
        NpgsqlConnection connection,
        long key,
        string lockName,
        ILogger logger) : IAsyncDisposable
    {
        private int _disposed;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            try
            {
                if (connection.State == System.Data.ConnectionState.Open)
                {
                    await using var cmd = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
                    cmd.Parameters.AddWithValue("key", key);
                    await cmd.ExecuteScalarAsync();
                }
            }
            catch (Exception ex)
            {
                LogUnlockFailure(logger, lockName, ex);
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
