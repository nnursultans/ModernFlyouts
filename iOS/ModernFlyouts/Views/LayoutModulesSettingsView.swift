import SwiftUI

struct LayoutModulesSettingsView: View {
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var system: SystemStatusManager

    var body: some View {
        NavigationStack {
            Form {
                // Visual 6-Zone Screen Placement Picker
                Section(t("layout.placement")) {
                    VStack(spacing: 14) {
                        VStack(spacing: 24) {
                            HStack(spacing: 12) {
                                zoneButton(.topLeft)
                                zoneButton(.topCenter)
                                zoneButton(.topRight)
                            }
                            HStack(spacing: 12) {
                                zoneButton(.bottomLeft)
                                zoneButton(.bottomCenter)
                                zoneButton(.bottomRight)
                            }
                        }
                        .padding(14)
                        .background(
                            RoundedRectangle(cornerRadius: 14, style: .continuous)
                                .fill(Color(uiColor: .tertiarySystemGroupedBackground))
                                .overlay(
                                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                                        .strokeBorder(Color.secondary.opacity(0.25), lineWidth: 1)
                                )
                        )

                        VStack(alignment: .leading, spacing: 4) {
                            HStack {
                                Text(t("layout.timeout"))
                                Spacer()
                                Text(String(format: "%.1f %@", settings.hideTimeoutSeconds, t("layout.sec")))
                                    .foregroundStyle(settings.accentColor)
                                    .fontWeight(.semibold)
                            }
                            Slider(value: $settings.hideTimeoutSeconds, in: 1.0...10.0, step: 0.5)
                                .tint(settings.accentColor)
                        }
                    }
                    .padding(.vertical, 4)
                }

                // Modules
                Section(t("layout.modules")) {
                    Toggle(t("layout.audio"), isOn: $settings.audioEnabled)
                    Toggle(t("layout.media"), isOn: $settings.showMediaCard)
                        .disabled(!settings.audioEnabled)
                    Toggle(t("layout.trackChange"), isOn: $settings.showOnTrackChange)
                        .disabled(!settings.audioEnabled || !settings.showMediaCard)
                    Toggle(t("layout.brightness"), isOn: $settings.brightnessEnabled)
                    Toggle(t("layout.airplane"), isOn: $settings.airplaneEnabled)
                    Toggle(t("layout.lockKeys"), isOn: $settings.lockKeysEnabled)
                }
            }
            .navigationTitle(t("layout.title"))
        }
    }

    private func zoneButton(_ preset: FlyoutAlignmentPreset) -> some View {
        let active = settings.alignmentPreset == preset
        return Button {
            settings.alignmentPreset = preset
            system.customOffset = .zero
            system.triggerHaptic(.light, enabled: settings.hapticsEnabled)
        } label: {
            RoundedRectangle(cornerRadius: 6, style: .continuous)
                .fill(active ? settings.accentColor : Color.secondary.opacity(0.22))
                .frame(height: 26)
                .frame(maxWidth: .infinity)
        }
        .buttonStyle(.plain)
    }

    private func t(_ key: String) -> String {
        LocalizationManager.text(key, languageCode: settings.languageCode)
    }
}
