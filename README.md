# ModernFlyouts (Fluent Design OSD)

A lightweight, native **C# / WPF** utility for **Windows 10 & Windows 11** that replaces legacy system hardware indicators (OSD) with modern **Fluent Design** flyouts featuring hardware-accelerated **DWM Acrylic blur** and rich media transport controls.

## Features

- **Audio & Media (`SMTC`):**
  - Interactive master volume slider, `Mute` toggle, and mouse-wheel volume adjustment directly over the flyout.
  - Native Windows `GlobalSystemMediaTransportControlsSessionManager` integration: track title, artist, source media app badge, album artwork thumbnail, timeline progress bar, and playback controls (`Play/Pause`, `Previous`, `Next`, `Shuffle`, `Repeat`).
- **System Hardware & Key Indicators:**
  - **Display Brightness:** interactive brightness slider and live hardware backlight monitoring via `WMI`.
  - **Airplane Mode:** monitors Windows wireless radios (`Wi-Fi`, `Bluetooth`, `MobileBroadband`) for Airplane Mode state changes.
  - **Lock Keys:** non-intrusive indicators for `Caps Lock`, `Num Lock`, `Scroll Lock`, and `Insert / Overtype` (ignores `Ctrl+Insert` and `Shift+Insert` clipboard shortcuts).
- **Fluent Design & Customization:**
  - Native **Acrylic** backdrop blur (`DWM`) and Windows 11 rounded corners.
  - **No-Activate OSD (`WS_EX_NOACTIVATE`):** clicking media controls or dragging sliders never steals focus from full-screen games or active windows.
  - **TopBar & Placement:** freely drag the flyout anywhere on screen or snap to 6 alignment presets (`Top Left`, `Bottom Center` Windows 11 style, etc.).
  - Automatic sync with Windows Light/Dark theme, adjustable tint opacity, customizable auto-hide timeout (pauses while hovering), and per-module toggles.
  - System Tray integration and a full Settings window with one-click **Interactive Module Previews**.
- **Windows Setup Installer (`ModernFlyouts_Setup.exe`):**
  - Self-contained single-file Setup Wizard with Desktop & Start Menu shortcuts, optional Windows startup launch, silent install mode (`/S`), and a dedicated `Uninstall.exe` integrated into **Windows Settings → Installed Apps**.

## Download

Grab the ready-to-run Windows Installer (`ModernFlyouts_Setup.exe`) or Portable executable (`ModernFlyouts.exe`) from the [**Releases**](https://github.com/nnursultans/ModernFlyouts/releases) page.

## Building from Source

No external SDKs or NuGet packages are required — the project compiles out of the box using Windows's built-in `.NET Framework 4.8` toolchain (`MSBuild.exe` and `csc.exe`).

### Build Application
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Output executable: `bin\Release\ModernFlyouts.exe`

### Build Single-File Setup Installer (`ModernFlyouts_Setup.exe`)
```powershell
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```
Output installer: `dist\ModernFlyouts_Setup.exe`

## Project Structure

- `Core/` — persistent configuration (`AppSettings`), dynamic Light/Dark theme resources (`ThemeManager`), Win32/DWM P/Invoke (`NativeMethods`), and `WinRT` async bridge (`WinRtBridge`).
- `Modules/` — system modules for `AudioModule`, `MediaModule` (`SMTC`), `BrightnessModule` (`WMI`), `AirplaneModeModule` (`Radios`), and `LockKeysModule` (`WH_KEYBOARD_LL`).
- `UI/` — `FlyoutWindow`, `SettingsWindow`, and `TrayIconManager`.
- `Installer/` — multi-resolution `.ico` generator, `SetupWizardProgram.cs`, `UninstallerProgram.cs`, and packaging script.
