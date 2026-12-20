import SwiftUI

struct FlyoutOverlayView: View {
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var audio: AudioBrightnessManager
    @EnvironmentObject var media: MediaPlayerManager
    @EnvironmentObject var system: SystemStatusManager
    @EnvironmentObject var liveActivity: LiveActivityController

    @GestureState private var dragDelta: CGSize = .zero
    @State private var isSeeking: Bool = false
    @State private var seekDraft: Double = 0

    var body: some View {
        let radius = settings.cornerStyle.radius
        let accent = settings.accentColor

        VStack(spacing: 0) {
            if settings.showTopBar {
                topBarView
            }

            switch system.activeMode {
            case .audio:
                audioSection(accent: accent)
                if settings.showMediaCard {
                    Divider()
                        .background(Color.white.opacity(0.14))
                        .padding(.vertical, 8)
                    mediaSection(accent: accent)
                }
            case .brightness:
                brightnessSection(accent: accent)
            case .airplane:
                statusSection(
                    symbol: "airplane",
                    title: t("flyout.airplaneTitle"),
                    subtitle: system.isOfflineOrAirplane ? t("flyout.airplaneOn") : t("flyout.airplaneOff"),
                    isActive: system.isOfflineOrAirplane,
                    pill: system.isOfflineOrAirplane ? t("flyout.on") : t("flyout.off"),
                    accent: accent
                )
            case .capsLock:
                statusSection(
                    symbol: "capslock.fill",
                    title: "Caps Lock",
                    subtitle: system.isCapsLockOn ? t("flyout.capsOn") : t("flyout.capsOff"),
                    isActive: system.isCapsLockOn,
                    pill: system.isCapsLockOn ? t("flyout.on") : t("flyout.off"),
                    accent: accent
                )
            }
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 12)
        .frame(maxWidth: 348)
        .background {
            if settings.useGlassBlur {
                RoundedRectangle(cornerRadius: radius, style: .continuous)
                    .fill(.ultraThinMaterial)
                    .overlay(
                        RoundedRectangle(cornerRadius: radius, style: .continuous)
                            .fill(Color.black.opacity(0.28 * settings.flyoutOpacity))
                    )
            } else {
                RoundedRectangle(cornerRadius: radius, style: .continuous)
                    .fill(Color(uiColor: .secondarySystemBackground).opacity(settings.flyoutOpacity))
            }
        }
        .overlay(
            RoundedRectangle(cornerRadius: radius, style: .continuous)
                .strokeBorder(Color.white.opacity(0.18), lineWidth: 1)
        )
        .shadow(color: Color.black.opacity(0.32), radius: 18, x: 0, y: 10)
        .scaleEffect(settings.flyoutScale)
        .offset(
            x: system.customOffset.width + dragDelta.width,
            y: system.customOffset.height + dragDelta.height
        )
        .gesture(
            DragGesture()
                .updating($dragDelta) { value, state, _ in
                    state = value.translation
                    system.cancelAutoHide()
                }
                .onEnded { value in
                    let nextX = system.customOffset.width + value.translation.width
                    let nextY = system.customOffset.height + value.translation.height
                    system.customOffset.width = min(140, max(-140, nextX))
                    system.customOffset.height = min(140, max(-140, nextY))
                    settings.alignmentPreset = .custom
                }
        )
    }

    private var topBarView: some View {
        HStack(spacing: 8) {
            HStack(spacing: 5) {
                Image(systemName: "line.3.horizontal")
                    .font(.system(size: 11, weight: .semibold))
                Text("ModernFlyouts")
                    .font(.system(size: 11, weight: .medium))
            }
            .foregroundStyle(.secondary)

            Spacer()

            Button {
                withAnimation(.spring()) {
                    system.customOffset = .zero
                    settings.alignmentPreset = .topCenter
                }
            } label: {
                Image(systemName: "arrow.counterclockwise")
                    .font(.system(size: 11, weight: .semibold))
                    .foregroundStyle(.secondary)
                    .frame(width: 24, height: 22)
            }

            Button {
                system.hideFlyout(animated: settings.enableAnimations)
            } label: {
                Image(systemName: "xmark")
                    .font(.system(size: 10, weight: .bold))
                    .foregroundStyle(.secondary)
                    .frame(width: 24, height: 22)
            }
        }
        .padding(.bottom, 6)
    }

    private func audioSection(accent: Color) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack(spacing: 6) {
                Image(systemName: audio.outputDeviceSymbol)
                    .font(.system(size: 12, weight: .semibold))
                    .foregroundStyle(accent)
                Text(audio.outputDeviceName)
                    .font(.system(size: 12, weight: .medium))
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
            }

            HStack(spacing: 10) {
                Button {
                    audio.toggleMute()
                    system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
                    syncLive()
                } label: {
                    Image(systemName: audio.volumeSymbol)
                        .font(.system(size: 17, weight: .semibold))
                        .foregroundStyle(audio.isMuted ? .secondary : .primary)
                        .frame(width: 30, height: 30)
                }

                Slider(
                    value: Binding(
                        get: { audio.volume },
                        set: { val in
                            audio.setVolume(val)
                        }
                    ),
                    in: 0...1,
                    onEditingChanged: { editing in
                        if editing {
                            system.cancelAutoHide()
                        } else {
                            syncLive()
                        }
                    }
                )
                .tint(accent)
                .opacity(audio.isMuted ? 0.45 : 1.0)

                Text(audio.isMuted ? t("flyout.muted") : "\(audio.volumePercent)")
                    .font(.system(size: audio.isMuted ? 12 : 14, weight: .semibold, design: .rounded))
                    .frame(width: 36, alignment: .trailing)
            }
        }
    }

    private func mediaSection(accent: Color) -> some View {
        VStack(spacing: 10) {
            HStack(spacing: 12) {
                VStack(alignment: .leading, spacing: 3) {
                    Text(media.hasActiveMedia ? media.sourceApp : "Apple Music")
                        .font(.system(size: 11, weight: .semibold))
                        .foregroundStyle(accent)

                    Text(media.hasActiveMedia ? media.title : t("flyout.noMedia"))
                        .font(.system(size: 14, weight: .semibold))
                        .lineLimit(1)

                    Text(media.hasActiveMedia ? media.artist : t("flyout.noMediaSub"))
                        .font(.system(size: 12))
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                }

                Spacer()

                ZStack {
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .fill(Color.white.opacity(0.08))
                        .frame(width: 56, height: 56)

                    if let art = media.artwork {
                        Image(uiImage: art)
                            .resizable()
                            .scaledToFill()
                            .frame(width: 56, height: 56)
                            .clipShape(RoundedRectangle(cornerRadius: 10, style: .continuous))
                    } else {
                        Image(systemName: "music.note")
                            .font(.system(size: 22))
                            .foregroundStyle(accent)
                    }
                }
                .overlay(
                    RoundedRectangle(cornerRadius: 10, style: .continuous)
                        .strokeBorder(Color.white.opacity(0.22), lineWidth: 1)
                )
                .opacity(media.isPlaying || !media.hasActiveMedia ? 1.0 : 0.55)
            }

            if media.hasActiveMedia && media.durationSeconds > 1 {
                VStack(spacing: 2) {
                    Slider(
                        value: Binding(
                            get: { isSeeking ? seekDraft : media.elapsedSeconds },
                            set: { val in
                                isSeeking = true
                                seekDraft = val
                            }
                        ),
                        in: 0...max(1, media.durationSeconds),
                        onEditingChanged: { editing in
                            if editing {
                                system.cancelAutoHide()
                            } else {
                                isSeeking = false
                                media.seek(to: seekDraft)
                                syncLive()
                            }
                        }
                    )
                    .tint(accent)

                    HStack {
                        Text(MediaPlayerManager.formatTime(isSeeking ? seekDraft : media.elapsedSeconds))
                        Spacer()
                        Text(MediaPlayerManager.formatTime(media.durationSeconds))
                    }
                    .font(.system(size: 10.5, design: .monospaced))
                    .foregroundStyle(.secondary)
                }
            }

            HStack {
                Button {
                    media.toggleShuffle()
                    system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
                } label: {
                    Image(systemName: "shuffle")
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(media.isShuffleOn ? accent : .secondary)
                        .frame(width: 34, height: 32)
                }

                Spacer()

                Button {
                    media.skipPrevious()
                    system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
                    syncLive()
                } label: {
                    Image(systemName: "backward.end.fill")
                        .font(.system(size: 15))
                        .foregroundStyle(.primary)
                        .frame(width: 36, height: 32)
                }

                Button {
                    media.togglePlayPause()
                    system.triggerHaptic(.medium, enabled: settings.hapticsEnabled)
                    syncLive()
                } label: {
                    Image(systemName: media.isPlaying ? "pause.fill" : "play.fill")
                        .font(.system(size: 17, weight: .bold))
                        .foregroundStyle(.primary)
                        .frame(width: 40, height: 40)
                        .background(
                            Circle()
                                .fill(settings.accentGradient.opacity(0.24))
                                .overlay(Circle().strokeBorder(settings.accentGradient, lineWidth: 1.4))
                        )
                }
                .padding(.horizontal, 6)

                Button {
                    media.skipNext()
                    system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
                    syncLive()
                } label: {
                    Image(systemName: "forward.end.fill")
                        .font(.system(size: 15))
                        .foregroundStyle(.primary)
                        .frame(width: 36, height: 32)
                }

                Spacer()

                Button {
                    media.cycleRepeat()
                    system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
                } label: {
                    Image(systemName: media.repeatMode == 2 ? "repeat.1" : "repeat")
                        .font(.system(size: 13, weight: .semibold))
                        .foregroundStyle(media.repeatMode > 0 ? accent : .secondary)
                        .frame(width: 34, height: 32)
                }
            }
        }
        .padding(11)
        .background(
            RoundedRectangle(cornerRadius: max(4, settings.cornerStyle.radius - 4), style: .continuous)
                .fill(Color.white.opacity(0.06))
                .overlay(
                    RoundedRectangle(cornerRadius: max(4, settings.cornerStyle.radius - 4), style: .continuous)
                        .strokeBorder(Color.white.opacity(0.10), lineWidth: 1)
                )
        )
    }

    private func brightnessSection(accent: Color) -> some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(t("flyout.brightness"))
                .font(.system(size: 12, weight: .medium))
                .foregroundStyle(.secondary)

            HStack(spacing: 10) {
                Image(systemName: "sun.max.fill")
                    .font(.system(size: 18))
                    .foregroundStyle(accent)
                    .frame(width: 30, height: 30)

                Slider(
                    value: Binding(
                        get: { audio.brightness },
                        set: { val in
                            audio.setBrightness(val)
                        }
                    ),
                    in: 0...1,
                    onEditingChanged: { editing in
                        if editing {
                            system.cancelAutoHide()
                        } else {
                            syncLive()
                        }
                    }
                )
                .tint(accent)

                Text("\(audio.brightnessPercent)")
                    .font(.system(size: 14, weight: .semibold, design: .rounded))
                    .frame(width: 36, alignment: .trailing)
            }
        }
    }

    private func statusSection(
        symbol: String,
        title: String,
        subtitle: String,
        isActive: Bool,
        pill: String,
        accent: Color
    ) -> some View {
        HStack(spacing: 12) {
            ZStack {
                Circle()
                    .fill(isActive ? accent.opacity(0.20) : Color.white.opacity(0.08))
                    .frame(width: 38, height: 38)
                Image(systemName: symbol)
                    .font(.system(size: 16, weight: .semibold))
                    .foregroundStyle(isActive ? accent : .secondary)
            }

            VStack(alignment: .leading, spacing: 2) {
                Text(title)
                    .font(.system(size: 14, weight: .semibold))
                Text(subtitle)
                    .font(.system(size: 12))
                    .foregroundStyle(.secondary)
            }

            Spacer()

            Text(pill)
                .font(.system(size: 11, weight: .bold))
                .foregroundStyle(isActive ? Color.black : Color.secondary)
                .padding(.horizontal, 10)
                .padding(.vertical, 4)
                .background(
                    Group {
                        if isActive {
                            Capsule().fill(settings.accentGradient)
                        } else {
                            Capsule().fill(Color.white.opacity(0.12))
                        }
                    }
                )
        }
        .padding(.vertical, 4)
    }

    private func syncLive() {
        if liveActivity.isActivityRunning {
            liveActivity.startOrUpdate(settings: settings, audio: audio, media: media, system: system)
        }
    }

    private func t(_ key: String) -> String {
        LocalizationManager.text(key, languageCode: settings.languageCode)
    }
}
