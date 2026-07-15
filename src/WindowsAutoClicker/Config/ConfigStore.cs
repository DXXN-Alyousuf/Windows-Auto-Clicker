using System.Text.Json;
using System.Text.Json.Serialization;
using WindowsAutoClicker.Models;

namespace WindowsAutoClicker.Config;

internal static class ConfigStore
{
    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "WindowsAutoClicker", "config.json");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Never throws: returns a fresh, empty AppConfig if the file is missing or corrupt.</summary>
    public static AppConfig Load()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return new AppConfig();
            string json = File.ReadAllText(ConfigPath);
            return JsonSerializer.Deserialize<AppConfig>(json, Options) ?? new AppConfig();
        }
        catch
        {
            return new AppConfig();
        }
    }

    /// <summary>Best-effort save: swallows failures (e.g. locked or unwritable AppData) rather
    /// than crashing the app on exit.</summary>
    public static void Save(AppConfig config)
    {
        try
        {
            string? dir = Path.GetDirectoryName(ConfigPath);
            if (dir != null) Directory.CreateDirectory(dir);
            string json = JsonSerializer.Serialize(config, Options);
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // Best-effort persistence; a failed save should never crash the app.
        }
    }
}
