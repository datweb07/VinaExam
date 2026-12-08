using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Api.OpenApi;
using VinaExam.Domain.Users;
using VinaExam.Infrastructure.Auth;

namespace VinaExam.Api;

/// <summary>Registers and wires up everything that belongs to the HTTP layer.</summary>
internal static class DependencyInjection
{
    private const string CorsPolicyName = "Frontend";

    public static IServiceCollection AddPresentation(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .AddJsonOptions(options =>
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        // RFC 7807 ProblemDetails for every error response, with a traceId for log correlation.
        services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
                context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
            });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.AssumeDefaultVersionWhenUnspecified = true;
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'VVV";
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddSwaggerDocumentation();

        services.AddAuthServices();
        services.AddForwardedHeadersServices(configuration);
        services.AddVinaExamRateLimiting(configuration);

        services.AddOptions<CorsSettings>()
            .Bind(configuration.GetSection(CorsSettings.SectionName));
        var corsSettings = configuration.GetSection(CorsSettings.SectionName).Get<CorsSettings>() ?? new CorsSettings();
        services.AddCors(options => options.AddPolicy(CorsPolicyName, policy => policy
            .WithOrigins(corsSettings.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Retry-After", "X-Request-Id", "ETag")
            .AllowCredentials()));

        return services;
    }

    public static WebApplication UsePresentation(this WebApplication app)
    {
        var forwardedSettings = app.Services.GetRequiredService<IOptions<ForwardedHeadersSettings>>().Value;
        if (forwardedSettings.Enabled)
        {
            app.UseForwardedHeaders();
        }

        app.UseSecurityHeaders();
        app.UseExceptionHandler();
        app.UseStatusCodePages(); // empty 401/403/404/405... responses become ProblemDetails too
        app.UseSerilogRequestLogging();

        if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
        {
            app.UseSwaggerDocumentation();
            app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
        }

        app.UseCors(CorsPolicyName);
        app.UseAuthentication();
        app.UseMiddleware<TenantResolutionMiddleware>();
        // Rate limiting runs AFTER Authentication and TenantResolutionMiddleware so authenticated
        // endpoints can partition by userId / tenantId while anonymous endpoints partition by IP / slug.
        app.UseRateLimiter();
        app.UseMiddleware<TenantLockEnforcementMiddleware>();
        app.UseAuthorization();

        app.MapControllers();

        // Liveness: process is up (no dependencies checked) -> restart container if this fails.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthCheckResponseWriter.WriteAsync,
        });

        // Readiness: dependencies (SQL Server) reachable -> only then route traffic here.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(Infrastructure.DependencyInjection.ReadyHealthCheckTag),
            ResponseWriter = HealthCheckResponseWriter.WriteAsync,
        });

        return app;
    }

    private static IServiceCollection AddAuthServices(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        // Configure JwtBearerOptions from validated JwtOptions so test/env overrides apply consistently.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.SuperAdminOnly, p => p.RequireRole(nameof(UserRole.SuperAdmin)))
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(Policies.TeacherOrAdmin, p => p.RequireRole(nameof(UserRole.Teacher), nameof(UserRole.Admin)))
            .AddPolicy(Policies.StudentOnly, p => p.RequireRole(nameof(UserRole.Student)))
            .AddPolicy(Policies.ParentOnly, p => p.RequireRole(nameof(UserRole.Parent)));

        services.AddScoped<IAuthorizationHandler, ResourceOwnerAuthorizationHandler>();

        return services;
    }

    private static IServiceCollection AddForwardedHeadersServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ForwardedHeadersSettings>()
            .Bind(configuration.GetSection(ForwardedHeadersSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ForwardedHeadersSettings>>((options, settingsAccessor) =>
            {
                var settings = settingsAccessor.Value;
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = settings.ForwardLimit;
                options.RequireHeaderSymmetry = false;

                if (settings.TrustAllProxies)
                {
                    options.KnownNetworks.Clear();
                    options.KnownProxies.Clear();
                    return;
                }

                foreach (var proxy in settings.KnownProxies)
                {
                    if (IPAddress.TryParse(proxy.Trim(), out var ip))
                    {
                        options.KnownProxies.Add(ip);
                    }
                }

                foreach (var cidr in settings.KnownNetworks)
                {
                    if (ForwardedHeadersSettings.TryParseNetwork(cidr, out var address, out var prefixLength))
                    {
                        options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(address, prefixLength));
                    }
                }
            });

        return services;
    }
}
