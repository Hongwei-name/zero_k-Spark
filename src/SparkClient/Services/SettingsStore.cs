using System.IO;
using System.Text.Json;
using SparkClient.Models;

namespace SparkClient.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public string AppDataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZeroKSpark", "Client");
    public string SettingsPath => Path.Combine(AppDataDirectory, "settings.json");
    public string LogPath => Path.Combine(AppDataDirectory, "automation.log");
    public string BrowserDataDirectory => Path.Combine(AppDataDirectory, "webview2-profile");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return new AppSettings();
            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty(nameof(AppSettings.SettingsVersion), out _))
                settings.OnlyNeedsRenewal = true;
            settings.SettingsVersion = 2;
            settings.Targets = settings.Targets
                .Where(t => !string.IsNullOrWhiteSpace(t.Name))
                .GroupBy(t => t.Name.Trim(), StringComparer.Ordinal)
                .Select(g => g.First())
                .ToList();
            settings.MaxMessagesPerRun = Math.Clamp(settings.MaxMessagesPerRun, 1, 50);
            settings.MinDelayMilliseconds = Math.Clamp(settings.MinDelayMilliseconds, 500, 60000);
            settings.MaxDelayMilliseconds = Math.Clamp(settings.MaxDelayMilliseconds, settings.MinDelayMilliseconds, 120000);
            return settings;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(AppDataDirectory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
