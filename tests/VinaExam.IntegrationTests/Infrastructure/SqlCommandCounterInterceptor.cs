using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace VinaExam.IntegrationTests.Infrastructure;

/// <summary>
/// EF Core <see cref="DbCommandInterceptor"/> registered inside <see cref="ApiFactory"/> to count
/// exact SQL statements executed within a test scope (N+1 query guardrail). Uses <see cref="AsyncLocal{T}"/>
/// so background hosted-service ticks running on other threads never pollute per-request counts.
/// </summary>
public sealed class SqlCommandCounterInterceptor : DbCommandInterceptor
{
    private readonly AsyncLocal<SqlCaptureScope?> _activeScope = new();

    public SqlCaptureScope BeginCapture()
    {
        var scope = new SqlCaptureScope(_activeScope);
        _activeScope.Value = scope;
        return scope;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Record(command.CommandText);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Record(command.CommandText);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        Record(command.CommandText);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Record(command.CommandText);
        return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        Record(command.CommandText);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        Record(command.CommandText);
        return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void Record(string sql) => _activeScope.Value?.Add(sql);
}

public sealed class SqlCaptureScope : IDisposable
{
    private readonly AsyncLocal<SqlCaptureScope?> _slot;
    private readonly SqlCaptureScope? _parent;
    private readonly ConcurrentQueue<string> _commands = new();

    internal SqlCaptureScope(AsyncLocal<SqlCaptureScope?> slot)
    {
        _slot = slot;
        _parent = slot.Value;
    }

    public int CommandCount => _commands.Count;

    public IReadOnlyList<string> Commands => _commands.ToArray();

    internal void Add(string sql)
    {
        _commands.Enqueue(sql);
        _parent?.Add(sql);
    }

    public void Dispose() => _slot.Value = _parent;
}
