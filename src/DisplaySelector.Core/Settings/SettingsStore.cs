using System.Globalization;
using System.Text.Json;

namespace DisplaySelector.Core.Settings;

public sealed class SettingsStore
{
    private const string SettingsMutexName = @"Local\DisplaySelector.Settings";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public SettingsStore(string? filePath = null)
    {
        FilePath = filePath ?? DefaultFilePath;
    }

    public string FilePath { get; }

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DisplaySelector",
        "settings.json");

    public AppSettings Load()
    {
        if (!File.Exists(FilePath))
        {
            return new AppSettings();
        }

        AppSettings? settings;
        try
        {
            using var stream = new FileStream(
                FilePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var json = reader.ReadToEnd();
            settings = JsonSerializer.Deserialize<AppSettings>(json, SerializerOptions);
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new AppSettings();
        }

        if (settings is null)
        {
            return new AppSettings();
        }

        settings.Monitors ??= [];
        settings.Capabilities ??= [];
        foreach (var monitor in settings.Monitors.Values)
        {
            monitor.Inputs ??= [];
        }

        foreach (var capabilities in settings.Capabilities.Values)
        {
            capabilities.InputSources ??= [];
        }

        return settings;
    }

    /// <summary>
    /// Atomically reloads the latest file, applies <paramref name="update"/> and saves it,
    /// serialized across threads and processes.
    /// </summary>
    public AppSettings Update(Func<AppSettings, AppSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        using var mutex = new Mutex(false, SettingsMutexName);
        var acquired = false;
        try
        {
            acquired = WaitForMutex(mutex);
            var updated = update(Load());
            SaveCore(updated);
            return updated;
        }
        finally
        {
            if (acquired)
            {
                mutex.ReleaseMutex();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        using var mutex = new Mutex(false, SettingsMutexName);
        var acquired = false;
        try
        {
            acquired = WaitForMutex(mutex);
            SaveCore(settings);
        }
        finally
        {
            if (acquired)
            {
                mutex.ReleaseMutex();
            }
        }
    }

    private static bool WaitForMutex(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne();
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    private void SaveCore(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, SerializerOptions);
        var tempPath = $"{FilePath}.{Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture)}.tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, FilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // Best-effort cleanup of the temp file.
                }
                catch (UnauthorizedAccessException)
                {
                    // Best-effort cleanup of the temp file.
                }
            }
        }
    }
}
