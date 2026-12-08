using System.ComponentModel.DataAnnotations;
using VinaExam.Api.Common;

namespace VinaExam.UnitTests.Api;

public sealed class ForwardedHeadersSettingsTests
{
    [Fact]
    public void ValidProxiesAndCidrs_PassValidation()
    {
        var settings = new ForwardedHeadersSettings
        {
            Enabled = true,
            ForwardLimit = 2,
            KnownProxies = ["127.0.0.1", "::1", "10.0.0.5"],
            KnownNetworks = ["10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "fd00::/8"],
        };

        var results = settings.Validate(new ValidationContext(settings)).ToList();
        results.Should().BeEmpty();
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("")]
    [InlineData("999.999.999.999")]
    public void InvalidKnownProxy_FailsValidation(string badProxy)
    {
        var settings = new ForwardedHeadersSettings { KnownProxies = [badProxy] };

        var results = settings.Validate(new ValidationContext(settings)).ToList();
        results.Should().ContainSingle();
    }

    [Theory]
    [InlineData("10.0.0.0")]
    [InlineData("10.0.0.0/33")]
    [InlineData("10.0.0.0/-1")]
    [InlineData("not-cidr/8")]
    [InlineData("fd00::/129")]
    public void InvalidKnownNetwork_FailsValidation(string badCidr)
    {
        var settings = new ForwardedHeadersSettings { KnownNetworks = [badCidr] };

        var results = settings.Validate(new ValidationContext(settings)).ToList();
        results.Should().ContainSingle();
    }
}
