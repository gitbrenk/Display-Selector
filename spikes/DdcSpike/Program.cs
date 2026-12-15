using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace DdcSpike;

internal static class Program
{
    private const byte InputSourceVcp = 0x60;
    private static readonly IntPtr InvalidHandleValue = new(-1);
    private static readonly object Sync = new();

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                Inspect();
                return 0;
            }

            if (args.Length == 2 && byte.TryParse(args[1], System.Globalization.NumberStyles.HexNumber, null, out _) || args.Length == 2 && args[1].StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                var hex = args[1].StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? args[1][2..] : args[1];
                if (!byte.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var value))
                {
                    Console.Error.WriteLine($"Invalid input value: {args[1]}");
                    return 1;
                }

                return int.TryParse(args[0], out var monitorIndex)
                    ? SetInput(monitorIndex, value)
                    : Usage();
            }

            return Usage();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"ERROR: {ex.Message}");
            return 1;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine("Usage: DdcSpike                 # list monitors, capabilities, current input");
        Console.Error.WriteLine("       DdcSpike <index> <0xNN>  # write VCP 0x60 on monitor <index>");
        return 1;
    }

    private static void Inspect()
    {
        var monitors = EnumerateMonitors();
        if (monitors.Count == 0)
        {
            Console.WriteLine("No physical monitors found.");
            return;
        }

        for (var i = 0; i < monitors.Count; i++)
        {
            using var monitor = monitors[i];
            Console.WriteLine($"Monitor {i}: {monitor.Description}");
            Console.WriteLine($"  Handle: 0x{monitor.Handle.ToInt64():X}");

            try
            {
                var capabilities = monitor.GetCapabilities();
                Console.WriteLine($"  Capabilities: {capabilities}");
                Console.WriteLine($"  Parsed 60(...): {FormatInputs(capabilities)}");
            }
            catch (Win32Exception ex)
            {
                Console.WriteLine($"  Capabilities: ERROR 0x{ex.NativeErrorCode:X} ({ex.Message})");
            }

            try
            {
                var (current, max) = monitor.GetVcp(InputSourceVcp);
                Console.WriteLine($"  Current VCP 0x60: 0x{current:X2} (raw 0x{current:X}, max 0x{max:X})");
            }
            catch (Win32Exception ex)
            {
                Console.WriteLine($"  Current VCP 0x60: ERROR 0x{ex.NativeErrorCode:X} ({ex.Message})");
                Console.WriteLine("  Hint: turn on DDC/CI in the monitor's on-screen menu.");
            }
        }
    }

    private static int SetInput(int monitorIndex, byte value)
    {
        var monitors = EnumerateMonitors();
        if (monitorIndex < 0 || monitorIndex >= monitors.Count)
        {
            Console.Error.WriteLine($"Monitor index {monitorIndex} out of range (found {monitors.Count}).");
            return 1;
        }

        using var monitor = monitors[monitorIndex];
        Console.WriteLine($"Setting VCP 0x60 = 0x{value:X2} on {monitor.Description}...");
        if (!SetVCPFeature(monitor.Handle, InputSourceVcp, value))
        {
            var err = Marshal.GetLastWin32Error();
            Console.Error.WriteLine($"SetVCPFeature failed: 0x{err:X} ({new Win32Exception(err).Message})");
            return 2;
        }

        Console.WriteLine("OK.");
        return 0;
    }

    private static string FormatInputs(string capabilities)
    {
        var vcpIndex = capabilities.IndexOf("vcp(", StringComparison.OrdinalIgnoreCase);
        if (vcpIndex < 0)
        {
            return "(no vcp group)";
        }

        var open = capabilities.IndexOf('(', vcpIndex);
        var close = FindClosingParen(capabilities, open);
        if (close < 0)
        {
            return "(unterminated vcp group)";
        }

        var body = capabilities[(open + 1)..close];
        foreach (var part in body.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!part.StartsWith("60(", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var inner = part[3..].TrimEnd(')');
            return string.Join(' ', inner.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => "0x" + v.ToUpperInvariant()));
        }

        return "(no 60 entry)";
    }

    private static int FindClosingParen(string text, int openIndex)
    {
        var depth = 0;
        for (var i = openIndex; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')' && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    private static List<PhysicalMonitor> EnumerateMonitors()
    {
        var result = new List<PhysicalMonitor>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMonitor, _, ref _, _) =>
        {
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
            {
                return true;
            }

            var physical = new PHYSICAL_MONITOR[count];
            if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, physical))
            {
                return true;
            }

            foreach (var p in physical)
            {
                result.Add(new PhysicalMonitor(p.hPhysicalMonitor, p.szPhysicalMonitorDescription ?? string.Empty));
            }

            return true;
        }, IntPtr.Zero);
        return result;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string? szPhysicalMonitorDescription;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyPhysicalMonitors(uint dwPhysicalMonitorArraySize, [In] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCapabilitiesStringLength(IntPtr hMonitor, out uint pdwCapabilitiesStringLengthInCharacters);

    [DllImport("dxva2.dll", SetLastError = true, CharSet = CharSet.Ansi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CapabilitiesRequestAndCapabilitiesReply(IntPtr hMonitor, [Out] StringBuilder pszASCIICapabilitiesString, uint dwCapabilitiesStringLengthInCharacters);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte bVCPCode, out MC_VCP_CODE_TYPE pvct, out uint pdwCurrentValue, out uint pdwMaximumValue);

    [DllImport("dxva2.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetVCPFeature(IntPtr hMonitor, byte bVCPCode, uint dwNewValue);

    private enum MC_VCP_CODE_TYPE
    {
        MC_MOMENTARY,
        MC_SET_PARAMETER,
    }

    private sealed class PhysicalMonitor : IDisposable
    {
        public PhysicalMonitor(IntPtr handle, string description)
        {
            Handle = handle;
            Description = description;
        }

        public IntPtr Handle { get; }

        public string Description { get; }

        public string GetCapabilities()
        {
            if (!GetCapabilitiesStringLength(Handle, out var length))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            var sb = new StringBuilder((int)length + 1);
            if (!CapabilitiesRequestAndCapabilitiesReply(Handle, sb, length))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return sb.ToString();
        }

        public (uint Current, uint Max) GetVcp(byte code)
        {
            if (!GetVCPFeatureAndVCPFeatureReply(Handle, code, out _, out var current, out var max))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            return (current, max);
        }

        public void Dispose()
        {
            var array = new[]
            {
                new PHYSICAL_MONITOR { hPhysicalMonitor = Handle, szPhysicalMonitorDescription = Description },
            };
            DestroyPhysicalMonitors(1, array);
        }
    }

    private static bool IsValid(IntPtr handle) => handle != IntPtr.Zero && handle != InvalidHandleValue;
}
