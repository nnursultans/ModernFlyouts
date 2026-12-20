import Foundation
import AVFoundation
import MediaPlayer
import SwiftUI
import UIKit

public final class AudioBrightnessManager: ObservableObject {
    @Published public var volume: Double = 0.5
    @Published public var isMuted: Bool = false
    @Published public var brightness: Double = Double(UIScreen.main.brightness)
    @Published public var outputDeviceName: String = "iPhone"
    @Published public var outputDeviceSymbol: String = "speaker.wave.2.fill"

    public var onHardwareVolumeChanged: ((Double) -> Void)?
    public var onHardwareBrightnessChanged: ((Double) -> Void)?

    private var volumeObservation: NSKeyValueObservation?
    private var previousNonZeroVolume: Double = 0.5
    private var suppressVolumeCallbackUntil: Date = .distantPast
    private var suppressBrightnessCallbackUntil: Date = .distantPast
    private weak var hiddenVolumeSlider: UISlider?

    public init() {
        configureAudioSession()
        refreshOutputRoute()
        observeSystemEvents()
    }

    deinit {
        volumeObservation?.invalidate()
        NotificationCenter.default.removeObserver(self)
    }

    private func configureAudioSession() {
        let session = AVAudioSession.sharedInstance()
        do {
            try session.setCategory(.ambient, options: [.mixWithOthers])
            try session.setActive(true)
        } catch {
            // Non-fatal in simulator or restricted session
        }

        let currentVol = Double(session.outputVolume)
        self.volume = currentVol
        self.isMuted = currentVol <= 0.001
        if currentVol > 0.05 { self.previousNonZeroVolume = currentVol }
    }

    private func observeSystemEvents() {
        let session = AVAudioSession.sharedInstance()
        volumeObservation = session.observe(\.outputVolume, options: [.new]) { [weak self] _, change in
            guard let self = self, let newVal = change.newValue else { return }
            DispatchQueue.main.async {
                let dVal = Double(newVal)
                self.volume = dVal
                self.isMuted = dVal <= 0.001
                if dVal > 0.05 { self.previousNonZeroVolume = dVal }
                if Date() > self.suppressVolumeCallbackUntil {
                    self.onHardwareVolumeChanged?(dVal)
                }
            }
        }

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleRouteChange),
            name: AVAudioSession.routeChangeNotification,
            object: nil
        )

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleBrightnessChange),
            name: UIScreen.brightnessDidChangeNotification,
            object: nil
        )

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleAppBecameActive),
            name: UIApplication.didBecomeActiveNotification,
            object: nil
        )

        NotificationCenter.default.addObserver(
            self,
            selector: #selector(handleAudioInterruption(_:)),
            name: AVAudioSession.interruptionNotification,
            object: nil
        )
    }

    @objc private func handleRouteChange() {
        DispatchQueue.main.async { [weak self] in
            self?.refreshOutputRoute()
        }
    }

    @objc private func handleBrightnessChange() {
        DispatchQueue.main.async { [weak self] in
            guard let self = self else { return }
            let level = Double(UIScreen.main.brightness)
            self.brightness = level
            if Date() > self.suppressBrightnessCallbackUntil {
                self.onHardwareBrightnessChanged?(level)
            }
        }
    }

    @objc private func handleAppBecameActive() {
        DispatchQueue.main.async { [weak self] in
            guard let self = self else { return }
            self.configureAudioSession()
            self.refreshOutputRoute()
            self.brightness = Double(UIScreen.main.brightness)
        }
    }

    @objc private func handleAudioInterruption(_ notification: Notification) {
        guard let info = notification.userInfo,
              let typeRaw = info[AVAudioSessionInterruptionTypeKey] as? UInt,
              let type = AVAudioSession.InterruptionType(rawValue: typeRaw),
              type == .ended else {
            return
        }
        DispatchQueue.main.async { [weak self] in
            self?.configureAudioSession()
            self?.refreshOutputRoute()
        }
    }

    public func refreshOutputRoute() {
        let outputs = AVAudioSession.sharedInstance().currentRoute.outputs
        guard let port = outputs.first else {
            outputDeviceName = UIDevice.current.name
            outputDeviceSymbol = "speaker.wave.2.fill"
            return
        }

        outputDeviceName = port.portName.isEmpty ? UIDevice.current.name : port.portName
        let lower = port.portName.lowercased()

        switch port.portType {
        case .bluetoothA2DP, .bluetoothHFP, .bluetoothLE:
            if lower.contains("airpods") {
                outputDeviceSymbol = "airpodspro"
            } else {
                outputDeviceSymbol = "headphones"
            }
        case .headphones:
            outputDeviceSymbol = "headphones"
        case .airPlay:
            outputDeviceSymbol = "airplayaudio"
        case .carAudio:
            outputDeviceSymbol = "car.fill"
        case .HDMI:
            outputDeviceSymbol = "display"
        default:
            outputDeviceSymbol = "speaker.wave.2.fill"
        }
    }

    public func attachSystemVolumeSlider(_ slider: UISlider) {
        self.hiddenVolumeSlider = slider
    }

    public func setVolume(_ newValue: Double) {
        let clamped = min(1.0, max(0.0, newValue))
        suppressVolumeCallbackUntil = Date().addingTimeInterval(0.35)
        volume = clamped
        isMuted = clamped <= 0.001
        if clamped > 0.05 { previousNonZeroVolume = clamped }

        DispatchQueue.main.async { [weak self] in
            guard let slider = self?.hiddenVolumeSlider else { return }
            slider.setValue(Float(clamped), animated: false)
            slider.sendActions(for: .valueChanged)
            slider.sendActions(for: .touchUpInside)
        }
    }

    public func toggleMute() {
        if isMuted || volume <= 0.001 {
            setVolume(max(0.25, previousNonZeroVolume))
        } else {
            previousNonZeroVolume = volume
            setVolume(0.0)
        }
    }

    public func setBrightness(_ newValue: Double) {
        let clamped = min(1.0, max(0.0, newValue))
        suppressBrightnessCallbackUntil = Date().addingTimeInterval(0.35)
        brightness = clamped
        UIScreen.main.brightness = CGFloat(clamped)
    }

    public var volumePercent: Int {
        Int((volume * 100.0).rounded())
    }

    public var brightnessPercent: Int {
        Int((brightness * 100.0).rounded())
    }

    public var volumeSymbol: String {
        if isMuted || volumePercent == 0 { return "speaker.slash.fill" }
        if volumePercent < 33 { return "speaker.wave.1.fill" }
        if volumePercent < 66 { return "speaker.wave.2.fill" }
        return "speaker.wave.3.fill"
    }
}

/// Invisible MPVolumeView bridge used to control real hardware system volume programmatically on iOS.
public struct HiddenSystemVolumeBridge: UIViewRepresentable {
    public let manager: AudioBrightnessManager

    public func makeUIView(context: Context) -> MPVolumeView {
        let view = MPVolumeView(frame: CGRect(x: -2000, y: -2000, width: 1, height: 1))
        view.alpha = 0.001
        view.isUserInteractionEnabled = false
        if let slider = view.subviews.compactMap({ $0 as? UISlider }).first {
            manager.attachSystemVolumeSlider(slider)
        } else {
            DispatchQueue.main.async { [weak view, weak manager] in
                if let slider = view?.subviews.compactMap({ $0 as? UISlider }).first {
                    manager?.attachSystemVolumeSlider(slider)
                }
            }
        }
        return view
    }

    public func updateUIView(_ uiView: MPVolumeView, context: Context) {
        if let slider = uiView.subviews.compactMap({ $0 as? UISlider }).first {
            manager.attachSystemVolumeSlider(slider)
        }
    }
}
