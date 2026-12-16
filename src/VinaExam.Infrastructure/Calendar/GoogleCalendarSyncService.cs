using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaExam.Application.Common.Interfaces;
using VinaExam.Application.Common.Options;
using VinaExam.Domain.Common;

namespace VinaExam.Infrastructure.Calendar;

internal sealed partial class GoogleCalendarSyncService(
    IHttpClientFactory httpClientFactory,
    IOptions<GoogleOptions> options,
    ILogger<GoogleCalendarSyncService> logger) : IGoogleCalendarSyncService
{
    public const string HttpClientName = "GoogleCalendar";

    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string CalendarApiBase = "https://www.googleapis.com/calendar/v3/calendars";
    private const string UserInfoEndpoint = "https://www.googleapis.com/oauth2/v2/userinfo";
    private const string CalendarScopes = "https://www.googleapis.com/auth/calendar.events https://www.googleapis.com/auth/userinfo.email";

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google Calendar token exchange failed with status {Status}")]
    private static partial void LogTokenExchangeFailed(ILogger logger, System.Net.HttpStatusCode status);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not fetch Google account email during calendar connect.")]
    private static partial void LogUserInfoFetchFailed(ILogger logger, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Google Calendar event upsert returned {Status} for key {Key}")]
    private static partial void LogEventUpsertFailed(ILogger logger, System.Net.HttpStatusCode status, string key);

    public bool IsServerConfigured => options.Value.IsCalendarSyncConfigured;

    public string BuildAuthorizationUrl(string state)
    {
        var opt = options.Value;
        if (!opt.IsCalendarSyncConfigured)
        {
            throw new DomainException("Google Calendar OAuth is not configured on this server.");
        }

        var query = new Dictionary<string, string>
        {
            ["client_id"] = opt.ClientId!,
            ["redirect_uri"] = opt.CalendarRedirectUri!,
            ["response_type"] = "code",
            ["scope"] = CalendarScopes,
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["include_granted_scopes"] = "true",
            ["state"] = state,
        };

        var qs = string.Join("&", query.Select(kv =>
            $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return $"{AuthEndpoint}?{qs}";
    }

    public async Task<GoogleOAuthTokenResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var opt = options.Value;
        if (!opt.IsCalendarSyncConfigured)
        {
            throw new DomainException("Google Calendar OAuth is not configured on this server.");
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = code,
            ["client_id"] = opt.ClientId!,
            ["client_secret"] = opt.ClientSecret!,
            ["redirect_uri"] = opt.CalendarRedirectUri!,
            ["grant_type"] = "authorization_code",
        });

        using var response = await client.PostAsync(TokenEndpoint, form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            LogTokenExchangeFailed(logger, response.StatusCode);
            throw new DomainException("Failed to connect Google Calendar. Please try authorizing again.");
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = doc.RootElement;
        var accessToken = root.GetProperty("access_token").GetString()
            ?? throw new DomainException("Google OAuth did not return an access token.");
        var refreshToken = root.TryGetProperty("refresh_token", out var rt) ? rt.GetString() : null;
        var expiresIn = root.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 3500;
        var expiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60));

        string? email = null;
        try
        {
            using var infoReq = new HttpRequestMessage(HttpMethod.Get, UserInfoEndpoint);
            infoReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var infoRes = await client.SendAsync(infoReq, cancellationToken);
            if (infoRes.IsSuccessStatusCode)
            {
                using var infoDoc = await JsonDocument.ParseAsync(await infoRes.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                if (infoDoc.RootElement.TryGetProperty("email", out var emailProp))
                {
                    email = emailProp.GetString();
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogUserInfoFetchFailed(logger, ex);
        }

        return new GoogleOAuthTokenResult(accessToken, refreshToken, expiresAt, email);
    }

    public async Task<GoogleOAuthTokenResult> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var opt = options.Value;
        if (!opt.IsCalendarSyncConfigured)
        {
            throw new DomainException("Google Calendar OAuth is not configured on this server.");
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["refresh_token"] = refreshToken,
            ["client_id"] = opt.ClientId!,
            ["client_secret"] = opt.ClientSecret!,
            ["grant_type"] = "refresh_token",
        });

        using var response = await client.PostAsync(TokenEndpoint, form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new DomainException("Google Calendar authorization expired. Please reconnect your Google Calendar.");
        }

        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = doc.RootElement;
        var accessToken = root.GetProperty("access_token").GetString()
            ?? throw new DomainException("Google OAuth refresh did not return an access token.");
        var expiresIn = root.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 3500;
        return new GoogleOAuthTokenResult(accessToken, refreshToken, DateTimeOffset.UtcNow.AddSeconds(Math.Max(60, expiresIn - 60)), null);
    }

    public async Task<int> UpsertEventsAsync(
        string accessToken,
        string calendarId,
        IReadOnlyList<CalendarPushItem> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            return 0;
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        var escapedCal = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);
        var syncedCount = 0;

        foreach (var item in items.Take(40))
        {
            var lookupUrl = $"{CalendarApiBase}/{escapedCal}/events?privateExtendedProperty={Uri.EscapeDataString($"vinaexamKey={item.VinaExamKey}")}&maxResults=1";
            string? existingEventId = null;

            using (var lookupReq = new HttpRequestMessage(HttpMethod.Get, lookupUrl))
            {
                lookupReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var lookupRes = await client.SendAsync(lookupReq, cancellationToken);
                if (lookupRes.IsSuccessStatusCode)
                {
                    using var doc = await JsonDocument.ParseAsync(await lookupRes.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                    if (doc.RootElement.TryGetProperty("items", out var arr) && arr.ValueKind == JsonValueKind.Array && arr.GetArrayLength() > 0)
                    {
                        existingEventId = arr[0].TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                    }
                }
            }

            var payload = new
            {
                summary = item.Summary,
                description = item.Description ?? "Synced from VinaExam Student Portal",
                location = item.Location,
                start = new { dateTime = item.StartsAt.ToUniversalTime().ToString("O") },
                end = new { dateTime = item.EndsAt.ToUniversalTime().ToString("O") },
                extendedProperties = new
                {
                    @private = new Dictionary<string, string>
                    {
                        ["vinaexamKey"] = item.VinaExamKey,
                    },
                },
            };

            var method = existingEventId is null ? HttpMethod.Post : HttpMethod.Patch;
            var targetUrl = existingEventId is null
                ? $"{CalendarApiBase}/{escapedCal}/events"
                : $"{CalendarApiBase}/{escapedCal}/events/{Uri.EscapeDataString(existingEventId)}";

            using var req = new HttpRequestMessage(method, targetUrl)
            {
                Content = JsonContent.Create(payload),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var res = await client.SendAsync(req, cancellationToken);
            if (res.IsSuccessStatusCode)
            {
                syncedCount++;
            }
            else
            {
                LogEventUpsertFailed(logger, res.StatusCode, item.VinaExamKey);
            }
        }

        return syncedCount;
    }

    public async Task<IReadOnlyList<ExternalCalendarEventDto>> PullExternalEventsAsync(
        string accessToken,
        string calendarId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        var escapedCal = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);
        var url = $"{CalendarApiBase}/{escapedCal}/events?singleEvents=true&orderBy=startTime&maxResults=50" +
            $"&timeMin={Uri.EscapeDataString(fromUtc.ToUniversalTime().ToString("O"))}" +
            $"&timeMax={Uri.EscapeDataString(toUtc.ToUniversalTime().ToString("O"))}";

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var res = await client.SendAsync(req, cancellationToken);
        if (!res.IsSuccessStatusCode)
        {
            return [];
        }

        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("items", out var itemsProp) || itemsProp.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var results = new List<ExternalCalendarEventDto>();
        foreach (var ev in itemsProp.EnumerateArray())
        {
            // Skip events that VinaExam itself pushed so they don't appear duplicated as "external".
            if (ev.TryGetProperty("extendedProperties", out var ext)
                && ext.TryGetProperty("private", out var priv)
                && priv.TryGetProperty("vinaexamKey", out _))
            {
                continue;
            }

            if (ev.TryGetProperty("status", out var statusProp)
                && string.Equals(statusProp.GetString(), "cancelled", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var id = ev.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
            var summary = ev.TryGetProperty("summary", out var sumProp) ? sumProp.GetString() ?? "(Busy)" : "(Busy)";
            var htmlLink = ev.TryGetProperty("htmlLink", out var linkProp) ? linkProp.GetString() : null;

            if (!ev.TryGetProperty("start", out var startObj) || !ev.TryGetProperty("end", out var endObj))
            {
                continue;
            }

            DateTimeOffset startsAt;
            DateTimeOffset endsAt;
            bool isAllDay;

            if (startObj.TryGetProperty("dateTime", out var startDt) && DateTimeOffset.TryParse(startDt.GetString(), out var parsedStart))
            {
                startsAt = parsedStart;
                endsAt = endObj.TryGetProperty("dateTime", out var endDt) && DateTimeOffset.TryParse(endDt.GetString(), out var parsedEnd)
                    ? parsedEnd
                    : startsAt.AddHours(1);
                isAllDay = false;
            }
            else if (startObj.TryGetProperty("date", out var startDate) && DateOnly.TryParse(startDate.GetString(), out var parsedDate))
            {
                startsAt = new DateTimeOffset(parsedDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                endsAt = startsAt.AddDays(1);
                isAllDay = true;
            }
            else
            {
                continue;
            }

            results.Add(new ExternalCalendarEventDto(id, summary, startsAt, endsAt, isAllDay, htmlLink));
        }

        return results;
    }
}
