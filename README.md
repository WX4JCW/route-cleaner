# Route Cleaner

A small Windows app that removes stale [SimBrief](https://www.simbrief.com) generated flight plans and weather data from your flight simulator's export folders.

Every SimBrief flight you download can scatter a dozen-plus files across your sim install — PMDG `.rte`/`.wx` pairs, iFly `.route` files, MSFS `.pln` plans, and more, duplicated into Community package folders and WASM work directories. Nobody cleans them up. Route Cleaner does.

## How it works

Route Cleaner reads the **SimBrief Downloader's own settings file** (`%APPDATA%\SimBrief Downloader\Settings`), so it always cleans exactly the folders your Downloader is configured to write to — zero folder setup, and it automatically follows any changes you make in the Downloader.

- **Manual purge**: Scan → review the results grouped by flight → check/uncheck → Delete Selected.
- **Auto purge**: set your threshold, click **Purge Now**, done.
- **Staleness policy**: files older than N days (default 7), or "Everything" for a complete clean.
- Optionally include folders from disabled formats and legacy sim installs (e.g. an old MSFS 2020 root still full of `_MFS_` plans).

## Safety

Deleting files is the whole job, so the guardrails are strict:

- Files go to the **Recycle Bin**, never permanently deleted.
- A file is only eligible if it matches both a known SimBrief extension **and** a strict SimBrief filename pattern (`KLAXKORD.rte`, `KLAXKORD_M24_19Jul26.pln`, …). Hand-made files never match.
- All 69 SimBrief Downloader export formats are mapped; formats that write **fixed or shared filenames** (e.g. FlightFactor `corte.in`, ProSim `companyroutes.xml`, Zibo `b738x.xml` — some hold your saved company routes) are hard-excluded and can never be cleaned.
- Files are re-verified immediately before deletion — if SimBrief overwrote a file after your scan, it's skipped, not deleted.
- If the Downloader settings file is missing or unreadable, the app cleans nothing.

## Building

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows.

```
dotnet publish RouteCleaner/RouteCleaner.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The result is a single portable `RouteCleaner.exe` — no installer, no runtime to install.

## Disclaimer

Not affiliated with SimBrief or Navigraph. Deleted files land in the Recycle Bin, but review your selection before purging — you fly the airplane, you fly the cleanup.
