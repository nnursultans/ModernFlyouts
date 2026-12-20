import Foundation
import MediaPlayer
import SwiftUI
import UIKit

public final class MediaPlayerManager: ObservableObject {
    @Published public var hasActiveMedia: Bool = false
    @Published public var isDemoMode: Bool = false
    @Published public var sourceApp: String = "Apple Music"
    @Published public var title: String = ""
    @Published public var artist: String = ""
    @Published public var artwork: UIImage?
    @Published public var isPlaying: Bool = false
    @Published public var isShuffleOn: Bool = false
    @Published public var repeatMode: Int = 0 // 0: off, 1: all, 2: one
    @Published public var elapsedSeconds: Double = 0
    @Published public var durationSeconds: Double = 0

    public var onTrackChanged: (() -> Void)?

    private let player = MPMusicPlayerController.systemMusicPlayer
    private var ticker: Timer?
    private var lastTrackKey: String = ""

    private struct DemoTrack {
        let title: String
        let artist: String
        let duration: Double
    }

    private let demoPlaylist: [DemoTrack] = [
        DemoTrack(title: "Midnight Fluent", artist: "ModernFlyouts Audio", duration: 214),
        DemoTrack(title: "Acrylic Horizon", artist: "Glasswave Collective", duration: 186),
        DemoTrack(title: "Dynamic Island Pulse", artist: "SwiftUI Sessions", duration: 242)
    ]
    private var demoIndex: Int = 0

    public init() {
        player.beginGeneratingPlaybackNotifications()
        NotificationCenter.default.addObserver(
            self,
            selector: #selector(syncFromSystemMusic),
            name: .MPMusicPlayerControllerNowPlayingItemDidChange,
            object: player
        )
        NotificationCenter.default.addObserver(
            self,
            selector: #selector(syncFromSystemMusic),
            name: .MPMusicPlayerControllerPlaybackStateDidChange,
            object: player
        )

        syncFromSystemMusic()
        startTicker()
    }

    deinit {
        ticker?.invalidate()
        player.endGeneratingPlaybackNotifications()
        NotificationCenter.default.removeObserver(self)
    }

    private func startTicker() {
        ticker?.invalidate()
        ticker = Timer.scheduledTimer(withTimeInterval: 0.5, repeats: true) { [weak self] _ in
            guard let self = self else { return }
            guard UIApplication.shared.applicationState == .active else { return }
            if self.isDemoMode {
                if self.isPlaying && self.durationSeconds > 0 {
                    self.elapsedSeconds += 0.5
                    if self.elapsedSeconds >= self.durationSeconds {
                        if self.repeatMode == 2 {
                            self.elapsedSeconds = 0
                        } else {
                            self.skipNext()
                        }
                    }
                }
            } else if self.hasActiveMedia && self.isPlaying {
                let current = self.player.currentPlaybackTime
                if current.isFinite && current >= 0 {
                    self.elapsedSeconds = min(self.durationSeconds, current)
                }
            }
        }
    }

    @objc public func syncFromSystemMusic() {
        DispatchQueue.main.async { [weak self] in
            guard let self = self else { return }
            guard let item = self.player.nowPlayingItem else {
                if !self.isDemoMode {
                    self.hasActiveMedia = false
                    self.isPlaying = false
                }
                return
            }

            self.isDemoMode = false
            self.hasActiveMedia = true
            self.sourceApp = "Apple Music"
            let newTitle = item.title ?? "Unknown Track"
            let newArtist = item.artist ?? item.albumTitle ?? "Apple Music"
            let key = "\(newTitle)|\(newArtist)"
            let trackChanged = key != self.lastTrackKey

            self.title = newTitle
            self.artist = newArtist
            self.durationSeconds = max(0, item.playbackDuration)
            let pos = self.player.currentPlaybackTime
            self.elapsedSeconds = (pos.isFinite && pos >= 0) ? min(self.durationSeconds, pos) : 0
            self.isPlaying = self.player.playbackState == .playing
            self.isShuffleOn = self.player.shuffleMode != .off && self.player.shuffleMode != .default
            switch self.player.repeatMode {
            case .all: self.repeatMode = 1
            case .one: self.repeatMode = 2
            default:   self.repeatMode = 0
            }
            if trackChanged || self.artwork == nil {
                self.artwork = item.artwork?.image(at: CGSize(width: 120, height: 120))
            }

            if !self.lastTrackKey.isEmpty && trackChanged && self.isPlaying {
                self.onTrackChanged?()
            }
            self.lastTrackKey = key
        }
    }

    public func activateDemoTrack() {
        isDemoMode = true
        hasActiveMedia = true
        sourceApp = "Demo Player"
        applyDemoIndex(demoIndex)
        isPlaying = true
    }

    private func applyDemoIndex(_ index: Int) {
        let track = demoPlaylist[index % demoPlaylist.count]
        title = track.title
        artist = track.artist
        durationSeconds = track.duration
        elapsedSeconds = min(42, track.duration * 0.25)
        artwork = nil
    }

    public func togglePlayPause() {
        if isDemoMode {
            isPlaying.toggle()
            return
        }
        if !hasActiveMedia {
            activateDemoTrack()
            return
        }
        if player.playbackState == .playing {
            player.pause()
        } else {
            player.play()
        }
        syncFromSystemMusic()
    }

    public func skipNext() {
        if isDemoMode {
            demoIndex = (demoIndex + 1) % demoPlaylist.count
            applyDemoIndex(demoIndex)
            onTrackChanged?()
            return
        }
        player.skipToNextItem()
    }

    public func skipPrevious() {
        if isDemoMode {
            demoIndex = (demoIndex - 1 + demoPlaylist.count) % demoPlaylist.count
            applyDemoIndex(demoIndex)
            onTrackChanged?()
            return
        }
        player.skipToPreviousItem()
    }

    public func seek(to seconds: Double) {
        let clamped = min(durationSeconds, max(0, seconds))
        elapsedSeconds = clamped
        if !isDemoMode && hasActiveMedia {
            player.currentPlaybackTime = clamped
        }
    }

    public func toggleShuffle() {
        isShuffleOn.toggle()
        if !isDemoMode && hasActiveMedia {
            player.shuffleMode = isShuffleOn ? .songs : .off
        }
    }

    public func cycleRepeat() {
        repeatMode = (repeatMode + 1) % 3
        if !isDemoMode && hasActiveMedia {
            switch repeatMode {
            case 1:  player.repeatMode = .all
            case 2:  player.repeatMode = .one
            default: player.repeatMode = .none
            }
        }
    }

    public var progressFraction: Double {
        guard durationSeconds > 1 else { return 0 }
        return min(1.0, max(0.0, elapsedSeconds / durationSeconds))
    }

    public static func formatTime(_ seconds: Double) -> String {
        let total = max(0, Int(seconds.rounded()))
        let mins = total / 60
        let secs = total % 60
        return String(format: "%d:%02d", mins, secs)
    }
}
