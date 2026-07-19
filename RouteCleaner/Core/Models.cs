using System;
using System.Collections.Generic;

namespace RouteCleaner.Core;

/// <summary>How filenames for a format are shaped, used to gate what the scanner may touch.</summary>
public enum FilenameKind
{
    /// <summary>ORIGDEST.ext — e.g. KLAXKORD.rte, KLAXKORD.wx, KLAXKORD.route</summary>
    RoutePair,
    /// <summary>ORIGDEST_TAG_ddMMMyy.ext — e.g. KLAXKORD_M24_19Jul26.pln, KSJCKDFW_MFS_01Jun26.pln</summary>
    TaggedDated,
    /// <summary>Format code exists in the Settings schema but we cannot safely map it; never scanned.</summary>
    Unknown,
    /// <summary>ORIGDESTNN.ext — SimBrief route counter, e.g. KLAXKORD01.flp (psx adds a trailing underscore).</summary>
    Numbered,
    /// <summary>ORIG-DEST.ext — e.g. KLAX-KORD.gfp. Route token is normalized to ORIGDEST.</summary>
    Dashed,
    /// <summary>Format-specific shape gated only by its NamePattern — e.g. fsl CALLSIGN_ORIGDEST.txt.</summary>
    Custom,
    /// <summary>
    /// Mapped, but its files must NEVER be cleaned: fixed/shared filenames (some are append
    /// targets holding the user's saved company routes — deleting them loses data) or names
    /// too weak to gate safely. ExtractRouteToken always returns null for these.
    /// </summary>
    NeverClean,
}

/// <summary>One SimBrief Downloader export format.</summary>
public sealed record FormatInfo(
    string Code,           // e.g. "pmr" — key in Settings "folderData"
    string DisplayName,    // e.g. "PMDG Flight Plan (.rte)"
    string Extension,      // e.g. ".rte" (lowercase, with dot); empty for Unknown
    FilenameKind NameKind,
    string? NamePattern = null); // authoritative filename regex with a (?<route>) capture;
                                 // null => generic gate derived from NameKind (RoutePair/TaggedDated only)

/// <summary>A folder the app may clean, tied to the format that writes into it.</summary>
public sealed record CleanTarget(
    FormatInfo Format,
    string Folder,
    bool FormatEnabled,    // false = format toggled off in Downloader but folder remembered
    bool IsLegacySimRoot); // true = discovered via simPaths (old sim roots), not folderData

/// <summary>Result of reading the SimBrief Downloader Settings file.</summary>
public sealed record SettingsReadResult(
    IReadOnlyList<CleanTarget> Targets,
    IReadOnlyList<string> Warnings);   // unknown codes, unparseable sections, missing file, etc.

/// <summary>A file found by the scanner that passed the extension + name-pattern gates.</summary>
public sealed record ScannedFile(
    CleanTarget Target,
    string FullPath,
    string FileName,
    DateTime ModifiedUtc,
    long SizeBytes,
    string RouteToken);    // "KLAXKORD" — extracted from the filename

/// <summary>All files for one flight/route, grouped for display.</summary>
public sealed record FlightGroup(
    string RouteToken,
    DateTime NewestModifiedUtc,
    IReadOnlyList<ScannedFile> Files);

/// <summary>Staleness policy. MaxAgeDays == null means "everything" (complete clean).</summary>
public sealed record PurgePolicy(int? MaxAgeDays);

/// <summary>Scan output: what was found plus anything that went wrong.</summary>
public sealed record ScanReport(
    IReadOnlyList<CleanTarget> ScannedTargets,
    IReadOnlyList<ScannedFile> Files,
    IReadOnlyList<string> Warnings);   // unreadable folders, skipped symlinks, etc.

/// <summary>Purge output. Failures never abort the run.</summary>
public sealed record PurgeOutcome(
    IReadOnlyList<ScannedFile> Recycled,
    IReadOnlyList<PurgeFailure> Failures);

public sealed record PurgeFailure(ScannedFile File, string Error);
