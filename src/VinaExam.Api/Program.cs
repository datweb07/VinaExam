using System.Globalization;
using Serilog;
using VinaExam.Api;
using VinaExam.Application;
using VinaExam.Infrastructure;
using VinaExam.Infrastructure.Persistence;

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

    await app.Services.InitialiseDatabaseAsync();

    app.UsePresentation();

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
