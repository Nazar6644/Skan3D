import SwiftUI
import RealityKit
import ARKit

@MainActor
final class LaptopScanModel: NSObject, ObservableObject, ARSessionDelegate {
    @Published var recording = false
    @Published var frames = 0
    @Published var megabytes = 0
    @Published var saving = false
    @Published var hint = ""
    @Published var saved: String?
    @Published var error: String?

    static let limit = 900
    let view = ARView(frame: .zero, cameraMode: .ar, automaticallyConfigureSession: false)
    private let queue = DispatchQueue(label: "ua.skan3d.record", qos: .userInitiated)
    private let context = CIContext()
    private var writer: FrameWriter?
    private var pending = 0
    private var last: simd_float4x4?
    private var lastTime = 0.0

    func start() {
        let c = ARWorldTrackingConfiguration()
        c.frameSemantics = .sceneDepth
        c.sceneReconstruction = .mesh
        view.debugOptions.insert(.showSceneUnderstanding)
        view.session.delegate = self
        view.session.run(c)
    }

    func record() {
        do {
            let url = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString + ".s3d")
            writer = try FrameWriter(url: url)
            recording = true
        } catch { self.error = error.localizedDescription }
    }

    nonisolated func session(_ session: ARSession, didUpdate frame: ARFrame) {
        MainActor.assumeIsolated { take(frame) }
    }

    nonisolated func session(_ session: ARSession, didFailWithError error: Error) {
        MainActor.assumeIsolated { self.error = error.localizedDescription }
    }

    /// Беремо кадр лише після помітного руху: однакові кадри нічого не додають.
    private func take(_ f: ARFrame) {
        guard recording, let writer, pending < 3, let depth = f.sceneDepth, let conf = depth.confidenceMap else { return }
        guard case .normal = f.camera.trackingState else { hint = "Рухайся повільніше, телефон губить положення"; return }
        let pose = f.camera.transform
        if let last {
            let moved = simd_distance(pose.columns.3, last.columns.3), turned = simd_dot(pose.columns.2, last.columns.2)
            guard f.timestamp - lastTime > 0.12, moved > 0.03 || turned < 0.9986 else { return }
            hint = Double(moved) / (f.timestamp - lastTime) > 0.8 ? "Повільніше, щоб кадри не змазувались" : ""
        }
        last = pose
        lastTime = f.timestamp
        pending += 1
        let image = f.capturedImage, map = depth.depthMap, k = f.camera.intrinsics
        queue.async {
            let s: CGFloat = 0.5
            let ci = CIImage(cvPixelBuffer: image).transformed(by: CGAffineTransform(scaleX: s, y: s))
            var failure: Error?
            if let jpeg = self.context.jpegRepresentation(of: ci, colorSpace: CGColorSpaceCreateDeviceRGB()) {
                let (d, w, h) = Self.depth(map)
                do {
                    try writer.add(pose: pose, k: SIMD4<Float>(k[0][0], k[1][1], k[2][0], k[2][1]) * Float(s),
                                   width: Int(ci.extent.width), height: Int(ci.extent.height), jpeg: jpeg,
                                   depth: d, confidence: Self.bytes(conf), depthWidth: w, depthHeight: h)
                } catch { failure = error }
            }
            let size = (try? URL(fileURLWithPath: writer.url.path).resourceValues(forKeys: [.fileSizeKey]))?.fileSize ?? 0
            DispatchQueue.main.async {
                self.pending -= 1
                if let failure { self.recording = false; self.error = failure.localizedDescription; return }
                self.frames += 1
                self.megabytes = size / 1_000_000
                if self.frames >= Self.limit, self.recording { self.finish() }
            }
        }
    }

    nonisolated private static func depth(_ b: CVPixelBuffer) -> ([UInt16], Int, Int) {
        CVPixelBufferLockBaseAddress(b, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
        let w = CVPixelBufferGetWidth(b), h = CVPixelBufferGetHeight(b), row = CVPixelBufferGetBytesPerRow(b)
        var out = [UInt16](repeating: 0, count: w * h)
        for y in 0..<h {
            let line = CVPixelBufferGetBaseAddress(b)!.advanced(by: y * row).assumingMemoryBound(to: Float.self)
            for x in 0..<w where line[x].isFinite && line[x] > 0 && line[x] < 60 { out[y * w + x] = UInt16(line[x] * 1000) }
        }
        return (out, w, h)
    }

    nonisolated private static func bytes(_ b: CVPixelBuffer) -> [UInt8] {
        CVPixelBufferLockBaseAddress(b, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
        let w = CVPixelBufferGetWidth(b), h = CVPixelBufferGetHeight(b), row = CVPixelBufferGetBytesPerRow(b)
        var out = [UInt8]()
        out.reserveCapacity(w * h)
        for y in 0..<h {
            let line = CVPixelBufferGetBaseAddress(b)!.advanced(by: y * row).assumingMemoryBound(to: UInt8.self)
            out.append(contentsOf: UnsafeBufferPointer(start: line, count: w))
        }
        return out
    }

    func finish() {
        guard let writer, recording else { return }
        recording = false
        saving = true
        view.session.pause()
        queue.async {
            let result = Result {
                try writer.close()
                let folder = try ScanStore.newFolder("Для ноутбука")
                try FileManager.default.moveItem(at: writer.url, to: folder.appendingPathComponent("zapys.s3d"))
            }
            DispatchQueue.main.async {
                self.writer = nil
                self.saving = false
                switch result {
                case .success:
                    self.saved = WebServer.shared.paired
                        ? "Запис піде на ноутбук сам. Не закривай додаток, доки він передається. Модель складе програма Skan3D."
                        : "Запис збережено. З'єднай телефон із програмою Skan3D на ноутбуці, і вона складе модель."
                case .failure(let e): self.error = e.localizedDescription
                }
            }
        }
    }

    func stop() {
        recording = false
        view.session.pause()
        if let w = writer { queue.async { try? w.close(); try? FileManager.default.removeItem(at: w.url) } }
        writer = nil
    }
}

struct LaptopScanView: View {
    @StateObject private var model = LaptopScanModel()
    @Environment(\.dismiss) private var dismiss
    @State private var torch = false

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else {
                ARContainer(view: model.view).ignoresSafeArea()
                VStack(spacing: 14) {
                    HStack {
                        CloseButton { dismiss() }
                        TorchButton(on: torch) { torch.toggle(); Torch.set(torch) }
                        Spacer()
                        if model.frames > 0 { HintLabel(text: "\(model.frames) з \(LaptopScanModel.limit), \(model.megabytes) МБ") }
                    }
                    Spacer()
                    HintLabel(text: !model.hint.isEmpty ? model.hint
                              : model.recording ? "Повільно веди камерою, знімай кожне місце з кількох боків"
                              : "Телефон записує, модель складає ноутбук")
                    if model.saving {
                        ProgressView("Зберігаю…").padding().background(.ultraThinMaterial, in: Capsule())
                    } else if model.recording {
                        ShutterButton(recording: true, label: "Завершити запис") { model.finish() }.disabled(model.frames < 15).opacity(model.frames < 15 ? 0.6 : 1)
                    } else {
                        ShutterButton(recording: false, label: "Почати запис") { model.record() }
                    }
                }
                .padding()
            }
        }
        .onAppear { UIApplication.shared.isIdleTimerDisabled = true; model.start() }
        .onDisappear { UIApplication.shared.isIdleTimerDisabled = false; model.stop() }
    }
}
