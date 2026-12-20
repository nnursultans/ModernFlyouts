import SwiftUI

struct AppearanceSettingsView: View {
    @EnvironmentObject var settings: AppSettings

    var body: some View {
        NavigationStack {
            Form {
                // Live Preview Banner
                Section(t("appearance.preview")) {
                    ZStack {
                        LinearGradient(
                            colors: [
                                Color(red: 0.17, green: 0.11, blue: 0.37),
                                Color(red: 0.76, green: 0.25, blue: 0.48),
                                Color(red: 0.95, green: 0.63, blue: 0.24)
                            ],
                            startPoint: .topLeading,
                            endPoint: .bottomTrailing
                        )
                        .clipShape(RoundedRectangle(cornerRadius: 12, style: .continuous))

                        HStack(spacing: 10) {
                            Image(systemName: "speaker.wave.2.fill")
                                .foregroundStyle(.white)
                            ProgressView(value: 0.55)
                                .tint(settings.accentColor)
                            Text("55")
                                .font(.caption.bold())
                                .foregroundStyle(.white)
                        }
                        .padding(.horizontal, 14)
                        .padding(.vertical, 12)
                        .frame(width: 245)
                        .background {
                            let r = settings.cornerStyle.radius
                            if settings.useGlassBlur {
                                RoundedRectangle(cornerRadius: r, style: .continuous)
                                    .fill(.ultraThinMaterial)
                                    .overlay(
                                        RoundedRectangle(cornerRadius: r, style: .continuous)
                                            .fill(Color.black.opacity(0.30 * settings.flyoutOpacity))
                                    )
                            } else {
                                RoundedRectangle(cornerRadius: r, style: .continuous)
                                    .fill(Color(red: 0.14, green: 0.15, blue: 0.18).opacity(settings.flyoutOpacity))
                            }
                        }
                        .overlay(
                            RoundedRectangle(cornerRadius: settings.cornerStyle.radius, style: .continuous)
                                .strokeBorder(Color.white.opacity(0.22), lineWidth: 1)
                        )
                        .scaleEffect(min(1.08, max(0.85, settings.flyoutScale)))
                    }
                    .frame(height: 106)
                    .listRowInsets(EdgeInsets(top: 8, leading: 12, bottom: 8, trailing: 12))
                }

                // Language & Theme
                Section {
                    Picker(t("appearance.language"), selection: $settings.languageCode) {
                        ForEach(LocalizationManager.supportedLanguages) { lang in
                            Text(lang.nativeName).tag(lang.code)
                        }
                    }

                    Picker(t("appearance.theme"), selection: Binding(
                        get: { settings.themeMode },
                        set: { settings.themeMode = $0 }
                    )) {
                        Text(t("appearance.themeSystem")).tag(FlyoutThemeMode.system)
                        Text(t("appearance.themeDark")).tag(FlyoutThemeMode.dark)
                        Text(t("appearance.themeLight")).tag(FlyoutThemeMode.light)
                    }
                    .pickerStyle(.segmented)
                }

                // Interactive Accent Color Swatches (Solids & Gradients)
                Section(t("appearance.accent")) {
                    LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 8), count: 7), spacing: 10) {
                        ForEach(AccentPreset.allCases) { preset in
                            Button {
                                settings.accentPreset = preset
                            } label: {
                                Circle()
                                    .fill(preset.gradient)
                                    .frame(width: 28, height: 28)
                                    .padding(3)
                                    .overlay(
                                        Circle()
                                            .strokeBorder(
                                                settings.accentPreset == preset ? Color.primary : Color.clear,
                                                lineWidth: 2
                                            )
                                    )
                            }
                            .buttonStyle(.plain)
                        }
                    }
                    .padding(.vertical, 4)
                }

                // Surface & Effects
                Section {
                    Toggle(t("appearance.glass"), isOn: $settings.useGlassBlur)

                    Picker(t("appearance.corners"), selection: Binding(
                        get: { settings.cornerStyle },
                        set: { settings.cornerStyle = $0 }
                    )) {
                        Text(t("appearance.rounded")).tag(FlyoutCornerStyle.rounded)
                        Text(t("appearance.sharp")).tag(FlyoutCornerStyle.sharp)
                    }

                    VStack(alignment: .leading, spacing: 4) {
                        HStack {
                            Text(t("appearance.opacity"))
                            Spacer()
                            Text("\(Int((settings.flyoutOpacity * 100).rounded()))%")
                                .foregroundStyle(settings.accentColor)
                                .fontWeight(.semibold)
                        }
                        Slider(value: $settings.flyoutOpacity, in: 0.35...1.0, step: 0.01)
                            .tint(settings.accentColor)
                    }

                    VStack(alignment: .leading, spacing: 4) {
                        HStack {
                            Text(t("appearance.scale"))
                            Spacer()
                            Text("\(Int((settings.flyoutScale * 100).rounded()))%")
                                .foregroundStyle(settings.accentColor)
                                .fontWeight(.semibold)
                        }
                        Slider(value: $settings.flyoutScale, in: 0.85...1.20, step: 0.05)
                            .tint(settings.accentColor)
                    }

                    Toggle(t("appearance.topBar"), isOn: $settings.showTopBar)
                    Toggle(t("appearance.animations"), isOn: $settings.enableAnimations)
                }
            }
            .navigationTitle(t("appearance.title"))
        }
    }

    private func t(_ key: String) -> String {
        LocalizationManager.text(key, languageCode: settings.languageCode)
    }
}
