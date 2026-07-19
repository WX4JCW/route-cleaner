# SimBrief Downloader — format code map

Reference table for Route Cleaner. Maps every 3-letter `folderData` key in the SimBrief
Downloader Settings JSON to its addon, written file extension, and filename pattern.

**Primary source:** the SimBrief server's own per-format download records (display name +
actual written filename), captured verbatim in the downloader's log on the live machine
(`%APPDATA%\SimBrief Downloader\console.log`, SimBrief Downloader v1.x, observed 2026-07-19,
two real OFPs: KLAX-KORD and KSJC-KDFW). Because these are the app's real runtime records —
not inference — every code lands in the **confirmed** tier. All seven previously confirmed
entries matched exactly.

Placeholders: `ORIG`/`DEST` = 4-letter ICAO codes; `ddMMMyy` = OFP date (e.g. `19Jul26`);
`NN` = SimBrief route counter, observed as `01`; `<unix>` = unix timestamp; `CALLSIGN` =
flight callsign (e.g. `AAL1009`). Extensions are shown in the exact case the app writes.

**Cleaning caveat:** rows marked *Fixed filename* are single shared files (some are
append/merge targets like `corte.in` or `companyroutes.xml`). They are not per-route
exports and must never be auto-cleaned; they are listed for completeness only.

| code | addon/display name | extension | filename pattern kind | confidence | source |
|------|--------------------|-----------|----------------------|------------|--------|
| pdf | PDF Document (OFP) | .pdf | TaggedDated(PDF): `ORIGDEST_PDF_ddMMMyy.pdf` | confirmed | live log |
| abx | Aerosoft Airbus | .flp | Other: RoutePair+NN `ORIGDESTNN.flp` | confirmed | live log |
| a3e | Aerosoft Airbus EFB | .pdf | Other: Fixed filename `Flightplan.pdf` | confirmed | live log |
| crx | Aerosoft CRJ | .flp | RoutePair: `ORIGDEST.flp` | confirmed | live log |
| cra | Aerosoft CRJ (Airways) | .flp | RoutePair: `ORIGDEST.flp` | confirmed | live log |
| psx | Aerowinx PSX 747 | .route | Other: RoutePair+NN+underscore `ORIGDESTNN_.route` | confirmed | live log |
| efb | AivlaSoft EFB | .efbr | Other: RoutePair+NN `ORIGDESTNN.efbr` | confirmed | live log |
| ef2 | AivlaSoft EFB v2 | .efbr | Other: RoutePair+NN `ORIGDESTNN.efbr` | confirmed | live log |
| bbs | Black Box Airbus | .pln | RoutePair: `ORIGDEST.pln` | confirmed | live log |
| csf | Captain Sim (PLN) | .pln | RoutePair: `ORIGDEST.pln` | confirmed | live log |
| ftr | FeelThere | .nz2k.fpl | Other: RoutePair+NN, double extension `ORIGDESTNN.nz2k.fpl` | confirmed | live log |
| gtn | Flight1 GTN | .gfp | Other: RoutePair dashed `ORIG-DEST.gfp` | confirmed | live log |
| vm5 | FlightFactor 757 V2 | .flp | RoutePair: `ORIGDEST.flp` | confirmed | live log |
| vmx | FlightFactor 767-777 | .flp | Other: RoutePair+NN `ORIGDESTNN.flp` | confirmed | live log |
| ffa | FlightFactor A320 | .in | Other: Fixed filename `corte.in` (append target — do not clean) | confirmed | live log |
| fsc | FS Commander | .pln | RoutePair: `ORIGDEST.pln` | confirmed | live log |
| fs9 | FS2004 | .pln | TaggedDated(FS9): `ORIGDEST_FS9_ddMMMyy.pln` | confirmed | live log |
| mfs | FS2020 (MSFS 2020) | .pln | TaggedDated(MFS): `ORIGDEST_MFS_ddMMMyy.pln` | confirmed | live machine + log |
| mfn | FS2020 (No SID/STAR) | .pln | TaggedDated(MFS_NoProc): `ORIGDEST_MFS_NoProc_ddMMMyy.pln` | confirmed | live log |
| m24 | FS2024 (MSFS 2024) | .pln | TaggedDated(M24): `ORIGDEST_M24_ddMMMyy.pln` | confirmed | live machine + log |
| fsx | FSX/P3D | .pln | TaggedDated(FSX): `ORIGDEST_FSX_ddMMMyy.pln` | confirmed | live log |
| fsn | FSX/P3D (No SID/STAR) | .pln | TaggedDated(FSX_NoProc): `ORIGDEST_FSX_NoProc_ddMMMyy.pln` | confirmed | live log |
| fsl | FSLabs A320 | .txt | Other: `CALLSIGN_ORIGDEST.txt` (e.g. `AAL1009_KLAXKORD.txt`) | confirmed | live log |
| gfs | GeoFS Flight Plan | .json | Other: RoutePair dashed `ORIG-DEST.json` | confirmed | live log |
| kml | Google Earth KML | .kml | RoutePair: `ORIGDEST.kml` | confirmed | live log |
| ify | iFly 737NG | .FLTPLAN | RoutePair: `ORIGDEST.FLTPLAN` | confirmed | live log |
| i74 | iFly 747 V2 | .route | RoutePair: `ORIGDEST.route` | confirmed | live log |
| ifa | iFly Jets Advanced Series (737 MAX) | .route | RoutePair: `ORIGDEST.route` | confirmed | live machine + log |
| ifw | iFly Jets Wind Uplink | .wx | RoutePair: `ORIGDEST.wx` | confirmed | live machine + log |
| inb | iniBuilds Flightplan | .fpl | Other: RoutePair+NN `ORIGDESTNN.fpl` | confirmed | live log |
| ina | iniBuilds Flightplan (A350) | .fpl | Other: RoutePair+NN `ORIGDESTNN.fpl` | confirmed | live log |
| ivo | IVAO/IVAP | .fpl | RoutePair: `ORIGDEST.fpl` | confirmed | live log |
| xvd | IVAO/IVAP (Default.fpl) | .fpl | Other: Fixed filename `Default.fpl` (do not clean) | confirmed | live log |
| xvp | IVAO/XIVAP | .fpl | Other: Fixed filename `Default.fpl` (do not clean) | confirmed | live log |
| ixg | IXEG 737 Classic | .fpl | RoutePair: `ORIGDEST.fpl` | confirmed | live log |
| jar | JARDesign Airbus | .txt | RoutePair: `ORIGDEST.txt` | confirmed | live log |
| jhe | JeeHell A320 FMGS | .xml | Other: Fixed filename `Corte.xml` (append target — do not clean) | confirmed | live log |
| jfb | Just Flight 146 | .RTE | Other: RoutePair+NN `ORIGDESTNN.RTE` | confirmed | live log |
| jff | Just Flight F70/F100 | .rte | RoutePair: `ORIGDEST.rte` | confirmed | live log |
| mdr | Leonardo MD80 | .mdr | RoutePair: `ORIGDEST.mdr` | confirmed | live log |
| mda | Leonardo MD80 (ACARS) | .txt | Other: `ORIGDEST_ACARS.txt` | confirmed | live log |
| lvd | Level-D 767 | .rte | Other: RoutePair+NN `ORIGDESTNN.rte` | confirmed | live log |
| mjc | Majestic Q400 (v1.024) | .fpr | RoutePair: `ORIGDEST.fpr` | confirmed | live log |
| mjq | Majestic Q400 (v1.025) | .fpr | RoutePair: `ORIGDEST.fpr` | confirmed | live log |
| atm | Microsoft ATR 42/72 | .flp | RoutePair: `ORIGDEST.flp` | confirmed | live log |
| mvz | Milviz | .xml | RoutePair: `ORIGDEST.xml` | confirmed | live log |
| vms | phpVMS ACARS | .xml | Other: `VMS_ORIG_DEST_<unix>.xml` | confirmed | live log |
| pmo | PMDG 747-400X (FS2004) | .rt2 | RoutePair: `ORIGDEST.rt2` | confirmed | live log |
| pmr | PMDG Flightplan | .rte | RoutePair: `ORIGDEST.rte` | confirmed | live machine + log |
| pmw | PMDG Wind Uplink | .wx | RoutePair: `ORIGDEST.wx` | confirmed | live machine + log |
| pgt | PMS50 GTN750 | .pln | Other: Fixed filename `fpl.pln` (do not clean) | confirmed | live log |
| mga | Project Magenta | .sbp | Other: RoutePair dashed `ORIG-DEST.sbp` | confirmed | live log |
| psm | ProSim 737 | .xml | Other: Fixed filename `companyroutes.xml` (append target — do not clean) | confirmed | live log |
| qty | QualityWings | .RTE | Other: RoutePair+NN `ORIGDESTNN.RTE` | confirmed | live log |
| rmd | Rotate MD-11 | .txt | RoutePair: `ORIGDEST.txt` | confirmed | live log |
| sbr | Sim-Avionics | .sbr | Other: RoutePair+NN `ORIGDESTNN.sbr` | confirmed | live log |
| sfp | Squawkbox | .sfp | RoutePair: `ORIGDEST.sfp` | confirmed | live log |
| tdg | TDS GTNXi | .gfp | Other: RoutePair dashed `ORIG-DEST.gfp` | confirmed | live log |
| tfd | TFDi Design 717 | .xml | Other: RoutePair+NN `ORIGDESTNN.xml` | confirmed | live log |
| ufc | UFMC - Universal FMC | .ufmc | RoutePair: `ORIGDEST.ufmc` | confirmed | live log |
| vas | vasFMC | .fmc | Other: RoutePair+NN `ORIGDESTNN.fmc` | confirmed | live log |
| vfp | vPilot | .vfp | Other: RoutePair dashed `ORIG-DEST.vfp` | confirmed | live log |
| wae | Wilco Airbus Evo | .rte | Other: RoutePair+NN `ORIGDESTNN.rte` | confirmed | live log |
| xfm | X-FMC | .FPL | RoutePair: `ORIGDEST.FPL` | confirmed | live log |
| xp9 | X-Plane 9/10 | .fms | Other: RoutePair+NN `ORIGDESTNN.fms` | confirmed | live log |
| xpe | X-Plane 11/12 | .fms | Other: RoutePair+NN `ORIGDESTNN.fms` | confirmed | live log |
| xpn | X-Plane 11/12 (No SID/STAR) | .fms | Other: RoutePair+NN `ORIGDESTNN.fms` | confirmed | live log |
| xml | XML Datafile | .xml | Other: TaggedUnix `ORIGDEST_XML_<unix>.xml` | confirmed | live log |
| zbo | Zibo Mod B737 | .xml | Other: Fixed filename `b738x.xml` (overwritten each download — do not clean) | confirmed | live log |

## Notes for the cleaner

- **Safe to auto-clean (per-route/dated files):** all RoutePair, RoutePair+NN,
  RoutePair-dashed, TaggedDated, TaggedUnix, and the fsl/mda/vms patterns.
- **Never clean (fixed shared filenames):** a3e (`Flightplan.pdf`), ffa (`corte.in`),
  jhe (`Corte.xml`), psm (`companyroutes.xml`), pgt (`fpl.pln`), xvd/xvp (`Default.fpl`),
  zbo (`b738x.xml`). ffa/jhe/psm are append targets that accumulate the user's saved
  company routes; deleting them loses data.
- Extension case matters if matching case-sensitively: `.FLTPLAN`, `.FPL` (xfm), `.RTE`
  (jfb, qty) are written uppercase; ivo/ixg/inb/ina write lowercase `.fpl`.
- `NN` was `01` in every observed record (SimBrief's route counter); match `\d{2}` to be safe.
- The date in TaggedDated names is the OFP generation date, not the download date.
- crx/cra, efb/ef2, inb/ina, xpe/xpn, and mjc/mjq pairs write identical filename shapes;
  only the destination folder distinguishes them.

## Sources

- Live machine (primary, authoritative): `%APPDATA%\SimBrief Downloader\console.log` —
  verbatim SimBrief server format records (`name`, `link`, `file`, `idx` fields) for two
  real OFPs, extracted 2026-07-19; cross-checked against
  `%APPDATA%\SimBrief Downloader\Settings` (`folderData` keys) and the seven entries
  previously confirmed from downloaded files on disk.
- SimBrief Downloader distribution page: https://dispatch.simbrief.com/home/downloads
- Navigraph SimBrief developer docs (API/XML overview): https://developers.navigraph.com/docs/simbrief/introduction
