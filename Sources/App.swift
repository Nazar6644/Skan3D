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

extension ScanMode {
    @MainActor var isAvailable: Bool {
        switch self {
        case .object: return ObjectCaptureSession.isSupported && PhotogrammetrySession.isSupported
        case .small: return PhotogrammetrySession.isSupported
        case .measureRoom: return RoomCaptureSession.isSupported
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
        case .mesh: MeshScanView()
        case .laptop: LaptopScanView()
        case .photos: PhotoScanView(small: false)
        }
    }
}
