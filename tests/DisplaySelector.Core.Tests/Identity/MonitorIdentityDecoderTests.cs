using DisplaySelector.Core.Identity;

namespace DisplaySelector.Core.Tests.Identity;

public class MonitorIdentityDecoderTests
{
    [Fact]
    public void DecodeString_UInt16Array_StopsAtNull()
    {
        ushort[] codes = ['O', 'M', 'E', 'N', ' ', '3', '4', 'c', ' ', 'G', '2', 0, 'X'];

        Assert.Equal("OMEN 34c G2", MonitorIdentityDecoder.DecodeString(codes));
    }

    [Fact]
    public void DecodeString_SerialNumber_ReturnsText()
    {
        ushort[] codes = ['C', 'N', 'C', '5', '0', '8', '1', '8', 'J', '8', 0, 0];

        Assert.Equal("CNC50818J8", MonitorIdentityDecoder.DecodeString(codes));
    }

    [Fact]
    public void DecodeString_TrimsWhitespace()
    {
        ushort[] codes = [' ', 'H', 'P', ' ', ' ', 0];

        Assert.Equal("HP", MonitorIdentityDecoder.DecodeString(codes));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(new ushort[0])]
    [InlineData(new ushort[] { 0 })]
    public void DecodeString_NullEmptyOrZeroOnly_ReturnsEmpty(ushort[]? codes)
    {
        Assert.Equal(string.Empty, MonitorIdentityDecoder.DecodeString(codes));
    }
}
