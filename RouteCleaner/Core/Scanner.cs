using System;
using System.Collections.Generic;
using System.IO;

namespace RouteCleaner.Core;

/// <summary>
/// Enumerates clean-target folders (non-recursively) for files that pass both the
/// extension and filename gates of their format. Never throws; problems become warnings.
/// </summary>
public sealed class Scanner
{
    /// <summary>
    /// Scans each target folder top-level only.
    /// With <paramref name="includeDisabled"/> false, targets whose format is toggled off
    /// or that were discovered via legacy simPaths are skipped. Missing folders are skipped
    /// silently; folders that error produce a warning. Reparse-point folders are noted in a
    /// warning but still scanned (the Downloader may legitimately write through links).
    /// </summary>
    public ScanReport Scan(IEnumerable<CleanTarget> targets, bool includeDisabled)
    {
        var scannedTargets = new List<CleanTarget>();
        var files = new List<ScannedFile>();
        var warnings = new List<string>();

        foreach (var target in targets ?? Array.Empty<CleanTarget>())
        {
            if (target is null)
                continue;
            if (!includeDisabled && (!target.FormatEnabled || target.IsLegacySimRoot))
                continue;
            // Defensive: unmapped formats have no filename gate, and NeverClean formats write
            // fixed/shared files (some hold the user's saved company routes) — never scanned.
            if (target.Format.NameKind is FilenameKind.Unknown or FilenameKind.NeverClean ||
                string.IsNullOrEmpty(target.Format.Extension))
                continue;

            try
            {
                if (!Directory.Exists(target.Folder))
                    continue; // Skip silently per contract.

                if ((File.GetAttributes(target.Folder) & FileAttributes.ReparsePoint) != 0)
                {
                    warnings.Add(
                        $"Folder '{target.Folder}' is a symlink/junction; scanning it anyway.");
                }

                scannedTargets.Add(target);
                foreach (var path in Directory.EnumerateFiles(target.Folder))
                {
                    var fileName = Path.GetFileName(path);
                    var routeToken = FormatCatalog.ExtractRouteToken(target.Format, fileName);
                    if (routeToken is null)
                        continue; // Failed the name gate: not ours to touch.

                    try
                    {
                        var info = new FileInfo(path);
                        files.Add(new ScannedFile(
                            target, path, fileName, info.LastWriteTimeUtc, info.Length, routeToken));
                    }
                    catch (Exception ex)
                    {
                        warnings.Add($"Could not read file info for '{path}': {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"Could not scan folder '{target.Folder}': {ex.Message}");
            }
        }

        return new ScanReport(scannedTargets, files, warnings);
    }
}
