import Foundation
import SwiftUI
import UniformTypeIdentifiers

public enum FlyoutThemeMode: String, CaseIterable, Codable {
    case system
    case dark
    case light

    public var colorScheme: ColorScheme? {
        switch self {
        case .system: return nil
        case .dark: return .dark
        case .light: return .light
        }
    }
}

public enum AccentPreset: String, CaseIterable, Codable, Identifiable {
    case blue
    case emerald
    case violet
    case rose
    case amber
    case teal
    case indigo
    case coral
    case silver
    case gradientSunset
    case gradientOcean
    case gradientAurora
    case gradientNeon
    case gradientGold

    public var id: String { rawValue }

    public var gradientColors: [Color] {
        switch self {
        case .blue:           return [Color(red: 0.38, green: 0.80, blue: 1.00)]
        case .emerald:        return [Color(red: 0.20, green: 0.83, blue: 0.60)]
        case .violet:         return [Color(red: 0.65, green: 0.55, blue: 0.98)]
        case .rose:           return [Color(red: 0.98, green: 0.44, blue: 0.52)]
        case .amber:          return [Color(red: 0.98, green: 0.75, blue: 0.14)]
        case .teal:           return [Color(red: 0.18, green: 0.83, blue: 0.75)]
        case .indigo:         return [Color(red: 0.51, green: 0.55, blue: 0.97)]
        case .coral:          return [Color(red: 0.98, green: 0.57, blue: 0.24)]
        case .silver:         return [Color(red: 0.80, green: 0.84, blue: 0.88)]
        case .gradientSunset: return [Color(red: 1.00, green: 0.42, blue: 0.42), Color(red: 0.96, green: 0.62, blue: 0.04)]
        case .gradientOcean:  return [Color(red: 0.22, green: 0.74, blue: 0.97), Color(red: 0.39, green: 0.40, blue: 0.95)]
        case .gradientAurora: return [Color(red: 0.20, green: 0.83, blue: 0.60), Color(red: 0.13, green: 0.83, blue: 0.93), Color(red: 0.51, green: 0.55, blue: 0.97)]
        case .gradientNeon:   return [Color(red: 0.93, green: 0.28, blue: 0.60), Color(red: 0.55, green: 0.36, blue: 0.96), Color(red: 0.22, green: 0.74, blue: 0.97)]
        case .gradientGold:   return [Color(red: 0.99, green: 0.88, blue: 0.28), Color(red: 0.96, green: 0.62, blue: 0.04)]
        }
    }

    public var color: Color {
        gradientColors.first ?? Color(red: 0.38, green: 0.80, blue: 1.00)
    }

    public var gradient: LinearGradient {
        let colors = gradientColors.count > 1 ? gradientColors : [color, color]
        return LinearGradient(colors: colors, startPoint: .topLeading, endPoint: .bottomTrailing)
    }

    public var hex: String {
        switch self {
        case .blue:           return "#60CDFF"
        case .emerald:        return "#34D399"
        case .violet:         return "#A78BFA"
        case .rose:           return "#FB7185"
        case .amber:          return "#FBBF24"
        case .teal:           return "#2DD4BF"
        case .indigo:         return "#818CF8"
        case .coral:          return "#FB923C"
        case .silver:         return "#CBD5E1"
        case .gradientSunset: return "#FF6B6B"
        case .gradientOcean:  return "#38BDF8"
        case .gradientAurora: return "#22D3EE"
        case .gradientNeon:   return "#EC4899"
        case .gradientGold:   return "#F59E0B"
        }
    }
}

public enum FlyoutCornerStyle: String, CaseIterable, Codable {
    case rounded
    case sharp

    public var radius: CGFloat {
        self == .rounded ? 16 : 2
    }
}

public enum FlyoutAlignmentPreset: String, CaseIterable, Codable {
    case topLeft
    case topCenter
    case topRight
    case bottomLeft
    case bottomCenter
    case bottomRight
    case custom
}

public struct FlyoutPresetPayload: Codable {
    public var languageCode: String
    public var themeMode: FlyoutThemeMode
    public var accentPreset: AccentPreset
    public var useGlassBlur: Bool
    public var flyoutOpacity: Double
    public var flyoutScale: Double
    public var cornerStyle: FlyoutCornerStyle
    public var showTopBar: Bool
    public var enableAnimations: Bool
    public var alignmentPreset: FlyoutAlignmentPreset
    public var hideTimeoutSeconds: Double
    public var audioEnabled: Bool
    public var showMediaCard: Bool
    public var showOnTrackChange: Bool
    public var brightnessEnabled: Bool
    public var airplaneEnabled: Bool
    public var lockKeysEnabled: Bool
    public var hapticsEnabled: Bool
}

extension UTType {
    public static var mflyoutPreset: UTType {
        UTType(exportedAs: "com.modernflyouts.preset", conformingTo: .json)
    }
}

public struct FlyoutPresetDocument: FileDocument {
    public static var readableContentTypes: [UTType] { [.mflyoutPreset, .json] }
    public var data: Data

    public init(payload: FlyoutPresetPayload) {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        self.data = (try? encoder.encode(payload)) ?? Data()
    }

    public init(configuration: ReadConfiguration) throws {
        self.data = configuration.file.regularFileContents ?? Data()
    }

    public func fileWrapper(configuration: WriteConfiguration) throws -> FileWrapper {
        FileWrapper(regularFileWithContents: data)
    }
}

public final class AppSettings: ObservableObject {
    public static let shared = AppSettings()

    @AppStorage("mf.languageCode") public var languageCode: String = "auto" { didSet { objectWillChange.send() } }
    @AppStorage("mf.themeMode") public var themeModeRaw: String = FlyoutThemeMode.dark.rawValue { didSet { objectWillChange.send() } }
    @AppStorage("mf.accentPreset") public var accentPresetRaw: String = AccentPreset.blue.rawValue { didSet { objectWillChange.send() } }
    @AppStorage("mf.useGlassBlur") public var useGlassBlur: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.flyoutOpacity") public var flyoutOpacity: Double = 0.86 { didSet { objectWillChange.send() } }
    @AppStorage("mf.flyoutScale") public var flyoutScale: Double = 1.0 { didSet { objectWillChange.send() } }
    @AppStorage("mf.cornerStyle") public var cornerStyleRaw: String = FlyoutCornerStyle.rounded.rawValue { didSet { objectWillChange.send() } }
    @AppStorage("mf.showTopBar") public var showTopBar: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.enableAnimations") public var enableAnimations: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.alignmentPreset") public var alignmentPresetRaw: String = FlyoutAlignmentPreset.topCenter.rawValue { didSet { objectWillChange.send() } }
    @AppStorage("mf.hideTimeoutSeconds") public var hideTimeoutSeconds: Double = 3.5 { didSet { objectWillChange.send() } }

    // Modules
    @AppStorage("mf.audioEnabled") public var audioEnabled: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.showMediaCard") public var showMediaCard: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.showOnTrackChange") public var showOnTrackChange: Bool = false { didSet { objectWillChange.send() } }
    @AppStorage("mf.brightnessEnabled") public var brightnessEnabled: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.airplaneEnabled") public var airplaneEnabled: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.lockKeysEnabled") public var lockKeysEnabled: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.hapticsEnabled") public var hapticsEnabled: Bool = true { didSet { objectWillChange.send() } }
    @AppStorage("mf.liveActivityEnabled") public var liveActivityEnabled: Bool = true { didSet { objectWillChange.send() } }

    public var themeMode: FlyoutThemeMode {
        get { FlyoutThemeMode(rawValue: themeModeRaw) ?? .dark }
        set { themeModeRaw = newValue.rawValue }
    }

    public var accentPreset: AccentPreset {
        get { AccentPreset(rawValue: accentPresetRaw) ?? .blue }
        set { accentPresetRaw = newValue.rawValue }
    }

    public var cornerStyle: FlyoutCornerStyle {
        get { FlyoutCornerStyle(rawValue: cornerStyleRaw) ?? .rounded }
        set { cornerStyleRaw = newValue.rawValue }
    }

    public var alignmentPreset: FlyoutAlignmentPreset {
        get { FlyoutAlignmentPreset(rawValue: alignmentPresetRaw) ?? .topCenter }
        set { alignmentPresetRaw = newValue.rawValue }
    }

    public var accentColor: Color {
        accentPreset.color
    }

    public var accentGradient: LinearGradient {
        accentPreset.gradient
    }

    public func makePresetPayload() -> FlyoutPresetPayload {
        FlyoutPresetPayload(
            languageCode: languageCode,
            themeMode: themeMode,
            accentPreset: accentPreset,
            useGlassBlur: useGlassBlur,
            flyoutOpacity: flyoutOpacity,
            flyoutScale: flyoutScale,
            cornerStyle: cornerStyle,
            showTopBar: showTopBar,
            enableAnimations: enableAnimations,
            alignmentPreset: alignmentPreset,
            hideTimeoutSeconds: hideTimeoutSeconds,
            audioEnabled: audioEnabled,
            showMediaCard: showMediaCard,
            showOnTrackChange: showOnTrackChange,
            brightnessEnabled: brightnessEnabled,
            airplaneEnabled: airplaneEnabled,
            lockKeysEnabled: lockKeysEnabled,
            hapticsEnabled: hapticsEnabled
        )
    }

    public func applyPreset(from data: Data) -> Bool {
        guard let decoded = try? JSONDecoder().decode(FlyoutPresetPayload.self, from: data) else {
            return false
        }
        languageCode = decoded.languageCode
        themeMode = decoded.themeMode
        accentPreset = decoded.accentPreset
        useGlassBlur = decoded.useGlassBlur
        flyoutOpacity = min(1.0, max(0.35, decoded.flyoutOpacity))
        flyoutScale = min(1.2, max(0.85, decoded.flyoutScale))
        cornerStyle = decoded.cornerStyle
        showTopBar = decoded.showTopBar
        enableAnimations = decoded.enableAnimations
        alignmentPreset = decoded.alignmentPreset
        hideTimeoutSeconds = min(10.0, max(1.0, decoded.hideTimeoutSeconds))
        audioEnabled = decoded.audioEnabled
        showMediaCard = decoded.showMediaCard
        showOnTrackChange = decoded.showOnTrackChange
        brightnessEnabled = decoded.brightnessEnabled
        airplaneEnabled = decoded.airplaneEnabled
        lockKeysEnabled = decoded.lockKeysEnabled
        hapticsEnabled = decoded.hapticsEnabled
        return true
    }

    public func resetToDefaults() {
        languageCode = "auto"
        themeMode = .dark
        accentPreset = .blue
        useGlassBlur = true
        flyoutOpacity = 0.86
        flyoutScale = 1.0
        cornerStyle = .rounded
        showTopBar = true
        enableAnimations = true
        alignmentPreset = .topCenter
        hideTimeoutSeconds = 3.5
        audioEnabled = true
        showMediaCard = true
        showOnTrackChange = false
        brightnessEnabled = true
        airplaneEnabled = true
        lockKeysEnabled = true
        hapticsEnabled = true
        liveActivityEnabled = true
    }
}
