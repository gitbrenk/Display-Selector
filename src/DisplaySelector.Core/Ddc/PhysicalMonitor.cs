using System.Runtime.InteropServices;
using System.Text;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;

namespace DisplaySelector.Core.Ddc;

/// <summary>
/// Owns a physical monitor handle returned by <c>GetPhysicalMonitorsFromHMONITOR</c>.
/// The handle is always released with <c>DestroyPhysicalMonitors</c>.
/// </summary>
public sealed class PhysicalMonitor : IPhysicalMonitor
{
    private PHYSICAL_MONITOR _native;
    private HANDLE _handle;
    private bool _disposed;

    internal PhysicalMonitor(PHYSICAL_MONITOR native)
    {
        _native = native;
        _handle = native.hPhysicalMonitor;
        Description = native.szPhysicalMonitorDescription.ToString();
    }

    public string Description { get; }

    public unsafe string GetCapabilitiesString()
    {
        ThrowIfDisposed();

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

    public unsafe (uint CurrentValue, uint MaximumValue) GetVcpFeature(byte code)
    {
        ThrowIfDisposed();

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

    public unsafe void SetVcpFeature(byte code, uint value)
    {
        ThrowIfDisposed();

        var status = PInvoke.SetVCPFeature(_handle, code, value);
        if (status == 0)
        {
            throw new DdcNativeException(nameof(PInvoke.SetVCPFeature), Marshal.GetLastWin32Error());
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            var array = new[] { _native };
            PInvoke.DestroyPhysicalMonitors(array.AsSpan());
        }
        finally
        {
            _native = default;
            _handle = default;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
