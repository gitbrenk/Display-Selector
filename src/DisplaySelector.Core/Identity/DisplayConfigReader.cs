using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace DisplaySelector.Core.Identity;

internal sealed record DisplayConfigTarget(
    string GdiDeviceName,
    string FriendlyName,
    string DevicePath,
    DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY OutputTechnology);

internal static class DisplayConfigReader
{
    public static unsafe string? GetGdiDeviceName(HMONITOR hMonitor)
    {
        MONITORINFOEXW info = default;
        info.monitorInfo.cbSize = (uint)sizeof(MONITORINFOEXW);
        if (!PInvoke.GetMonitorInfo(hMonitor, (MONITORINFO*)&info))
        {
            return null;
        }

        return info.szDevice.ToString();
    }

    public static List<DisplayConfigTarget> GetActiveTargets()
    {
        var status = PInvoke.GetDisplayConfigBufferSizes(
            QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS,
            out var pathCount,
            out var modeCount);
        if (status != WIN32_ERROR.ERROR_SUCCESS || pathCount == 0)
        {
            return [];
        }

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        status = PInvoke.QueryDisplayConfig(
            QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS,
            ref pathCount,
            paths.AsSpan(),
            ref modeCount,
            modes.AsSpan());
        if (status != WIN32_ERROR.ERROR_SUCCESS)
        {
            return [];
        }

        var targets = new List<DisplayConfigTarget>((int)pathCount);
        for (var i = 0; i < pathCount; i++)
        {
            var target = ReadTarget(paths[i]);
            if (target is not null)
            {
                targets.Add(target);
            }
        }

        return targets;
    }

    private static unsafe DisplayConfigTarget? ReadTarget(DISPLAYCONFIG_PATH_INFO path)
    {
        var sourceName = default(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
        sourceName.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
        sourceName.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
        sourceName.header.adapterId = path.sourceInfo.adapterId;
        sourceName.header.id = path.sourceInfo.id;
        if (PInvoke.DisplayConfigGetDeviceInfo((DISPLAYCONFIG_DEVICE_INFO_HEADER*)&sourceName) != 0)
        {
            return null;
        }

        var targetName = default(DISPLAYCONFIG_TARGET_DEVICE_NAME);
        targetName.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
        targetName.header.size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME);
        targetName.header.adapterId = path.targetInfo.adapterId;
        targetName.header.id = path.targetInfo.id;
        if (PInvoke.DisplayConfigGetDeviceInfo((DISPLAYCONFIG_DEVICE_INFO_HEADER*)&targetName) != 0)
        {
            return null;
        }

        return new DisplayConfigTarget(
            sourceName.viewGdiDeviceName.ToString(),
            targetName.monitorFriendlyDeviceName.ToString(),
            targetName.monitorDevicePath.ToString(),
            targetName.outputTechnology);
    }
}
