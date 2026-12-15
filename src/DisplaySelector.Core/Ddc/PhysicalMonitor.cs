using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;

namespace DisplaySelector.Core.Ddc;

/// <summary>
/// Owns a physical monitor handle returned by <c>GetPhysicalMonitorsFromHMONITOR</c>.
/// The handle is always released with <c>DestroyPhysicalMonitors</c>, deferred until any
/// in-flight native call on the handle has returned.
/// </summary>
public sealed class PhysicalMonitor : IPhysicalMonitor
{
    private readonly InFlightGuard _guard = new();
    private PHYSICAL_MONITOR _native;
    private HANDLE _handle;

    internal PhysicalMonitor(PHYSICAL_MONITOR native)
    {
        _native = native;
        _handle = native.hPhysicalMonitor;
        Description = native.szPhysicalMonitorDescription.ToString();
    }

    public string Description { get; }

    public unsafe string GetCapabilitiesString()
    {
        _guard.Enter();
        try
        {
            uint length;
            var status = PInvoke.GetCapabilitiesStringLength(_handle, &length);
            if (status == 0)
            {
                throw new DdcNativeException(nameof(PInvoke.GetCapabilitiesStringLength), Marshal.GetLastWin32Error());
            }

            if (length == 0)
            {
                return string.Empty;
            }

            var buffer = new byte[length];
            fixed (byte* pointer = buffer)
            {
                status = PInvoke.CapabilitiesRequestAndCapabilitiesReply(_handle, pointer, length);
            }

            if (status == 0)
            {
                throw new DdcNativeException(
                    nameof(PInvoke.CapabilitiesRequestAndCapabilitiesReply),
                    Marshal.GetLastWin32Error());
            }

            var nullIndex = Array.IndexOf(buffer, (byte)0);
            var count = nullIndex >= 0 ? nullIndex : buffer.Length;
            return Encoding.ASCII.GetString(buffer, 0, count);
        }
        finally
        {
            if (_guard.Exit())
            {
                DestroyNative();
            }
        }
    }

    public unsafe (uint CurrentValue, uint MaximumValue) GetVcpFeature(byte code)
    {
        _guard.Enter();
        try
        {
            uint currentValue = 0;
            uint maximumValue = 0;
            var status = PInvoke.GetVCPFeatureAndVCPFeatureReply(
                _handle,
                code,
                null,
                &currentValue,
                &maximumValue);
            if (status == 0)
            {
                throw new DdcNativeException(
                    nameof(PInvoke.GetVCPFeatureAndVCPFeatureReply),
                    Marshal.GetLastWin32Error());
            }

            return (currentValue, maximumValue);
        }
        finally
        {
            if (_guard.Exit())
            {
                DestroyNative();
            }
        }
    }

    public unsafe void SetVcpFeature(byte code, uint value)
    {
        _guard.Enter();
        try
        {
            var status = PInvoke.SetVCPFeature(_handle, code, value);
            if (status == 0)
            {
                throw new DdcNativeException(nameof(PInvoke.SetVCPFeature), Marshal.GetLastWin32Error());
            }
        }
        finally
        {
            if (_guard.Exit())
            {
                DestroyNative();
            }
        }
    }

    public void Dispose()
    {
        if (_guard.RequestDispose())
        {
            DestroyNative();
        }
    }

    private void DestroyNative()
    {
        var array = new[] { _native };
        PInvoke.DestroyPhysicalMonitors(array.AsSpan());
        _native = default;
        _handle = default;
    }
}
