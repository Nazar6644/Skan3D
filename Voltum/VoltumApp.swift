import SwiftUI

@main
struct VoltumApp: App {
    @Environment(\.scenePhase) private var phase
    init() { SiteStore.connect() }
    var body: some Scene {
        WindowGroup { HomeScreen() }
            .onChange(of: phase) { _, now in
                if now == .background { Linger.begin() }
                if now == .active { Linger.end(); WebServer.shared.resume() }
            }
    }
}
