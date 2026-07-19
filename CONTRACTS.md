# Route Cleaner — internal API contracts

All engine code lives in `RouteCleaner/Core/`, namespace `RouteCleaner.Core`.
Shared models are already defined in `Core/Models.cs` — do not modify that file; code against it.
Target framework: net8.0-windows, WinForms project. Engine classes must have NO WinForms/UI dependencies.

## FormatCatalog (Core/FormatCatalog.cs)

```csharp
public static class FormatCatalog
{
    // Every format code that can appear in the Downloader Settings "folderData" object.
    // All 69 codes are mapped from docs/format-map.md (live Downloader-log confirmed).
    public static IReadOnlyDictionary<string, FormatInfo> Formats { get; }

    // Filename gate. Each FormatInfo carries an authoritative NamePattern regex with a
    // (?<route>) capture; FilenameKind is only the coarse family classification. Families:
    //   RoutePair:   ^(?<route>[A-Z0-9]{6,8})\.(?i:ext)$                 KLAXKORD.rte
    //   Numbered:    ^(?<route>[A-Z0-9]{6,8})\d{2}\.(?i:ext)$            KLAXKORD01.flp
    //                (psx variant adds a trailing underscore: KLAXKORD01_.route;
    //                 ftr uses the double extension .nz2k.fpl)
    //   Dashed:      ^(?<route>[A-Z0-9]{3,4}-[A-Z0-9]{3,4})\.(?i:ext)$   KLAX-KORD.gfp
    //                (token normalized to ORIGDEST — the dash is removed)
    //   TaggedDated: ^(?<route>[A-Z0-9]{6,8})_[A-Z0-9]{2,4}(?:_NoProc)?_\d{2}[A-Za-z]{3}\d{2}\.(?i:ext)$
    //                KLAXKORD_M24_19Jul26.pln, KLAXKORD_MFS_NoProc_19Jul26.pln
    //   Custom:      format-specific regex (fsl CALLSIGN_ORIGDEST.txt, mda ORIGDEST_ACARS.txt)
    //   NeverClean:  ALWAYS returns null — fixed/shared filenames (a3e Flightplan.pdf,
    //                ffa corte.in, jhe Corte.xml, psm companyroutes.xml, pgt fpl.pln,
    //                xvd/xvp Default.fpl, zbo b738x.xml; ffa/jhe/psm accumulate the user's
    //                saved company routes — deleting them loses data) plus the two
    //                unix-timestamp-named formats (xml, vms) whose names are too weak to
    //                gate deletions on.
    //   Unknown:     always returns null (kept for safety; no catalog entry uses it now).
    // Extensions match case-insensitively (.FLTPLAN/.FPL/.RTE included); route tokens are
    // uppercase alnum. A FormatInfo with NamePattern == null (e.g. the synthetic legacy-sim
    // format) falls back to the generic RoutePair/TaggedDated gate for its kind.
    // Returns null if the name does not match (file must be skipped).
    public static string? ExtractRouteToken(FormatInfo format, string fileName);
}
```

`FormatInfo` gained an optional fifth positional parameter `string? NamePattern = null` and
`FilenameKind` gained `Numbered`, `Dashed`, `Custom`, `NeverClean` (appended after `Unknown`;
existing members and 4-argument `FormatInfo` construction are unchanged).
The seven live-machine-confirmed mappings behave as before: `m24`/`mfs` → .pln TaggedDated,
`pmr` → .rte RoutePair, `pmw` → .wx RoutePair, `ifa` → .route RoutePair, `ifw` → .wx RoutePair,
`pdf` → .pdf TaggedDated (tag PDF). The TaggedDated gate accepts any tag because mfs/m24
commonly share one folder.
`SimbriefSettingsReader` skips NeverClean formats' folders with an explanatory warning (no
CleanTarget is created), and `Scanner` defensively skips NeverClean targets as well.

## SimbriefSettingsReader (Core/SimbriefSettingsReader.cs)

```csharp
public sealed class SimbriefSettingsReader
{
    public static string DefaultSettingsPath { get; } // %APPDATA%\SimBrief Downloader\Settings

    // Never throws. Missing/corrupt file => empty Targets + warning entries.
    // - folderData: each format code with one or more non-empty folder strings becomes one
    //   CleanTarget per folder (FormatEnabled from its "enabled" flag). Unknown codes with
    //   configured folders => warning, no target.
    // - simPaths: entries that are non-false strings (e.g. "MSFS") become CleanTargets with
    //   IsLegacySimRoot=true, using the mfs/m24-style .pln TaggedDated format (any tag).
    //   Skip the "Documents" entry.
    // - Deduplicate identical (folder, extension) pairs case-insensitively.
    public SettingsReadResult Read(string settingsPath);
}
```

## Scanner (Core/Scanner.cs)

```csharp
public sealed class Scanner
{
    // Enumerates each target folder NON-recursively for files matching the format's
    // extension AND name pattern (via FormatCatalog.ExtractRouteToken).
    // - includeDisabled=false: skip targets where FormatEnabled==false or IsLegacySimRoot==true.
    // - Folders that don't exist: skip silently. Folders that error: warning entry.
    // - Do not follow directory symlinks/junctions (folder paths are used as given; if the
    //   target folder itself is a reparse point, note it in a warning but still scan it —
    //   the Downloader may legitimately write through links).
    // - Never throws.
    public ScanReport Scan(IEnumerable<CleanTarget> targets, bool includeDisabled);
}
```

## Classifier (Core/Classifier.cs)

```csharp
public static class Classifier
{
    // Stale = ModifiedUtc older than (nowUtc - MaxAgeDays). MaxAgeDays null => always stale.
    public static bool IsStale(ScannedFile file, PurgePolicy policy, DateTime nowUtc);

    // Group by RouteToken (case-insensitive). Within a token, files whose ModifiedUtc differ
    // by more than 48h are split into separate FlightGroups (same route flown on different
    // days = different flights). Groups ordered newest first; files within a group by path.
    public static IReadOnlyList<FlightGroup> GroupByFlight(IEnumerable<ScannedFile> files);
}
```

## Purger (Core/Purger.cs)

```csharp
public sealed class Purger
{
    // Sends each file to the Windows Recycle Bin (Microsoft.VisualBasic.FileIO.FileSystem
    // .DeleteFile with RecycleOption.SendToRecycleBin, UIOption.OnlyErrorDialogs suppressed —
    // use ShowNoUI equivalent; no shell dialogs ever). Continues past failures. Never throws.
    public PurgeOutcome Recycle(IEnumerable<ScannedFile> files);
}
```

## AppConfig (Core/AppConfig.cs)

```csharp
public sealed class AppConfig
{
    public int? MaxAgeDays { get; set; }          // null = "everything"
    public bool IncludeDisabledAndLegacy { get; set; }
    public bool LastModeWasAuto { get; set; }

    public static AppConfig Load();               // %APPDATA%\RouteCleaner\config.json; defaults: 7, false, false
    public void Save();                           // never throws; best-effort
}
```

## UI (RouteCleaner/MainForm.cs + Program.cs) — wave 2

Single window, two tabs or a mode toggle:
- Manual: [Scan] -> TreeView/ListView grouped by FlightGroup (checkbox per group and per file,
  pre-checked when stale under current policy) -> [Delete Selected] -> summary + warnings panel.
- Auto: threshold control (numeric days + "Everything" radio) -> [Purge Now] -> confirmation
  dialog (always when policy is Everything; otherwise only if the newest flight would be deleted)
  -> one-line summary.
Options row shared: days up/down, Everything radio, "Include disabled/legacy locations" checkbox.
Persist via AppConfig on change. Status strip shows counts (files found / stale / kept).
No blocking UI: scan and purge run on a background task; controls disabled while running.
