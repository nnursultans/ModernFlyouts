import Foundation
import Network
import SwiftUI
import UIKit

public enum ActiveFlyoutMode: String {
    case audio
    case brightness
    case airplane
    case capsLock
}

public final class SystemStatusManager: ObservableObject {
    @Published public var isOfflineOrAirplane: Bool = false
    @Published public var isCapsLockOn: Bool = false
    @Published public var activeMode: ActiveFlyoutMode = .audio
    @Published public var isFlyoutVisible: Bool = true
    @Published public var customOffset: CGSize = .zero

    private let pathMonitor = NWPathMonitor()
    private let monitorQueue = DispatchQueue(label: "com.modernflyouts.network")
    private var autoHideWorkItem: DispatchWorkItem?
    private var autoHideToken = UUID()
    private var hasReceivedInitialNetwork = false

    public var onAirplaneStateChanged: ((Bool) -> Void)?

    public init() {
        pathMonitor.pathUpdateHandler = { [weak self] path in
            let offline = (path.status != .satisfied)
            DispatchQueue.main.async { [weak self] in
                guard let self = self else { return }
                let changed = self.hasReceivedInitialNetwork && (self.isOfflineOrAirplane != offline)
                self.hasReceivedInitialNetwork = true
                self.isOfflineOrAirplane = offline
                if changed {
                    self.onAirplaneStateChanged?(offline)
                }
            }
        }
        pathMonitor.start(queue: monitorQueue)
    }

    deinit {
        pathMonitor.cancel()
        autoHideWorkItem?.cancel()
    }

    public func triggerHaptic(_ style: UIImpactFeedbackGenerator.FeedbackStyle = .light, enabled: Bool) {
        guard enabled else { return }
        let gen = UIImpactFeedbackGenerator(style: style)
        gen.impactOccurred()
    }

    public func showFlyout(mode: ActiveFlyoutMode, settings: AppSettings, autoHide: Bool = true) {
        activeMode = mode
        if settings.enableAnimations {
            withAnimation(.spring(response: 0.34, dampingFraction: 0.82)) {
                isFlyoutVisible = true
            }
        } else {
            isFlyoutVisible = true
        }
        triggerHaptic(.light, enabled: settings.hapticsEnabled)

        autoHideWorkItem?.cancel()
        let token = UUID()
        autoHideToken = token
        guard autoHide else { return }

        let enableAnimations = settings.enableAnimations
        let work = DispatchWorkItem { [weak self] in
            guard let self = self, self.autoHideToken == token else { return }
            if enableAnimations {
                withAnimation(.easeInOut(duration: 0.22)) {
                    self.isFlyoutVisible = false
                }
            } else {
                self.isFlyoutVisible = false
            }
        }
        autoHideWorkItem = work
        DispatchQueue.main.asyncAfter(deadline: .now() + settings.hideTimeoutSeconds, execute: work)
    }

    public func cancelAutoHide() {
        autoHideWorkItem?.cancel()
        autoHideToken = UUID()
    }

    public func hideFlyout(animated: Bool) {
        autoHideWorkItem?.cancel()
        autoHideToken = UUID()
        if animated {
            withAnimation(.easeInOut(duration: 0.18)) {
                isFlyoutVisible = false
            }
        } else {
            isFlyoutVisible = false
        }
    }

    public func toggleCapsLockPreview(settings: AppSettings, autoHide: Bool = false) {
        isCapsLockOn.toggle()
        showFlyout(mode: .capsLock, settings: settings, autoHide: autoHide)
    }
}
