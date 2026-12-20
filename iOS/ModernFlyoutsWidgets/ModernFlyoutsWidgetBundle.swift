import WidgetKit
import SwiftUI

@main
struct ModernFlyoutsWidgetBundle: WidgetBundle {
    var body: some Widget {
        #if canImport(ActivityKit)
        FlyoutLiveActivityWidget()
        #endif
    }
}
