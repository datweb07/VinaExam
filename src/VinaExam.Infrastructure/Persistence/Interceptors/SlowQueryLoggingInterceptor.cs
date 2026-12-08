using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;

namespace VinaExam.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Emits a structured warning whenever an EF Core SQL command exceeds <see cref="ObservabilityOptions.SlowQueryThresholdMs"/>.
/// Parameter values are NEVER logged so sensitive user/payment data cannot leak into logs.
/// </summary>
internal sealed partial class SlowQueryLoggingInterceptor(
    ITenantContext tenantContext,
    IOptions<ObservabilityOptions> options,
    ILogger<SlowQueryLoggingInterceptor> logger) : DbCommandInterceptor
{
    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result)
    {
        LogIfSlow(command, eventData);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result)
    {
        LogIfSlow(command, eventData);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        LogIfSlow(command, eventData);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void LogIfSlow(DbCommand command, CommandExecutedEventData eventData)
    {
        var thresholdMs = options.Value.SlowQueryThresholdMs;
        var durationMs = eventData.Duration.TotalMilliseconds;
        if (durationMs < thresholdMs)
        {
            return;
        }

        var sql = command.CommandText.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (sql.Length > 400)
        {
            sql = sql[..400] + "...";
        }

        var tenantId = tenantContext.CurrentTenantId?.ToString("N") ?? "platform";
        LogSlowSqlCommand(logger, Math.Round(durationMs, 1), thresholdMs, tenantId, sql);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Slow SQL command detected ({DurationMs}ms >= {ThresholdMs}ms). TenantId={TenantId} Sql={Sql}")]
    private static partial void LogSlowSqlCommand(
        ILogger logger,
        double durationMs,
        int thresholdMs,
        string tenantId,
        string sql);
}
