import Foundation
#if canImport(ActivityKit)
import ActivityKit
#endif

@MainActor
public final class LiveActivityController: ObservableObject {
    @Published public var isActivityRunning: Bool = false
    @Published public var statusMessage: String = ""

    #if canImport(ActivityKit)
    private var currentActivity: Activity<FlyoutActivityAttributes>?
    #endif

    public init() {}

    public func startOrUpdate(
        settings: AppSettings,
        audio: AudioBrightnessManager,
        media: MediaPlayerManager,
        system: SystemStatusManager
    ) {
        #if canImport(ActivityKit)
        guard ActivityAuthorizationInfo().areActivitiesEnabled else {
            statusMessage = "Live Activities disabled in iOS Settings"
            return
        }

        let state = buildState(settings: settings, audio: audio, media: media, system: system)
        let content = ActivityContent(state: state, staleDate: nil)

        if let activity = currentActivity {
            Task {
                await activity.update(content)
            }
            isActivityRunning = true
            return
        }

        do {
            let attributes = FlyoutActivityAttributes(sessionId: UUID().uuidString)
            let activity = try Activity.request(
                attributes: attributes,
                content: content,
                pushType: nil
            )
            currentActivity = activity
            isActivityRunning = true
            statusMessage = ""
        } catch {
            statusMessage = error.localizedDescription
            isActivityRunning = false
        }
        #endif
    }

    public func stop() {
        #if canImport(ActivityKit)
        guard let activity = currentActivity else {
            isActivityRunning = false
            return
        }
        Task {
            let finalContent = ActivityContent(state: activity.content.state, staleDate: nil)
            await activity.end(finalContent, dismissalPolicy: .immediate)
            self.currentActivity = nil
            self.isActivityRunning = false
        }
        #endif
    }

    #if canImport(ActivityKit)
    private func buildState(
        settings: AppSettings,
        audio: AudioBrightnessManager,
        media: MediaPlayerManager,
        system: SystemStatusManager
    ) -> FlyoutActivityAttributes.ContentState {
        let lang = settings.languageCode
        let statusTitle: String
        let statusSub: String
        let active: Bool

        switch system.activeMode {
        case .airplane:
            statusTitle = LocalizationManager.text("flyout.airplaneTitle", languageCode: lang)
            statusSub = system.isOfflineOrAirplane
                ? LocalizationManager.text("flyout.airplaneOn", languageCode: lang)
                : LocalizationManager.text("flyout.airplaneOff", languageCode: lang)
            active = system.isOfflineOrAirplane
        case .capsLock:
            statusTitle = "Caps Lock"
            statusSub = system.isCapsLockOn
                ? LocalizationManager.text("flyout.capsOn", languageCode: lang)
                : LocalizationManager.text("flyout.capsOff", languageCode: lang)
            active = system.isCapsLockOn
        default:
            statusTitle = audio.outputDeviceName
            statusSub = media.hasActiveMedia ? media.artist : ""
            active = !audio.isMuted
        }

        return FlyoutActivityAttributes.ContentState(
            mode: system.activeMode.rawValue,
            volumePercent: audio.volumePercent,
            isMuted: audio.isMuted,
            brightnessPercent: audio.brightnessPercent,
            deviceName: audio.outputDeviceName,
            deviceSymbol: audio.outputDeviceSymbol,
            trackTitle: media.hasActiveMedia ? media.title : "",
            trackArtist: media.hasActiveMedia ? media.artist : "",
            isPlaying: media.isPlaying,
            progress: media.progressFraction,
            statusTitle: statusTitle,
            statusSubtitle: statusSub,
            statusActive: active,
            accentHex: settings.accentPreset.hex
        )
    }
    #endif
}
