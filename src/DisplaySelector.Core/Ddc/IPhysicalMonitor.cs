namespace DisplaySelector.Core.Ddc;

/// <summary>
/// Low-level DDC/CI channel to a single physical monitor.
/// </summary>
public interface IPhysicalMonitor : IDisposable
{
    string Description { get; }

    string GetCapabilitiesString();

    (uint CurrentValue, uint MaximumValue) GetVcpFeature(byte code);

    void SetVcpFeature(byte code, uint value);
}
