using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace VinaExam.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in-memory against a real SQL Server 2022 started in Docker by Testcontainers.
/// One container is shared by all tests in <see cref="ApiCollection"/> (startup takes ~10-20s).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();
        ConnectionString = new SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "VinaExam_IntegrationTests",
        }.ConnectionString;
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
        builder.UseSetting("RateLimiting:AuthPermitLimit", "1000");
        builder.UseSetting("Billing:SePayApiKey", "Integration-Test-SePay-Key");
        builder.UseSetting("Email:Provider", "Fake");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _sqlServer.DisposeAsync();
        await base.DisposeAsync();
    }
}

[CollectionDefinition(nameof(ApiCollection))]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>;
