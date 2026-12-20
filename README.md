# SwiftFlyouts (Fluent Design OSD)

A lightweight, native **C# / WPF** utility for **Windows 10 & Windows 11** (plus a native **SwiftUI iOS** edition) that replaces legacy and bottom-center system hardware indicators (OSD) with modern **Fluent Design** flyouts featuring hardware-accelerated **DWM Acrylic blur**, solid & gradient accent colors, **9 built-in languages**, multi-session media controls, and multi-monitor support.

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
- **System Hardware & Key Indicators:**
  - **Display Brightness:** labeled interactive brightness slider and live hardware backlight monitoring via `WMI`.
  - **Airplane Mode:** monitors Windows wireless radios (`Wi-Fi`, `Bluetooth`, `MobileBroadband`).
  - **Lock Keys:** non-intrusive indicators for `Caps Lock`, `Num Lock`, `Scroll Lock`, and `Insert / Overtype` (ignores `Ctrl+Insert` and `Shift+Insert` clipboard shortcuts).
- **Multi-Language Support (Instant Hot-Switch, No Restart):**
  - Automatic Windows UI language detection (`Auto`) + **9 built-in languages**:
    - English, Русский (Russian), Қазақша (Kazakh), Español (Spanish), Deutsch (German), Français (French), Türkçe (Turkish), 中文 (简体), 日本語 (Japanese).
- **Redesigned Fluent Settings & Personalization:**
  - **Live Flyout Preview** card inside Settings that reacts in real time to theme, accent color, opacity, and scale changes.
  - **Interactive Accent Color Swatches** (Windows DWM Accent Sync + 6 curated Fluent color presets) and thin Fluent scrollbars.
  - **Visual 6-Zone Screen Placement Picker** + multi-monitor selection (Primary Monitor, Active Cursor Monitor, or specific display) and free drag-and-drop via `TopBar`.
  - **No-Activate OSD (`WS_EX_NOACTIVATE`):** never steals focus from full-screen games or active windows.
  - **Quick Summon Shortcut (`Ctrl + Alt + F`)**, **`.mflyout` Presets** (export/import), **`modernflyouts://` URL protocol** (`settings`, `settings/appearance`, `settings/modules`, `settings/about`, `show`, `brightness`, `pause`, `resume`), and **Windows Default Apps** integration.
  - **About & Diagnostics Page:** quick links to GitHub, rotating error log (`error.log`), settings folder, shortcuts reference, atomic debounced config saves, and one-click Reset to Defaults.
- **Windows 10 & Windows 11 Adaptive Engine:**
  - Full **Windows 10** support (1803–22H2+): adaptive dark title bar (`DWMWA` attributes `20` & `19`), zero-lag drag-safe Win10 Acrylic (`SetWindowCompositionAttribute` with automatic `BlurBehind` while dragging), DPI-aware `SetWindowRgn` rounded corners, selectable **Corner Style** (`Auto`, `Rounded Win 11`, `Sharp Win 10 Classic`), HiDPI `NativeHWNDHost` suppression, and safe `SMTC` guard for pre-1809 builds.
  - Native **Windows 11** `DWMSBT_TRANSIENTWINDOW` Acrylic and `DWMWCP_ROUND` hardware corners.
- **iOS Edition (`iOS/` — SwiftUI + Live Activity & Dynamic Island):**
  - Native **Swift / SwiftUI** app for iOS 16.2+ (`XcodeGen` + automated `macos-14` GitHub Actions `.ipa` builds) featuring Glassmorphism (`.ultraThinMaterial`), Live Activity & Dynamic Island widget (`ModernFlyoutsWidgets`), `AVAudioSession` hardware volume & AirPods/Headphones route detection, `UIScreen` brightness, Apple Music player, 9 languages, and `.mflyout` presets.
- **Windows Setup Installer (`SwiftFlyouts_Setup.exe`) & MSIX:**
  - Self-contained single-file Setup Wizard (with `English` / `Русский` / `Қазақша` selector), Desktop & Start Menu shortcuts, optional Windows startup launch, silent install mode (`/S`), built-in GitHub update checker inside Settings, and `Uninstall.exe` integrated into **Windows Settings → Installed Apps** & **Default Apps**.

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

- `Core/` — atomic debounced settings & presets (`AppSettings`), 9-language hot-switch engine (`LocalizationManager`), dynamic Light/Dark + Windows Accent theming (`ThemeManager`), Win32/DWM/WinEvent OSD suppressor (`NativeMethods`), Windows Default Apps registration (`ShellRegistration`), rotating crash logger (`Logger`), and `WinRT` async bridge (`WinRtBridge`).
- `Modules/` — system modules for `AudioModule` (CoreAudio + friendly device name), `MediaModule` (`SMTC` + multi-session + seeking), `BrightnessModule` (`WMI`), `AirplaneModeModule` (`Radios`), and `LockKeysModule` (`WH_KEYBOARD_LL` + `Ctrl+Alt+F`).
- `UI/` — `FlyoutWindow`, `SettingsWindow`, and `TrayIconManager`.
- `Installer/` — multi-resolution `.ico` generator, multilingual `SetupWizardProgram.cs`, `UninstallerProgram.cs`, and packaging script.
- `iOS/` — native Swift / SwiftUI iOS 16.2+ project (`project.yml`, `ModernFlyouts/`, `ModernFlyoutsWidgets/` Live Activity & Dynamic Island, `Shared/`).
- `.github/workflows/ios-build.yml` — automated `macos-latest` Xcode build producing unsigned `.ipa` artifacts.

## Code Signing Policy

Free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- **Committers and Reviewers:** [@nnursultans](https://github.com/nnursultans)
- **Approvers:** [@nnursultans](https://github.com/nnursultans)
- **Build Environment:** All release binaries (`SwiftFlyouts.exe`, `SwiftFlyouts_Setup.exe`, `Uninstall.exe`) are built strictly from source on public GitHub Actions runners via [`.github/workflows/release.yml`](.github/workflows/release.yml).
- **Privacy Policy:** This program will not transfer any information to other networked systems unless specifically requested by the user (see [PRIVACY.md](PRIVACY.md)).

## License

Released under the [MIT License](LICENSE).
