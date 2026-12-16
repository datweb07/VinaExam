using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Infrastructure.Persistence.Seeding;

namespace VinaExam.Infrastructure.Persistence;

public static partial class DatabaseInitializer
{
    /// <summary>
    /// Applies pending migrations when <see cref="DatabaseOptions.ApplyMigrationsOnStartup"/> is enabled
    /// (Development only). Production uses an EF Core migration bundle instead - see docs/DEPLOYMENT.md.
    /// </summary>
    public static async Task InitialiseDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseInitializer).FullName!);
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (options.ApplyMigrationsOnStartup)
        {
            LogApplyingMigrations(logger);
            await dbContext.Database.MigrateAsync(cancellationToken);
            LogMigrationsApplied(logger);
        }
        else
        {
            var pending = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            if (pending.Count > 0)
            {
                LogPendingMigrationsWarning(logger, pending.Count, string.Join(", ", pending));
            }
        }

        if (options.SeedDevData)
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DevDataSeeder>();
            await seeder.SeedAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Non-blocking production startup check: logs pending EF Core migrations with a bounded timeout
    /// and never throws so Kestrel port binding and host liveness are unaffected by DB cold starts.
    /// </summary>
    public static async Task CheckPendingMigrationsSafeAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(DatabaseInitializer).FullName!);

        try
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pending = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
            if (pending.Count > 0)
            {
                LogPendingMigrationsWarning(logger, pending.Count, string.Join(", ", pending));
            }
        }
        catch (OperationCanceledException)
        {
            LogPendingMigrationsCheckTimedOut(logger);
        }
        catch (Exception ex)
        {
            LogPendingMigrationsCheckFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations...")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrationsApplied(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Database has {Count} pending EF Core migration(s) ({Migrations}) and Database:ApplyMigrationsOnStartup is false. Run `dotnet ef database update` or enable ApplyMigrationsOnStartup before serving traffic.")]
    private static partial void LogPendingMigrationsWarning(ILogger logger, int count, string migrations);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Startup pending-migrations check timed out; host will continue serving requests.")]
    private static partial void LogPendingMigrationsCheckTimedOut(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Startup pending-migrations check failed; host will continue serving requests.")]
    private static partial void LogPendingMigrationsCheckFailed(ILogger logger, Exception ex);
}
