namespace DisplaySelector.Core.Settings;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }

    public Dictionary<string, MonitorSettings> Monitors { get; set; } = new();

    public Dictionary<string, CachedCapabilities> Capabilities { get; set; } = new();
}

public sealed class MonitorSettings
{
    public Dictionary<byte, InputOverride> Inputs { get; set; } = new();
}

public sealed class InputOverride
{
    public string? Label { get; set; }

    public bool Hidden { get; set; }
}

public sealed class CachedCapabilities
{
    public string? Model { get; set; }

    public string? MccsVersion { get; set; }

    public List<byte> InputSources { get; set; } = new();

    public DateTimeOffset RetrievedAt { get; set; }
}
