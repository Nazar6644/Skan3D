import SwiftUI
import RealityKit
import ARKit

@MainActor
final class MeshScanModel: ObservableObject {
    @Published var saving = false
    @Published var saved: String?
    @Published var error: String?
    let view = ARView(frame: .zero, cameraMode: .ar, automaticallyConfigureSession: false)

    func start() {
        let config = ARWorldTrackingConfiguration()
        config.sceneReconstruction = .mesh
        view.debugOptions.insert(.showSceneUnderstanding)
        view.session.run(config, options: [.resetTracking, .removeExistingAnchors, .resetSceneReconstruction])
    }

    func stop() { view.session.pause() }

    func save() {
        guard let anchors = view.session.currentFrame?.anchors.compactMap({ $0 as? ARMeshAnchor }),
              !anchors.isEmpty else {
            error = "Ще нічого не відскановано."
            return
        }
        saving = true
        stop()
        Task {
            do {
                try await Task.detached(priority: .userInitiated) {
                    let mesh = Self.merge(anchors)
                    guard !mesh.indices.isEmpty else { throw ScanError.emptyMesh }
                    let folder = try ScanStore.newFolder("Вільний скан")
                    try mesh.writeSTL(to: folder.appendingPathComponent("scan.stl"), millimetersPerUnit: 1000)
                }.value
                saved = "Збережено STL у міліметрах. Зайве довкола обріж у Blender."
            } catch {
                self.error = error.localizedDescription
            }
            saving = false
        }
    }

    nonisolated static func merge(_ anchors: [ARMeshAnchor]) -> TriangleMesh {
        var out = TriangleMesh()
        for a in anchors {
            let g = a.geometry
            let base = UInt32(out.positions.count)
            let vp = g.vertices.buffer.contents().advanced(by: g.vertices.offset)
            for i in 0..<g.vertices.count {
                let f = vp.advanced(by: i * g.vertices.stride).assumingMemoryBound(to: Float.self)
                let w = a.transform * SIMD4<Float>(f[0], f[1], f[2], 1)
                out.positions.append(SIMD3<Float>(w.x, w.y, w.z))
            }
            guard g.faces.bytesPerIndex == 4 else { continue }
            let ip = g.faces.buffer.contents().assumingMemoryBound(to: UInt32.self)
            for i in 0..<(g.faces.count * g.faces.indexCountPerPrimitive) {
                out.indices.append(base + ip[i])
            }
        }
        return out
    }
}

private struct ARContainer: UIViewRepresentable {
    let view: ARView
    func makeUIView(context: Context) -> ARView { view }
    func updateUIView(_ uiView: ARView, context: Context) {}
}

struct MeshScanView: View {
    @StateObject private var model = MeshScanModel()
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else {
                ARContainer(view: model.view).ignoresSafeArea()
                VStack(spacing: 14) {
                    HStack { CloseButton { dismiss() }; Spacer() }
                    Spacer()
                    HintLabel(text: "Води камерою, доки сітка не вкриє об'єкт")
                    HStack {
                        Button("Заново") { model.start() }.buttonStyle(.bordered)
                        Button(model.saving ? "Зберігаю…" : "Зберегти") { model.save() }
                            .buttonStyle(.borderedProminent)
                    }
                    .controlSize(.large).disabled(model.saving)
                }
                .padding()
            }
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            model.start()
        }
        .onDisappear {
            UIApplication.shared.isIdleTimerDisabled = false
            model.stop()
        }
    }
}
