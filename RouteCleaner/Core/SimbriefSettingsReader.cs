using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace RouteCleaner.Core;

/// <summary>
/// Reads the SimBrief Downloader "Settings" JSON file and turns it into the list of
/// folders Route Cleaner is allowed to clean. Never throws; every problem becomes a
/// warning entry instead.
/// </summary>
public sealed class SimbriefSettingsReader
{
    /// <summary>Synthetic format for old sim roots discovered via "simPaths": .pln, any tag.</summary>
    private static readonly FormatInfo LegacySimPlanFormat =
        new("sim", "Legacy sim flight plan (.pln)", ".pln", FilenameKind.TaggedDated);

    /// <summary>%APPDATA%\SimBrief Downloader\Settings</summary>
    public static string DefaultSettingsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SimBrief Downloader",
        "Settings");

    /// <summary>
    /// Reads and parses the Settings file. A missing or corrupt file yields empty
    /// Targets plus warning entries; this method never throws.
    /// </summary>
    public SettingsReadResult Read(string settingsPath)
    {
        var targets = new List<CleanTarget>();
        var warnings = new List<string>();
        // Dedup key: "folder|extension", case-insensitive, trailing separators ignored.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (string.IsNullOrWhiteSpace(settingsPath) || !File.Exists(settingsPath))
            {
                warnings.Add($"SimBrief Downloader settings file not found: {settingsPath}");
                return new SettingsReadResult(targets, warnings);
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                warnings.Add("Settings file is not a JSON object; no folders read.");
                return new SettingsReadResult(targets, warnings);
            }

            ReadFolderData(root, targets, warnings, seen);
            ReadSimPaths(root, targets, warnings, seen);
        }
        catch (Exception ex)
        {
            warnings.Add($"Could not read SimBrief Downloader settings ({settingsPath}): {ex.Message}");
        }

        return new SettingsReadResult(targets, warnings);
    }

    private static void ReadFolderData(
        JsonElement root, List<CleanTarget> targets, List<string> warnings, HashSet<string> seen)
    {
        if (!root.TryGetProperty("folderData", out var folderData) ||
            folderData.ValueKind != JsonValueKind.Object)
        {
            warnings.Add("Settings file has no usable \"folderData\" section.");
            return;
        }

        foreach (var formatProp in folderData.EnumerateObject())
        {
            if (formatProp.Value.ValueKind != JsonValueKind.Object)
                continue;

            var enabled = true;
            var folders = new List<string>();
            foreach (var entry in formatProp.Value.EnumerateObject())
            {
                if (string.Equals(entry.Name, "enabled", StringComparison.OrdinalIgnoreCase))
                {
                    if (entry.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                        enabled = entry.Value.GetBoolean();
                }
                else if (entry.Value.ValueKind == JsonValueKind.String)
                {
                    // Folder slots use numeric string keys: "0", "1", ...
                    var folder = entry.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(folder))
                        folders.Add(folder.Trim());
                }
            }

            if (folders.Count == 0)
                continue;

            if (!FormatCatalog.Formats.TryGetValue(formatProp.Name, out var format) ||
                format.NameKind == FilenameKind.Unknown)
            {
                warnings.Add(
                    $"Format code '{formatProp.Name}' has configured folders but is not safely mapped; skipping it.");
                continue;
            }

            if (format.NameKind == FilenameKind.NeverClean)
            {
                // Fixed/shared filenames (corte.in, companyroutes.xml, ...) — some accumulate
                // the user's saved company routes. Never a clean target.
                warnings.Add(
                    $"Format '{formatProp.Name}' ({format.DisplayName}) writes a fixed/shared file that is never cleaned; skipping its folders.");
                continue;
            }

            foreach (var folder in folders)
            {
                if (seen.Add(DedupKey(folder, format.Extension)))
                    targets.Add(new CleanTarget(format, folder, enabled, IsLegacySimRoot: false));
            }
        }
    }

    private static void ReadSimPaths(
        JsonElement root, List<CleanTarget> targets, List<string> warnings, HashSet<string> seen)
    {
        if (!root.TryGetProperty("simPaths", out var simPaths) ||
            simPaths.ValueKind != JsonValueKind.Object)
        {
            return; // Optional section; nothing to warn about.
        }

        foreach (var simProp in simPaths.EnumerateObject())
        {
            if (string.Equals(simProp.Name, "Documents", StringComparison.OrdinalIgnoreCase))
                continue; // The user's documents root is never a clean target.
            if (simProp.Value.ValueKind != JsonValueKind.String)
                continue; // "false" means the sim is not installed.

            var folder = simProp.Value.GetString();
            if (string.IsNullOrWhiteSpace(folder))
                continue;

            folder = folder.Trim();
            if (seen.Add(DedupKey(folder, LegacySimPlanFormat.Extension)))
                targets.Add(new CleanTarget(LegacySimPlanFormat, folder, FormatEnabled: true, IsLegacySimRoot: true));
        }
    }

    private static string DedupKey(string folder, string extension)
        => $"{folder.TrimEnd('\\', '/')}|{extension}";
}
