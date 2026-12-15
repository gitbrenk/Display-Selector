using DisplaySelector.Core.Identity;

namespace DisplaySelector.Core.Tests.Identity;

public class MonitorIdentityMatcherTests
{
    private const string RealInstanceName = @"DISPLAY\HPN3B23\5&73512d7&0&UID8449_0";
    private const string RealDevicePath = @"\\?\DISPLAY#HPN3B23#5&73512d7&0&UID8449#{e6f07b5f-ee75-11cf-8e4b-00aa005f45e9}";

    [Fact]
    public void Matches_RealWmiInstanceAndDisplayConfigPath_ReturnsTrue()
    {
        Assert.True(MonitorIdentityMatcher.Matches(RealInstanceName, RealDevicePath));
    }

    [Fact]
    public void Matches_DiffersOnlyInCase_ReturnsTrue()
    {
        Assert.True(MonitorIdentityMatcher.Matches(
            RealInstanceName.ToLowerInvariant(),
            RealDevicePath.ToUpperInvariant()));
    }

    [Fact]
    public void Matches_DifferentUidInPath_ReturnsFalse()
    {
        var otherPath = @"\\?\DISPLAY#HPN3B23#5&73512d7&0&UID4352#{e6f07b5f-ee75-11cf-8e4b-00aa005f45e9}";

        Assert.False(MonitorIdentityMatcher.Matches(RealInstanceName, otherPath));
    }

    [Fact]
    public void Matches_DifferentMonitorModel_ReturnsFalse()
    {
        var otherPath = @"\\?\DISPLAY#DEL4098#5&73512d7&0&UID8449#{e6f07b5f-ee75-11cf-8e4b-00aa005f45e9}";

        Assert.False(MonitorIdentityMatcher.Matches(RealInstanceName, otherPath));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(RealInstanceName, null)]
    [InlineData(null, RealDevicePath)]
    [InlineData("   ", RealDevicePath)]
    public void Matches_MissingInput_ReturnsFalse(string? instanceName, string? devicePath)
    {
        Assert.False(MonitorIdentityMatcher.Matches(instanceName, devicePath));
    }
}
