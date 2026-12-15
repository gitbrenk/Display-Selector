using DisplaySelector.Core.Capabilities;

namespace DisplaySelector.Core.Tests.Capabilities;

public class CapabilitiesParserTests
{
    [Fact]
    public void Parse_RealOmenMonitor_ExtractsModelMccsAndInputs()
    {
        var capabilities = CapabilitiesParser.Parse(ReadSample("omen-34c-g2.txt"));

        Assert.Equal("OMEN 34c G2", capabilities.Model);
        Assert.Equal("2.2", capabilities.MccsVersion);
        Assert.Equal(new byte[] { 0x0F, 0x11, 0x12 }, capabilities.InputSources);
    }

    [Fact]
    public void Parse_NoVcpGroup_ReturnsNoInputsButKeepsModel()
    {
        var capabilities = CapabilitiesParser.Parse(ReadSample("no-vcp.txt"));

        Assert.Equal("Simple", capabilities.Model);
        Assert.Null(capabilities.MccsVersion);
        Assert.Empty(capabilities.InputSources);
    }

    [Fact]
    public void Parse_NestedParentheses_IgnoresNested60Entry()
    {
        var capabilities = CapabilitiesParser.Parse(ReadSample("nested-vcp.txt"));

        Assert.Equal("Test Monitor", capabilities.Model);
        Assert.Equal("2.1", capabilities.MccsVersion);
        Assert.Equal(new byte[] { 0x0F, 0x11, 0x12 }, capabilities.InputSources);
    }

    [Fact]
    public void Parse_LowercaseHexExtraWhitespaceAndTrailingNul_IsTolerated()
    {
        var text = ReadSample("lowercase-whitespace.txt") + "\0\0";

        var capabilities = CapabilitiesParser.Parse(text);

        Assert.Equal("Test Monitor", capabilities.Model);
        Assert.Equal("2.1", capabilities.MccsVersion);
        Assert.Equal(new byte[] { 0x0F, 0x11, 0x12 }, capabilities.InputSources);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a capabilities string")]
    public void Parse_EmptyOrGarbage_ReturnsEmptyResult(string? text)
    {
        var capabilities = CapabilitiesParser.Parse(text);

        Assert.Null(capabilities.Model);
        Assert.Null(capabilities.MccsVersion);
        Assert.Empty(capabilities.InputSources);
    }

    [Fact]
    public void Parse_UnclosedVcpGroup_DoesNotThrowAndIgnoresInputs()
    {
        var capabilities = CapabilitiesParser.Parse(ReadSample("malformed-unclosed.txt"));

        Assert.Equal("Partial", capabilities.Model);
        Assert.Empty(capabilities.InputSources);
    }

    [Fact]
    public void Parse_InvalidValueTokens_AreSkipped()
    {
        var capabilities = CapabilitiesParser.Parse(ReadSample("hex-garbage.txt"));

        Assert.Equal(new byte[] { 0x0F, 0x12, 0x01 }, capabilities.InputSources);
    }

    private static string ReadSample(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", fileName));
}
