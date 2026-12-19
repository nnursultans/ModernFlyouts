# ModernFlyouts (Fluent Design OSD)

A lightweight, native **C# / WPF** utility for **Windows 10 & Windows 11** that replaces legacy system hardware indicators (OSD) with modern **Fluent Design** flyouts featuring hardware-accelerated **DWM Acrylic blur**, **9 built-in languages**, multi-session media controls, and multi-monitor support.

## Features

- **Audio & Media (`SMTC`):**
  - Displays the **active audio output device name** (e.g., Speakers, Headphones, Bluetooth headsets) with automatic switch detection.
  - Interactive master volume slider, `Mute` toggle, and customizable mouse-wheel volume step (`1%`–`10%`) directly over the flyout.
  - Native Windows `GlobalSystemMediaTransportControlsSessionManager` integration: track title, artist, source app badge, album artwork thumbnail, **interactive timeline seekbar with live timecodes**, **multi-player session switcher (`< 1/2 >`)**, and playback controls (`Play/Pause`, `Previous`, `Next`, `Shuffle`, `Repeat`).
- **System Hardware & Key Indicators:**
  - **Display Brightness:** interactive brightness slider and live hardware backlight monitoring via `WMI`.
  - **Airplane Mode:** monitors Windows wireless radios (`Wi-Fi`, `Bluetooth`, `MobileBroadband`).
  - **Lock Keys:** non-intrusive indicators for `Caps Lock`, `Num Lock`, `Scroll Lock`, and `Insert / Overtype` (ignores `Ctrl+Insert` and `Shift+Insert` clipboard shortcuts).
- **Multi-Language Support (Instant Hot-Switch, No Restart):**
  - Automatic Windows UI language detection (`Auto`) + **9 built-in languages**:
    - English, Русский (Russian), Қазақша (Kazakh), Español (Spanish), Deutsch (German), Français (French), Türkçe (Turkish), 中文 (简体), 日本語 (Japanese).
- **Fluent Design & Personalization:**
  - Native **Acrylic** backdrop blur (`DWM`), Windows 11 rounded corners, and custom dark/light Fluent dropdowns.
  - **Windows Accent Color Sync** (`DWM`) + 6 curated Fluent color presets (`Blue`, `Emerald`, `Violet`, `Rose`, `Amber`, `Teal`).
  - **Multi-Monitor Support:** choose Primary Monitor, Active Cursor Monitor, or any specific connected display.
  - **Flyout Scale (`85%`–`125%`)**, customizable opacity, smooth animations toggle, free drag-and-drop (`TopBar`), and 6 alignment presets (`Top Left`, `Bottom Center` Win 11 style, etc.).
  - **No-Activate OSD (`WS_EX_NOACTIVATE`):** clicking controls or dragging sliders never steals focus from full-screen games or active windows.
  - **Quick Summon Shortcut (`Ctrl + Alt + F`):** reveal the Audio & Media flyout anytime without changing system volume.
  - **Presets & Windows Default Apps Integration (`.mflyout` & `modernflyouts://`):**
    - Export and import theme/layout configuration presets as `.mflyout` files.
    - Supports `modernflyouts://settings`, `modernflyouts://show`, `modernflyouts://brightness`, `modernflyouts://pause`, and `modernflyouts://resume` protocol links.
    - Automatically registers in **Windows Settings → Apps → Default apps** (`RegisteredApplications`).
- **Windows Setup Installer (`ModernFlyouts_Setup.exe`):**
  - Self-contained single-file Setup Wizard (with `English` / `Русский` / `Қазақша` selector), Desktop & Start Menu shortcuts, optional Windows startup launch, silent install mode (`/S`), and `Uninstall.exe` integrated into **Windows Settings → Installed Apps**.

## Download

Grab the latest Windows Setup Installer (`ModernFlyouts_Setup.exe`) or Portable executable (`ModernFlyouts.exe`) from the [**Releases**](https://github.com/nnursultans/ModernFlyouts/releases) page.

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

- `Core/` — persistent configuration (`AppSettings`), 9-language hot-switch engine (`LocalizationManager`), dynamic Light/Dark + Windows Accent theming (`ThemeManager`), Win32/DWM P/Invoke (`NativeMethods`), and `WinRT` async bridge (`WinRtBridge`).
- `Modules/` — system modules for `AudioModule` (CoreAudio + friendly device name), `MediaModule` (`SMTC` + multi-session + seeking), `BrightnessModule` (`WMI`), `AirplaneModeModule` (`Radios`), and `LockKeysModule` (`WH_KEYBOARD_LL` + `Ctrl+Alt+F`).
- `UI/` — `FlyoutWindow`, `SettingsWindow`, and `TrayIconManager`.
- `Installer/` — multi-resolution `.ico` generator, multilingual `SetupWizardProgram.cs`, `UninstallerProgram.cs`, and packaging script.
