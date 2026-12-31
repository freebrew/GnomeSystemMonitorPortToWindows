using System;
using System.IO;
using System.Text.Json;
using SystemMonitor.Models;

namespace SystemMonitor.Services;

internal sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsPath;

    public SettingsService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SystemMonitor",
            "settings.json"))
    {
    }

    public SettingsService(string settingsPath) => _settingsPath = settingsPath;

    /// <summary>Returns the saved settings, or defaults when there are none or they cannot be read.</summary>
    public AppSettings Load()
    {
        var settings = new AppSettings();
        try
        {
            if (File.Exists(_settingsPath))
            {
                settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_settingsPath)) ?? settings;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Error("Could not load settings", ex);
        }

        settings.UpdateInterval = Math.Clamp(
            settings.UpdateInterval,
            AppSettings.MinUpdateInterval,
            AppSettings.MaxUpdateInterval);
        return settings;
    }

    public bool Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);

            // Write then rename, so a crash cannot leave a half-written file.
            var temporaryPath = _settingsPath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, _settingsPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save settings", ex);
            return false;
        }
    }
}
