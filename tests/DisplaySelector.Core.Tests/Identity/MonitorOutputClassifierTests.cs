using DisplaySelector.Core.Identity;
using Windows.Win32.Devices.Display;

namespace DisplaySelector.Core.Tests.Identity;

public class MonitorOutputClassifierTests
{
    [Theory]
    [InlineData(-2147483648)] // INTERNAL
    [InlineData(11)] // DISPLAYPORT_EMBEDDED
    [InlineData(6)] // LVDS
    [InlineData(13)] // UDI_EMBEDDED
    public void IsInternal_EmbeddedOutputs_ReturnTrue(int technology)
    {
        Assert.True(MonitorOutputClassifier.IsInternal(
            (DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY)technology));
    }

    [Theory]
    [InlineData(5)] // HDMI
    [InlineData(10)] // DISPLAYPORT_EXTERNAL
    [InlineData(4)] // DVI
    [InlineData(-1)] // OTHER
    public void IsInternal_ExternalOutputs_ReturnFalse(int technology)
    {
        Assert.False(MonitorOutputClassifier.IsInternal(
            (DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY)technology));
    }
}
