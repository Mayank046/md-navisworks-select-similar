# MD Select Similar

A dockable Navisworks panel that selects geometry similar to your selection and exports a support schedule to Excel, even on bare NWD files.

**Author:** MD (Mayank Dholariya)  
**Version:** 1.0.3 (no-admin installer)  
**License:** MIT

## What it does

- **Select Similar**: finds geometry whose size fingerprint (sorted bounding-box extents and ratios) matches the selected item within a tolerance (default 2 %, slider 0.5–10 %). Works on bare NWD files with little or no attributes.
- **Save Selection Set** under the folder "MD Select Similar".
- Tag matches as **Primary** or **Secondary** supports with a Family (writes MD properties `SupportType`, `SupportFamily`).
- **Export Support Schedule** to Excel (Open XML, Excel does not need to be installed): sheets "Support Schedule" (grouped with counts) and "Instances".

## Screenshots

_Add screenshots of the panel in Navisworks to `docs/images/`._

## Supported Navisworks versions

Autodesk Navisworks **Manage** and **Simulate** **2017–2027** (64-bit). Navisworks Freedom is not supported (it does not load plugins).

## Install (no administrator rights)

Download the latest installer or portable zip from [Releases](../../releases). Close Navisworks first.

- **Installer:** run `MD_Navisworks_SelectSimilar_NoAdmin_Setup_v1.0.3.exe`. It installs for your Windows user only, to `%APPDATA%\Autodesk\ApplicationPlugins\MD.MDSelectSimilar.bundle`. No admin rights, no Program Files.
- **Portable zip:** extract it, double-click `install.cmd`, then start Navisworks.
- **Uninstall:** Windows Settings → Apps → "MD Select Similar".

The installer also warns you if the Tool add-ins, Import or Export tab of an installed Navisworks 2017–2022 already holds 9 or more add-ins (Navisworks 2017–2022 fail to start when a tab holds exactly 10). This plugin sits on **its own ribbon tab**, so it never adds to that count.

## Use

1. Start Navisworks and open a model.
2. Open the **MD Select Similar** ribbon tab and click the **MD Select Similar** button. Click it again to hide the panel.
3. Use the panel as described above.

More detail is in [docs/MD_SelectSimilar_USE.md](docs/MD_SelectSimilar_USE.md).
The log is `%APPDATA%\MDSelectSimilar\mdselectsimilar.log`.

## Known limits

- Matching uses sorted AABB extents (L ≥ W ≥ H) and size ratios. It is **not** mesh tessellation or CAD feature recognition.
- Rotated identical parts match if the sorted extents agree within tolerance.
- Different LOD / fillets may need a looser tolerance.
- Very large models (> ~100k geometry items): a warning is shown; prefer "Within current selection".

## Build from source

You need the .NET SDK (8 or later; plugin builds target .NET Framework 4.6–4.8).

**Do not commit Autodesk Navisworks DLLs.** They are not redistributable. Point `NwRefDir` at your own Navisworks install. The project references `Autodesk.Navisworks.Api` through a `HintPath` of `$(NwRefDir)/Autodesk.Navisworks.Api.dll` (plus `Autodesk.Navisworks.ComApi.dll` and `Autodesk.Navisworks.Interop.ComApi.dll` where the plugin uses COM).

```bash
# Core unit tests (no Navisworks required)
dotnet test tests/SelectSimilar.Tests/SelectSimilar.Tests.csproj -c Release

# Plugin DLL for one year, against your Navisworks install
dotnet build src/MDSelectSimilar/MDSelectSimilar.csproj -c Release \
  -p:NwYear=2024 \
  -p:NwRefDir="C:/Program Files/Autodesk/Navisworks Manage 2024" \
  -p:NwTfm=net48
```

`NwTfm` is `net46` for 2017–2018, `net47` for 2019–2020, and `net48` for 2021–2027.

To build every year, set `NW_REFS` to a directory of per-year API folders (`$NW_REFS/2017`, …) and run `./build_all.sh`.

To package: run `./stage_bundle.sh` (creates `stage/MD.MDSelectSimilar.bundle/`), optionally build `tools/MDTabCount` (see its README), then compile `installer/SelectSimilar_NoAdmin.iss` with [Inno Setup 6](https://jrsoftware.org/isinfo.php).

## Tests

```bash
dotnet test tests/SelectSimilar.Tests/SelectSimilar.Tests.csproj -c Release
```

The Core tests do not need Navisworks.

## License

MIT © 2026 MD (Mayank Dholariya). See [LICENSE](LICENSE).
