using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Graphics.Gdi;

namespace DisplaySelector.Core.Ddc;

internal sealed record EnumeratedPhysicalMonitor(IntPtr HMonitor, PhysicalMonitor Monitor);

internal static class PhysicalMonitorEnumerator
{
    public static List<EnumeratedPhysicalMonitor> Enumerate()
    {
        var monitors = new List<EnumeratedPhysicalMonitor>();
        unsafe
        {
            MONITORENUMPROC callback = (hMonitor, _, _, _) =>
            {
                if (PInvoke.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) && count > 0)
                {
                    var physicalMonitors = new PHYSICAL_MONITOR[count];
                    if (PInvoke.GetPhysicalMonitorsFromHMONITOR(hMonitor, physicalMonitors))
                    {
                        foreach (var physicalMonitor in physicalMonitors)
                        {
                            monitors.Add(new EnumeratedPhysicalMonitor(
                                (IntPtr)hMonitor,
                                new PhysicalMonitor(physicalMonitor)));
                        }
                    }
                }

                return true;
            };

            PInvoke.EnumDisplayMonitors(default, null, callback, default);
            GC.KeepAlive(callback);
        }

        return monitors;
    }
}
