using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Settings;

namespace DisplaySelector.Core.Tests.Inputs;

public class InputListBuilderTests
{
    [Fact]
    public void Build_CapabilitiesOnly_UsesCatalogNamesInOrder()
    {
        var result = InputListBuilder.Build([0x0F, 0x11, 0x12], null);

        Assert.Equal(
            [
                new MonitorInput(0x0F, "DisplayPort 1", false),
                new MonitorInput(0x11, "HDMI 1", false),
                new MonitorInput(0x12, "HDMI 2", false),
            ],
            result);
    }

    [Fact]
    public void Build_AppliesRenameAndHideOverrides()
    {
        var settings = new MonitorSettings
        {
            Inputs =
            {
                [0x11] = new InputOverride { Label = "Work laptop" },
                [0x12] = new InputOverride { Hidden = true },
            },
        };

        var result = InputListBuilder.Build([0x0F, 0x11, 0x12], settings);

        Assert.Equal(
            [
                new MonitorInput(0x0F, "DisplayPort 1", false),
                new MonitorInput(0x11, "Work laptop", false),
                new MonitorInput(0x12, "HDMI 2", true),
            ],
            result);
    }

    [Fact]
    public void Build_AddsCustomInputsFromSettingsAfterCapabilityInputs()
    {
        var settings = new MonitorSettings
        {
            Inputs =
            {
                [0x90] = new InputOverride { Label = "Gaming PC" },
                [0x91] = new InputOverride(),
            },
        };

        var result = InputListBuilder.Build([0x0F, 0x11], settings);

        Assert.Equal(
            [
                new MonitorInput(0x0F, "DisplayPort 1", false),
                new MonitorInput(0x11, "HDMI 1", false),
                new MonitorInput(0x90, "Gaming PC", false),
                new MonitorInput(0x91, "Input 0x91", false),
            ],
            result);
    }

    [Fact]
    public void Build_BlankLabel_FallsBackToCatalogName()
    {
        var settings = new MonitorSettings
        {
            Inputs = { [0x11] = new InputOverride { Label = "   " } },
        };

        var result = InputListBuilder.Build([0x11], settings);

        Assert.Equal("HDMI 1", Assert.Single(result).Label);
    }

    [Fact]
    public void Build_DuplicateCapabilityInputs_AreDeduplicated()
    {
        var result = InputListBuilder.Build([0x0F, 0x0F, 0x11], null);

        Assert.Equal(2, result.Count);
        Assert.Equal(new byte[] { 0x0F, 0x11 }, result.Select(i => i.Value));
    }

    [Fact]
    public void Build_EmptyCapabilities_StillReturnsCustomInputsWithOverrides()
    {
        var settings = new MonitorSettings
        {
            Inputs =
            {
                [0x90] = new InputOverride { Label = "HDMI (vendor)" },
                [0x91] = new InputOverride { Hidden = true },
            },
        };

        var result = InputListBuilder.Build([], settings);

        Assert.Equal(
            [
                new MonitorInput(0x90, "HDMI (vendor)", false),
                new MonitorInput(0x91, "Input 0x91", true),
            ],
            result);
    }
}
