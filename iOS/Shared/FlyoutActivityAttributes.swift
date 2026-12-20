import Foundation
#if canImport(ActivityKit)
import ActivityKit

public struct FlyoutActivityAttributes: ActivityAttributes {
    public struct ContentState: Codable, Hashable {
        public var mode: String           // "audio", "brightness", "airplane", "lockkey"
        public var volumePercent: Int
        public var isMuted: Bool
        public var brightnessPercent: Int
        public var deviceName: String
        public var deviceSymbol: String
        public var trackTitle: String
        public var trackArtist: String
        public var isPlaying: Bool
        public var progress: Double
        public var statusTitle: String
        public var statusSubtitle: String
        public var statusActive: Bool
        public var accentHex: String

        public init(
            mode: String = "audio",
            volumePercent: Int = 50,
            isMuted: Bool = false,
            brightnessPercent: Int = 75,
            deviceName: String = "iPhone",
            deviceSymbol: String = "speaker.wave.2.fill",
            trackTitle: String = "",
            trackArtist: String = "",
            isPlaying: Bool = false,
            progress: Double = 0,
            statusTitle: String = "",
            statusSubtitle: String = "",
            statusActive: Bool = false,
            accentHex: String = "#60CDFF"
        ) {
            self.mode = mode
            self.volumePercent = volumePercent
            self.isMuted = isMuted
            self.brightnessPercent = brightnessPercent
            self.deviceName = deviceName
            self.deviceSymbol = deviceSymbol
            self.trackTitle = trackTitle
            self.trackArtist = trackArtist
            self.isPlaying = isPlaying
            self.progress = progress
            self.statusTitle = statusTitle
            self.statusSubtitle = statusSubtitle
            self.statusActive = statusActive
            self.accentHex = accentHex
        }
    }

    public var sessionId: String

    public init(sessionId: String = "modernflyouts-live-hud") {
        self.sessionId = sessionId
    }
}
#endif
