# Display Selector

A small Windows 11 tray app for switching the active input of an external monitor (HDMI 1, HDMI 2, DisplayPort and so on) from the PC, so one monitor can be shared by several computers. Each computer connected to the monitor runs the app.

## How it works

Input switching uses **DDC/CI**, the VESA standard that runs over the monitor cable. The app calls the Monitor Configuration API built into Windows (`dxva2.dll`) to read/write VCP feature code `0x60` (Input Source). The monitor's capabilities string reports the inputs it supports; the current input is read live (masked to the low byte).

WMI is used **only for friendly identification** (`WmiMonitorID` gives the model name and serial). WMI cannot switch inputs. `QueryDisplayConfig` / `DisplayConfigGetDeviceInfo` match each monitor handle to its WMI entry, and internal laptop panels are left out of the list.

### Things to know about DDC/CI

- **Turn DDC/CI on in the monitor's on-screen menu.** Some monitors ship with it off. If the monitor does not answer, the app shows a hint to check this.
- **Capabilities strings can be wrong.** Some monitors list inputs they don't have or leave out inputs they do. Use **Settings** to rename, hide or add a raw hex input (for example `0x90` on some LG models, `0x1B` for USB-C on some Dell models).
- **Right after switching, the monitor may not answer DDC/CI** until it settles; many monitors still accept DDC/CI from the inactive input, so you can switch back from the same PC. Some don't — in that case switch back from the other PC or with the monitor's buttons.
- **Docks, KVMs and some USB-C/DisplayLink adapters** often block DDC/CI. The app reports "DDC/CI is not supported or is disabled" instead of failing silently.
- **TVs usually don't support DDC/CI** (they use HDMI-CEC, which most PC graphics cards don't expose). Out of scope.
- The capabilities query can take several seconds on real hardware (about 7 s on the test OMEN 34c G2), so results are cached per monitor (model + serial) in settings. Use **Re-query monitor** in Settings to refresh.

## Requirements

- Windows 11 (x64) with .NET 10 SDK for building.
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the installer: `winget install JRSoftware.InnoSetup`.
- No admin rights are needed to run or install the app.

## Build and run

PowerShell commands from the repository root:

```powershell
dotnet build
dotnet test
dotnet format --verify-no-changes
```

Run from source (tray app):

```powershell
dotnet run --project src/DisplaySelector.App
```

Build the self-contained single-file exe:

```powershell
dotnet publish src/DisplaySelector.App -p:PublishProfile=win-x64
# output: artifacts\publish\DisplaySelector.exe
```

Build the unsigned installer (runs format check, tests, publish and ISCC in one step):

```powershell
./build.ps1
# output: artifacts\installer\DisplaySelectorSetup.exe
```

`build.ps1` looks for `ISCC.exe` under `%ProgramFiles(x86)%`, `%ProgramFiles%` and `%LOCALAPPDATA%\Programs\Inno Setup 6` (winget installs Inno Setup per-user there).

## Installing

The installer and app are **unsigned** (no code-signing certificate). The installer is **per-user**, installs into `%LOCALAPPDATA%\Programs\Display Selector` and does not ask for admin rights (no UAC prompt).

1. Run `DisplaySelectorSetup.exe`.
2. If **SmartScreen** shows "Windows protected your PC": click **More info**, then **Run anyway**.
   - Alternatively, unblock the file first: in PowerShell run `Unblock-File .\DisplaySelectorSetup.exe`, or open the file's Properties and tick **Unblock**.
   - Files built locally or copied from a USB drive or network share usually carry no download mark and skip SmartScreen.
3. **Smart App Control** (Windows 11): when it is **On**, it blocks unsigned apps and there is no per-app override. Turn it off in Windows Security → App & browser control → Smart App Control. **This cannot be turned back on without resetting Windows.** Only do this if you understand that trade-off.
4. The installer offers a Start Menu shortcut, an optional desktop shortcut, and an optional **Start with Windows** task. You can also toggle Start with Windows later in the app's Settings.

The installer does not change any Windows security settings. If you later want a signed build, options for open-source projects include SignPath Foundation (free) and Azure Trusted Signing (paid); both are out of scope for now.

### Upgrading and uninstalling

- Exit the running app before upgrading (right-click the tray icon → **Exit**). The installer also checks for a running instance and asks you to exit it.
- Uninstall from Settings → Apps → Display Selector, or the Start Menu folder. Uninstalling removes the app and the `HKCU\...\Run` entry for Start with Windows, and asks whether to also remove saved settings (`%APPDATA%\DisplaySelector`) and logs (`%LOCALAPPDATA%\DisplaySelector`).

## Using the app

- **Left-click the tray icon** to open the flyout near the tray. It lists each external monitor and its inputs; the active input is highlighted. Click an input to switch. The flyout closes when it loses focus.
- **Right-click the tray icon** for Open, Refresh, Settings and Exit.
- **Settings**: rename inputs ("Work laptop", "Gaming PC"), hide inputs, add an input by raw hex value (0x00–0xFF), toggle Start with Windows, and **Re-query monitor** to refresh cached capabilities.
- A second launch with no arguments brings up the existing instance's flyout.
- Errors show inline: "DDC/CI is not supported or is disabled. Turn on DDC/CI in the monitor's on-screen menu." or "The monitor did not respond. Check that DDC/CI is turned on in its on-screen menu."

### Command line

Works from the installed app or `artifacts\publish\DisplaySelector.exe`:

```powershell
DisplaySelector.exe --list
DisplaySelector.exe --monitor <index|serial> --input <label|name|0xNN>
```

Examples:

```powershell
DisplaySelector.exe --list
DisplaySelector.exe --monitor 0 --input "HDMI 1"
DisplaySelector.exe --monitor CNC50818J8 --input 0x0F
```

- `--list` prints monitors (index, model, serial) and visible inputs, marking the current input with `*`.
- `--monitor` accepts the index shown by `--list` (0-based) or the monitor serial (or id).
- `--input` accepts an input label, a standard input name (for example `HDMI 2`), or a raw hex value `0xNN` (raw hex works even if the input is not in the monitor's capabilities list).
- Exit codes: `0` success, `1` bad arguments/unknown input, `2` monitor not found, `3` DDC failure. Output goes to stdout; logs go to stderr.

## Files

- Settings: `%APPDATA%\DisplaySelector\settings.json` (per-monitor input labels, hidden inputs, extra hex inputs, Start with Windows, cached capabilities).
- Logs: `%LOCALAPPDATA%\DisplaySelector\logs\displayselector.log`.

## Project structure

```
Display Selector/
  CLAUDE.md
  README.md
  DisplaySelector.slnx
  Directory.Build.props
  build.ps1
  src/
    DisplaySelector.Core/         # no UI; all monitor logic behind IMonitorController
      Native/NativeMethods.txt    # CsWin32 API list
      Ddc/                        # PhysicalMonitor, DdcClient (retries, timeout)
      Capabilities/               # capabilities string parser
      Inputs/                     # InputSourceCatalog, input list builder
      Identity/                   # WMI + DisplayConfig monitor identity
      Cli/                        # CLI parsing and selection helpers
      Monitors/                   # IMonitorController, MonitorController
      Settings/                   # settings model, JSON store, startup registration
    DisplaySelector.App/          # WPF tray app + CLI entry point
  tests/
    DisplaySelector.Core.Tests/   # xUnit tests and sample capabilities strings
  installer/
    DisplaySelector.iss           # Inno Setup script
  spikes/
    DdcSpike/                     # throwaway hardware spike (not shipped, not in solution)
  docs/
    PLAN.md                       # execution plan and manual test results
```

## Tests and manual verification

`dotnet test` runs the parser, input catalog, DDC retry/timeout/error-mapping, identity matching/decoding, settings round-trip and CLI parsing tests. Switching inputs can only be verified by hand on real hardware; manual results are recorded in `docs/PLAN.md`.
