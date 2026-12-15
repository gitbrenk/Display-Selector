using System.Globalization;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.Core.Cli;

public static class MonitorSelection
{
    public static MonitorInfo? Resolve(IReadOnlyList<MonitorInfo> monitors, string selector)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        if (string.IsNullOrWhiteSpace(selector))
        {
            return null;
        }

        var trimmed = selector.Trim();
        if (int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var index))
        {
            return index >= 0 && index < monitors.Count ? monitors[index] : null;
        }

        return monitors.FirstOrDefault(
            m => string.Equals(m.Serial, trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(m.Id, trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
