import SwiftUI
import RealityKit
import RoomPlan
import ARKit
import UIKit

@main
struct Skan3DApp: App {
    @Environment(\.scenePhase) private var phase

    var body: some SwiftUI.Scene {
        WindowGroup { RootView() }
            .onChange(of: phase) { _, now in
                if now == .background { Linger.begin() }
                if now == .active { Linger.end(); WebServer.shared.resume() }
            }
    }
}

/// iOS дає близько пів хвилини після згортання: встигаємо дослати файл, а тоді зупиняємо зв'язок.
@MainActor enum Linger {
    private static var task = UIBackgroundTaskIdentifier.invalid
    static func begin() {
        guard task == .invalid else { return }
        task = UIApplication.shared.beginBackgroundTask { MainActor.assumeIsolated { WebServer.shared.stop(); end() } }
        if task == .invalid { WebServer.shared.stop() }
    }
    static func end() {
        guard task != .invalid else { return }
        UIApplication.shared.endBackgroundTask(task)
        task = .invalid
    }
}

extension ScanMode {
    @MainActor var isAvailable: Bool {
        switch self {
        case .object: return ObjectCaptureSession.isSupported && PhotogrammetrySession.isSupported
        case .small: return PhotogrammetrySession.isSupported
        case .room, .measureRoom: return RoomCaptureSession.isSupported
        case .measureObject, .laptop: return ARWorldTrackingConfiguration.supportsFrameSemantics(.sceneDepth)
        case .mesh: return ARWorldTrackingConfiguration.supportsSceneReconstruction(.mesh)
        case .photos: return true
        }
    }
}

struct ScanScreen: View {
    let mode: ScanMode
    var body: some View {
        switch mode {
        case .measureRoom: MeasureRoomView()
        case .measureObject: MeasureObjectView()
        case .object: ObjectScanView()
        case .small: PhotoScanView(small: true)
        case .room: RoomScanView()
        case .mesh: MeshScanView()
        case .laptop: LaptopScanView()
        case .photos: PhotoScanView(small: false)
        }
    }
}
