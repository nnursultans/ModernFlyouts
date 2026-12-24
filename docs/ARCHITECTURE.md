# SwiftFlyouts Architecture

This document describes the actual runtime architecture of **SwiftFlyouts** (`.NET Framework 4.8`, WPF, C# 5) and its companion Installer and test suite.

## High-Level Component Diagram

```mermaid
flowchart TD
    App["App.xaml.cs (WPF Entry, Single-Instance Mutex, IPC Pipe, Lifecycle)"]
    Core["Core/ (AppSettings, ThemeManager, LocalizationManager, DeviceDetector, ShellRegistration, WinRtBridge)"]
    Native["Core/NativeMethods.cs (Win32 P/Invoke, DWM Acrylic, SetWinEventHook OSD Suppression)"]
    Logger["Core/Logger.cs (INFO/WARNING/ERROR/CRITICAL, Secret Sanitization, 256 KB x 3 Rotation)"]
    Updater["Core/UpdateChecker.cs (HTTPS + Redirect Validation, RSA-SHA256 Manifest, SHA-256, WinVerifyTrust)"]
    GSync["Core/GoogleAccountSync.cs (OAuth 2.0 Loopback PKCE, DPAPI Vault, Drive appDataFolder)"]
    Modules["Modules/ (Audio, Media, Microphone, Brightness, Touchpad, AirplaneMode, DisplayMonitor, EyeCare, LockKeys)"]
    UI["UI/ (FlyoutWindow, SettingsWindow, EyeCareOverlayWindow, TrayIconManager)"]
    Installer["Installer/ (Fluent Setup Wizard + Uninstaller + build_installer.ps1)"]
    Tests["Tests/SwiftFlyouts.Tests (xUnit on net48, Mock HTTP & Lifecycle Tests)"]

    App --> Core
    App --> Native
    App --> Modules
    App --> UI
    App --> Updater
    App --> GSync
    App --> Logger

    Modules --> Native
    Modules --> Core
    Modules --> Logger

    UI --> Core
    UI --> Modules
    UI --> Updater
    UI --> GSync

    Core --> Logger
    Updater --> Logger
    GSync --> Logger
    GSync --> Core

    Tests -.-> Core
    Tests -.-> Modules
    Tests -.-> UI
    Installer -.-> App
```

## Component Responsibilities

### 1. WPF Application (`App.xaml.cs`)
- **Single-instance coordination:** Acquires a local `Mutex` (`Local\ModernFlyouts_FluentOSD_SingleInstance`). Secondary launches forward command-line payloads (`modernflyouts://...`, `.mflyout` preset paths, or `OPEN_SETTINGS`) over an asynchronous `NamedPipeServerStream` (`ModernFlyouts_IPC_Pipe_v1`).
- **Centralized exception handling:** Handles `DispatcherUnhandledException` (rethrows fatal exceptions via `IsFatalException`, logs recoverable ones), `AppDomain.UnhandledException`, and `TaskScheduler.UnobservedTaskException`.
- **Idempotent shutdown (`CleanupResources` / `OnExit` / `OnSessionEnding`):** Cancels `_appShutdownCts`, closes the active IPC pipe, unsubscribes static events (`AppSettings.SettingsChanged`, `NativeMethods.OemHotkeyOsdDetected`), flushes pending settings, calls `GoogleAccountSync.Shutdown()`, stops Win32 OSD hooks, and disposes all hardware modules.

### 2. Core Layer (`Core/`)
- **`AppSettings.cs`:** Configuration model and XML persistence (`%APPDATA%\ModernFlyoutsClone\settings.xml`). Uses `DeserializeSafe` (`DtdProcessing.Prohibit`, `XmlResolver = null`, 256 KB hard limit), strict `ClampValues()` validation (including `TargetMonitor` `Screen:N` and `AccentColorMode` whitelist), and atomic `SaveAtomicWithBackup` (`settings.xml.bak`) with automatic recovery (`LoadWithBackupRecovery`).
- **`NativeMethods.cs`:** Win32 P/Invoke layer for Windows 10/11 DWM Acrylic/Mica blur, dark title bars, `DWMWA_CLOAK` zero-flash rendering, and `SetWinEventHook` suppression of legacy Windows/OEM OSD windows with thread-safe `_clippedOemHwnds` and `PidNameCache` synchronization.
- **`Logger.cs`:** Thread-safe centralized logger supporting `INFO`, `WARNING`, `ERROR`, `CRITICAL`. Automatically redacts OAuth tokens, `Bearer`/`Authorization` headers, `client_secret`, authorization codes, passwords, and email addresses via `SanitizeMessage(string)`. Rotates `error.log` at 256 KB up to 3 archives (`error.log.1..3`) with `FileStream.Flush(true)`.
- **`UpdateChecker.cs`:** Checks GitHub Releases via API with a rate-limit-free `HEAD` redirect fallback. Validates every redirect hop against official HTTPS GitHub hosts (blocking HTTP, IP literals, `localhost`, and untrusted domains). Enforces fail-closed RSA-SHA256 verification of `SHA256SUMS.txt.sig`, constant-time SHA-256 verification of the installer, and Win32 `WinVerifyTrust` Authenticode + publisher checks. Stages downloads in `%LOCALAPPDATA%\SwiftFlyoutsSync\Updates\`.
- **`GoogleAccountSync.cs`:** Optional Google Account OAuth 2.0 (RFC 8252 loopback `HttpListener` + RFC 7636 PKCE S256) and Google Drive `appDataFolder` sync. Validates `HTTP GET`, exact callback path, constant-time `state`, single-use callback consumption, and auth timeout. Encrypts tokens at rest via Windows DPAPI (`CurrentUser`) with transparent migration of legacy plaintext files, handles `invalid_grant` revocation without losing valid tokens on transient network errors, and respects `GoogleAutoSyncEnabled` and `Shutdown()`.
- **`ThemeManager.cs`, `LocalizationManager.cs`, `DeviceDetector.cs`, `ShellRegistration.cs`, `WinRtBridge.cs`:** Dynamic Light/Dark + adaptive accent theming, 8-language runtime hot-switching, Laptop/Desktop PC detection, Windows Default Apps registration, and `.NET 4.8` WinRT `IAsyncOperation<T>` bridging.

### 3. Hardware & System Modules (`Modules/`)
- **`AudioModule.cs` / `MicrophoneModule.cs`:** CoreAudio COM endpoints for master volume, mute, input gain, and device-change notifications.
- **`MediaModule.cs`:** WinRT `GlobalSystemMediaTransportControlsSessionManager` bridge with synchronized session swapping (`_sessionGate`) and post-`Dispose` callback guards.
- **`BrightnessModule.cs` / `TouchpadModule.cs`:** WMI backlight monitoring (`WmiMonitorBrightnessEvent`) and Precision Touchpad / Lenovo WMI EC lock watchers with synchronized lifecycle locks (`_watcherGate`).
- **`AirplaneModeModule.cs`:** Native `IRadioManager` COM interface + WinRT `Radio` fallback with synchronized `_trackedRadios`.
- **`DisplayMonitorModule.cs`:** Multi-monitor detection and 4-mode projection switcher (`PC screen only`, `Duplicate`, `Extend`, `Second screen only`).
- **`EyeCareModule.cs`:** Monitors active foreground window context in memory to adapt accent palettes and toggle the warm reading overlay.
- **`LockKeysModule.cs`:** Low-level keyboard hook (`WH_KEYBOARD_LL`) for volume, media, Caps/Num/Scroll Lock, Insert, and hardware toggle keys (never records or transmits keystrokes).

### 4. UI Layer (`UI/`)
- **`FlyoutWindow.xaml(.cs)`:** Topmost, `WS_EX_NOACTIVATE` Fluent OSD window with live media controls, sliders, and quick action tiles.
- **`SettingsWindow.xaml(.cs)`:** Multi-page Fluent configuration UI with live preview, module toggles, Google Sync management, update checker, and diagnostics links.
- **`EyeCareOverlayWindow.cs`:** Click-through (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE`) warm reading filter overlay with idempotent `HwndSource`/`WndProc` hook cleanup on close.
- **`TrayIconManager.cs`:** System tray icon, context menu, and update balloon notifications.

### 5. Installer (`Installer/`) & Automated Tests (`Tests/SwiftFlyouts.Tests/`)
- **`Installer/`:** Self-contained single-file WPF Setup Wizard (`SwiftFlyouts_Setup.exe`), modern `Uninstall.exe`, multi-resolution `.ico` generator, and `build_installer.ps1`.
- **`Tests/SwiftFlyouts.Tests/`:** xUnit suite targeting `net48` directly referencing the compiled `bin/Release/SwiftFlyouts.exe`, using mock HTTP transports and fake watchers/sessions to verify security and lifecycle invariants without live hardware or external network calls.
