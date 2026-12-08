namespace VinaExam.Application.Common.Interfaces;

/// <summary>
/// Lightweight distributed mutex for multi-instance background workers (e.g., 2+ API replicas).
/// Backed by PostgreSQL session advisory locks (<c>pg_try_advisory_lock</c>) with zero extra infrastructure.
/// </summary>
public interface IDistributedLockService
{
    /// <summary>
    /// Attempts to acquire a named lock without blocking. Returns a disposable lock handle when acquired,
    /// or <see langword="null"/> if another instance currently holds the lock.
    /// </summary>
    Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken cancellationToken = default);
}
