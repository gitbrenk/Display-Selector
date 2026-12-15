using DisplaySelector.Core.Capabilities;
using DisplaySelector.Core.Ddc;
using DisplaySelector.Core.Identity;
using DisplaySelector.Core.Inputs;
using DisplaySelector.Core.Settings;

namespace DisplaySelector.Core.Monitors;

public sealed class MonitorController : IMonitorController
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly DdcClient _ddcClient;
    private readonly Lock _settingsLock = new();

    public MonitorController(AppSettings settings, SettingsStore store, DdcClient? ddcClient = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(store);
        _settings = settings;
        _store = store;
        _ddcClient = ddcClient ?? new DdcClient();
    }

    public async Task<IReadOnlyList<MonitorInfo>> ListMonitorsAsync(CancellationToken cancellationToken = default)
    {
        var discovered = await Task.Run(MonitorDiscovery.Discover, cancellationToken).ConfigureAwait(false);
        try
        {
            var result = new List<MonitorInfo>(discovered.Count);
            foreach (var monitor in discovered)
            {
                cancellationToken.ThrowIfCancellationRequested();
                result.Add(await BuildMonitorInfoAsync(monitor, cancellationToken).ConfigureAwait(false));
            }

            return result;
        }
        finally
        {
            foreach (var monitor in discovered)
            {
                monitor.Dispose();
            }
        }
    }

    public async Task RefreshCapabilitiesAsync(string monitorId, CancellationToken cancellationToken = default)
    {
        var discovered = await Task.Run(MonitorDiscovery.Discover, cancellationToken).ConfigureAwait(false);
        try
        {
            var match = FindMonitor(discovered, monitorId);
            if (match is null)
            {
                return;
            }

            try
            {
                var raw = await _ddcClient.GetCapabilitiesAsync(match.PhysicalMonitor, cancellationToken)
                    .ConfigureAwait(false);
                CacheCapabilities(match.Identity.CapabilitiesKey, match.Identity.Model, CapabilitiesParser.Parse(raw));
            }
            catch (DdcException)
            {
                // Keep the existing cache; the next list call reports the monitor's current error state.
            }
        }
        finally
        {
            foreach (var monitor in discovered)
            {
                monitor.Dispose();
            }
        }
    }

    public async Task SwitchAsync(string monitorId, byte inputValue, CancellationToken cancellationToken = default)
    {
        var discovered = await Task.Run(MonitorDiscovery.Discover, cancellationToken).ConfigureAwait(false);
        try
        {
            var match = FindMonitor(discovered, monitorId)
                ?? throw new MonitorNotFoundException(monitorId);
            await _ddcClient.SetInputAsync(match.PhysicalMonitor, inputValue, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            foreach (var monitor in discovered)
            {
                monitor.Dispose();
            }
        }
    }

    private async Task<MonitorInfo> BuildMonitorInfoAsync(DiscoveredMonitor monitor, CancellationToken cancellationToken)
    {
        var identity = monitor.Identity;
        var key = identity.CapabilitiesKey;

        MonitorSettings? monitorSettings;
        CachedCapabilities? cached;
        lock (_settingsLock)
        {
            _settings.Monitors.TryGetValue(key, out monitorSettings);
            _settings.Capabilities.TryGetValue(key, out cached);
        }

        DdcError? error = null;
        IReadOnlyList<byte> capabilityInputs;
        if (cached is not null)
        {
            capabilityInputs = cached.InputSources;
        }
        else
        {
            try
            {
                var raw = await _ddcClient.GetCapabilitiesAsync(monitor.PhysicalMonitor, cancellationToken)
                    .ConfigureAwait(false);
                var parsed = CapabilitiesParser.Parse(raw);
                capabilityInputs = parsed.InputSources;
                CacheCapabilities(key, identity.Model, parsed);
            }
            catch (DdcException ex)
            {
                capabilityInputs = [];
                error = ex.Code;
            }
        }

        byte? currentInput = null;
        try
        {
            currentInput = await _ddcClient.GetCurrentInputAsync(monitor.PhysicalMonitor, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DdcException ex)
        {
            error ??= ex.Code;
        }

        var inputs = InputListBuilder.Build(capabilityInputs, monitorSettings);
        return new MonitorInfo(identity.Id, key, identity.Model, identity.Serial, inputs, currentInput, error);
    }

    private void CacheCapabilities(string key, string identityModel, MonitorCapabilities parsed)
    {
        lock (_settingsLock)
        {
            _settings.Capabilities[key] = new CachedCapabilities
            {
                Model = parsed.Model ?? identityModel,
                MccsVersion = parsed.MccsVersion,
                InputSources = [.. parsed.InputSources],
                RetrievedAt = DateTimeOffset.UtcNow,
            };

            try
            {
                _store.Save(_settings);
            }
            catch (IOException)
            {
                // Caching is best-effort; a failed write must not stop monitor listing.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }
        }
    }

    private static DiscoveredMonitor? FindMonitor(
        IReadOnlyList<DiscoveredMonitor> monitors,
        string monitorId) =>
        monitors.FirstOrDefault(
            m => string.Equals(m.Identity.Id, monitorId, StringComparison.OrdinalIgnoreCase));
}
