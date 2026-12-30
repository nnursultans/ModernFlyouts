# Changelog

All notable changes to **SwiftFlyouts** are documented in this file.

## [1.8.3]

### New Features & UI Improvements
- **Windows Taskbar JumpList & CLI Commands (`Core/JumpListHelper.cs`, `App.xaml.cs`):** Added Taskbar JumpList shortcuts for Show Flyout (`/show`), Settings (`/settings`), Reset Position (`/restore`), and Safe Exit (`/exit-safe`) routed through single-instance IPC.
- **Visual Multi-Monitor Picker (`Core/DisplayMonitorLayoutCalculator.cs`, `UI/SettingsWindow.xaml`, `UI/SettingsWindow.xaml.cs`):** Added an interactive proportional monitor map under Position & Display allowing one-click target monitor selection synchronized with `Target Display`.
- **Multi-Session Media Switcher & Stop Button (`Modules/MediaModule.cs`, `UI/FlyoutWindow.xaml`, `UI/FlyoutWindow.xaml.cs`):** Added `SessionNames`, `CanStop`, and `SelectSessionAsync` to `MediaModule`, clickable multi-session switcher pills (`SessionPillsPanel`) when 2+ media players are active, and a `Stop` transport button when supported by the active player.
- **No-Audio-Device Indicator (`UI/FlyoutWindow.xaml.cs`):** Gracefully disables the volume slider and mute button and displays `No audio device` (`--`) when no audio endpoint is available.

### Testing & Attribution
- **Unit Tests (`Tests/SwiftFlyouts.Tests/ModernFlyoutsFeaturesTests.cs`):** Added 12 xUnit tests covering `JumpListHelper`, `DisplayMonitorLayoutCalculator`, and `MediaSessionSnapshot` (95 tests total).
- **Third-Party Attribution (`NOTICE.md`):** Added MIT License attribution for ModernFlyouts design concepts.

## [1.8.2]

### Reliability & Bug Fixes
- **Windows 11 Flyout & Volume Key Handling (`UI/FlyoutWindow.xaml.cs`, `Modules/LockKeysModule.cs`, `Modules/AudioModule.cs`):** Kept the Windows 11 DWM Acrylic surface alive via `DWMWA_CLOAK` to eliminate blank gray flashes on reopen; coalesced rapid volume key deltas in `WH_KEYBOARD_LL` and removed redundant COM/`FindWindowEx` calls; added `IsVolumeInputActive` (600 ms tap grace / 1100 ms hold timeout, tracked even when volume keys pass through to Windows) and cleared `_lastVolumeKeyDownUtcTicks` on `Dispose()`; invalidated cached volume/mute (`_cacheStale`) on `ReconnectEndpoint()` and checked default audio device changes at the start of a new `StepVolume` sequence.
- **Media Controls & Session Tracking (`Modules/MediaModule.cs`, `App.xaml.cs`):** Added `StopAsync()` and wired `VK_MEDIA_STOP` to stop playback instead of toggling play/pause; preserved the selected media session across refreshes by `SourceAppUserModelId`.
- **Single-Instance & OEM OSD Suppression (`App.xaml.cs`):** Guarded `CleanupResources()` with `_isPrimaryInstance` so secondary launches do not disturb the running instance's OSD state; synchronized `SuppressOemOsdWindows` when `HideDefaultWindowsOSD` or `FlyoutsPaused` changes.
- **Installer & Uninstaller (`Installer/Setup.Engine.cs`, `Installer/UninstallerProgram.cs`, `Installer/installer.manifest`, `Properties/AssemblyInfo.cs`):** Removed `%LOCALAPPDATA%\SwiftFlyoutsSync` during full uninstall when deleting settings; updated assembly and installer metadata versions.

### Testing & CI/CD
- **Volume Key Timing Tests (`Tests/SwiftFlyouts.Tests/VolumeKeyTimingTests.cs`):** Added unit tests covering `LockKeysModule.IsVolumeInputActive` tap-grace and key-hold timing windows.
- **iOS CI Runner (`.github/workflows/`):** Switched iOS build jobs from deprecated `macos-15-intel` to `macos-15`.

## [Unreleased]

### Security Hardening
- **Logger Security Hardening (`Core/Logger.cs`):** Added `INFO`, `WARNING`, `ERROR`, and `CRITICAL` levels; centralized `SanitizeMessage` redacting OAuth tokens (`access_token`, `refresh_token`), `client_secret`, `Bearer`/`Authorization` headers, authorization codes, passwords, and email addresses; added 256 KB × 3 log rotation (`error.log.1..3`) with `FileStream.Flush(true)` and thread-safe writes.
- **XML Security Hardening (`Core/AppSettings.cs`, `Core/GoogleAccountSync.cs`):** Replaced all raw `XmlSerializer.Deserialize(Stream)` calls with `DeserializeSafe` / `LoadFromFileSafe` (`DtdProcessing.Prohibit`, `XmlResolver = null`, `MaxCharactersInDocument = 262144`, `MaxCharactersFromEntities = 0`, 256 KB file-size limit) and pre-validated cloud XML before updating `cloud_mirror.xml`.
- **UpdateChecker Security Hardening (`Core/UpdateChecker.cs`):** Replaced `WebClient` with explicit per-redirect HTTPS validation (`AllowAutoRedirect = false`) restricted to official GitHub hosts (blocking HTTP, IP literals, `localhost`, and untrusted domains), strict semantic-version tag validation, fail-closed RSA-SHA256 verification of `SHA256SUMS.txt.sig`, constant-time SHA-256 verification, Win32 `WinVerifyTrust` Authenticode + publisher checks, isolated per-user staging (`%LOCALAPPDATA%\SwiftFlyoutsSync\Updates`), size caps, cancellation support, and `AutoCheckUpdatesEnabled` control.
- **GoogleAccountSync Security Hardening (`Core/GoogleAccountSync.cs`):** Hardened loopback OAuth callback validation (`HTTP GET` only, exact callback path, constant-time `state`, single-use replay protection, auth timeout, `try/finally` `HttpListener` cleanup), automatic `invalid_grant` credential reset without dropping valid tokens on transient network errors, transparent legacy plaintext → DPAPI migration, `GoogleAutoSyncEnabled` enforcement, and centralized `Shutdown()`.

### Reliability & Bug Fixes
- **Application Lifecycle & Thread Safety (`App.xaml.cs`, `Core/NativeMethods.cs`, `Modules/*`, `UI/EyeCareOverlayWindow.cs`):** Added idempotent `CleanupResources()` / `OnExit()` with `_appShutdownCts` cancellation for IPC pipe and background tasks, unsubscribed static event handlers, synchronized `NativeMethods` (`_clippedOemHwnds`, `PidNameCache`), `AirplaneModeModule` (`_trackedRadios`), `TouchpadModule` & `BrightnessModule` (WMI watchers), and `MediaModule` (`_activeSession`), and ensured `EyeCareOverlayWindow` removes its `WndProc` hook and disposes `HwndSource` on close.
- **Exception Handling & Settings Validation (`App.xaml.cs`, `Core/AppSettings.cs`, `Modules/*`):** Added `IsFatalException` check in `DispatcherUnhandledException` (fatal errors are logged as `CRITICAL` and not silently swallowed), wrapped `async void` event handlers, added `AccentColorMode` whitelist, fixed `TargetMonitor` validation to preserve `"Screen:N"` multi-monitor selections, and implemented `SaveAtomicWithBackup` (`settings.xml.bak`) + `LoadWithBackupRecovery`.

### Testing, CI/CD & Documentation
- **Automated Test Suite (`Tests/SwiftFlyouts.Tests`):** Added 76 xUnit unit tests targeting `net48` with mock HTTP transports and fake WMI/MediaSession harnesses covering XML/XXE, Logger sanitization/rotation, UpdateChecker redirects/signatures, Google OAuth/DPAPI, lifecycle/thread safety, and settings recovery.
- **CI/CD & Automation (`.github/`):** Added PR CI workflow (`ci.yml`), hardened `release.yml` (unit tests gate, `SHA256SUMS.txt` + `SHA256SUMS.txt.sig` self-verification, Draft Release gate when unsigned), added `dependabot.yml`, YAML Issue Forms (`bug_report.yml`, `feature_request.yml`, `config.yml`), `pull_request_template.md`, and hardened `.gitignore`.
- **Documentation:** Added `docs/ARCHITECTURE.md` (with Mermaid diagram), `SECURITY.md`, `CONTRIBUTING.md`, updated `PRIVACY.md` and `README.md`.

## [1.7.6]
- Baseline open-source release prior to the security and stability hardening cycle (Windows 10/11 WPF Fluent OSD, hardware modules, Eye-Care adaptive palette, optional Google Account Sync, Setup Installer, MSIX packaging, and SwiftUI iOS companion).
