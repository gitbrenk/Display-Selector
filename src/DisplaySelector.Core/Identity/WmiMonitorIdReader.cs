using System.Management;
using System.Runtime.InteropServices;

namespace DisplaySelector.Core.Identity;

internal sealed record WmiMonitorRecord(string InstanceName, string Manufacturer, string Model, string Serial);

internal static class WmiMonitorIdReader
{
    public static List<WmiMonitorRecord> ReadAll()
    {
        var records = new List<WmiMonitorRecord>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\wmi",
                "SELECT InstanceName, ManufacturerName, UserFriendlyName, SerialNumberID FROM WmiMonitorID");
            using var results = searcher.Get();
            foreach (ManagementBaseObject item in results)
            {
                using var writableItem = item;
                var instanceName = writableItem["InstanceName"] as string ?? string.Empty;
                var manufacturer = MonitorIdentityDecoder.DecodeString(writableItem["ManufacturerName"] as ushort[]);
                var model = MonitorIdentityDecoder.DecodeString(writableItem["UserFriendlyName"] as ushort[]);
                var serial = MonitorIdentityDecoder.DecodeString(writableItem["SerialNumberID"] as ushort[]);
                records.Add(new WmiMonitorRecord(instanceName, manufacturer, model, serial));
            }
        }
        catch (ManagementException)
        {
            // WMI identification is best-effort; discovery still works with DisplayConfig names.
        }
        catch (COMException)
        {
            // Same as above: never fail discovery because WMI is unavailable.
        }

        return records;
    }
}
