using Npgsql;
using VinaExam.Api.Common;
using VinaExam.Application.Common.Pagination;
using VinaExam.Infrastructure;
using VinaExam.Infrastructure.Persistence;

namespace VinaExam.UnitTests.Application.Pagination;

public sealed class KeysetCursorAndNpgsqlPoolTests
{
    [Theory]
    [InlineData("2026-12-08T10:15:30.123456Z")]
    [InlineData("2026-01-01T00:00:00+07:00")]
    [InlineData("2025-06-15T23:59:59.999999-05:00")]
    public void KeysetCursor_RoundTripsTimestampAndGuid(string isoTimestamp)
    {
        var ts = DateTimeOffset.Parse(isoTimestamp, System.Globalization.CultureInfo.InvariantCulture);
        var id = Guid.NewGuid();

        var token = KeysetCursor.Encode(ts, id);

        token.Should().NotContain("+").And.NotContain("/").And.NotContain("=");
        KeysetCursor.TryDecode(token, out var decodedTs, out var decodedId).Should().BeTrue();
        decodedTs.UtcTicks.Should().Be(ts.UtcTicks);
        decodedId.Should().Be(id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-valid-base64!!!")]
    [InlineData("MTIzOm5vdC1hLWd1aWQ")]
    public void KeysetCursor_InvalidTokens_ReturnFalse(string? raw)
    {
        KeysetCursor.TryDecode(raw, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void NormalizeNpgsqlConnectionString_AppliesSafePoolDefaults_AndTransactionPoolerFlags()
    {
        const string raw = "Host=db.example.supabase.co;Port=6543;Database=postgres;Username=app;Password=secret";

        var defaultNormalized = DependencyInjection.NormalizeNpgsqlConnectionString(raw, new DatabaseOptions());
        var defaultBuilder = new NpgsqlConnectionStringBuilder(defaultNormalized);
        defaultBuilder.MaxPoolSize.Should().Be(25);
        defaultBuilder.ConnectionIdleLifetime.Should().Be(60);
        defaultBuilder.NoResetOnClose.Should().BeFalse();

        var poolerNormalized = DependencyInjection.NormalizeNpgsqlConnectionString(
            raw,
            new DatabaseOptions { MaxPoolSize = 18, ConnectionIdleLifetimeSeconds = 45, UseTransactionPooler = true });
        var poolerBuilder = new NpgsqlConnectionStringBuilder(poolerNormalized);
        poolerBuilder.MaxPoolSize.Should().Be(18);
        poolerBuilder.ConnectionIdleLifetime.Should().Be(45);
        poolerBuilder.NoResetOnClose.Should().BeTrue();
        poolerBuilder.MaxAutoPrepare.Should().Be(0);

        // Explicit Maximum Pool Size in raw connection string must never be overwritten.
        var explicitRaw = raw + ";Maximum Pool Size=42";
        var explicitNormalized = DependencyInjection.NormalizeNpgsqlConnectionString(explicitRaw, new DatabaseOptions { MaxPoolSize = 15 });
        new NpgsqlConnectionStringBuilder(explicitNormalized).MaxPoolSize.Should().Be(42);
    }

    [Theory]
    [InlineData("W/\"ABC123\"", "W/\"ABC123\"", true)]
    [InlineData("\"ABC123\"", "W/\"ABC123\"", true)]
    [InlineData("W/\"OLD\", W/\"ABC123\"", "W/\"ABC123\"", true)]
    [InlineData("*", "W/\"ABC123\"", true)]
    [InlineData("W/\"OTHER\"", "W/\"ABC123\"", false)]
    [InlineData(null, "W/\"ABC123\"", false)]
    public void ConditionalETag_MatchesIfNoneMatch_FollowsWeakComparisonRules(
        string? ifNoneMatch,
        string currentTag,
        bool expected)
    {
        ConditionalETagAttribute.MatchesIfNoneMatch(ifNoneMatch, currentTag).Should().Be(expected);
    }
}
