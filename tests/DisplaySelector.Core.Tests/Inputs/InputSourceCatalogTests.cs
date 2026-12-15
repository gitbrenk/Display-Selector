using DisplaySelector.Core.Inputs;

namespace DisplaySelector.Core.Tests.Inputs;

public class InputSourceCatalogTests
{
    [Theory]
    [InlineData(0x01, "VGA 1")]
    [InlineData(0x02, "VGA 2")]
    [InlineData(0x03, "DVI 1")]
    [InlineData(0x04, "DVI 2")]
    [InlineData(0x05, "Composite 1")]
    [InlineData(0x0F, "DisplayPort 1")]
    [InlineData(0x10, "DisplayPort 2")]
    [InlineData(0x11, "HDMI 1")]
    [InlineData(0x12, "HDMI 2")]
    [InlineData(0x1B, "USB-C")]
    public void GetDisplayName_KnownMccsValue_ReturnsStandardName(byte value, string expected)
    {
        Assert.Equal(expected, InputSourceCatalog.GetDisplayName(value));
    }

    [Theory]
    [InlineData(0x00, "Input 0x00")]
    [InlineData(0x90, "Input 0x90")]
    [InlineData(0xAB, "Input 0xAB")]
    public void GetDisplayName_UnknownValue_ReturnsHexFallback(byte value, string expected)
    {
        Assert.Equal(expected, InputSourceCatalog.GetDisplayName(value));
    }
}
