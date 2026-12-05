namespace VinaExam.Api.Common;

/// <summary>CORS settings bound from the <c>Cors</c> section (env: <c>Cors__AllowedOrigins__0</c>, ...).</summary>
internal sealed class CorsSettings
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
}
