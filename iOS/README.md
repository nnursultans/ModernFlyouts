# ModernFlyouts for iOS (SwiftUI + Live Activity)

Native **Swift / SwiftUI** iOS 16.2+ edition of **ModernFlyouts** with Glassmorphism (`.ultraThinMaterial`), **Live Activity & Dynamic Island**, **9 built-in languages**, interactive media controls, `.mflyout` presets, and automated **GitHub Actions** `.ipa` builds.

## Features

- **Audio & Brightness HUD:**
  - Observes real iPhone hardware volume (`AVAudioSession.outputVolume`) and adjusts system volume via `MPVolumeView`.
  - Automatically detects audio output routes (**AirPods**, **Headphones**, **AirPlay**, **CarPlay**, **Built-in Speaker**) with matching SF Symbols.
  - Real screen brightness monitoring and slider control (`UIScreen.main.brightness`).
- **Media Player Card:**
  - Integrates with `MPMusicPlayerController.systemMusicPlayer` (Apple Music track title, artist, artwork, interactive seekbar, Play/Pause, Next, Previous, Shuffle, Repeat) + built-in Demo Player mode.
- **Lock Screen Live Activity & Dynamic Island:**
  - Dedicated `WidgetKit` / `ActivityKit` extension (`ModernFlyoutsWidgets`) displaying live volume, brightness, audio route, and track progress in the Dynamic Island (Compact, Minimal, Expanded) and Lock Screen banner.
- **Fluent Personalization & 9 Languages:**
  - Instant hot-switch across **English, Русский, Қазақша, Español, Deutsch, Français, Türkçe, 中文 (简体), and 日本語** (+ System Auto).
  - Live Preview card, 7 interactive Accent Color swatches, Dark/Light/System themes, Glass blur toggle, Opacity & Scale sliders, Rounded (iOS/Win 11) vs Sharp (Win 10) corners, 6-Zone screen anchor picker, and free drag-and-drop.
  - `.mflyout` preset Export/Import (Files app / AirDrop) and `modernflyouts://` URL deep links (`show`, `brightness`, `appearance`, `modules`, `about`).

> **Note on iOS Sandbox:** Apple does not permit App Store / non-jailbroken apps to draw floating system-wide overlays over other apps or replace iOS's built-in volume HUD globally. Inside the app, ModernFlyouts responds directly to hardware volume buttons, and via **Live Activity / Dynamic Island** it stays visible on your Lock Screen and Dynamic Island.

## How to Build

### Option 1 — Build `.ipa` Automatically on GitHub Actions (No Mac Required)
1. Push this folder to a GitHub repository.
2. Open the **Actions** tab → run **Build iOS (.ipa)** on `macos-14`.
3. Download the compiled **`ModernFlyouts-iOS-unsigned.ipa`** artifact and sideload via AltStore, SideStore, Sideloadly, or TrollStore.

### Option 2 — Build Locally on macOS with Xcode
```bash
brew install xcodegen
xcodegen generate
open ModernFlyouts.xcodeproj
```
Select your iPhone / Simulator in Xcode and press **Run (`Cmd + R`)**.
