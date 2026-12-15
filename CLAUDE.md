# Display Selector

A small Windows 11 desktop app that switches the active input of an external monitor from the PC, so one monitor can be shared by two or more computers. Each computer is connected to a different input on the monitor (HDMI 1, HDMI 2, DisplayPort and so on), and each one runs this app. The user picks an input in the app and the monitor switches to it.

This file overrides the global defaults in `~/.claude/CLAUDE.md` where they differ. The global defaults assume a web stack; this project is a native Windows desktop app.

The execution plan is in `docs/PLAN.md`. Read it before starting work and update it when the plan changes.

## How input switching works (read this first)

**WMI cannot switch monitor inputs.** The built-in Windows 11 WMI classes for monitors (`root\wmi`: `WmiMonitorID`, `WmiMonitorBasicDisplayParams`, `WmiMonitorConnectionParams`) are read-only: they report the monitor's name, manufacturer, serial number and connection type. `WmiMonitorBrightnessMethods` only works for built-in laptop panels. No WMI class sends commands to an external monitor.

Switching works through **DDC/CI**, a standard protocol that runs over the HDMI, DisplayPort or DVI cable. The VESA MCCS standard defines VCP feature code **`0x60` (Input Source)**:

* Reading `0x60` returns the input that is active now.
* Writing `0x60` switches the monitor to another input.
* The monitor's **capabilities string**, for example `...vcp(... 60(0F 11 12) ...)...`, lists the input values the monitor says it supports. This is how the app "queries the display for its other ports".

Windows 11 has DDC/CI built in: the **Monitor Configuration API** in `dxva2.dll`, part of the OS. No driver or third-party tool is needed. The functions are:

| Purpose | Function (`dxva2.dll` / `user32.dll`) |
|---|---|
| List monitors | `EnumDisplayMonitors` (user32) |
| Get the physical monitor handles | `GetNumberOfPhysicalMonitorsFromHMONITOR`, `GetPhysicalMonitorsFromHMONITOR` |
| Free the handles | `DestroyPhysicalMonitors` (always call it, in a `finally` block) |
| Read the capabilities string | `GetCapabilitiesStringLength`, `CapabilitiesRequestAndCapabilitiesReply` |
| Read the current input | `GetVCPFeatureAndVCPFeatureReply(handle, 0x60, ...)` |
| Switch the input | `SetVCPFeature(handle, 0x60, value)` |

The app uses **WMI only for friendly identification**: `WmiMonitorID` gives the model name and serial (decode the UInt16 arrays), and `QueryDisplayConfig` + `DisplayConfigGetDeviceInfo` (`DISPLAYCONFIG_TARGET_DEVICE_NAME`) map each `HMONITOR` to that WMI instance. This meets the "use built-in Windows facilities" requirement. Do not claim WMI does the switching, in code comments or in the docs.

### Standard MCCS input values for VCP 0x60

| Value | Input | Value | Input |
|---|---|---|---|
| `0x01` | VGA 1 | `0x0F` | DisplayPort 1 |
| `0x02` | VGA 2 | `0x10` | DisplayPort 2 |
| `0x03` | DVI 1 | `0x11` | HDMI 1 |
| `0x04` | DVI 2 | `0x12` | HDMI 2 |
| `0x1B` | USB-C (common vendor use, not in MCCS 2.2) | | |

### Real-world quirks the code must handle

* **The capabilities list can be wrong.** Some monitors list inputs they don't have, or leave out inputs they have. Show the parsed list, but let the user add, hide and rename inputs in settings.
* **Some vendors use non-standard values**: certain LG models use `0x90`/`0x91` for HDMI, and some Dell models use `0x1B` for USB-C. Settings must accept a raw hex value per input.
* **The current value may carry extra bits.** Mask to the low byte (`value & 0xFF`) before comparing.
* **DDC/CI is slow and unreliable.** Capabilities requests can take 1–3 s and can fail at random. Run all DDC calls off the UI thread, retry up to 3 times with about 50 ms between attempts, and cache the capabilities per monitor (keyed by model + serial).
* **After switching away**, many monitors still accept DDC/CI from the inactive input, so the user can often switch back from the same PC. Some monitors don't. In that case the user switches from the other computer, or with the monitor's buttons. Say this in the UI and README; don't treat it as a bug.
* **DDC/CI must be turned on** in the monitor's on-screen menu. Some monitors ship with it off. When a monitor doesn't respond, show this hint.
* **TVs usually don't support DDC/CI.** They use HDMI-CEC, which most PC graphics cards don't expose. This is out of scope (see "Third-party options" below).
* **Docks, KVMs and some USB-C/DisplayLink adapters** often block DDC/CI. Report "monitor does not support DDC/CI" instead of failing silently.
* The built-in laptop panel has no DDC/CI. Leave it out of the list.

## Technology stack (decided)

| Area | Choice | Why |
|---|---|---|
| Language / runtime | **C# on .NET 10 (LTS)**, `net10.0-windows` | Native Win32 interop, P/Invoke to `dxva2.dll`, first-class WMI support. .NET 10 SDK is installed on this machine. Move to a newer stable .NET when one is released, and say so first if it has breaking changes. |
| UI | **WPF** with the built-in Fluent theme (`ThemeMode="System"`) | Ships with .NET, looks native on Windows 11, simple to package unsigned. WinUI 3 / Windows App SDK was rejected: unpackaged deployment adds runtime bootstrapping and gains nothing for an app this small. |
| Tray icon | `System.Windows.Forms.NotifyIcon` (`<UseWindowsForms>true</UseWindowsForms>`) | Built into .NET, so no extra dependency. |
| Win32 interop | **Microsoft.Windows.CsWin32** source generator (free, MIT, by Microsoft) | Generates correct, typed P/Invoke signatures from Windows metadata. Add each API to `NativeMethods.txt`. |
| WMI | `System.Management` (Microsoft NuGet package) | Official WMI client for .NET. |
| Settings | JSON in `%APPDATA%\DisplaySelector\settings.json` via `System.Text.Json` | Simple. No database. |
| Tests | **xUnit** + `dotnet test` | Standard for .NET. |
| Lint / format | `dotnet format`, `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest-recommended</AnalysisLevel>` | C# equivalent of the global "strict + lint" rule. |
| Publish | `dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true` | The user doesn't need to install the .NET runtime. |
| Installer | **Inno Setup 6** (free for commercial and non-commercial use) | Produces one unsigned `DisplaySelectorSetup.exe`. Install it with `winget install JRSoftware.InnoSetup`. |

Don't add other NuGet packages without asking. The only planned third-party packages are CsWin32, System.Management and the xUnit test packages.

## Third-party options (only if built-ins are not enough)

The built-in `dxva2.dll` API covers everything this app needs. These are for diagnosing monitors and for cases outside scope:

* **ControlMyMonitor** (NirSoft, freeware): GUI and command line to read and write VCP codes. Use it to check which `0x60` values a monitor really accepts. For diagnosis only; don't ship it.
* **Monitorian** (MIT, open source): a reference DDC/CI implementation in C#, worth reading for edge cases. It does brightness, not input switching.
* **HDMI-CEC for TVs**: needs hardware such as the Pulse-Eight USB-CEC Adapter (paid) and the libCEC library (GPL/commercial). Out of scope unless the user asks.

## Installer and code signing

Requirement: an **unsigned** Windows 11 installer `.exe` that installs without a code-signing certificate.

* The installer and app are **not signed**. Nothing in the build requires a certificate.
* The installer installs **per user** (`PrivilegesRequired=lowest`, into `{localappdata}\Programs\Display Selector`). It needs no admin rights, so there is no UAC "Unknown publisher" prompt. DDC/CI does not need admin rights either.
* **We do not try to defeat Windows security checks** in code (no disabling SmartScreen, Defender or Smart App Control, no stripping security zones from other files, no registry tricks). Doing that would make the installer behave like malware and get it flagged. The supported way to run an unsigned installer is to document what the user does:
  * **SmartScreen** ("Windows protected your PC"): click **More info**, then **Run anyway**. Or unblock the file first: `Unblock-File .\DisplaySelectorSetup.exe` in PowerShell, or Properties → **Unblock**.
  * **Smart App Control** (Windows 11): when it is **On**, it blocks unsigned apps and there is no per-app override. The user must turn it off in Windows Security → App & browser control → Smart App Control. This can't be turned back on without resetting Windows, so the README must say so plainly.
  * Files copied from a USB drive or network share, or built locally, carry no download mark and usually skip SmartScreen.
* Put these steps in `README.md` under "Installing".
* If signing is wanted later, the free option for open-source projects is **SignPath Foundation**. Azure Trusted Signing is a low-cost paid alternative. Both are out of scope now.

## Features (MVP)

1. A **tray icon**. Left click opens a small flyout near the tray listing each external monitor, its inputs, and the active input highlighted.
2. Click an input to switch to it.
3. **Settings**: rename inputs ("Work laptop", "Gaming PC"), hide inputs, add an input by raw hex value, start with Windows (per-user `HKCU\...\Run` entry).
4. **Command line** for shortcuts and scripts: `DisplaySelector.exe --list`, `DisplaySelector.exe --monitor <index|serial> --input <name|0xNN>`. Exit code 0 on success, non-zero on failure.
5. Clear errors: "DDC/CI not supported or disabled", "monitor did not respond".

Later, not in the MVP: global hotkeys, per-input hotkeys, automatic switching.

## Project structure

```
Display Selector/
  CLAUDE.md
  README.md                       # setup, build, install, SmartScreen steps
  DisplaySelector.slnx
  Directory.Build.props           # shared: Nullable, TreatWarningsAsErrors, AnalysisLevel
  src/
    DisplaySelector.Core/         # no UI; all monitor logic
      Native/NativeMethods.txt    # CsWin32 API list
      Ddc/                        # PhysicalMonitor, DdcClient, retries
      Capabilities/               # capabilities string parser
      Inputs/                     # InputSource catalog (VCP 0x60 values to names)
      Identity/                   # WMI + DisplayConfig monitor identity
      Settings/                   # settings model + JSON store
    DisplaySelector.App/          # WPF tray app + CLI entry point
  tests/
    DisplaySelector.Core.Tests/   # xUnit
  installer/
    DisplaySelector.iss           # Inno Setup script
  docs/
    PLAN.md
```

## Code rules

* Keep all P/Invoke and WMI code in `DisplaySelector.Core`, behind an `IMonitorController` interface, so the UI and tests can use a fake.
* Wrap physical monitor handles in a disposable type that calls `DestroyPhysicalMonitors`. Never leak handles.
* Never call DDC/CI on the UI thread. Use `async` + `Task.Run`, and add a timeout.
* The capabilities parser is a pure function with unit tests over real capabilities strings, including malformed ones and ones with nested parentheses. Store sample strings in `tests/.../Samples/`.
* Log to `%LOCALAPPDATA%\DisplaySelector\logs\` with `Microsoft.Extensions.Logging` (console + simple file sink). Don't add Serilog unasked.

## Commands

Commands for the user are in PowerShell.

```powershell
dotnet build
dotnet test
dotnet format --verify-no-changes
dotnet publish src/DisplaySelector.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o artifacts/publish
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer\DisplaySelector.iss   # writes artifacts/installer/DisplaySelectorSetup.exe
```

After every change, run `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes`, and report the results honestly. Switching inputs can only be tested by hand on real hardware, so record manual test results in `docs/PLAN.md`.

## Git

* This project gets its own repo. Work on `feat/...` / `fix/...` / `chore/...` branches; never commit straight to `main`.
* Conventional Commits.
* No GitHub CI workflows. Builds and installers are made locally.
* Ignore `bin/`, `obj/`, `artifacts/`, `*.user` and `.vs/`.
