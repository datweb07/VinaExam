using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VinaExam.Infrastructure.Persistence;

namespace VinaExam.Infrastructure;

public static class DependencyInjection
{
    public const string ReadyHealthCheckTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // TimeProvider (built into .NET 8) instead of DateTime.UtcNow: lets tests freeze/advance time,
        // which is essential for exam timers and expiry logic.
        services.AddSingleton(TimeProvider.System);

        services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // The connection string is resolved lazily (per DbContext creation), so tests and hosting
        // platforms can override it through any configuration source.
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var dbOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var connectionString = configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException(
                    "Connection string 'Database' is not configured (env var ConnectionStrings__Database).");

            // The only place that knows the provider is SQL Server. Switching to PostgreSQL means
            // changing this call (UseNpgsql) and regenerating migrations — see docs/DECISIONS.md.
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                sql.EnableRetryOnFailure(dbOptions.MaxRetryCount);
                sql.CommandTimeout(dbOptions.CommandTimeoutSeconds);
            });

            options.EnableSensitiveDataLogging(dbOptions.EnableSensitiveDataLogging);
        });

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database", tags: [ReadyHealthCheckTag]);

        return services;
    }
}
