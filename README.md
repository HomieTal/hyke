# Hyke Notch

A notch for Windows. Hyke Notch lives at the top of your screen — a WPF desktop
application targeting .NET Framework 4.8.

## Layout

| Path | Project | Description |
| --- | --- | --- |
| `src/Vayli` | `Vayli.csproj` | Main application. Produces `HykeNotch.exe`. |
| `src/Vayli.Drop` | `Vayli.Drop.csproj` | Companion "Hyke Notch Drop" utility. |
| `src/Package` | — | MSIX manifest and store assets. |

## Build

```powershell
dotnet build src/Vayli/Vayli.csproj -c Release
```

Output lands at `src/Vayli/bin/Release/net48/HykeNotch.exe`.

## QA verbs

The executable doubles as its own QA harness. Point `VAYLI_DATA_DIR` at a
scratch directory first — without it the QA verbs are unavailable in a release
build.

```powershell
$env:VAYLI_DATA_DIR = "$env:TEMP\hyke-qa"

.\HykeNotch.exe onboarding-qa
.\HykeNotch.exe settings-qa
.\HykeNotch.exe settings-nav-qa
```

Other verbs: `version`, `startup-status`, `quit`.

## Releases

Prebuilt binaries are attached to the [Releases](../../releases) page.
