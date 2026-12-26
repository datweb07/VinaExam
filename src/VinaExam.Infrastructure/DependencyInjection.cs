using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Infrastructure.Ai;
using VinaExam.Infrastructure.Auth;
using VinaExam.Infrastructure.BackgroundServices;
using VinaExam.Infrastructure.Billing;
using VinaExam.Infrastructure.Caching;
using VinaExam.Infrastructure.Email;
using VinaExam.Infrastructure.Health;
using VinaExam.Infrastructure.Import;
using VinaExam.Infrastructure.Pdf;
using VinaExam.Infrastructure.Persistence;
using VinaExam.Infrastructure.Persistence.Interceptors;
using VinaExam.Infrastructure.Persistence.Seeding;
using VinaExam.Infrastructure.Storage;
using VinaExam.Infrastructure.Tenancy;

namespace VinaExam.Infrastructure;

public static class DependencyInjection
{
    public const string ReadyHealthCheckTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // TimeProvider (built into .NET 8) instead of DateTime.UtcNow: lets tests freeze/advance time,
        // which is essential for exam timers and expiry logic.
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();

        services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<GoogleOptions>().BindConfiguration(GoogleOptions.SectionName);

        services.AddOptions<StorageOptions>()
            .BindConfiguration(StorageOptions.SectionName);

        services.AddOptions<BillingOptions>()
            .BindConfiguration(BillingOptions.SectionName);

        services.AddOptions<PlatformBillingOptions>()
            .BindConfiguration(PlatformBillingOptions.SectionName);

        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient(ResendEmailSender.HttpClientName);
        services.AddScoped<IVietQrService, VietQrService>();
        services.AddSingleton<IEmailSender>(sp =>
        {
            var emailOptions = sp.GetRequiredService<IOptions<EmailOptions>>();
            if (string.Equals(emailOptions.Value.Provider, "Resend", StringComparison.OrdinalIgnoreCase))
            {
                return new ResendEmailSender(sp.GetRequiredService<IHttpClientFactory>(), emailOptions);
            }

            return string.Equals(emailOptions.Value.Provider, "Smtp", StringComparison.OrdinalIgnoreCase)
                ? new SmtpEmailSender(emailOptions)
                : new FakeEmailSender(sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<FakeEmailSender>>());
        });

        services.AddOptions<ExamAttemptOptions>()
            .BindConfiguration(ExamAttemptOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<TenantSignupOptions>()
            .BindConfiguration(TenantSignupOptions.SectionName);

        services.AddOptions<ObservabilityOptions>()
            .BindConfiguration(ObservabilityOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<CacheOptions>()
            .BindConfiguration(CacheOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<ICacheService, MemoryCacheService>();
        services.AddSingleton<ISignedAttachmentUrlService, SignedAttachmentUrlService>();

        services.AddOptions<PublicChatOptions>()
            .BindConfiguration(PublicChatOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IPublicChatQuotaTracker, InMemoryPublicChatQuotaTracker>();
        services.AddSingleton<IDistributedLockService, PostgresAdvisoryLockService>();

        services.AddOptions<AiOptions>()
            .BindConfiguration(AiOptions.SectionName);
        services.AddHttpClient(ConfigurableAiProvider.HttpClientName);
        services.AddSingleton<IAiProvider, ConfigurableAiProvider>();

        services.AddHostedService<AutoSubmitExpiredAttemptsWorker>();
        services.AddHostedService<OutboxEmailWorker>();
        services.AddHostedService<OverdueInvoiceReminderWorker>();
        services.AddHostedService<ExpiredRegistrationCleanupWorker>();
        services.AddHostedService<TenantSignupLifecycleWorker>();
        services.AddHostedService<ExamReminderWorker>();
        services.AddHostedService<RecurringBillingWorker>();
        services.AddHostedService<ChildAlertWorker>();
        services.AddSingleton<ICaptchaVerifier, FakeCaptchaVerifier>();

        // Persist ASP.NET Core Data Protection keys in PostgreSQL so encrypted tenant secrets
        // (e.g. SePay API keys) survive ephemeral container restarts and scale across instances.
        services.AddDataProtection()
            .SetApplicationName("VinaExam")
            .PersistKeysToDbContext<AppDbContext>();
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddScoped<IEntitlementService, EntitlementService>();
        services.AddSingleton<ITenantSecretProtector, TenantSecretProtector>();
        services.AddSingleton<IRichTextSanitizer, VinaExam.Infrastructure.Content.RichTextSanitizer>();

        services.AddHttpClient(CloudinaryFileStorageService.HttpClientName);
        services.AddScoped<IFileStorageService>(sp =>
        {
            var storageOptions = sp.GetRequiredService<IOptions<StorageOptions>>();
            var tenantContext = sp.GetRequiredService<ITenantContext>();
            return string.Equals(storageOptions.Value.Provider, "Cloudinary", StringComparison.OrdinalIgnoreCase)
                ? new CloudinaryFileStorageService(storageOptions, tenantContext, sp.GetRequiredService<IHttpClientFactory>())
                : new LocalFileStorageService(storageOptions, tenantContext);
        });
        services.AddSingleton<IQuestionImportParser, QuestionImportParser>();
        services.AddSingleton<IPdfDocumentGenerator, QuestPdfDocumentGenerator>();

        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<IStaffPermissionService, StaffPermissionService>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<IGoogleTokenVerifier, GoogleTokenVerifier>();
        services.AddHttpClient(VinaExam.Infrastructure.Calendar.GoogleCalendarSyncService.HttpClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddScoped<IGoogleCalendarSyncService, VinaExam.Infrastructure.Calendar.GoogleCalendarSyncService>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<GoogleRolePromotionInterceptor>();
        services.AddScoped<TenantSaveChangesInterceptor>();
        services.AddScoped<CacheInvalidationSaveChangesInterceptor>();
        services.AddScoped<SlowQueryLoggingInterceptor>();
        services.AddScoped<DevDataSeeder>();
        services.AddScoped<IDemoDataRemover, DemoDataRemover>();

        // The connection string is resolved lazily (per DbContext creation), so tests and hosting
        // platforms can override it through any configuration source.
        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var dbOptions = serviceProvider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            var rawConnectionString = configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException(
                    "Connection string 'Database' is not configured (env var ConnectionStrings__Database).");

            var connectionString = NormalizeNpgsqlConnectionString(rawConnectionString, dbOptions);

            // PostgreSQL via Npgsql 8 (Neon.tech / Supabase / local Postgres compatible).
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                npgsql.EnableRetryOnFailure(dbOptions.MaxRetryCount);
                npgsql.CommandTimeout(dbOptions.CommandTimeoutSeconds);
            });

            // AuditableEntityInterceptor runs first (may add AuditLog entries);
            // TenantSaveChangesInterceptor runs second so both domain entities and AuditLogs receive TenantId.
            options.AddInterceptors(
                serviceProvider.GetRequiredService<AuditableEntityInterceptor>(),
                serviceProvider.GetRequiredService<GoogleRolePromotionInterceptor>(),
                serviceProvider.GetRequiredService<TenantSaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<CacheInvalidationSaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<SlowQueryLoggingInterceptor>());
            options.AddInterceptors(serviceProvider.GetServices<IInterceptor>());
            options.EnableSensitiveDataLogging(dbOptions.EnableSensitiveDataLogging);
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database", tags: [ReadyHealthCheckTag])
            .AddCheck<WorkerHeartbeatHealthCheck>("workers", tags: [ReadyHealthCheckTag]);

        return services;
    }

    internal static string NormalizeNpgsqlConnectionString(string rawConnectionString, DatabaseOptions dbOptions)
    {
        var builder = new NpgsqlConnectionStringBuilder(rawConnectionString);

        if (!rawConnectionString.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase)
            && !rawConnectionString.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
        {
            builder.MaxPoolSize = dbOptions.MaxPoolSize;
        }

        if (!rawConnectionString.Contains("Connection Idle Lifetime", StringComparison.OrdinalIgnoreCase)
            && !rawConnectionString.Contains("ConnectionIdleLifetime", StringComparison.OrdinalIgnoreCase))
        {
            builder.ConnectionIdleLifetime = dbOptions.ConnectionIdleLifetimeSeconds;
        }

        if (dbOptions.UseTransactionPooler)
        {
            builder.NoResetOnClose = true;
            builder.MaxAutoPrepare = 0;
        }

        return builder.ConnectionString;
    }
}
