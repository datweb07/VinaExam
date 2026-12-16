namespace VinaExam.Application.Common.Interfaces;

public sealed record GoogleOAuthTokenResult(
    string AccessToken,
    string? RefreshToken,
    DateTimeOffset ExpiresAt,
    string? AccountEmail);

public sealed record CalendarPushItem(
    string VinaExamKey,
    string Summary,
    string? Description,
    string? Location,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt);

public sealed record ExternalCalendarEventDto(
    string ExternalEventId,
    string Summary,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool IsAllDay,
    string? HtmlLink);

public interface IGoogleCalendarSyncService
{
    bool IsServerConfigured { get; }

    string BuildAuthorizationUrl(string state);

    Task<GoogleOAuthTokenResult> ExchangeCodeAsync(string code, CancellationToken cancellationToken = default);

    Task<GoogleOAuthTokenResult> RefreshAccessTokenAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task<int> UpsertEventsAsync(
        string accessToken,
        string calendarId,
        IReadOnlyList<CalendarPushItem> items,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExternalCalendarEventDto>> PullExternalEventsAsync(
        string accessToken,
        string calendarId,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        CancellationToken cancellationToken = default);
}
