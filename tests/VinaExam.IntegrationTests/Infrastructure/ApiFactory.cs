using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using VinaExam.Application.Common.Interfaces;
using Testcontainers.PostgreSql;

namespace VinaExam.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in-memory against a real PostgreSQL 16 started in Docker by Testcontainers.
/// One container is shared by all tests in <see cref="ApiCollection"/>.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("vinaexam_integration_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public SqlCommandCounterInterceptor SqlCounter { get; } = new();

    public SqlCaptureScope BeginSqlCapture()
    {
        Server.PreserveExecutionContext = true;
        return SqlCounter.BeginCapture();
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        ConnectionString = _postgres.GetConnectionString();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("Database:SeedDevData", "true");
        builder.UseSetting("Jwt:Issuer", "VinaExam.IntegrationTests");
        builder.UseSetting("Jwt:Audience", "VinaExam.Client");
        builder.UseSetting("Jwt:SecretKey", "Integration-Test-Signing-Key-At-Least-32-Bytes-2026!");
        builder.UseSetting("RateLimiting:Enabled", "true");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "1000");
        builder.UseSetting("RateLimiting:RegistrationPermitLimit", "1000");
        builder.UseSetting("RateLimiting:PublicFormPermitLimit", "1000");
        builder.UseSetting("RateLimiting:ApiDefaultTokenLimit", "1000");
        builder.UseSetting("RateLimiting:ApiDefaultTokensPerPeriod", "1000");
        builder.UseSetting("RateLimiting:ExamAutosaveTokenLimit", "1000");
        builder.UseSetting("RateLimiting:ExamStartSubmitPermitLimit", "1000");
        builder.UseSetting("RateLimiting:HeavyExportConcurrencyLimit", "50");
        builder.UseSetting("RateLimiting:AiPermitLimit", "1000");
        builder.UseSetting("RateLimiting:UploadPermitLimit", "1000");
        builder.UseSetting("RateLimiting:WebhookPermitLimit", "1000");
        builder.UseSetting("RateLimiting:LiveMonitorTokenLimit", "1000");
        builder.UseSetting("Billing:SePayApiKey", "Integration-Test-SePay-Key");
        builder.UseSetting("Email:Provider", "Fake");
        builder.UseSetting("Google:Enabled", "true");
        builder.UseSetting("Google:ClientId", "integration-test-client");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IGoogleTokenVerifier>();
            services.AddSingleton<IGoogleTokenVerifier>(new FakeGoogleTokenVerifier());
            services.AddSingleton(SqlCounter);
            services.AddSingleton<IInterceptor>(SqlCounter);
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await base.DisposeAsync();
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;
