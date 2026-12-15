namespace DisplaySelector.Core.Settings;

/// <summary>
/// Owns the in-memory settings and serializes all mutations and persistence through <see cref="SettingsStore"/>.
/// </summary>
public sealed class SettingsService
{
    private readonly SettingsStore _store;
    private readonly Lock _gate = new();
    private AppSettings _settings;

    public SettingsService(SettingsStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _settings = store.Load();
    }

    public T Read<T>(Func<AppSettings, T> reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        lock (_gate)
        {
            return reader(_settings);
        }
    }

    public void SaveUserSettings(IReadOnlyDictionary<string, MonitorSettings> monitors, bool startWithWindows)
    {
        ArgumentNullException.ThrowIfNull(monitors);
        lock (_gate)
        {
            _settings = _store.Update(settings =>
            {
                foreach (var (key, value) in monitors)
                {
                    settings.Monitors[key] = value;
                }

                settings.StartWithWindows = startWithWindows;
                return settings;
            });
        }
    }

    public void UpdateCapabilities(string key, CachedCapabilities capabilities)
    {
        lock (_gate)
        {
            _settings = _store.Update(settings =>
            {
                settings.Capabilities[key] = capabilities;
                return settings;
            });
        }
    }
}
