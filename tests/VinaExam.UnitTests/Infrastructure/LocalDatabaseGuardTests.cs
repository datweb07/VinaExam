using VinaExam.Infrastructure.Persistence;

namespace VinaExam.UnitTests.Infrastructure;

public sealed class LocalDatabaseGuardTests
{
    [Theory]
    [InlineData("Development", "localhost")]
    [InlineData("Development", "postgres")]
    [InlineData("Testing", "127.0.0.1")]
    [InlineData("Testing", "::1")]
    [InlineData("testing", "host.docker.internal")]
    [InlineData("Development", "localhost:5433,127.0.0.1")]
    public void Local_hosts_are_accepted(string environment, string host)
    {
        var act = () => LocalDatabaseGuard.EnsureLocalDatabase(environment, $"Host={host};Database=x;Username=u;Password=p");
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Development", "ep-example-pooler.region.aws.example.com")]
    [InlineData("Testing", "db.example.com")]
    [InlineData("Development", "localhost,db.example.com")]
    [InlineData("Development", "localhost.example.com")]
    public void Remote_hosts_are_rejected_without_leaking_the_password(string environment, string host)
    {
        var act = () => LocalDatabaseGuard.EnsureLocalDatabase(environment, $"Host={host};Database=x;Username=u;Password=top-secret");
        act.Should().Throw<InvalidOperationException>()
            .Where(e => !e.Message.Contains("top-secret", StringComparison.Ordinal));
    }

    [Fact]
    public void Unparseable_connection_string_is_rejected_without_echoing_it()
    {
        var act = () => LocalDatabaseGuard.EnsureLocalDatabase("Development", "postgresql://u:top-secret@db.example.com/x");
        act.Should().Throw<InvalidOperationException>()
            .Where(e => !e.Message.Contains("top-secret", StringComparison.Ordinal));
    }

    [Fact]
    public void Production_is_not_guarded()
    {
        var act = () => LocalDatabaseGuard.EnsureLocalDatabase("Production", "Host=db.example.com;Database=x");
        act.Should().NotThrow();
    }
}
