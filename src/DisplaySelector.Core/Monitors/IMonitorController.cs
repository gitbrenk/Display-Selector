using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Inputs;

namespace DisplaySelector.Core.Monitors;

public interface IMonitorController
{
    Task<IReadOnlyList<MonitorInfo>> ListMonitorsAsync(CancellationToken cancellationToken = default);

    Task RefreshCapabilitiesAsync(string monitorId, CancellationToken cancellationToken = default);

    Task SwitchAsync(string monitorId, byte inputValue, CancellationToken cancellationToken = default);
}

public sealed record MonitorInfo(
    string Id,
    string Key,
    string Model,
    string Serial,
    IReadOnlyList<MonitorInput> Inputs,
    byte? CurrentInput,
    DdcError? Error)
{
    public string? ErrorMessage => Error is { } error ? DdcException.GetUserMessage(error) : null;
}

public sealed class MonitorNotFoundException : Exception
{
    public MonitorNotFoundException(string monitorId)
        : base($"Monitor '{monitorId}' was not found.")
    {
        MonitorId = monitorId;
    }

    public string MonitorId { get; }
}
