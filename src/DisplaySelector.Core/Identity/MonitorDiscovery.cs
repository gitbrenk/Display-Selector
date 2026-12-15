using DisplaySelector.Core.Ddc;
using Windows.Win32.Devices.Display;
using Windows.Win32.Graphics.Gdi;

namespace DisplaySelector.Core.Identity;

internal sealed class DiscoveredMonitor(MonitorIdentity identity, PhysicalMonitor physicalMonitor) : IDisposable
{
    public MonitorIdentity Identity { get; } = identity;

    public PhysicalMonitor PhysicalMonitor { get; } = physicalMonitor;

    public void Dispose() => PhysicalMonitor.Dispose();
}

internal static class MonitorDiscovery
{
    public static List<DiscoveredMonitor> Discover()
    {
        var entries = PhysicalMonitorEnumerator.Enumerate();
        var result = new List<DiscoveredMonitor>(entries.Count);
        var completed = false;
        try
        {
            if (entries.Count == 0)
            {
                completed = true;
                return result;
            }

            var wmiRecords = WmiMonitorIdReader.ReadAll();
            var targets = DisplayConfigReader.GetActiveTargets();

            foreach (var entry in entries)
            {
                var gdiName = DisplayConfigReader.GetGdiDeviceName((HMONITOR)entry.HMonitor);
                var target = targets.FirstOrDefault(
                    t => string.Equals(t.GdiDeviceName, gdiName, StringComparison.OrdinalIgnoreCase));

                if (target is not null
                    && target.OutputTechnology == DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY.DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL)
                {
                    entry.Monitor.Dispose();
                    continue;
                }

                var wmi = target is null
                    ? null
                    : wmiRecords.FirstOrDefault(r => MonitorIdentityMatcher.Matches(r.InstanceName, target.DevicePath));

                var model = FirstNonEmpty(
                    wmi?.Model,
                    target?.FriendlyName,
                    entry.Monitor.Description,
                    "Monitor");
                var serial = wmi?.Serial ?? string.Empty;
                var manufacturer = wmi?.Manufacturer ?? string.Empty;
                var devicePath = target?.DevicePath ?? string.Empty;
                if (string.IsNullOrWhiteSpace(devicePath) && string.IsNullOrWhiteSpace(serial))
                {
                    devicePath = $"hmonitor:0x{entry.HMonitor.ToInt64():X}";
                }

                var identity = new MonitorIdentity(model, serial, manufacturer, devicePath);
                result.Add(new DiscoveredMonitor(identity, entry.Monitor));
            }

            completed = true;
            return result;
        }
        finally
        {
            if (!completed)
            {
                foreach (var entry in entries)
                {
                    entry.Monitor.Dispose();
                }
            }
        }
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "Monitor";
}
