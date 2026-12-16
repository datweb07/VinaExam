namespace VinaExam.Application.Common.Options;

public sealed class GoogleOptions
{
    public const string SectionName = "Google";
    public bool Enabled { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? CalendarRedirectUri { get; init; }
    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ClientId);
    public bool IsCalendarSyncConfigured =>
        Enabled
        && !string.IsNullOrWhiteSpace(ClientId)
        && !string.IsNullOrWhiteSpace(ClientSecret)
        && !string.IsNullOrWhiteSpace(CalendarRedirectUri);
}
