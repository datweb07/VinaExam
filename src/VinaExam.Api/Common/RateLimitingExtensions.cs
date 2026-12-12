using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VinaExam.Application.Common.Diagnostics;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Domain.Common;

namespace VinaExam.Api.Common;

/// <summary>
/// Registers all 11 ASP.NET Core rate-limiting policies, structured 429 rejection logging,
/// <c>Retry-After</c> header generation, <see cref="ProblemDetails"/> response contract, and rejection metrics.
/// </summary>
internal static partial class RateLimitingExtensions
{
    private const string RateLimitPolicyItemKey = "__VinaExamRateLimitPolicy";

    public static IServiceCollection AddVinaExamRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RateLimitSettings>()
            .Bind(configuration.GetSection(RateLimitSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var settings = configuration.GetSection(RateLimitSettings.SectionName).Get<RateLimitSettings>()
            ?? new RateLimitSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;
                var policyName = ResolvePolicyName(httpContext);
                var endpoint = ResolveNormalizedEndpoint(httpContext);
                var retryAfterSeconds = ResolveRetryAfterSeconds(context.Lease, policyName, settings);

                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                httpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                var metrics = httpContext.RequestServices.GetService<VinaExamMetrics>();
                metrics?.RecordRateLimitRejected(policyName, endpoint);

                var logger = httpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("VinaExam.Api.RateLimiting");
                var tenantId = ResolveTenantId(httpContext) ?? "anonymous";
                var userId = ResolveUserId(httpContext) ?? "anonymous";
                var remoteIp = ResolveRemoteIp(httpContext);

                LogRateLimitRejected(logger, policyName, tenantId, userId, endpoint, remoteIp, retryAfterSeconds);

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many requests.",
                    Detail = "Rate limit exceeded. Please wait before trying again.",
                };
                problem.Extensions["errorCode"] = ErrorCodes.RateLimitExceeded;
                problem.Extensions["policy"] = policyName;
                problem.Extensions["retryAfterSeconds"] = retryAfterSeconds;

                var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = httpContext,
                    ProblemDetails = problem,
                });
            };

            // 1. auth: Fixed Window partitioned by client IP
            options.AddPolicy(RateLimitSettings.AuthPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.AuthPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"auth:{ResolveRemoteIp(httpContext)}";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 2. registration: Fixed Window partitioned by tenantSlug:IP
            options.AddPolicy(RateLimitSettings.RegistrationPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.RegistrationPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var slug = ResolveTenantSlug(httpContext);
                var ip = ResolveRemoteIp(httpContext);
                return RateLimitPartition.GetFixedWindowLimiter($"reg:{slug}:{ip}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.RegistrationPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.RegistrationWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 3. public-form: Sliding Window partitioned by IP:tenantSlug
            options.AddPolicy(RateLimitSettings.PublicFormPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.PublicFormPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var ip = ResolveRemoteIp(httpContext);
                var slug = ResolveTenantSlug(httpContext);
                return RateLimitPartition.GetSlidingWindowLimiter($"pub:{ip}:{slug}", _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = settings.PublicFormPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.PublicFormWindowSeconds),
                    SegmentsPerWindow = settings.PublicFormSegmentsPerWindow,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 4. api-default: Token Bucket partitioned by userId (fallback IP)
            options.AddPolicy(RateLimitSettings.ApiDefaultPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.ApiDefaultPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"api:{ResolveUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = settings.ApiDefaultTokenLimit,
                    TokensPerPeriod = settings.ApiDefaultTokensPerPeriod,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(settings.ApiDefaultReplenishmentSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 5. exam-autosave: Generous Token Bucket partitioned by attemptId:userId
            options.AddPolicy(RateLimitSettings.ExamAutosavePolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.ExamAutosavePolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var attemptId = httpContext.Request.RouteValues.TryGetValue("attemptId", out var rawAttempt)
                    ? rawAttempt?.ToString()
                    : null;
                var actor = ResolveUserOrIpKey(httpContext);
                var key = !string.IsNullOrWhiteSpace(attemptId)
                    ? $"autosave:{attemptId}:{actor}"
                    : $"autosave:{actor}";

                return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = settings.ExamAutosaveTokenLimit,
                    TokensPerPeriod = settings.ExamAutosaveTokensPerPeriod,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(settings.ExamAutosaveReplenishmentSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 6. exam-start-submit: Fixed Window partitioned by userId
            options.AddPolicy(RateLimitSettings.ExamStartSubmitPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.ExamStartSubmitPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"exam-submit:{ResolveUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.ExamStartSubmitPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.ExamStartSubmitWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 7. heavy-export: Concurrency Limiter partitioned by tenantId
            options.AddPolicy(RateLimitSettings.HeavyExportPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.HeavyExportPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"export:{ResolveTenantOrUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetConcurrencyLimiter(key, _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = settings.HeavyExportConcurrencyLimit,
                    QueueLimit = 0,
                });
            });

            // 8. ai: Sliding Window partitioned by tenantId
            options.AddPolicy(RateLimitSettings.AiPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.AiPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"ai:{ResolveTenantOrUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = settings.AiPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.AiWindowSeconds),
                    SegmentsPerWindow = settings.AiSegmentsPerWindow,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 9. upload: Fixed Window partitioned by userId
            options.AddPolicy(RateLimitSettings.UploadPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.UploadPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"upload:{ResolveUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.UploadPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.UploadWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 10. webhook: Wide Fixed Window partitioned by source (slug/platform + IP)
            options.AddPolicy(RateLimitSettings.WebhookPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.WebhookPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var path = httpContext.Request.Path.Value ?? string.Empty;
                var source = path.EndsWith("/platform", StringComparison.OrdinalIgnoreCase)
                    ? "platform"
                    : ResolveTenantSlug(httpContext);
                var ip = ResolveRemoteIp(httpContext);

                return RateLimitPartition.GetFixedWindowLimiter($"webhook:{source}:{ip}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.WebhookPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.WebhookWindowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 11. live-monitor: Token Bucket partitioned by userId (5-10s polling + manual refreshes)
            options.AddPolicy(RateLimitSettings.LiveMonitorPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.LiveMonitorPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var key = $"monitor:{ResolveUserOrIpKey(httpContext)}";
                return RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = settings.LiveMonitorTokenLimit,
                    TokensPerPeriod = settings.LiveMonitorTokensPerPeriod,
                    ReplenishmentPeriod = TimeSpan.FromSeconds(settings.LiveMonitorReplenishmentSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });

            // 12. public-chat: Sliding Window partitioned strictly by client IP (anonymous landing chatbot)
            options.AddPolicy(RateLimitSettings.PublicChatPolicyName, httpContext =>
            {
                SetPolicyName(httpContext, RateLimitSettings.PublicChatPolicyName);
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                var ip = ResolveRemoteIp(httpContext);
                return RateLimitPartition.GetSlidingWindowLimiter($"pubchat:{ip}", _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = settings.PublicChatPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.PublicChatWindowSeconds),
                    SegmentsPerWindow = settings.PublicChatSegmentsPerWindow,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
            });
        });

        return services;
    }

    private static void SetPolicyName(HttpContext httpContext, string policyName) =>
        httpContext.Items[RateLimitPolicyItemKey] = policyName;

    private static string ResolvePolicyName(HttpContext httpContext)
    {
        if (httpContext.Items.TryGetValue(RateLimitPolicyItemKey, out var item) && item is string policy)
        {
            return policy;
        }

        return httpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName ?? "unknown";
    }

    private static string ResolveNormalizedEndpoint(HttpContext httpContext)
    {
        if (httpContext.GetEndpoint() is RouteEndpoint routeEndpoint
            && !string.IsNullOrWhiteSpace(routeEndpoint.RoutePattern.RawText))
        {
            return $"{httpContext.Request.Method} /{routeEndpoint.RoutePattern.RawText.TrimStart('/')}";
        }

        return $"{httpContext.Request.Method} {httpContext.Request.Path.Value ?? "/"}";
    }

    private static int ResolveRetryAfterSeconds(RateLimitLease lease, string policyName, RateLimitSettings settings)
    {
        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            return Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        }

        return policyName == RateLimitSettings.HeavyExportPolicyName
            ? settings.HeavyExportRetryAfterSeconds
            : 1;
    }

    private static string ResolveRemoteIp(HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static string? ResolveUserId(HttpContext httpContext) =>
        httpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);

    private static string? ResolveTenantId(HttpContext httpContext)
    {
        var tenantContext = httpContext.RequestServices.GetService<ITenantContext>();
        if (tenantContext?.CurrentTenantId is { } tenantId)
        {
            return tenantId.ToString("N");
        }

        return httpContext.User.FindFirstValue("tenant_id");
    }

    private static string ResolveTenantSlug(HttpContext httpContext)
    {
        var tenantContext = httpContext.RequestServices.GetService<ITenantContext>();
        if (!string.IsNullOrWhiteSpace(tenantContext?.CurrentTenantSlug))
        {
            return tenantContext.CurrentTenantSlug;
        }

        return TenantResolutionMiddleware.ResolveSlugFromRequest(httpContext);
    }

    private static string ResolveUserOrIpKey(HttpContext httpContext)
    {
        var userId = ResolveUserId(httpContext);
        return !string.IsNullOrWhiteSpace(userId)
            ? $"u:{userId}"
            : $"ip:{ResolveRemoteIp(httpContext)}";
    }

    private static string ResolveTenantOrUserOrIpKey(HttpContext httpContext)
    {
        var tenantId = ResolveTenantId(httpContext);
        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            return $"t:{tenantId}";
        }

        return ResolveUserOrIpKey(httpContext);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Rate limit exceeded. Policy={Policy} TenantId={TenantId} UserId={UserId} Endpoint={Endpoint} RemoteIp={RemoteIp} RetryAfterSeconds={RetryAfterSeconds}")]
    private static partial void LogRateLimitRejected(
        ILogger logger,
        string policy,
        string tenantId,
        string userId,
        string endpoint,
        string remoteIp,
        int retryAfterSeconds);
}
