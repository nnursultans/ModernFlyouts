import SwiftUI

struct GeneralAboutView: View {
    @EnvironmentObject var settings: AppSettings
    @EnvironmentObject var system: SystemStatusManager

    @State private var isExporting: Bool = false
    @State private var isImporting: Bool = false
    @State private var showResetConfirm: Bool = false
    @State private var importBanner: String = ""

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    Toggle(t("general.haptics"), isOn: $settings.hapticsEnabled)
                }

                // .mflyout Presets
                Section(t("general.presets")) {
                    Button {
                        isExporting = true
                    } label: {
                        Label(t("general.export"), systemImage: "square.and.arrow.up")
                    }

                    Button {
                        isImporting = true
                    } label: {
                        Label(t("general.import"), systemImage: "square.and.arrow.down")
                    }

                    if !importBanner.isEmpty {
                        Text(importBanner)
                            .font(.caption)
                            .foregroundStyle(settings.accentColor)
                    }
                }

                // About Card
                Section(t("general.about")) {
                    HStack(spacing: 14) {
                        ZStack {
                            RoundedRectangle(cornerRadius: 14, style: .continuous)
                                .fill(settings.accentColor)
                                .frame(width: 56, height: 56)
                            Image(systemName: "speaker.wave.2.fill")
                                .font(.title2.bold())
                                .foregroundStyle(.black)
                        }
                        VStack(alignment: .leading, spacing: 3) {
                            Text("ModernFlyouts for iOS")
                                .font(.headline)
                            Text("v\(appVersion) · SwiftUI & ActivityKit")
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                    .padding(.vertical, 4)

                    Text(t("general.desc"))
                        .font(.footnote)
                        .foregroundStyle(.secondary)

                    if let url = URL(string: "https://github.com/nnursultans/ModernFlyouts") {
                        Link(destination: url) {
                            Label(t("general.github"), systemImage: "safari")
                        }
                    }
                }

                // Reset
                Section {
                    Button(role: .destructive) {
                        showResetConfirm = true
                    } label: {
                        Label(t("general.reset"), systemImage: "arrow.counterclockwise")
                    }
                }
            }
            .navigationTitle(t("general.title"))
            .fileExporter(
                isPresented: $isExporting,
                document: FlyoutPresetDocument(payload: settings.makePresetPayload()),
                contentType: .mflyoutPreset,
                defaultFilename: "MyModernFlyouts"
            ) { _ in }
            .fileImporter(
                isPresented: $isImporting,
                allowedContentTypes: [.mflyoutPreset, .json]
            ) { result in
                if case .success(let url) = result {
                    let accessed = url.startAccessingSecurityScopedResource()
                    defer { if accessed { url.stopAccessingSecurityScopedResource() } }
                    if let data = try? Data(contentsOf: url), settings.applyPreset(from: data) {
                        importBanner = t("general.importedOk")
                    }
                }
            }
            .confirmationDialog(t("general.resetConfirm"), isPresented: $showResetConfirm, titleVisibility: .visible) {
                Button(t("general.reset"), role: .destructive) {
                    settings.resetToDefaults()
                    system.customOffset = .zero
                }
                Button(t("general.cancel"), role: .cancel) {}
            }
        }
    }

    private var appVersion: String {
        Bundle.main.infoDictionary?["CFBundleShortVersionString"] as? String ?? "1.4.1"
    }

    private func t(_ key: String) -> String {
        LocalizationManager.text(key, languageCode: settings.languageCode)
    }
}
