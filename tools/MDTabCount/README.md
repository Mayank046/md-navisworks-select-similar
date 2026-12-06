# MDTabCount

Reusable helper for **MD plugin rules**. Before an MD Navisworks plugin is copied into `%APPDATA%\Autodesk\ApplicationPlugins`, this tool counts the add-ins already on Navisworks **Tool add-ins**, **Import** and **Export** for every installed **Manage/Simulate 2017–2022**. If any of those tabs already has **9 or more**, it prints the MD plugin rules warning (and exits 2). The plugin still installs on its **own ribbon tab** (R13) — this check only warns.

Author: MD (Mayank Dholariya) · version 1.0.0

## What it does

1. Finds Navisworks Manage and Simulate 2017–2022 through `HKLM\SOFTWARE\Autodesk\...`, the Uninstall keys, and `Program Files\Autodesk\Navisworks Manage|Simulate <year>` (Freedom is skipped). `Roamer.exe` must exist in the install folder.
2. For each year, lists plugin DLLs from:
   - `%APPDATA%\Autodesk\ApplicationPlugins\*.bundle` (uses `PackageContents.xml` `RuntimeRequirements` / `ComponentEntry` for that year; falls back to `Contents\<year>\*.dll`)
   - `%ProgramData%\Autodesk\ApplicationPlugins\*.bundle` (same)
   - `<install>\Plugins\*.dll` (recursive)
3. Reads `[AddInPlugin(AddInLocation.X)]` with **System.Reflection.Metadata** only — never `Assembly.Load`. `None` / Help / context-menu locations are not counted. If a DLL cannot be read, it counts as **1 on Tool add-ins** (safe side).
4. Does **not** count Autodesk's own add-ins that already have a ribbon item: Clash, TimeLiner, Quantification/Takeoff, App Manager, BIM 360 .
5. Prints a per-year, per-tab report and one JSON line. Exit **2** if any of Tool add-ins / Import / Export is `>= 9`; exit **0** otherwise; exit **1** on usage or unexpected error.

The warning text matches the MD plugin rules:

> Navisworks \<year\>: the \<tab\> tab already has \<n\> add-ins. Navisworks \<year\> crashes when a tab has exactly 10. \<Plugin\> installs on its own ribbon tab, so it will not add to this. Remove unused add-ins from that tab if you can.

2023–2027 are not scanned: those years do not have the start-up crash.

## Build

.NET SDK 8 is enough (the `net48` target uses `Microsoft.NETFramework.ReferenceAssemblies`, so Visual Studio is not required).

```bash
export DOTNET_ROOT=${DOTNET_ROOT:-$HOME/.dotnet}
export PATH="$DOTNET_ROOT:$PATH"
dotnet test tests/MDTabCount.Tests/MDTabCount.Tests.csproj -c Release
dotnet build src/MDTabCount/MDTabCount.csproj -c Release -f net48
dotnet build src/MDTabCount/MDTabCount.csproj -c Release -f net8.0
```

On the Azure VM (PowerShell):

```powershell
dotnet test  C:\path\to\MDTabCount\tests\MDTabCount.Tests\MDTabCount.Tests.csproj -c Release
dotnet build C:\path\to\MDTabCount\src\MDTabCount\MDTabCount.csproj -c Release -f net48
```

Ship **`src/MDTabCount/bin/Release/net48/MDTabCount.exe`** with Inno (`{tmp}`) and in the portable zip (`tools\MDTabCount.exe`). It is a .NET Framework 4.8 console EXE, so Navisworks 2017–2022 PCs can run it without a .NET 8 runtime. The net8.0 build is for tests and for machines that already have the SDK.

## Run

```text
MDTabCount --plugin-name "MD Example" --log install_log.txt --warn-file warn.txt
```

Useful overrides (tests, or a layout copied off a PC):

| Option | Meaning |
| --- | --- |
| `--plugin-name NAME` | Inserted into the warning sentence |
| `--appdata PATH` | Override `%APPDATA%` |
| `--programdata PATH` | Override `%ProgramData%` |
| `--program-files PATH` | Extra Autodesk parent folder (repeatable) |
| `--install-dir PATH` | Extra `Navisworks Manage 2018` (etc.) folder (repeatable) |
| `--no-registry` | Do not read HKLM (Linux / fixtures) |
| `--log PATH` | Write the full count log (also later copied to `{app}\install_log.txt`) |
| `--warn-file PATH` | Written only when a tab is at 9 or more |
| `--json-only` | Suppress the human report; still prints the JSON line |

JSON line example:

```json
{"plugin":"MD Example","warn":true,"years":[{"product":"Manage","year":2018,"path":"C:\\Program Files\\Autodesk\\Navisworks Manage 2018","tabs":{"Tool add-ins":9,"Import":0,"Export":0},"excluded":["Clash","TimeLiner"],"unreadable":0,"warn":true,"warnTabs":["Tool add-ins"]}]}
```

## Drop-in snippets

- `snippets/InnoTabCount.iss` — `[Files]` + `[Code]` for `InitializeWizard` / `{app}\install_log.txt`
- `snippets/InstallPs1-TabCount.ps1` — `Invoke-MDTabCount` for the portable `install.ps1`

Copy the snippet into each plugin installer. Do not put the new plugin on Tool add-ins / Import / Export regardless of the count.
