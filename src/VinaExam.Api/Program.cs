using System.Globalization;
using Microsoft.Extensions.Options;
using Serilog;
using VinaExam.Api;
using VinaExam.Application;
using VinaExam.Infrastructure;
using VinaExam.Infrastructure.Persistence;

Console.WriteLine($"[{DateTime.UtcNow:O}] Booting VinaExam.Api...");
Console.Out.Flush();

// Startup logger: captures failures that happen before the host (and its configuration) is built.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Services.AddSerilog((services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    builder.Services
        .AddApplication()
        .AddInfrastructure()
        .AddPresentation(builder.Configuration);

    var app = builder.Build();

    // Must run before migrations, seeding and hosted workers (those start in RunAsync).
    LocalDatabaseGuard.EnsureLocalDatabase(
        app.Environment.EnvironmentName,
        app.Configuration.GetConnectionString("Database"));

    var dbOptions = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    if (dbOptions.ApplyMigrationsOnStartup || dbOptions.SeedDevData)
    {
        // Development & IntegrationTests: apply migrations/seeding before accepting traffic.
        await app.Services.InitialiseDatabaseAsync();
    }
    else
    {
        // Production (e.g. Render Free 512MB / 0.1 vCPU): bind Kestrel port immediately and
        // run the non-blocking pending-migration check after ApplicationStarted with a 15s timeout.
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            _ = Task.Run(async () =>
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                await app.Services.CheckPendingMigrationsSafeAsync(cts.Token);
            });
        });
    }

    app.UsePresentation();

    Console.WriteLine($"[{DateTime.UtcNow:O}] Starting Kestrel web host...");
    Console.Out.Flush();
    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException) // HostAbortedException = EF Core design-time tooling
{
    Log.Fatal(ex, "VinaExam API terminated unexpectedly");
    throw;
}
finally
{
    await Log.CloseAndFlushAsync();
}

/// <summary>Exposed so integration tests can host the API with WebApplicationFactory.</summary>
public partial class Program;
