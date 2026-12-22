# SwiftFlyouts (Fluent Design OSD)

A lightweight, native **C# / WPF** utility for **Windows 10 & Windows 11** (plus a native **SwiftUI iOS** edition) that replaces legacy and bottom-center system hardware indicators (OSD) with modern **Fluent Design** flyouts featuring hardware-accelerated **DWM Acrylic blur**, solid & gradient accent colors, **8 built-in languages**, multi-session media controls, and multi-monitor support.

- **Microsoft Store:** https://apps.microsoft.com/detail/9PGXVFXCM47J
- **GitHub Releases:** https://github.com/nnursultans/ModernFlyouts/releases

## Features

- **Audio & Media (`SMTC`):**
  - Displays the **active audio output device name** with an automatic **Headphones / Speakers / Display** icon and live Bluetooth/headset switch detection.
  - Interactive master volume slider (dimmed when muted), `Mute` toggle, independent **volume key step** & **mouse-wheel step** (`1%`–`10%`).
  - Native Windows `GlobalSystemMediaTransportControlsSessionManager` integration: track title, artist, source app badge, bordered album artwork thumbnail (dimmed on pause), **interactive timeline seekbar with live timecodes**, **multi-player session switcher (`< 1/2 >`)**, circular accent **Play/Pause** button, and `Previous` / `Next` / `Shuffle` / `Repeat` controls.
  - Optional **Show Flyout on Track Change** to automatically display the media card when a new song starts.
- **Windows 11 & OEM Bottom OSD Suppression:**
  - Directly intercepts hardware Volume & Media keys via `WH_KEYBOARD_LL` and drives CoreAudio/`SMTC` natively so Windows 11's bottom volume bar never appears.
  - Real-time `SetWinEventHook` suppression for legacy Windows OSD (`NativeHWNDHost`), Windows 11 bottom brightness pill, Logitech Options+ (`logioptionsplus_agent`), and Lenovo Hotkeys (`FnHotkeyUtility`) bottom popups.
- **System Hardware, Quick Controls & Key Indicators:**
  - **Microphone Control (`CoreAudio`):** live microphone mute/unmute OSD, input gain slider (with mouse-wheel fine-tuning), synchronized default & communications (`Discord`/`Teams`/`Zoom`) mute toggle, and **`Ctrl + Alt + M`** global shortcut.
  - **Touchpad Toggle & OSD:** monitors Precision Touchpad / Synaptics / ELAN status and lets you toggle Touchpad On/Off directly from the flyout, tray menu, or settings.
  - **Airplane Mode Toggle & OSD:** monitors and actively toggles Windows wireless radios (`Wi-Fi`, `Bluetooth`, `MobileBroadband`) while remembering previously active radios.
  - **External Monitors & Display Projection:** detects external monitor connect/disconnect events (HDMI / DisplayPort / USB-C) and provides a 1-click **4-mode Display Projection Switcher** (`PC screen only`, `Duplicate`, `Extend`, `Second screen only`).
  - **Quick Controls Bar in Flyout:** compact Windows 11-style quick action tiles (`Mic`, `Touchpad`, `Airplane`, `Monitors`) right inside the flyout.
  - **Display Brightness:** labeled interactive brightness slider and live hardware backlight monitoring via `WMI`.
  - **Lock Keys:** non-intrusive indicators for `Caps Lock`, `Num Lock`, `Scroll Lock`, and `Insert / Overtype` (ignores `Ctrl+Insert` and `Shift+Insert` clipboard shortcuts).
- **Multi-Language Support (Instant Hot-Switch, No Restart):**
  - Automatic Windows UI language detection (`Auto`) + **8 built-in languages**:
    - English, Русский (Russian), Español (Spanish), Deutsch (German), Français (French), Türkçe (Turkish), 中文 (简体), 日本語 (Japanese).
- **Redesigned Fluent Settings & Personalization:**
  - **Live Flyout Preview** card inside Settings that reacts in real time to theme, accent color, opacity, and scale changes.
  - **Interactive Accent Color Swatches** (Windows DWM Accent Sync + curated solid & gradient Fluent presets), **Adaptive Tab Color & Warm Eye-Care Screen Filter** (`Auto in Browsers & Docs` / `Always On` click-through reading tint), and thin Fluent scrollbars.
  - **Visual 6-Zone Screen Placement Picker** + multi-monitor selection (Primary Monitor, Active Cursor Monitor, or specific display), **millisecond auto-hide timeout** (`200–15000 ms`), and free drag-and-drop via `TopBar`.
  - **Google Account Cloud Settings Sync (`drive.appdata` + PKCE):** optional DPAPI-encrypted Google Drive backup & automatic settings restoration after accidental uninstallation or reinstallation.
  - **No-Activate OSD (`WS_EX_NOACTIVATE`):** never steals focus from full-screen games or active windows.
  - **Quick Shortcuts (`Ctrl + Alt + F` / `Ctrl + Alt + M`)**, **`.mflyout` Presets** (export/import), **`modernflyouts://` URL protocol** (`settings`, `show`, `brightness`, `mic`, `touchpad`, `airplane`, `display`, `pause`, `resume`), and **Windows Default Apps** integration.
  - **About & Diagnostics Page:** quick links to GitHub, rotating error log (`error.log`), settings folder, shortcuts reference, atomic debounced config saves, and one-click Reset to Defaults.
- **Windows 10 & Windows 11 Adaptive Engine:**
  - Full **Windows 10** support (1803–22H2+): adaptive dark title bar (`DWMWA` attributes `20` & `19`), zero-lag drag-safe Win10 Acrylic (`SetWindowCompositionAttribute` with automatic `BlurBehind` while dragging), DPI-aware `SetWindowRgn` rounded corners, selectable **Corner Style** (`Auto`, `Rounded Win 11`, `Sharp Win 10 Classic`), HiDPI `NativeHWNDHost` suppression, and safe `SMTC` guard for pre-1809 builds.
  - Native **Windows 11** `DWMSBT_TRANSIENTWINDOW` Acrylic and `DWMWCP_ROUND` hardware corners.
- **iOS Edition (`iOS/` — SwiftUI + Live Activity & Dynamic Island):**
  - Native **Swift / SwiftUI** app for iOS 16.2+ (`XcodeGen` + automated `macos-14` GitHub Actions `.ipa` builds) featuring Glassmorphism (`.ultraThinMaterial`), Live Activity & Dynamic Island widget (`ModernFlyoutsWidgets`), `AVAudioSession` hardware volume & AirPods/Headphones route detection, `UIScreen` brightness, Apple Music player, 8 languages, and `.mflyout` presets.
- **Windows Setup Installer (`SwiftFlyouts_Setup.exe`) & MSIX:**
  - Self-contained single-file Setup Wizard (with `English` / `Русский` / `中文 (简体)` / `Français` selector), Desktop & Start Menu shortcuts, optional Windows startup launch, silent install mode (`/S`), built-in GitHub update checker inside Settings, and `Uninstall.exe` integrated into **Windows Settings → Installed Apps** & **Default Apps**.

## Download

Grab the latest Windows Setup Installer (`SwiftFlyouts_Setup.exe`), MSIX package (`SwiftFlyouts_<ver>_x64.msix`), Portable executable (`SwiftFlyouts.exe`), or iOS package (`SwiftFlyouts-iOS-unsigned.ipa`) from the [**Releases**](https://github.com/nnursultans/ModernFlyouts/releases) page, or install from the [**Microsoft Store**](https://apps.microsoft.com/detail/9PGXVFXCM47J).

## Building from Source

No external SDKs or NuGet packages are required — the project compiles out of the box using Windows's built-in `.NET Framework 4.8` toolchain (`MSBuild.exe` and `csc.exe`).

### Build Application
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Output executable: `bin\Release\SwiftFlyouts.exe`

### Build Single-File Setup Installer (`SwiftFlyouts_Setup.exe`)
```powershell
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```
Output installer: `dist\SwiftFlyouts_Setup.exe`

## Project Structure

- `Core/` — atomic debounced settings & presets (`AppSettings`), Google Account OAuth 2.0 PKCE + Drive `appDataFolder` sync (`GoogleAccountSync`), 8-language hot-switch engine (`LocalizationManager`), dynamic Light/Dark + adaptive tab theming (`ThemeManager`), Win32/DWM/WinEvent OSD suppressor (`NativeMethods`), Windows Default Apps registration (`ShellRegistration`), rotating crash logger (`Logger`), and `WinRT` async bridge (`WinRtBridge`).
- `Modules/` — system modules for `AudioModule`, `MicrophoneModule`, `MediaModule` (`SMTC` + multi-session + seeking), `BrightnessModule` (`WMI`), `TouchpadModule`, `AirplaneModeModule` (`IRadioManager`), `DisplayMonitorModule` (multi-monitor detection & projection), `EyeCareModule` (foreground app/browser tab monitor), and `LockKeysModule` (`WH_KEYBOARD_LL`).
- `UI/` — `FlyoutWindow`, `SettingsWindow`, `EyeCareOverlayWindow`, and `TrayIconManager`.
- `Installer/` — modular Windows 11 Fluent Setup Wizard (`Setup.Engine.cs`, `Setup.Ui.cs`, `Setup.Xaml.cs`) with atomic rollback, modern Fluent `UninstallerProgram.cs`, multi-resolution `.ico` generator, and packaging script.
- `iOS/` — native Swift / SwiftUI iOS 16.2+ project (`project.yml`, `ModernFlyouts/`, `ModernFlyoutsWidgets/` Live Activity & Dynamic Island, `Shared/`).
- `.github/workflows/ios-build.yml` — automated `macos-latest` Xcode build producing unsigned `.ipa` artifacts.

## License

Released under the [MIT License](LICENSE).
