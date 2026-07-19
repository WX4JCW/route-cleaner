using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace RouteCleaner.Core;

/// <summary>
/// Catalog of every SimBrief Downloader export format code that can appear in the
/// Settings "folderData" object, plus the filename gates that decide whether a file
/// may be scanned/deleted at all.
///
/// Source of truth: docs/format-map.md — the SimBrief server's own per-format download
/// records captured from the live machine's Downloader log (all 69 codes confirmed).
/// Each format carries an authoritative NamePattern regex (route token in the
/// (?&lt;route&gt;) capture); FilenameKind is only the coarse family classification.
/// Extensions always match case-insensitively; route tokens must be uppercase alnum.
/// </summary>
public static class FormatCatalog
{
    // ---- filename-pattern builders (route token = (?<route>...); extension case-insensitive) ----

    /// <summary>Case-insensitive literal extension, e.g. ".nz2k.fpl" => \.(?i:nz2k\.fpl)</summary>
    private static string Ext(string extension) => $@"\.(?i:{Regex.Escape(extension.TrimStart('.'))})";

    /// <summary>ORIGDEST.ext — e.g. KLAXKORD.rte</summary>
    private static string RoutePairName(string ext) => $@"^(?<route>[A-Z0-9]{{6,8}}){Ext(ext)}$";

    /// <summary>ORIGDESTNN.ext — SimBrief route counter, e.g. KLAXKORD01.flp</summary>
    private static string NumberedName(string ext) => $@"^(?<route>[A-Z0-9]{{6,8}})\d{{2}}{Ext(ext)}$";

    /// <summary>ORIGDESTNN_.ext — psx's trailing-underscore variant, e.g. KLAXKORD01_.route</summary>
    private static string NumberedUnderscoreName(string ext) => $@"^(?<route>[A-Z0-9]{{6,8}})\d{{2}}_{Ext(ext)}$";

    /// <summary>ORIG-DEST.ext — e.g. KLAX-KORD.gfp (token normalized to ORIGDEST on extraction)</summary>
    private static string DashedName(string ext) => $@"^(?<route>[A-Z0-9]{{3,4}}-[A-Z0-9]{{3,4}}){Ext(ext)}$";

    /// <summary>
    /// ORIGDEST_TAG_ddMMMyy.ext — e.g. KLAXKORD_M24_19Jul26.pln. Accepts any 2-4 char tag
    /// (mfs/m24 often share one folder, so the gate must accept every sim's tag) plus the
    /// "_NoProc" suffix written by the No-SID/STAR variants (mfn/fsn).
    /// </summary>
    private static string TaggedDatedName(string ext) =>
        $@"^(?<route>[A-Z0-9]{{6,8}})_[A-Z0-9]{{2,4}}(?:_NoProc)?_\d{{2}}[A-Za-z]{{3}}\d{{2}}{Ext(ext)}$";

    // One line per code, straight from docs/format-map.md (all rows confirmed from the live
    // Downloader log). NeverClean rows have no pattern: their files are fixed/shared names
    // (ffa/jhe/psm accumulate the user's saved company routes — deleting them loses data)
    // or, for xml/vms, unix-timestamp names whose signature is too weak to gate safely.
    //  code    display name                                         ext          kind                       filename gate
    private static readonly FormatInfo[] Table =
    {
        // ---- confirmed on the live machine AND in the log (do not change behavior) ----
        new("m24", "Microsoft Flight Simulator 2024 (.pln)",         ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag M24
        new("mfs", "Microsoft Flight Simulator 2020 (.pln)",         ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag MFS
        new("pmr", "PMDG Flight Plan (.rte)",                        ".rte",      FilenameKind.RoutePair,    RoutePairName(".rte")),
        new("pmw", "PMDG Weather (.wx)",                             ".wx",       FilenameKind.RoutePair,    RoutePairName(".wx")),
        new("ifa", "iFly Flight Plan (.route)",                      ".route",    FilenameKind.RoutePair,    RoutePairName(".route")),
        new("ifw", "iFly Weather (.wx)",                             ".wx",       FilenameKind.RoutePair,    RoutePairName(".wx")),
        new("pdf", "SimBrief OFP (.pdf)",                            ".pdf",      FilenameKind.TaggedDated,  TaggedDatedName(".pdf")),   // tag PDF
        // ---- confirmed from the live Downloader log (docs/format-map.md) ----
        new("abx", "Aerosoft Airbus (.flp)",                         ".flp",      FilenameKind.Numbered,     NumberedName(".flp")),
        new("crx", "Aerosoft CRJ (.flp)",                            ".flp",      FilenameKind.RoutePair,    RoutePairName(".flp")),
        new("cra", "Aerosoft CRJ Airways (.flp)",                    ".flp",      FilenameKind.RoutePair,    RoutePairName(".flp")),
        new("psx", "Aerowinx PSX 747 (.route)",                      ".route",    FilenameKind.Numbered,     NumberedUnderscoreName(".route")), // ORIGDEST01_.route
        new("efb", "AivlaSoft EFB (.efbr)",                          ".efbr",     FilenameKind.Numbered,     NumberedName(".efbr")),
        new("ef2", "AivlaSoft EFB v2 (.efbr)",                       ".efbr",     FilenameKind.Numbered,     NumberedName(".efbr")),
        new("bbs", "Black Box Airbus (.pln)",                        ".pln",      FilenameKind.RoutePair,    RoutePairName(".pln")),
        new("csf", "Captain Sim (.pln)",                             ".pln",      FilenameKind.RoutePair,    RoutePairName(".pln")),
        new("ftr", "FeelThere (.nz2k.fpl)",                          ".nz2k.fpl", FilenameKind.Numbered,     NumberedName(".nz2k.fpl")), // double extension
        new("gtn", "Flight1 GTN (.gfp)",                             ".gfp",      FilenameKind.Dashed,       DashedName(".gfp")),
        new("vm5", "FlightFactor 757 V2 (.flp)",                     ".flp",      FilenameKind.RoutePair,    RoutePairName(".flp")),
        new("vmx", "FlightFactor 767/777 (.flp)",                    ".flp",      FilenameKind.Numbered,     NumberedName(".flp")),
        new("fsc", "FS Commander (.pln)",                            ".pln",      FilenameKind.RoutePair,    RoutePairName(".pln")),
        new("fs9", "FS2004 (.pln)",                                  ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag FS9
        new("mfn", "FS2020 No SID/STAR (.pln)",                      ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag MFS_NoProc
        new("fsx", "FSX/P3D (.pln)",                                 ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag FSX
        new("fsn", "FSX/P3D No SID/STAR (.pln)",                     ".pln",      FilenameKind.TaggedDated,  TaggedDatedName(".pln")),   // tag FSX_NoProc
        new("fsl", "FSLabs A320 (.txt)",                             ".txt",      FilenameKind.Custom,       @"^[A-Z0-9]{2,8}_(?<route>[A-Z0-9]{6,8})\.(?i:txt)$"), // CALLSIGN_ORIGDEST.txt
        new("gfs", "GeoFS Flight Plan (.json)",                      ".json",     FilenameKind.Dashed,       DashedName(".json")),
        new("kml", "Google Earth KML (.kml)",                        ".kml",      FilenameKind.RoutePair,    RoutePairName(".kml")),
        new("ify", "iFly 737NG (.fltplan)",                          ".fltplan",  FilenameKind.RoutePair,    RoutePairName(".fltplan")), // app writes .FLTPLAN
        new("i74", "iFly 747 V2 (.route)",                           ".route",    FilenameKind.RoutePair,    RoutePairName(".route")),
        new("inb", "iniBuilds Flightplan (.fpl)",                    ".fpl",      FilenameKind.Numbered,     NumberedName(".fpl")),
        new("ina", "iniBuilds Flightplan A350 (.fpl)",               ".fpl",      FilenameKind.Numbered,     NumberedName(".fpl")),
        new("ivo", "IVAO/IVAP (.fpl)",                               ".fpl",      FilenameKind.RoutePair,    RoutePairName(".fpl")),
        new("ixg", "IXEG 737 Classic (.fpl)",                        ".fpl",      FilenameKind.RoutePair,    RoutePairName(".fpl")),
        new("jar", "JARDesign Airbus (.txt)",                        ".txt",      FilenameKind.RoutePair,    RoutePairName(".txt")),
        new("jfb", "Just Flight 146 (.rte)",                         ".rte",      FilenameKind.Numbered,     NumberedName(".rte")),      // app writes .RTE
        new("jff", "Just Flight F70/F100 (.rte)",                    ".rte",      FilenameKind.RoutePair,    RoutePairName(".rte")),
        new("mdr", "Leonardo MD80 (.mdr)",                           ".mdr",      FilenameKind.RoutePair,    RoutePairName(".mdr")),
        new("mda", "Leonardo MD80 ACARS (.txt)",                     ".txt",      FilenameKind.Custom,       @"^(?<route>[A-Z0-9]{6,8})_ACARS\.(?i:txt)$"), // ORIGDEST_ACARS.txt
        new("lvd", "Level-D 767 (.rte)",                             ".rte",      FilenameKind.Numbered,     NumberedName(".rte")),
        new("mjc", "Majestic Q400 v1.024 (.fpr)",                    ".fpr",      FilenameKind.RoutePair,    RoutePairName(".fpr")),
        new("mjq", "Majestic Q400 v1.025 (.fpr)",                    ".fpr",      FilenameKind.RoutePair,    RoutePairName(".fpr")),
        new("atm", "Microsoft ATR 42/72 (.flp)",                     ".flp",      FilenameKind.RoutePair,    RoutePairName(".flp")),
        new("mvz", "Milviz (.xml)",                                  ".xml",      FilenameKind.RoutePair,    RoutePairName(".xml")),
        new("pmo", "PMDG 747-400X FS2004 (.rt2)",                    ".rt2",      FilenameKind.RoutePair,    RoutePairName(".rt2")),
        new("mga", "Project Magenta (.sbp)",                         ".sbp",      FilenameKind.Dashed,       DashedName(".sbp")),
        new("qty", "QualityWings (.rte)",                            ".rte",      FilenameKind.Numbered,     NumberedName(".rte")),      // app writes .RTE
        new("rmd", "Rotate MD-11 (.txt)",                            ".txt",      FilenameKind.RoutePair,    RoutePairName(".txt")),
        new("sbr", "Sim-Avionics (.sbr)",                            ".sbr",      FilenameKind.Numbered,     NumberedName(".sbr")),
        new("sfp", "Squawkbox (.sfp)",                               ".sfp",      FilenameKind.RoutePair,    RoutePairName(".sfp")),
        new("tdg", "TDS GTNXi (.gfp)",                               ".gfp",      FilenameKind.Dashed,       DashedName(".gfp")),
        new("tfd", "TFDi Design 717 (.xml)",                         ".xml",      FilenameKind.Numbered,     NumberedName(".xml")),
        new("ufc", "UFMC Universal FMC (.ufmc)",                     ".ufmc",     FilenameKind.RoutePair,    RoutePairName(".ufmc")),
        new("vas", "vasFMC (.fmc)",                                  ".fmc",      FilenameKind.Numbered,     NumberedName(".fmc")),
        new("vfp", "vPilot (.vfp)",                                  ".vfp",      FilenameKind.Dashed,       DashedName(".vfp")),
        new("wae", "Wilco Airbus Evo (.rte)",                        ".rte",      FilenameKind.Numbered,     NumberedName(".rte")),
        new("xfm", "X-FMC (.fpl)",                                   ".fpl",      FilenameKind.RoutePair,    RoutePairName(".fpl")),     // app writes .FPL
        new("xp9", "X-Plane 9/10 (.fms)",                            ".fms",      FilenameKind.Numbered,     NumberedName(".fms")),
        new("xpe", "X-Plane 11/12 (.fms)",                           ".fms",      FilenameKind.Numbered,     NumberedName(".fms")),
        new("xpn", "X-Plane 11/12 No SID/STAR (.fms)",               ".fms",      FilenameKind.Numbered,     NumberedName(".fms")),
        // ---- NeverClean: fixed/shared filenames — deleting these can destroy user data ----
        // ffa/jhe/psm are APPEND targets accumulating the user's saved company routes.
        new("a3e", "Aerosoft Airbus EFB (Flightplan.pdf)",           ".pdf",      FilenameKind.NeverClean),  // fixed name Flightplan.pdf
        new("ffa", "FlightFactor A320 (corte.in)",                   ".in",       FilenameKind.NeverClean),  // append target corte.in — user's saved routes
        new("jhe", "JeeHell A320 FMGS (Corte.xml)",                  ".xml",      FilenameKind.NeverClean),  // append target Corte.xml — user's saved routes
        new("psm", "ProSim 737 (companyroutes.xml)",                 ".xml",      FilenameKind.NeverClean),  // append target companyroutes.xml — user's saved routes
        new("pgt", "PMS50 GTN750 (fpl.pln)",                         ".pln",      FilenameKind.NeverClean),  // fixed name fpl.pln
        new("xvd", "IVAO/IVAP Default (Default.fpl)",                ".fpl",      FilenameKind.NeverClean),  // fixed name Default.fpl
        new("xvp", "IVAO/XIVAP (Default.fpl)",                       ".fpl",      FilenameKind.NeverClean),  // fixed name Default.fpl
        new("zbo", "Zibo Mod B737 (b738x.xml)",                      ".xml",      FilenameKind.NeverClean),  // fixed name b738x.xml, overwritten each download
        // ---- NeverClean: unix-timestamp names — signature too weak to gate deletions on ----
        new("xml", "XML Datafile (.xml)",                            ".xml",      FilenameKind.NeverClean),  // ORIGDEST_XML_<unix>.xml; timestamp names are too weak — conservative
        new("vms", "phpVMS ACARS (.xml)",                            ".xml",      FilenameKind.NeverClean),  // VMS_ORIG_DEST_<unix>.xml; timestamp names are too weak — conservative
    };

    /// <summary>Every format code that can appear in the Downloader Settings "folderData" object.</summary>
    public static IReadOnlyDictionary<string, FormatInfo> Formats { get; } = BuildIndex();

    private static IReadOnlyDictionary<string, FormatInfo> BuildIndex()
    {
        var index = new Dictionary<string, FormatInfo>(Table.Length, StringComparer.OrdinalIgnoreCase);
        foreach (var info in Table)
            index[info.Code] = info;
        return index;
    }

    // Compiled regex per pattern string (formats sharing a family+extension share a regex).
    private static readonly ConcurrentDictionary<string, Regex> GateCache = new();

    /// <summary>
    /// Applies the filename gate for <paramref name="format"/> and returns the route token
    /// (e.g. "KLAXKORD"), or null if the name does not match — in which case the file must
    /// be skipped. The format's NamePattern is authoritative; formats built without one
    /// (e.g. the synthetic legacy-sim format) fall back to a generic gate derived from
    /// their FilenameKind. Dashed names (ORIG-DEST) are normalized to ORIGDEST.
    /// Never matches for Unknown formats, and — critically — never for NeverClean formats:
    /// those write fixed/shared files (corte.in, Corte.xml, companyroutes.xml hold the
    /// user's saved company routes) or timestamp names too weak to gate; deleting them
    /// would lose data.
    /// </summary>
    public static string? ExtractRouteToken(FormatInfo format, string fileName)
    {
        if (format is null || string.IsNullOrEmpty(fileName))
            return null;
        if (format.NameKind is FilenameKind.Unknown or FilenameKind.NeverClean)
            return null;

        string? pattern = format.NamePattern;
        if (string.IsNullOrEmpty(pattern))
        {
            if (string.IsNullOrEmpty(format.Extension))
                return null;
            // Generic fallback gates, matching the pre-catalog behavior.
            pattern = format.NameKind switch
            {
                FilenameKind.RoutePair => RoutePairName(format.Extension),
                FilenameKind.TaggedDated => TaggedDatedName(format.Extension),
                _ => null, // other kinds require an explicit NamePattern
            };
            if (pattern is null)
                return null;
        }

        var gate = GateCache.GetOrAdd(pattern, static p =>
            new Regex(p, RegexOptions.Compiled | RegexOptions.CultureInvariant));

        var match = gate.Match(fileName);
        if (!match.Success)
            return null;

        var route = match.Groups["route"];
        var token = route.Success ? route.Value : match.Groups[1].Value;
        // Dashed family: ORIG-DEST -> ORIGDEST so the same route groups across formats.
        return token.Replace("-", string.Empty);
    }
}
