import SwiftUI

struct ContentView: View {
    @Binding var selectedTab: Int
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var audio: AudioBrightnessManager
    @EnvironmentObject var media: MediaPlayerManager
    @EnvironmentObject var system: SystemStatusManager
    @EnvironmentObject var liveActivity: LiveActivityController

    var body: some View {
        TabView(selection: $selectedTab) {
            FlyoutStudioView()
                .tabItem {
                    Label(t("tab.studio"), systemImage: "rectangle.topthird.inset.filled")
                }
                .tag(0)

            AppearanceSettingsView()
                .tabItem {
                    Label(t("tab.appearance"), systemImage: "paintbrush.fill")
                }
                .tag(1)

            LayoutModulesSettingsView()
                .tabItem {
                    Label(t("tab.layout"), systemImage: "square.grid.2x2.fill")
                }
                .tag(2)

            GeneralAboutView()
                .tabItem {
                    Label(t("tab.general"), systemImage: "gearshape.fill")
                }
                .tag(3)
        }
    }

    private func t(_ key: String) -> String {
        LocalizationManager.text(key, languageCode: settings.languageCode)
    }
}

struct FlyoutStudioView: View {
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var audio: AudioBrightnessManager
    @EnvironmentObject var media: MediaPlayerManager
    @EnvironmentObject var system: SystemStatusManager
    @EnvironmentObject var liveActivity: LiveActivityController

    var body: some View {
        NavigationStack {
            ZStack(alignment: overlayAlignment) {
                ScrollView {
                    VStack(spacing: 18) {
                        // Interactive Wallpaper Canvas showing the Flyout
                        ZStack(alignment: overlayAlignment) {
                            LinearGradient(
                                colors: [
                                    Color(red: 0.16, green: 0.11, blue: 0.36),
                                    Color(red: 0.72, green: 0.24, blue: 0.48),
                                    Color(red: 0.94, green: 0.62, blue: 0.25)
                                ],
                                startPoint: .topLeading,
                                endPoint: .bottomTrailing
                            )
                            .clipShape(RoundedRectangle(cornerRadius: 20, style: .continuous))

                            if system.isFlyoutVisible {
                                FlyoutOverlayView()
                                    .padding(14)
                                    .transition(.opacity.combined(with: .scale(scale: 0.95)))
                            } else {
                                Button {
                                    system.showFlyout(mode: .audio, settings: settings, autoHide: false)
                                } label: {
                                    Label(t("studio.audioMedia"), systemImage: "speaker.wave.2.fill")
                                        .font(.subheadline.weight(.semibold))
                                        .padding(.horizontal, 16)
                                        .padding(.vertical, 10)
                                        .background(.ultraThinMaterial, in: Capsule())
                                }
                                .frame(maxWidth: .infinity, maxHeight: .infinity)
                            }
                        }
                        .frame(minHeight: 330)
                        .padding(.horizontal)

                        // Quick Trigger Buttons
                        VStack(alignment: .leading, spacing: 10) {
                            Text(t("studio.previewTriggers"))
                                .font(.footnote.weight(.semibold))
                                .foregroundStyle(.secondary)
                                .padding(.horizontal, 4)

                            LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                                triggerButton(t("studio.audioMedia"), icon: "speaker.wave.2.fill") {
                                    system.showFlyout(mode: .audio, settings: settings, autoHide: false)
                                    syncLive()
                                }
                                triggerButton(t("studio.brightness"), icon: "sun.max.fill") {
                                    system.showFlyout(mode: .brightness, settings: settings, autoHide: false)
                                    syncLive()
                                }
                                triggerButton(t("studio.airplane"), icon: "airplane") {
                                    system.showFlyout(mode: .airplane, settings: settings, autoHide: false)
                                    syncLive()
                                }
                                triggerButton(t("studio.capsLock"), icon: "capslock.fill") {
                                    system.toggleCapsLockPreview(settings: settings)
                                    syncLive()
                                }
                            }

                            if !media.hasActiveMedia {
                                Button {
                                    media.activateDemoTrack()
                                    system.showFlyout(mode: .audio, settings: settings, autoHide: false)
                                    syncLive()
                                } label: {
                                    HStack {
                                        Image(systemName: "music.note.list")
                                        Text(t("flyout.demoTrack"))
                                    }
                                    .font(.subheadline.weight(.semibold))
                                    .frame(maxWidth: .infinity)
                                    .padding(.vertical, 10)
                                    .background(Color(uiColor: .secondarySystemGroupedBackground), in: RoundedRectangle(cornerRadius: 12))
                                }
                            }
                        }
                        .padding(.horizontal)

                        // Live Activity & Dynamic Island Card
                        VStack(alignment: .leading, spacing: 10) {
                            HStack(spacing: 10) {
                                Image(systemName: "iphone.gen3.radiowaves.left.and.right")
                                    .font(.title3)
                                    .foregroundStyle(settings.accentColor)
                                VStack(alignment: .leading, spacing: 2) {
                                    Text(t("studio.liveActivity"))
                                        .font(.subheadline.weight(.semibold))
                                    Text(liveActivity.isActivityRunning ? t("studio.liveActive") : t("studio.sandboxNote"))
                                        .font(.caption)
                                        .foregroundStyle(.secondary)
                                }
                            }

                            Button {
                                if liveActivity.isActivityRunning {
                                    liveActivity.stop()
                                } else {
                                    liveActivity.startOrUpdate(settings: settings, audio: audio, media: media, system: system)
                                }
                            } label: {
                                Text(liveActivity.isActivityRunning ? t("studio.stopLive") : t("studio.startLive"))
                                    .font(.subheadline.weight(.semibold))
                                    .frame(maxWidth: .infinity)
                                    .padding(.vertical, 10)
                                    .foregroundStyle(liveActivity.isActivityRunning ? Color.white : Color.black)
                                    .background(
                                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                                            .fill(liveActivity.isActivityRunning ? Color.red : settings.accentColor)
                                    )
                            }

                            if !liveActivity.statusMessage.isEmpty {
                                Text(liveActivity.statusMessage)
                                    .font(.caption2)
                                    .foregroundStyle(.orange)
                            }
                        }
                        .padding(14)
                        .background(
                            RoundedRectangle(cornerRadius: 14, style: .continuous)
                                .fill(Color(uiColor: .secondarySystemGroupedBackground))
                        )
                        .padding(.horizontal)
                        .padding(.bottom, 16)
                    }
                    .padding(.top, 8)
                }
                .background(Color(uiColor: .systemGroupedBackground))
            }
            .navigationTitle(t("studio.title"))
            .navigationBarTitleDisplayMode(.large)
        }
    }

    private var overlayAlignment: Alignment {
        switch settings.alignmentPreset {
        case .topLeft:      return .topLeading
        case .topCenter:    return .top
        case .topRight:     return .topTrailing
        case .bottomLeft:   return .bottomLeading
        case .bottomCenter: return .bottom
        case .bottomRight:  return .bottomTrailing
        case .custom:       return .center
        }
    }

    private func triggerButton(_ title: String, icon: String, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 8) {
                Image(systemName: icon)
                    .foregroundStyle(settings.accentColor)
                Text(title)
                    .font(.subheadline.weight(.medium))
                    .foregroundStyle(.primary)
                    .lineLimit(1)
                Spacer()
            }
            .padding(.horizontal, 12)
            .padding(.vertical, 12)
            .background(
                RoundedRectangle(cornerRadius: 12, style: .continuous)
                    .fill(Color(uiColor: .secondarySystemGroupedBackground))
            )
        }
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
