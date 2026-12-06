using VinaExam.Domain.Common;
using VinaExam.Domain.Tenancy;

namespace VinaExam.UnitTests.Domain.Tenancy;

public sealed class TenantTests
{
    [Fact]
    public void Create_WithValidSlug_NormalizesLowercaseAndDefaultsActive()
    {
        var tenant = Tenant.Create("Sunshine Academy", "  SunShine-01  ", "hi@sunshine.edu.vn");

        tenant.Slug.Should().Be("sunshine-01");
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.IsActive.Should().BeTrue();
        tenant.MaxUsers.Should().Be(500);
        tenant.DefaultLocale.Should().Be("vi");
    }

    [Theory]
    [InlineData("a")]
    [InlineData("-bad")]
    [InlineData("bad-")]
    [InlineData("bad slug")]
    [InlineData("bad_slug")]
    public void Create_WithInvalidSlug_ThrowsDomainException(string invalidSlug)
    {
        var act = () => Tenant.Create("Center", invalidSlug);
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void SuspendAndActivate_TransitionsStatusCleanly()
    {
        var tenant = Tenant.Create("Center A", "center-a");
        tenant.Suspend();
        tenant.IsActive.Should().BeFalse();
        tenant.Status.Should().Be(TenantStatus.Suspended);

        tenant.Activate();
        tenant.IsActive.Should().BeTrue();
        tenant.Status.Should().Be(TenantStatus.Active);
    }

    [Fact]
    public void AddStorageUsage_NeverDropsBelowZero()
    {
        var tenant = Tenant.Create("Center A", "center-a");
        tenant.AddStorageUsage(1024);
        tenant.StorageUsedBytes.Should().Be(1024);

        tenant.AddStorageUsage(-5000);
        tenant.StorageUsedBytes.Should().Be(0);
    }
}
