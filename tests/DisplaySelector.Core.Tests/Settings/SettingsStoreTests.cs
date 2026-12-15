using DisplaySelector.Core.Settings;

namespace DisplaySelector.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "DisplaySelectorTests",
        Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var store = new SettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.False(settings.StartWithWindows);
        Assert.Empty(settings.Monitors);
        Assert.Empty(settings.Capabilities);
    }

    [Fact]
    public void Save_CreatesDirectoryAndRoundTrips()
    {
        var retrievedAt = new DateTimeOffset(2026, 12, 15, 10, 30, 0, TimeSpan.Zero);
        var settings = new AppSettings
        {
            StartWithWindows = true,
            Monitors =
            {
                ["OMEN 34c G2|CNC50818J8"] = new MonitorSettings
                {
                    Inputs =
                    {
                        [0x11] = new InputOverride { Label = "Work laptop" },
                        [0x12] = new InputOverride { Hidden = true },
                        [0x90] = new InputOverride { Label = "Gaming PC" },
                    },
                },
            },
            Capabilities =
            {
                ["OMEN 34c G2|CNC50818J8"] = new CachedCapabilities
                {
                    Model = "OMEN 34c G2",
                    MccsVersion = "2.2",
                    InputSources = [0x0F, 0x11, 0x12],
                    RetrievedAt = retrievedAt,
                },
            },
        };

        var store = new SettingsStore(SettingsPath);
        store.Save(settings);

        Assert.True(File.Exists(SettingsPath));
        var loaded = new SettingsStore(SettingsPath).Load();

        Assert.True(loaded.StartWithWindows);
        var monitor = Assert.Single(loaded.Monitors).Value;
        Assert.Equal("Work laptop", monitor.Inputs[0x11].Label);
        Assert.False(monitor.Inputs[0x11].Hidden);
        Assert.True(monitor.Inputs[0x12].Hidden);
        Assert.Equal("Gaming PC", monitor.Inputs[0x90].Label);

        var capabilities = Assert.Single(loaded.Capabilities).Value;
        Assert.Equal("OMEN 34c G2", capabilities.Model);
        Assert.Equal("2.2", capabilities.MccsVersion);
        Assert.Equal(new byte[] { 0x0F, 0x11, 0x12 }, capabilities.InputSources);
        Assert.Equal(retrievedAt, capabilities.RetrievedAt);
    }

    [Fact]
    public void Update_ReloadsLatestFileAndPreservesOtherWritersChanges()
    {
        var guiStore = new SettingsStore(SettingsPath);
        guiStore.Save(new AppSettings
        {
            Monitors =
            {
                ["k"] = new MonitorSettings
                {
                    Inputs = { [0x11] = new InputOverride { Label = "Work laptop" } },
                },
            },
        });

        var cliStore = new SettingsStore(SettingsPath);
        var updated = cliStore.Update(settings =>
        {
            settings.Capabilities["k"] = new CachedCapabilities
            {
                Model = "M",
                InputSources = [0x0F],
            };
            return settings;
        });

        var loaded = new SettingsStore(SettingsPath).Load();
        Assert.Equal("Work laptop", loaded.Monitors["k"].Inputs[0x11].Label);
        Assert.Equal(new byte[] { 0x0F }, loaded.Capabilities["k"].InputSources);
        Assert.Equal("M", updated.Capabilities["k"].Model);
    }

    [Fact]
    public async Task Update_ParallelCalls_DoNotLoseUpdates()
    {
        var tasks = Enumerable.Range(0, 8).Select(index => Task.Run(() =>
        {
            var store = new SettingsStore(SettingsPath);
            store.Update(settings =>
            {
                settings.Capabilities[$"key{index}"] = new CachedCapabilities { Model = $"M{index}" };
                return settings;
            });
        }));

        await Task.WhenAll(tasks);

        var loaded = new SettingsStore(SettingsPath).Load();
        Assert.Equal(8, loaded.Capabilities.Count);
    }

    [Fact]
    public void Load_CorruptJson_ReturnsDefaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, "{ this is not valid json");
        var store = new SettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.False(settings.StartWithWindows);
        Assert.Empty(settings.Monitors);
        Assert.Empty(settings.Capabilities);
    }

    [Fact]
    public void Load_JsonNull_ReturnsDefaults()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsPath, "null");
        var store = new SettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.NotNull(settings);
        Assert.Empty(settings.Monitors);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
