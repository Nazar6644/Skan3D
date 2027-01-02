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
                    let mesh = LidarMesh.merge(anchors)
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
}

struct ARContainer: UIViewRepresentable {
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
                        Button("Заново") { model.start() }.buttonStyle(GlassButton())
                        Button(model.saving ? "Зберігаю…" : "Зберегти") { model.save() }
                            .buttonStyle(TapeButton())
                    }
                    .disabled(model.saving)
                }
                .padding()
            }
        }
        .onAppear {
            Awake.set("scan", true)
            model.start()
        }
        .onDisappear {
            Awake.set("scan", false)
            model.stop()
        }
    }
}
