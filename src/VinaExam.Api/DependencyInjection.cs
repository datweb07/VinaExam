using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using Asp.Versioning;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;
using VinaExam.Api.Auth;
using VinaExam.Api.Common;
using VinaExam.Api.OpenApi;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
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
        services.AddVinaExamCompression(configuration);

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

        // Correlation ID runs immediately after ForwardedHeaders so ExceptionHandler, Serilog,
        // ProblemDetails.traceId, and AuditLogs all share the same validated X-Request-Id.
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSecurityHeaders();
        app.UseResponseCompression();
        app.UseExceptionHandler();
        app.UseStatusCodePages(); // empty 401/403/404/405... responses become ProblemDetails too

        var observability = app.Services.GetRequiredService<IOptions<ObservabilityOptions>>().Value;
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {Endpoint} responded {StatusCode} in {Elapsed:0.0} ms";
            options.GetLevel = (httpContext, elapsed, ex) =>
            {
                if (ex is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError)
                {
                    return LogEventLevel.Error;
                }

                if (elapsed >= observability.SlowRequestThresholdMs
                    || httpContext.Response.StatusCode >= StatusCodes.Status400BadRequest)
                {
                    return LogEventLevel.Warning;
                }

                return LogEventLevel.Information;
            };
            options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            {
                var endpoint = httpContext.GetEndpoint() is RouteEndpoint re && !string.IsNullOrWhiteSpace(re.RoutePattern.RawText)
                    ? "/" + re.RoutePattern.RawText.TrimStart('/')
                    : httpContext.Request.Path.Value ?? "/";

                var tenantContext = httpContext.RequestServices.GetService<ITenantContext>();
                var tenantId = tenantContext?.CurrentTenantId?.ToString("N")
                    ?? httpContext.User.FindFirstValue("tenant_id")
                    ?? "anonymous";
                var userId = httpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                    ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? "anonymous";

                diagnosticContext.Set("CorrelationId", httpContext.TraceIdentifier);
                diagnosticContext.Set("Endpoint", endpoint);
                diagnosticContext.Set("TenantId", tenantId);
                diagnosticContext.Set("UserId", userId);
                diagnosticContext.Set("RemoteIp", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
            };
        });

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
        app.UseMiddleware<SupportAccessEnforcementMiddleware>();
        app.UseMiddleware<PlatformMaintenanceMiddleware>();
        app.UseAuthorization();

        app.MapLocalUploads();
        app.MapControllers();

        // Liveness: process is up (no dependencies checked) -> restart container if this fails.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthCheckResponseWriter.WriteAsync,
        });

        // Readiness: dependencies (PostgreSQL + background worker heartbeats) reachable -> only then route traffic here.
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
            .AddPolicy(Policies.ParentOnly, p => p.RequireRole(nameof(UserRole.Parent)))
            .AddStaffPermissionPolicies();

        services.AddScoped<IAuthorizationHandler, ResourceOwnerAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, StaffPermissionAuthorizationHandler>();
        services.AddScoped<IAuthorizationHandler, DelegatedAdminActionHandler>();

        return services;
    }

    private static IServiceCollection AddVinaExamCompression(this IServiceCollection services, IConfiguration configuration)
    {
        var observability = configuration.GetSection(ObservabilityOptions.SectionName).Get<ObservabilityOptions>()
            ?? new ObservabilityOptions();

        services.AddResponseCompression(options =>
        {
            // Disabled over direct HTTPS by default (BREACH mitigation). Reverse proxies (Render/Nginx)
            // terminate TLS ahead of Kestrel HTTP so JSON/CSV/iCal payloads are still compressed safely.
            options.EnableForHttps = observability.EnableHttpsCompression;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes =
            [
                "application/json",
                "application/problem+json",
                "text/plain",
                "text/csv",
                "text/calendar",
                "text/html",
                "application/xml",
            ];
        });

        services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
        services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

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

                // When deployed behind managed reverse proxies (e.g. Render/Docker/Cloud load balancers)
                // without explicit proxy CIDRs, trust private RFC1918 proxy hops so X-Forwarded-For resolves
                // the student's real IP rather than rotating 10.x.x.x internal load-balancer IPs.
                if (settings.KnownProxies.Length == 0 && settings.KnownNetworks.Length == 0)
                {
                    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
                    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
                    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(IPAddress.Parse("192.168.0.0"), 16));
                }
            });

        return services;
    }
}
