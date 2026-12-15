namespace DisplaySelector.Core.Identity;

public static class MonitorIdentityMatcher
{
    private const string DevicePrefix = @"\\?\";

    public static bool Matches(string? wmiInstanceName, string? monitorDevicePath)
    {
        if (string.IsNullOrWhiteSpace(wmiInstanceName) || string.IsNullOrWhiteSpace(monitorDevicePath))
        {
            return false;
        }

        var instance = NormalizeInstanceName(wmiInstanceName);
        var device = NormalizeDevicePath(monitorDevicePath);
        if (instance.Length == 0 || device.Length == 0)
        {
            return false;
        }

        return string.Equals(instance, device, StringComparison.OrdinalIgnoreCase)
            || device.StartsWith(instance + "#", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeInstanceName(string instanceName)
    {
        var value = instanceName.Trim();
        if (value.StartsWith(DevicePrefix, StringComparison.Ordinal))
        {
            value = value[DevicePrefix.Length..];
        }

        value = value.Replace('\\', '#').TrimEnd('#');

        var underscore = value.LastIndexOf('_');
        if (underscore > 0 && underscore < value.Length - 1
            && value[(underscore + 1)..].All(char.IsAsciiDigit))
        {
            value = value[..underscore];
        }

        return value;
    }

    private static string NormalizeDevicePath(string devicePath)
    {
        var value = devicePath.Trim();
        if (value.StartsWith(DevicePrefix, StringComparison.Ordinal))
        {
            value = value[DevicePrefix.Length..];
        }

        var guidStart = value.IndexOf("#{", StringComparison.Ordinal);
        if (guidStart > 0)
        {
            value = value[..guidStart];
        }

        return value.Replace('\\', '#').TrimEnd('#');
    }
}
