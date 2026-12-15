using System.Globalization;
using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Monitors;

namespace DisplaySelector.Core.Cli;

public static class InputSelection
{
    public static bool TryResolve(MonitorInfo monitor, string selector, out byte value, out string? error)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        value = 0;
        error = null;

        var trimmed = selector?.Trim() ?? string.Empty;
        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            if (trimmed.Length > 2
                && byte.TryParse(trimmed[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            value = 0;
            error = $"Invalid hex input '{selector}'. Use 0x00 to 0xFF.";
            return false;
        }

        if (trimmed.Length == 0)
        {
            error = "Input name cannot be empty.";
            return false;
        }

        var match = monitor.Inputs.FirstOrDefault(
            i => string.Equals(i.Label, trimmed, StringComparison.OrdinalIgnoreCase));
        match ??= monitor.Inputs.FirstOrDefault(
            i => string.Equals(InputSourceCatalog.GetDisplayName(i.Value), trimmed, StringComparison.OrdinalIgnoreCase));

        if (match is null)
        {
            error = $"Unknown input '{selector}' for monitor '{monitor.Model}'.";
            return false;
        }

        value = match.Value;
        return true;
    }
}
