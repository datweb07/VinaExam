using Microsoft.AspNetCore.Http;
using VinaExam.Api.Common;
using VinaExam.Application.Features.Platform;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Application.Platform;

public sealed class PlatformPhase4OperationsTests
{
    [Theory]
    [InlineData("/api/v1/attempts/123/answers", true)]
    [InlineData("/api/v1/attempts/123/submit", true)]
    [InlineData("/api/v1/auth/login", true)]
    [InlineData("/health/ready", true)]
    [InlineData("/api/v1/system/info", true)]
    [InlineData("/api/v1/webhooks/sepay/platform", true)]
    [InlineData("/api/v1/classes", false)]
    [InlineData("/api/v1/invoices", false)]
    public void MaintenanceMiddleware_ExamSafePaths_AreAlwaysExempt(string path, bool expectedExempt)
    {
        PlatformMaintenanceMiddleware.IsExamSafeOrExemptPath(new PathString(path)).Should().Be(expectedExempt);
    }

    [Fact]
    public void OutboxEmailMasking_ProtectsRecipientLocalPart()
    {
        GetPlatformOutboxEmailsQueryHandler.MaskEmail("founder@horizon.edu.vn").Should().Be("fo***@horizon.edu.vn");
        GetPlatformOutboxEmailsQueryHandler.MaskEmail("ab@test.com").Should().Be("**@test.com");
        GetPlatformOutboxEmailsQueryHandler.MaskEmail(null).Should().Be("-");
    }

    [Fact]
    public void PlatformSettingKeys_RejectsSecretsAndAllowsSafeKeys()
    {
        PlatformSettingKeys.AllowedKeys.Contains(PlatformSettingKeys.DefaultTrialDays).Should().BeTrue();
        PlatformSettingKeys.AllowedKeys.Contains(PlatformSettingKeys.PublicChatEnabled).Should().BeTrue();
        PlatformSettingKeys.AllowedKeys.Contains("jwt.secret").Should().BeFalse();
        PlatformSettingKeys.AllowedKeys.Contains("sepay.apikey").Should().BeFalse();
    }
}
