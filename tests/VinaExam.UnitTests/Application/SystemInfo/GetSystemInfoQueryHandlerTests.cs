using Microsoft.Extensions.Time.Testing;
using VinaExam.Application.Features.SystemInfo;

namespace VinaExam.UnitTests.Application.SystemInfo;

public sealed class GetSystemInfoQueryHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsServerTimeFromTimeProvider()
    {
        var now = new DateTimeOffset(2026, 12, 5, 13, 0, 0, TimeSpan.Zero);
        var handler = new GetSystemInfoQueryHandler(new FakeTimeProvider(now));

        var response = await handler.Handle(new GetSystemInfoQuery(), CancellationToken.None);

        response.Application.Should().Be("VinaExam");
        response.Version.Should().NotBeNullOrWhiteSpace();
        response.ServerTimeUtc.Should().Be(now);
    }
}
