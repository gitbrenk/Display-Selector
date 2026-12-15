using DisplaySelector.Core.Cli;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.Core.Tests.Cli;

public class CliParsingTests
{
    [Fact]
    public void TryParse_List_ReturnsListCommand()
    {
        var ok = CliCommandParser.TryParse(["--list"], out var command, out var error);

        Assert.True(ok);
        Assert.IsType<CliCommand.List>(command);
        Assert.Null(error);
    }

    [Fact]
    public void TryParse_MonitorAndInput_ReturnsSwitchCommand()
    {
        var ok = CliCommandParser.TryParse(
            ["--monitor", "CNC50818J8", "--input", "0x11"],
            out var command,
            out var error);

        Assert.True(ok);
        Assert.Equal(new CliCommand.Switch("CNC50818J8", "0x11"), command);
        Assert.Null(error);
    }

    [Fact]
    public void TryParse_ReversedOrder_ReturnsSwitchCommand()
    {
        var ok = CliCommandParser.TryParse(
            ["--input", "HDMI 1", "--monitor", "0"],
            out var command,
            out _);

        Assert.True(ok);
        Assert.Equal(new CliCommand.Switch("0", "HDMI 1"), command);
    }

    public static TheoryData<string[]> InvalidArgs => new()
    {
        Array.Empty<string>(),
        new[] { "--unknown" },
        new[] { "--list", "--monitor", "0" },
        new[] { "--monitor" },
        new[] { "--monitor", "0" },
        new[] { "--input", "0x11" },
        new[] { "--monitor", "0", "--input" },
        new[] { "--monitor", "0", "--monitor", "1", "--input", "0x11" },
    };

    [Theory]
    [MemberData(nameof(InvalidArgs))]
    public void TryParse_InvalidArguments_ReturnsFalseWithError(string[] args)
    {
        var ok = CliCommandParser.TryParse(args, out var command, out var error);

        Assert.False(ok);
        Assert.Null(command);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void MonitorSelection_IndexAndSerialAndId_Resolve()
    {
        IReadOnlyList<MonitorInfo> monitors =
        [
            CreateMonitor("CNC50818J8", "OMEN 34c G2", "CNC50818J8"),
            CreateMonitor("ABC123", "Second Monitor", "ABC123"),
        ];

        Assert.Same(monitors[0], MonitorSelection.Resolve(monitors, "0"));
        Assert.Same(monitors[1], MonitorSelection.Resolve(monitors, "1"));
        Assert.Same(monitors[0], MonitorSelection.Resolve(monitors, "cnc50818j8"));
        Assert.Same(monitors[1], MonitorSelection.Resolve(monitors, "ABC123"));
        Assert.Null(MonitorSelection.Resolve(monitors, "2"));
        Assert.Null(MonitorSelection.Resolve(monitors, "-1"));
        Assert.Null(MonitorSelection.Resolve(monitors, "NOPE"));
    }

    [Fact]
    public void InputSelection_HexValue_ResolvesEvenWhenNotListed()
    {
        var monitor = CreateMonitor("CNC50818J8", "OMEN 34c G2", "CNC50818J8");

        Assert.True(InputSelection.TryResolve(monitor, "0x11", out var value, out _));
        Assert.Equal(0x11, value);
        Assert.True(InputSelection.TryResolve(monitor, "0X90", out value, out _));
        Assert.Equal(0x90, value);
    }

    [Fact]
    public void InputSelection_LabelAndStandardName_MatchCaseInsensitively()
    {
        var monitor = CreateMonitor(
            "CNC50818J8",
            "OMEN 34c G2",
            "CNC50818J8",
            new MonitorInput(0x11, "Work laptop", false),
            new MonitorInput(0x12, "HDMI 2", false));

        Assert.True(InputSelection.TryResolve(monitor, "work laptop", out var value, out _));
        Assert.Equal(0x11, value);
        Assert.True(InputSelection.TryResolve(monitor, "HDMI 1", out value, out _));
        Assert.Equal(0x11, value);
        Assert.True(InputSelection.TryResolve(monitor, "hdmi 2", out value, out _));
        Assert.Equal(0x12, value);
    }

    [Theory]
    [InlineData("DP 2")]
    [InlineData("0xZZ")]
    [InlineData("0x100")]
    [InlineData("")]
    public void InputSelection_UnknownOrInvalid_ReturnsFalse(string selector)
    {
        var monitor = CreateMonitor("CNC50818J8", "OMEN 34c G2", "CNC50818J8");

        Assert.False(InputSelection.TryResolve(monitor, selector, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    private static MonitorInfo CreateMonitor(string id, string model, string serial, params MonitorInput[] inputs) =>
        new(
            id,
            $"{model}|{serial}",
            model,
            serial,
            inputs.Length > 0
                ? inputs
                : [new MonitorInput(0x0F, "DisplayPort 1", false), new MonitorInput(0x11, "HDMI 1", false)],
            null,
            null);
}
