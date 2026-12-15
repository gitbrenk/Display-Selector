# Display Selector: execution plan

Goal: a Windows 11 tray app that switches an external monitor's input (HDMI 1, HDMI 2 and so on) over DDC/CI, shipped as an unsigned per-user installer `.exe`. Requirements, stack and constraints are in `../CLAUDE.md`.

Status key: `[ ]` to do, `[x]` done, `[~]` in progress.

---

## Phase 0: Prove it works on the real monitor (do this first)

The project only works if the target monitor accepts VCP `0x60` writes. Check this before building any UI.

- [x] 0.1 Turn on DDC/CI in the monitor's on-screen menu. (DDC/CI was already on; monitor responded immediately.)
- [x] 0.2 Write a throwaway console spike (`spikes/DdcSpike`, not shipped) that:
  - lists physical monitors through `dxva2.dll`
  - prints the capabilities string
  - reads VCP `0x60` (current input)
  - writes VCP `0x60` to another input given on the command line
- [x] 0.3 Run it on each PC connected to the monitor. Record in the table below: monitor model, capabilities `60(...)` list, current value on each PC, and whether switching *back* works from the inactive PC. (PC A done on 2026-12-15; PC B still to be run by hand.)
- [x] 0.4 If a write does nothing, use ControlMyMonitor (NirSoft, freeware) to look for vendor-specific values (for example `0x90`/`0x91`). (Not needed — standard values worked.)

**Exit criteria:** from at least one PC, the input switches to the other computer's HDMI port and back. — Met on PC A: wrote `0x60 = 0x11` (HDMI 1), monitor switched away, then wrote `0x60 = 0x0F` (DP 1) while on HDMI 1 and the monitor switched back.

| Monitor model | Capabilities `60(...)` | PC A current value | PC B current value | Switch back from inactive input? | Notes |
|---|---|---|---|---|---|
| HP OMEN 34c G2 | `60(0F 11 12)` (DP1, HDMI1, HDMI2) | `0x0F` (DisplayPort 1) | not run yet | Yes (PC A wrote `0x0F` while monitor was on HDMI 1) | Capabilities query intermittently fails with `0xC0262589` and succeeds on retry; current-input readback can return `0x00` right after a switch. Confirms retry + transient-error handling is required. |

---

## Phase 1: Repository and solution skeleton

- [x] 1.1 `git init`, `.gitignore` (bin, obj, artifacts, .vs, *.user), first commit on `main`, then branch `chore/scaffold`. (Deviation: no commit on `main` per CLAUDE.md; the scaffold commit is the first commit on `chore/scaffold`.)
- [x] 1.2 Create `DisplaySelector.slnx` with:
  - `src/DisplaySelector.Core` (class library, `net10.0-windows`)
  - `src/DisplaySelector.App` (WPF, `net10.0-windows`, `UseWPF` + `UseWindowsForms`)
  - `tests/DisplaySelector.Core.Tests` (xUnit)
- [x] 1.3 `Directory.Build.props`: `Nullable=enable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, `ImplicitUsings=enable`.
- [x] 1.4 Add packages: `Microsoft.Windows.CsWin32` 0.3.371 and `System.Management` 11.0.1 (Core); the xUnit packages (Tests).
- [x] 1.5 Check that `dotnet build`, `dotnet test` and `dotnet format --verify-no-changes` all pass. (Build and format pass; no tests yet until Phase 2.)

---

## Phase 2: Core, the DDC/CI layer (TDD where possible)

- [x] 2.1 **Capabilities parser** (pure, test first):
  - parse the top-level `vcp(...)` group, handling nested parentheses
  - pull out the value list for `60`
  - parse `model(...)` and `mccs_ver(...)` when present
  - tolerate missing parts, extra whitespace, lowercase or uppercase hex, and a trailing NUL
  - tests use real capabilities strings saved under `tests/.../Samples/` (add the Phase 0 monitor)
- [x] 2.2 **Input catalog**: map the MCCS values (`0x01`–`0x12`, `0x1B`) to display names. Unknown values show as `Input 0xNN`.
- [x] 2.3 **Native layer** via CsWin32 (`NativeMethods.txt`): `EnumDisplayMonitors`, `GetMonitorInfo`, `GetNumberOfPhysicalMonitorsFromHMONITOR`, `GetPhysicalMonitorsFromHMONITOR`, `DestroyPhysicalMonitors`, `GetCapabilitiesStringLength`, `CapabilitiesRequestAndCapabilitiesReply`, `GetVCPFeatureAndVCPFeatureReply`, `SetVCPFeature`, `GetDisplayConfigBufferSizes`, `QueryDisplayConfig`, `DisplayConfigGetDeviceInfo`.
- [x] 2.4 **`PhysicalMonitor`**: an `IDisposable` wrapper over the handle that always calls `DestroyPhysicalMonitors`.
- [x] 2.5 **`DdcClient`**: async methods `GetCapabilitiesAsync`, `GetCurrentInputAsync` (masks `& 0xFF`), `SetInputAsync`. Runs off the UI thread, retries 3 times with ~50 ms between attempts, times out after 10 s, and returns typed errors (`NotSupported`, `NoResponse`).
  - Deviation from the 5 s timeout: the real OMEN 34c G2 takes ~6.7 s to answer `GetCapabilitiesStringLength`, so 5 s always timed out. The default timeout is 10 s.
- [x] 2.6 **Monitor identity**: `WmiMonitorID` (decode the UInt16 arrays into name and serial) plus `DisplayConfigGetDeviceInfo(DISPLAYCONFIG_TARGET_DEVICE_NAME)` to match each `HMONITOR` to a WMI instance. Leave out internal panels (`outputTechnology == INTERNAL`).
  - The buffer sizes must come from `GetDisplayConfigBufferSizes`; calling `QueryDisplayConfig` with null buffers returns `ERROR_INVALID_PARAMETER`.
- [x] 2.7 **`IMonitorController`** facade: `ListMonitorsAsync()` returns monitors with their inputs (capabilities merged with user settings) and the current input; `SwitchAsync(monitorId, value)`.
- [x] 2.8 **Capabilities cache** keyed by model + serial, stored with the settings and refreshed on demand.
- [x] 2.9 **Settings store**: `%APPDATA%\DisplaySelector\settings.json` holds per-monitor input overrides (label, hidden, extra raw values) and start-with-Windows. Unit tests cover round-trip and defaults.

**Exit criteria:** parser and settings tests pass; the spike is rewritten against `DdcClient` and still switches inputs on the real monitor. — Met: 59 tests pass; rewritten spike resolved OMEN 34c G2 / CNC50818J8, cached list ran in ~180 ms, and switching `0x11` then back to `0x0F` succeeded with current input reading `0x0F`.

---

## Phase 3: App, tray UI and CLI

- [x] 3.1 Single-instance guard (a named mutex). A second launch with no arguments brings up the first instance's flyout. A launch with CLI arguments runs the command and exits. (Named mutex + named event; verified the second no-arg launch exits 0 and signals the first instance's flyout.)
- [x] 3.2 Tray icon (`NotifyIcon`) with a context menu: Open, Refresh, Settings, Exit. (Verified by clicking the icon from the taskbar overflow: flyout opened and became the foreground window; Exit closed the app cleanly and logged exit code 0.)
- [x] 3.3 Flyout window (WPF, Fluent theme, follows light and dark mode) placed near the tray:
  - one section per external monitor (friendly name)
  - one button per input with its label; the active input is highlighted
  - a spinner while switching, and an inline error with the "enable DDC/CI in the monitor menu" hint
  - closes when it loses focus
  - Verified on the real monitor in dark mode (system is dark): clicked HDMI 1, monitor switched and highlight moved; clicked DisplayPort 1, switched back. Focus-loss hide verified. Light mode not separately screenshot-tested; uses Fluent dynamic resource brushes. Footer has Refresh/Settings in addition to the tray menu.
- [x] 3.4 Settings window: rename and hide inputs, add an input by hex value, "Start with Windows" (writes the `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value), "Re-query monitor". (Verified via UI: renamed HDMI 1 to "Work laptop", hid HDMI 2, added 0x90 "Gaming PC"; Start with Windows wrote then removed the Run value; Re-query refreshed the cached capabilities timestamp.)
- [x] 3.5 CLI: `--list`, `--monitor <index|serial> --input <label|name|0xNN>`. Writes to stdout and returns exit codes (0 success, 1 bad arguments, 2 monitor not found, 3 DDC failure). Needs console attach (`AttachConsole(ATTACH_PARENT_PROCESS)`) because the app is a WinExe. (Verified: --list clean on stdout, exit 0; bad args 1; unknown monitor 2; label/hex switching both directions on the real monitor; console logs go to stderr. Exit 3 path is wired to `DdcException` and covered by unit tests, not triggered on hardware.)
- [x] 3.6 Logging to `%LOCALAPPDATA%\DisplaySelector\logs\`. (Microsoft.Extensions.Logging console + simple file sink; file verified at `%LOCALAPPDATA%\DisplaySelector\logs\displayselector.log`.)
- [x] 3.7 App icon (`.ico`) for the tray, the exe and the installer. (`Assets/app.ico`, multi-size 16/32/48/256; used by tray, windows and ApplicationIcon; installer in Phase 4.)

**Exit criteria:** on the real monitor, switching works from the flyout and from the CLI; labels survive a restart. — Met: flyout click and CLI both switched HDMI 1 and back to DisplayPort 1; "Work laptop"/"Gaming PC"/hidden HDMI 2 survived an app restart.

---

## Phase 4: Packaging, the unsigned installer

- [x] 4.1 Install Inno Setup: `winget install JRSoftware.InnoSetup`. (Installed 6.7.3 per-user to `%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe`; `build.ps1` checks that path as well as Program Files.)
- [x] 4.2 Publish profile: self-contained, single file, `win-x64`, `Release`, output to `artifacts/publish`. Optionally add `win-arm64` later. (`Properties/PublishProfiles/win-x64.pubxml`; `IncludeNativeLibrariesForSelfExtract` and Release `DebugType=embedded` so the output is a single `DisplaySelector.exe`, ~173 MB.)
- [x] 4.3 `installer/DisplaySelector.iss`:
  - `PrivilegesRequired=lowest`, `DefaultDirName={localappdata}\Programs\Display Selector`
  - Start Menu shortcut; optional desktop shortcut; optional "Start with Windows" task
  - Uninstaller that also removes the Run key (keeping settings is optional; ask the user)
  - Fixed `AppId` GUID, version taken from the build
  - Close the running app before upgrading (`CloseApplications=yes`, or a mutex check)
  - Output: `artifacts/installer/DisplaySelectorSetup.exe`, **unsigned** (no `SignTool` directive)
  - Implemented: mutex check in `PrepareToInstall` with a clear "exit from the tray menu" message; uninstaller removes `HKCU\...\Run\DisplaySelector` and asks (interactive) whether to delete `%APPDATA%\DisplaySelector` and `%LOCALAPPDATA%\DisplaySelector` (silent uninstall keeps them).
- [x] 4.4 `build.ps1` at the root runs format check, test, publish and ISCC in one step. (Verified; outputs `artifacts/installer/DisplaySelectorSetup.exe`, ~51 MB.)
- [x] 4.5 README "Installing" section covering SmartScreen **More info → Run anyway**, `Unblock-File`, and the Smart App Control warning (see `CLAUDE.md`). The installer doesn't change any Windows security settings.

**Exit criteria:** on a clean Windows 11 account, `DisplaySelectorSetup.exe` installs without admin rights, the app runs from the Start Menu, and uninstall removes it. — Verified on the current non-elevated user account (not a freshly created account): installer log shows "Administrative install mode: No", files go to `%LOCALAPPDATA%\Programs\Display Selector`, Start Menu shortcuts created, installed exe launched from the Start Menu shortcut, upgrade over the existing install succeeded, reinstall while the app is running was blocked with the exit message (exit 7), silent uninstall removed app, shortcuts, uninstall entry and the Run key while keeping settings/logs. Installer signature: NotSigned.

---

## Phase 5: Hardware testing and release

- [~] 5.1 Manual test matrix (record the results below):
  - each PC: list inputs, switch to the other PC, switch back (if the monitor allows it)
  - DDC/CI turned off in the monitor menu: the clear error appears and nothing crashes
  - monitor unplugged or asleep: error, then recovery after Refresh
  - two external monitors connected: each one is listed and controlled separately
  - sleep and resume, display hot-plug: the list refreshes
  - CLI exit codes
  - install, upgrade over the old version, uninstall
- [x] 5.2 Fix the issues found (with the `superpowers:systematic-debugging` skill). (Fixed during development: `GetDisplayConfigBufferSizes` instead of null-buffer `QueryDisplayConfig`; 10 s DDC timeout because the monitor takes ~6.7 s for capabilities; Fluent dynamic theme brushes because the system is in dark mode; AllowSetForegroundWindow for second-instance activation. Final code review fixes: DDC timeout now cancels the worker and stops retrying, and `PhysicalMonitor` defers `DestroyPhysicalMonitors` while a native call is in flight; all settings writes go through `SettingsService` + `SettingsStore.Update` (cross-process mutex, unique temp file, reload-merge) so CLI cache writes and GUI saves cannot clobber each other; the Settings checkbox reads the actual `HKCU\...\Run` state and is applied before saving; the single-instance event is created before slow startup; internal panels are filtered for INTERNAL, DISPLAYPORT_EMBEDDED, LVDS and UDI_EMBEDDED. 96 tests pass.)
- [x] 5.3 Tag `v1.0.0` and keep `DisplaySelectorSetup.exe` outside the repo (local release, no CI). (Tag on the release commit; installer at `artifacts/installer/DisplaySelectorSetup.exe`, under gitignored `artifacts/`, not committed.)

| Test | PC A | PC B | Result / notes |
|---|---|---|---|
| List inputs | PASS | not run | OMEN 34c G2, serial CNC50818J8, `60(0F 11 12)` → DisplayPort 1, HDMI 1, HDMI 2. PC B still needs a manual run. |
| Switch to other PC's input | PASS | not run | Flyout click and CLI `--input "HDMI 1"` both wrote `0x11`; monitor switched away (DDC readback then returns `0x00`). |
| Switch back from inactive input | PASS | not run | Flyout click and CLI `0x0F` while on HDMI 1 both brought the monitor back; readback may return garbage briefly after switching. |
| DDC/CI turned off in monitor menu | not run | not run | Needs manual OSD change; error mapping covered by `DdcClient` unit tests. |
| Monitor unplugged / asleep | not run | not run | Needs manual hardware action. |
| Two external monitors | not run | not run | Only one external monitor available on this PC. |
| Sleep/resume, display hot-plug | not run | not run | Needs manual action; flyout Refresh triggers rediscovery. |
| CLI exit codes | PASS (partial) | not run | 0 (`--list`, switch), 1 (bad args / unknown input), 2 (unknown monitor) verified; 3 (`DdcException`) covered by unit tests, not triggered on hardware. |
| Install / upgrade / uninstall | PASS | n/a | Silent per-user install as non-elevated user, Start Menu shortcut launch, reinstall blocked while running, upgrade over existing, silent uninstall removed files/shortcut/Run key and kept settings. Not run on a clean Windows account. |
| Settings: rename/hide/add/Start with Windows/Re-query | PASS | n/a | Verified in UI; labels survived app restart; Run value created and removed; Re-query refreshed cache timestamp. |
| Single instance | PASS | n/a | Second no-arg launch exited 0 and brought up the first instance's flyout. |
| Tray icon and menu | PASS | n/a | Left click opened flyout; context menu Exit exited with code 0. |

---

## Risks and mitigations

| Risk | Mitigation |
|---|---|
| Monitor doesn't support DDC/CI input switching (common on TVs and some budget monitors) | Phase 0 checks this first. If it fails, the fallbacks are HDMI-CEC hardware or a hardware KVM switch, outside this app's scope. |
| Capabilities list is wrong | User can add, hide and rename inputs; raw hex values allowed. |
| Monitor ignores DDC from an inactive input | Document it; the other PC runs the app to switch back. |
| Smart App Control blocks the unsigned app | Document it in the README; signing via SignPath Foundation is possible later. |
| DDC/CI timeouts freeze the UI | All calls are async with timeouts and retries. |

## Out of scope (v1)

HDMI-CEC/TV control, code signing, auto-update, global hotkeys, macOS/Linux companions, Microsoft Store / MSIX packaging.
