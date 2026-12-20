import SwiftUI

@main
struct ModernFlyoutsApp: App {
    @StateObject private var settings = AppSettings.shared
    @StateObject private var audio = AudioBrightnessManager()
    @StateObject private var media = MediaPlayerManager()
    @StateObject private var system = SystemStatusManager()
    @StateObject private var liveActivity = LiveActivityController()
    @State private var selectedTab: Int = 0

    var body: some Scene {
        WindowGroup {
            ContentView(selectedTab: $selectedTab)
                .environmentObject(settings)
                .environmentObject(audio)
                .environmentObject(media)
                .environmentObject(system)
                .environmentObject(liveActivity)
                .preferredColorScheme(settings.themeMode.colorScheme)
                .tint(settings.accentColor)
                .background(HiddenSystemVolumeBridge(manager: audio).frame(width: 1, height: 1))
                .onAppear {
                    wireSystemCallbacks()
                }
                .onOpenURL { url in
                    handleIncomingURL(url)
                }
        }
    }

    private func wireSystemCallbacks() {
        audio.onHardwareVolumeChanged = { _ in
            guard settings.audioEnabled else { return }
            system.showFlyout(mode: .audio, settings: settings)
            syncLiveActivityIfNeeded()
        }

        audio.onHardwareBrightnessChanged = { _ in
            guard settings.brightnessEnabled else { return }
            system.showFlyout(mode: .brightness, settings: settings)
            syncLiveActivityIfNeeded()
        }

        media.onTrackChanged = {
            guard settings.showOnTrackChange && settings.audioEnabled && settings.showMediaCard else { return }
            system.showFlyout(mode: .audio, settings: settings)
            syncLiveActivityIfNeeded()
        }

        system.onAirplaneStateChanged = { _ in
            guard settings.airplaneEnabled else { return }
            system.showFlyout(mode: .airplane, settings: settings)
            syncLiveActivityIfNeeded()
        }
    }

    private func syncLiveActivityIfNeeded() {
        if liveActivity.isActivityRunning {
            liveActivity.startOrUpdate(settings: settings, audio: audio, media: media, system: system)
        }
    }

    private func handleIncomingURL(_ url: URL) {
        if url.isFileURL && url.pathExtension.lowercased() == "mflyout" {
            let accessed = url.startAccessingSecurityScopedResource()
            defer { if accessed { url.stopAccessingSecurityScopedResource() } }
            if let data = try? Data(contentsOf: url), settings.applyPreset(from: data) {
                selectedTab = 0
                system.showFlyout(mode: .audio, settings: settings)
            }
            return
        }

        guard url.scheme?.lowercased() == "modernflyouts" else { return }
        let host = (url.host ?? "").lowercased()
        switch host {
        case "show", "audio":
            selectedTab = 0
            system.showFlyout(mode: .audio, settings: settings)
        case "brightness":
            selectedTab = 0
            system.showFlyout(mode: .brightness, settings: settings)
        case "appearance":
            selectedTab = 1
        case "modules", "layout":
            selectedTab = 2
        case "settings", "about":
            selectedTab = 3
        default:
            selectedTab = 0
        }
    }
}
