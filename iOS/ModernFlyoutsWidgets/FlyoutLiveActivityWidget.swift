import SwiftUI
import WidgetKit
#if canImport(ActivityKit)
import ActivityKit

struct FlyoutLiveActivityWidget: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: FlyoutActivityAttributes.self) { context in
            // Lock Screen / Notification Banner Live Activity
            LockScreenFlyoutView(state: context.state)
                .activityBackgroundTint(Color(red: 0.11, green: 0.12, blue: 0.14).opacity(0.92))
                .activitySystemActionForegroundColor(.white)
        } dynamicIsland: { context in
            let accent = Color(hex: context.state.accentHex)
            return DynamicIsland {
                DynamicIslandExpandedRegion(.leading) {
                    HStack(spacing: 6) {
                        Image(systemName: iconForMode(context.state))
                            .foregroundStyle(accent)
                            .font(.system(size: 16, weight: .semibold))
                        Text(context.state.mode == "brightness" ? "\(context.state.brightnessPercent)%" : (context.state.isMuted ? "Mute" : "\(context.state.volumePercent)%"))
                            .font(.system(size: 15, weight: .bold, design: .rounded))
                            .foregroundStyle(.white)
                    }
                    .padding(.leading, 4)
                }

                DynamicIslandExpandedRegion(.trailing) {
                    Text(context.state.deviceName)
                        .font(.caption2)
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                        .padding(.trailing, 4)
                }

                DynamicIslandExpandedRegion(.center) {
                    if !context.state.trackTitle.isEmpty {
                        VStack(spacing: 1) {
                            Text(context.state.trackTitle)
                                .font(.caption.bold())
                                .lineLimit(1)
                            Text(context.state.trackArtist)
                                .font(.caption2)
                                .foregroundStyle(.secondary)
                                .lineLimit(1)
                        }
                    }
                }

                DynamicIslandExpandedRegion(.bottom) {
                    let fraction = context.state.mode == "brightness"
                        ? Double(context.state.brightnessPercent) / 100.0
                        : Double(context.state.volumePercent) / 100.0
                    ProgressView(value: min(1.0, max(0.0, fraction)))
                        .tint(accent)
                        .padding(.horizontal, 8)
                        .padding(.top, 4)
                }
            } compactLeading: {
                Image(systemName: iconForMode(context.state))
                    .foregroundStyle(accent)
                    .font(.system(size: 13, weight: .semibold))
            } compactTrailing: {
                let pct = context.state.mode == "brightness" ? context.state.brightnessPercent : context.state.volumePercent
                Text(context.state.isMuted && context.state.mode == "audio" ? "Mute" : "\(pct)%")
                    .font(.system(size: 12, weight: .bold, design: .rounded))
                    .foregroundStyle(accent)
            } minimal: {
                Image(systemName: iconForMode(context.state))
                    .foregroundStyle(accent)
            }
        }
    }

    private func iconForMode(_ state: FlyoutActivityAttributes.ContentState) -> String {
        switch state.mode {
        case "brightness": return "sun.max.fill"
        case "airplane":   return "airplane"
        case "capsLock":   return "capslock.fill"
        default:
            return state.isMuted ? "speaker.slash.fill" : state.deviceSymbol
        }
    }
}

private struct LockScreenFlyoutView: View {
    let state: FlyoutActivityAttributes.ContentState

    var body: some View {
        let accent = Color(hex: state.accentHex)
        VStack(alignment: .leading, spacing: 10) {
            HStack(spacing: 8) {
                Image(systemName: state.mode == "brightness" ? "sun.max.fill" : state.deviceSymbol)
                    .foregroundStyle(accent)
                    .font(.system(size: 14, weight: .semibold))
                Text(state.mode == "brightness" ? "Display Brightness" : state.deviceName)
                    .font(.caption.weight(.medium))
                    .foregroundStyle(.secondary)
                    .lineLimit(1)
                Spacer()
                Text(state.mode == "brightness" ? "\(state.brightnessPercent)%" : (state.isMuted ? "Mute" : "\(state.volumePercent)%"))
                    .font(.system(size: 15, weight: .bold, design: .rounded))
                    .foregroundStyle(.white)
            }

            let val = state.mode == "brightness"
                ? Double(state.brightnessPercent) / 100.0
                : Double(state.volumePercent) / 100.0
            ProgressView(value: min(1.0, max(0.0, val)))
                .tint(accent)

            if !state.trackTitle.isEmpty {
                HStack(spacing: 8) {
                    Image(systemName: state.isPlaying ? "waveform" : "music.note")
                        .foregroundStyle(accent)
                        .font(.caption)
                    Text("\(state.trackTitle) — \(state.trackArtist)")
                        .font(.caption)
                        .foregroundStyle(.white.opacity(0.9))
                        .lineLimit(1)
                }
            }
        }
        .padding(14)
    }
}

private extension Color {
    init(hex: String) {
        let clean = hex.trimmingCharacters(in: CharacterSet.alphanumerics.inverted)
        var int: UInt64 = 0
        Scanner(string: clean).scanHexInt64(&int)
        let r = Double((int >> 16) & 0xFF) / 255.0
        let g = Double((int >> 8) & 0xFF) / 255.0
        let b = Double(int & 0xFF) / 255.0
        self.init(red: r, green: g, blue: b)
    }
}
#endif
