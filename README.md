<p align="center">
  <img src="assets/einkdock.png" alt="EInkDock Logo" width="96" height="96">
</p>

<h1 align="center">EInkDock</h1>

<p align="center">
  <strong>Zero-dependency Windows 11/10 E-Ink Monitor Auto-Docking &amp; LCD Eye-Care Control Center</strong><br>
  Plug in your E-Ink monitor → instant crisp B&amp;W workspace. Unplug → seamless dark/warm eye-care LCD restoration.
</p>

<p align="center">
  <b>English</b> | <a href="README_zh.md">简体中文</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-11%20%2F%2010%20x64-0078D4?style=flat-square&logo=windows" alt="Windows 11 / 10 x64">
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x%20(Built--in)-512BD4?style=flat-square" alt=".NET Framework 4.x">
  <img src="https://img.shields.io/badge/Size-~304%20KB%20Single%20EXE-2EA043?style=flat-square" alt="Single EXE">
  <img src="https://img.shields.io/badge/Privileges-No%20Admin%20Required-informational?style=flat-square" alt="No Admin">
  <img src="https://img.shields.io/badge/License-MIT-blue?style=flat-square" alt="MIT License">
</p>

---

## Why EInkDock?

Using an external E-Ink monitor (such as DASUNG Paperlike, BOOX Mira / Mira Pro, or Bigme) alongside a laptop LCD on Windows creates constant daily friction:

- High-contrast or light reading mode looks great on E-Ink, but blinds you the moment you unplug and return to your dark/warm laptop screen.
- Toggling Windows High Contrast repeatedly can break desktop icon labels (white-on-white), corrupt wallpapers, reset cursors, or leave stale theme caches behind.
- Standard LCD screens lack a unified, non-intrusive eye-care setup that automatically pauses whenever you dock onto E-Ink.

**EInkDock** solves the entire workflow in a single **~304 KB portable `.exe`** with **zero external dependencies**, **zero network calls**, and **zero administrator rights**.

---

## Screenshots

<p align="center">
  <img src="assets/screenshots/en-eink.png" alt="E-Ink Tab" width="32%">
  <img src="assets/screenshots/en-eyecare.png" alt="Eye Care Tab" width="32%">
  <img src="assets/screenshots/en-settings.png" alt="Settings Tab" width="32%">
</p>

---

## Key Features

### Fast Auto-Docking & Multi-Brand Support
- **Instant Hot-Plug Detection**: Combines `WM_DISPLAYCHANGE` instant wakeup with configurable debouncing — **Fast** (`0.25s` connect / `1.2s` disconnect) or **Steady** (`0.8s` connect / `3.0s` disconnect).
- **Multi-Brand E-Ink Detection**: Auto-detects popular E-Ink monitors (`DASUNG`, `Paperlike`, `BOOX / Onyx Mira`, `Bigme`, `Modos`, generic `E-Ink` EDIDs) out of the box, or lets you pick **any connected display** directly from the **Settings → Monitor** dropdown.
- **Single-Pass Fast Theme Switching**: Eliminates redundant theme reloads, coalesces Win32 `SystemParametersInfo` updates into a single non-blocking broadcast, and runs hardware backlight sync asynchronously.

### E-Ink Visual Optimization
- **Two Reading Profiles**: **Light Reading** (clean bright theme, zero-animation crisp UI) and **B&W High Contrast** (pure black-on-white Windows `AeroLite` high contrast with solid black mouse cursor).
- **Per-Display DPI Scaling**: Switch your E-Ink display between `100% / 125% / 150% / 175% / 200%` without touching your laptop LCD's scaling or resolution.
- **Per-Display Text Darkening (Gamma Curve)**: 5 monotonic darkening levels (`Off`, `Medium`, `Strong`, `Sharp`, `Solid`) applied strictly to the E-Ink monitor, remembered independently for Light vs. High Contrast profiles.
- **Crisp Grayscale Fonts**: Switches DirectWrite/Win32 subpixel RGB ClearType to high-contrast grayscale smoothing (`FontSmoothingType=1, Contrast=2200`) on E-Ink, and restores your original ClearType when returning to LCD.
- **One-Click Software Anti-Ghosting Flush**: Non-blocking, click-through black → white full-screen flash strictly bounded to your active E-Ink display (`Ctrl+Alt+R`).

### Atomic Safety & Recovery
- **Snapshot Before First Change**: Captures your theme, visual style, wallpaper bytes (SHA-256 verified durable backup), desktop icon label colors, cursor registry, animation flags, scaling, gamma ramp, and font settings before modifying anything.
- **Zero-Config Aero Fallback**: Cleanly restores Windows' built-in theme (`aero.theme`) even without custom saved `.theme` files.
- **Self-Healing Drift Guard**: Detects and fixes white-on-white desktop labels or unexpected Windows theme drift, with cooldown protection and graceful exit restoration (**Restore & Exit**).

### Unified LCD Eye-Care Suite (Auto-Pauses on E-Ink)
- **5×5 Color Matrix Filter (Windows Magnification API)**: Hardware-accelerated **Soft**, **Paper**, **Green**, and **Night** presets that apply smoothly without flickering or interfering with screenshots of standard content.
- **Software Dimmer Overlay**: Additional `0%–75%` click-through dimming for dark rooms beyond minimum hardware backlight.
- **Hardware Backlight Sync (WMI + DDC/CI)**: Automatically dims/restores your internal laptop panel (WMI) and external monitors (DDC/CI), strictly skipping the E-Ink display.
- **Windows Night Light Integration**: Automatically disables Night Light when docked to E-Ink and restores your preferred warmth (`0–100`) and Dark Mode on LCD.
- **Time-of-Day Circadian Schedule**: Smooth automatic curves (**Standard 07:00–20:00**, **Early 07:00–19:00**, **Late 08:00–22:00**) adjusting tint, dimming, backlight, and Night Light warmth throughout the day.

### Native Windows 11 Experience
- **Compact 3-Tab Fluent UI**: Follows Windows 11 dark/light mode, system accent color, DWM rounded corners, and automatically switches to high-contrast black-and-white styling when E-Ink High Contrast is active.
- **Built-in Bilingual UI**: Automatically follows system language (`English` / `简体中文`) with instant live switching in Settings.

---

## Quick Start

1. Download **`EInkDock.exe`** (or the portable `.zip`) from [Releases](../../releases).
2. Double-click `EInkDock.exe` — no installer or admin elevation required.
3. Click the system tray icon to open the control center:
   - Go to **Settings** → verify **Monitor** is `Auto-detect` (or choose your exact monitor from the dropdown and click **Refresh** if needed).
   - Enable **Auto Switch** (and optionally **Start with Windows**).
4. Plug or unplug your E-Ink display — EInkDock handles the rest automatically.

> **Portable & Safe Storage**: Preferences and recovery snapshots are saved in a local `state/` folder beside `EInkDock.exe` (or automatically fall back to `%LocalAppData%\EInkDock\state` if launched from a read-only directory such as `Program Files`).

---

## Global Hotkeys

| Hotkey | Action |
| :--- | :--- |
| `Ctrl + Alt + I` | Toggle **E-Ink Mode / Normal Mode** |
| `Ctrl + Alt + C` | Toggle **Light Reading / B&W High Contrast** |
| `Ctrl + Alt + G` | Cycle **Text Darken** level (`Off → Medium → Strong → Sharp → Solid`) |
| `Ctrl + Alt + E` | Cycle **LCD Eye Care** preset (`Off → Soft → Paper → Green → Night`) |
| `Ctrl + Alt + R` | Trigger **E-Ink Anti-Ghosting Flush** (Black → White) |

---

## Command-Line Interface

```powershell
# Start silently in the system tray with Auto Switch enabled
.\EInkDock.exe --auto

# Start directly in E-Ink mode or Normal mode
.\EInkDock.exe --ink
.\EInkDock.exe --normal

# Restore all original Windows settings and exit (also signals a running instance)
.\EInkDock.exe --restore

# Export a read-only diagnostic snapshot of current display & theme state
.\EInkDock.exe --diagnose .\diag.xml
```

Built-in offline verification suites (no system modifications):

```powershell
.\EInkDock.exe --verify-ui .\verify\ui
.\EInkDock.exe --verify-eyecare .\verify\eyecare
.\EInkDock.exe --verify-recovery .\verify\recovery
.\EInkDock.exe --verify-stability .\verify\stability
.\EInkDock.exe --verify-cursors .\verify\cursors
.\EInkDock.exe --verify-regressions .\verify\regressions
.\EInkDock.exe --verify-warmth .\verify\warmth
```

---

## Build from Source

No Visual Studio or .NET SDK download needed — Windows includes the .NET Framework 4.x C# compiler (`csc.exe`) out of the box:

```powershell
git clone https://github.com/Cheng120401/EInkDock.git
cd EInkDock
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Build.ps1
```

Output: `dist\EInkDock.exe` (~304 KB, x64) and `dist\EInkDock.exe.sha256`.

---

## Security & Windows SmartScreen Note

- **100% Auditable & Reproducible**: Every release binary is compiled directly from the C# source files in [`src/`](src/) via GitHub Actions with published SHA-256 checksums.
- **Zero Telemetry / Zero Network**: EInkDock makes no outbound network requests and requires no elevated privileges.
- Because open-source community builds are not signed with a paid EV code-signing certificate, Windows SmartScreen may show a warning on first launch — you can inspect the source and build your own binary in ~2 seconds with `scripts/Build.ps1`.

---

## Supported Monitors & Disclaimer

Auto-detection recognizes common EDID/device identifiers for **DASUNG (Paperlike)**, **BOOX / Onyx (Mira / Mira Pro)**, **Bigme**, **Modos**, and generic E-Ink panels, while the manual monitor selector works with **any** display connected to Windows.

*EInkDock is an independent open-source project and is not affiliated with, endorsed by, or sponsored by DASUNG, ONYX/BOOX, Bigme, or Microsoft. All product names and trademarks belong to their respective owners.*

---

## Acknowledgements & License

EInkDock is released under the [MIT License](LICENSE).

Portions of Windows Night Light, DPI scaling, and hardware brightness techniques were informed by open-source community research — see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) for full references.
