using DisplaySelector.Core.Settings;

namespace DisplaySelector.Core.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "DisplaySelectorTests",
        Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    [Fact]
    public void SaveUserSettings_PreservesCapabilitiesWrittenByAnotherProcess()
    {
        var service = new SettingsService(new SettingsStore(SettingsPath));
        new SettingsStore(SettingsPath).Update(settings =>
        {
            settings.Capabilities["k"] = new CachedCapabilities
            {
                Model = "M",
                InputSources = [0x0F, 0x11],
            };
            return settings;
        });

        service.SaveUserSettings(
            new Dictionary<string, MonitorSettings>
            {
                ["k"] = new MonitorSettings
                {
                    Inputs = { [0x11] = new InputOverride { Label = "Work laptop" } },
                },
            },
            startWithWindows: true);

        var loaded = new SettingsStore(SettingsPath).Load();
        Assert.Equal("Work laptop", loaded.Monitors["k"].Inputs[0x11].Label);
        Assert.True(loaded.StartWithWindows);
        Assert.Equal(new byte[] { 0x0F, 0x11 }, loaded.Capabilities["k"].InputSources);
    }

    [Fact]
    public void SaveUserSettings_LeavesOtherMonitorsUntouched()
    {
        var store = new SettingsStore(SettingsPath);
        store.Save(new AppSettings
        {
            Monitors =
            {
                ["other"] = new MonitorSettings
                {
                    Inputs = { [0x12] = new InputOverride { Label = "Other PC" } },
                },
            },
        });
        var service = new SettingsService(store);

        service.SaveUserSettings(
            new Dictionary<string, MonitorSettings>
            {
                ["k"] = new MonitorSettings
                {
                    Inputs = { [0x11] = new InputOverride { Label = "Work laptop" } },
                },
            },
            startWithWindows: false);

        var loaded = new SettingsStore(SettingsPath).Load();
        Assert.Equal("Other PC", loaded.Monitors["other"].Inputs[0x12].Label);
        Assert.Equal("Work laptop", loaded.Monitors["k"].Inputs[0x11].Label);
    }

    [Fact]
    public void UpdateCapabilities_PreservesUserSettingsSavedByAnotherProcess()
    {
        var service = new SettingsService(new SettingsStore(SettingsPath));
        new SettingsStore(SettingsPath).Update(settings =>
        {
            settings.Monitors["k"] = new MonitorSettings
            {
                Inputs = { [0x11] = new InputOverride { Label = "Work laptop" } },
            };
            return settings;
        });

        service.UpdateCapabilities("k", new CachedCapabilities { Model = "M", InputSources = [0x0F] });

        var label = service.Read(settings => settings.Monitors["k"].Inputs[0x11].Label);
        Assert.Equal("Work laptop", label);
        var loaded = new SettingsStore(SettingsPath).Load();
        Assert.Equal(new byte[] { 0x0F }, loaded.Capabilities["k"].InputSources);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
