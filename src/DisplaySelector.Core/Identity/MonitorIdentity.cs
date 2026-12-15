namespace DisplaySelector.Core.Identity;

public sealed record MonitorIdentity(string Model, string Serial, string Manufacturer, string DevicePath)
{
    /// <summary>Stable identifier used to address a monitor (serial when known, otherwise device path).</summary>
    public string Id => string.IsNullOrWhiteSpace(Serial) ? DevicePath : Serial;

    /// <summary>Key for the capabilities cache and per-monitor settings (model + serial).</summary>
    public string CapabilitiesKey => string.IsNullOrWhiteSpace(Serial)
        ? $"{Model}|{DevicePath}"
        : $"{Model}|{Serial}";
}
