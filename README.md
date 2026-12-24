# SwiftFlyouts (Fluent Design OSD)

A lightweight, native **C# / WPF** utility for **Windows 10 & Windows 11** (plus a native **SwiftUI iOS** companion in `iOS/`) that replaces legacy and bottom-center system hardware indicators (OSD) with modern **Fluent Design** flyouts featuring hardware-accelerated **DWM Acrylic blur**, solid & gradient accent colors, **8 built-in languages**, multi-session media controls, and multi-monitor support.

- **Microsoft Store:** https://apps.microsoft.com/detail/9PGXVFXCM47J
- **GitHub Releases:** https://github.com/nnursultans/ModernFlyouts/releases

## Supported Operating Systems & Requirements

- **OS:** Windows 10 (1803–22H2) or Windows 11 (21H2–24H2+)
- **Runtime:** `.NET Framework 4.8` (pre-installed on Windows 10 1903+ and Windows 11 — no extra runtime download required)
- **Building from source:** Windows 10/11 built-in `.NET Framework 4.8` (`MSBuild.exe` / `csc.exe`, strict C# 5)
- **Running automated tests:** `.NET SDK 8.0+` (`dotnet test`)

## Features

- **Audio & Media (`CoreAudio` + `SMTC`):**
  - Displays the active audio output device name with automatic Headphones / Speakers / Display icons and live device-switch detection.
  - Interactive master volume slider, `Mute` toggle, independent volume key step & mouse-wheel step (`1%`–`10%`).
  - Native `GlobalSystemMediaTransportControlsSessionManager` integration: track title, artist, source app badge, album artwork, interactive timeline seekbar, multi-player session switcher (`< 1/2 >`), Play/Pause, Previous, Next, Shuffle, and Repeat controls.
- **Windows 10/11 & OEM OSD Suppression:**
  - Intercepts hardware volume and media keys via `WH_KEYBOARD_LL` and suppresses legacy Windows (`NativeHWNDHost`), Windows 11 bottom indicators, Logitech Options+ (`logioptionsplus_agent`), and Lenovo Hotkeys (`FnHotkeyUtility`) popups via `SetWinEventHook`.
- **System Hardware & Quick Controls:**
  - **Microphone Control (`CoreAudio`):** live mute/unmute OSD, input gain slider, and `Ctrl + Alt + M` global shortcut.
  - **Touchpad Toggle & OSD:** monitors Precision Touchpad / Synaptics / Lenovo WMI EC status and toggles Touchpad On/Off.
  - **Airplane Mode Toggle & OSD:** monitors and toggles Windows wireless radios via `IRadioManager` / WinRT `Radio`.
  - **External Monitors & Display Projection:** detects monitor connect/disconnect events and provides a 4-mode Display Projection switcher (`PC screen only`, `Duplicate`, `Extend`, `Second screen only`).
  - **Display Brightness (`WMI`)** and **Lock Keys** (`Caps Lock`, `Num Lock`, `Scroll Lock`, `Insert`).
- **Fluent Personalization & Eye-Care:**
  - 8 built-in languages with instant hot-switching (English, Русский, Español, Deutsch, Français, Türkçe, 中文 (简体), 日本語).
  - Live flyout preview, Windows DWM accent sync + solid/gradient presets, **Adaptive Tab Color & Warm Eye-Care Screen Filter**, multi-monitor placement (`Primary`, `Cursor`, or specific `Screen:N`), and millisecond auto-hide timeout (`650–15000 ms`).
  - **Presets (`.mflyout`)**, **`modernflyouts://` URL protocol**, and optional **Google Account Cloud Settings Sync** (OAuth 2.0 PKCE + Google Drive `appDataFolder`, DPAPI-encrypted locally).
- **Security & Privacy Controls:**
  - XXE-hardened XML parsing (256 KB cap), atomic `settings.xml.bak` backup & recovery, secret-sanitizing rotating logs (`error.log`), signed-manifest + SHA-256 + Authenticode update verification, and a toggle in **Settings → General & Preview** to disable automatic background update checks.

## Installation

1. **Setup Wizard (recommended):** Download `SwiftFlyouts_Setup.exe` from [GitHub Releases](https://github.com/nnursultans/ModernFlyouts/releases) and follow the installer (supports silent `/S` install and clean uninstall via Windows Installed Apps).
2. **Portable:** Download `SwiftFlyouts.exe` and run directly.
3. **Microsoft Store (MSIX):** Install from [Microsoft Store](https://apps.microsoft.com/detail/9PGXVFXCM47J).

## Building from Source

```powershell
# 1. Clean Release build (.NET Framework 4.8 / C# 5)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" ModernFlyouts.csproj /p:Configuration=Release /t:Rebuild /v:minimal

# 2. Build Single-File Setup Installer (optional)
powershell -NoProfile -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```

Outputs: `bin\Release\SwiftFlyouts.exe` and `dist\SwiftFlyouts_Setup.exe`.

## Running Automated Tests

```powershell
dotnet test Tests\SwiftFlyouts.Tests\SwiftFlyouts.Tests.csproj -c Release
```

## Architecture & Technologies

- **Technologies:** C# 5, `.NET Framework 4.8`, WPF, Win32 P/Invoke & DWM (`AccentPolicy` / `DWMSBT_TRANSIENTWINDOW`), COM (`CoreAudio`, `IRadioManager`), WMI (`System.Management`), WinRT (`SMTC`, `Radio`), Windows DPAPI, xUnit (`net48`).
- **Structure:**
  - `App.xaml.cs` — single-instance mutex, IPC named pipe, centralized exception handling, and idempotent shutdown.
  - `Core/` — `AppSettings`, `NativeMethods`, `Logger`, `UpdateChecker`, `GoogleAccountSync`, `ThemeManager`, `LocalizationManager`, `DeviceDetector`, `ShellRegistration`, `WinRtBridge`.
  - `Modules/` — `AudioModule`, `MicrophoneModule`, `MediaModule`, `BrightnessModule`, `TouchpadModule`, `AirplaneModeModule`, `DisplayMonitorModule`, `EyeCareModule`, `LockKeysModule`.
  - `UI/` — `FlyoutWindow`, `SettingsWindow`, `EyeCareOverlayWindow`, `TrayIconManager`.
  - `Installer/` — Fluent Setup Wizard, `UninstallerProgram.cs`, and packaging script.
  - `Tests/SwiftFlyouts.Tests/` — xUnit security and lifecycle test suite.
  - `iOS/` — Swift / SwiftUI iOS 16.2+ companion project.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full architecture overview and Mermaid diagram.

## Documentation & Feedback

- [Architecture Overview](docs/ARCHITECTURE.md)
- [Security Policy](SECURITY.md) — private vulnerability reporting and security architecture
- [Privacy Policy](PRIVACY.md) — exact breakdown of local storage and network connections
- [Contributing Guide](CONTRIBUTING.md) — build instructions, CI checks, and PR guidelines
- [Changelog](CHANGELOG.md)
- **Bug Reports & Feature Requests:** [GitHub Issues](https://github.com/nnursultans/ModernFlyouts/issues)

## License

Released under the [MIT License](LICENSE).
