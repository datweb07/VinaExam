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
        if (options.ApplyMigrationsOnStartup)
        {
            var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(DatabaseInitializer).FullName!);
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            LogApplyingMigrations(logger);
            await dbContext.Database.MigrateAsync(cancellationToken);
            LogMigrationsApplied(logger);
        }

        if (options.SeedDevData)
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DevDataSeeder>();
            await seeder.SeedAsync(cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations...")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrationsApplied(ILogger logger);
}
