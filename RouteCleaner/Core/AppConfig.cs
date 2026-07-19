using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RouteCleaner.Core;

/// <summary>
/// Route Cleaner's own persisted settings, stored at %APPDATA%\RouteCleaner\config.json.
/// Load and Save never throw; a missing or corrupt file yields the defaults (7, false, false).
/// </summary>
public sealed class AppConfig
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never, // MaxAgeDays null ("everything") must round-trip.
    };

    private static string ConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RouteCleaner",
        "config.json");

    /// <summary>Staleness threshold in days; null = "everything".</summary>
    public int? MaxAgeDays { get; set; } = 7;

    public bool IncludeDisabledAndLegacy { get; set; }

    public bool LastModeWasAuto { get; set; }

    /// <summary>Loads the config, falling back to defaults on any problem. Never throws.</summary>
    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var loaded = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(ConfigPath), SerializerOptions);
                if (loaded is not null)
                    return loaded;
            }
        }
        catch
        {
            // Corrupt or unreadable config: fall through to defaults.
        }
        return new AppConfig();
    }

    /// <summary>Best-effort save. Never throws.</summary>
    public void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, SerializerOptions));
        }
        catch
        {
            // Best-effort per contract.
        }
    }
}
