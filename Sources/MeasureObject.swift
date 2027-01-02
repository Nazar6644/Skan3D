import SwiftUI
import ARKit
import Vision

@MainActor
final class MeasureObjectModel: ObservableObject {
    @Published var title = "Наведи хрестик на предмет"
    @Published var detail = "Тримай телефон прямо над ним, за 25–50 см"
    @Published var hint = ""
    @Published var toast: String?

    let camera = MeasureCameraView(frame: .zero)
    private let queue = DispatchQueue(label: "ua.skan3d.measure", qos: .userInitiated)
    private var busy = false
    private var last = Date.distantPast
    private var history: [ObjectMeasure.Result] = []
    private var shapes: [OverlayShape] = []
    private var misses = 0

    func start() {
        let c = ARWorldTrackingConfiguration()
        c.frameSemantics = .sceneDepth
        camera.ar.session.run(c)
        camera.onFrame = { [weak self] f in self?.update(f) }
        camera.startUpdates()
    }

    func stop() {
        camera.stopUpdates()
        camera.ar.session.pause()
    }

    private func update(_ frame: ARFrame) {
        camera.overlay.show(shapes, frame.camera)
        guard !busy, Date().timeIntervalSince(last) > 0.2, let depth = frame.sceneDepth?.depthMap else { return }
        busy = true
        last = Date()
        let image = frame.capturedImage, k = frame.camera.intrinsics, pose = frame.camera.transform
        queue.async {
            let result = Swift.Result { try Self.analyze(image, depth, k) }
            DispatchQueue.main.async {
                self.busy = false
                self.accept(result, pose)
            }
        }
    }

    nonisolated private static func analyze(_ image: CVPixelBuffer, _ depth: CVPixelBuffer,
                                            _ k: simd_float3x3) throws -> ObjectMeasure.Result {
        let handler = VNImageRequestHandler(cvPixelBuffer: image)
        let request = VNGenerateForegroundInstanceMaskRequest()
        try handler.perform([request])
        guard let found = request.results?.first else { throw ObjectMeasure.Problem.noObject }

        // Який із предметів під прицілом.
        let labels = found.instanceMask
        CVPixelBufferLockBaseAddress(labels, .readOnly)
        let lw = CVPixelBufferGetWidth(labels), lh = CVPixelBufferGetHeight(labels)
        let id = CVPixelBufferGetBaseAddress(labels)!.assumingMemoryBound(to: UInt8.self)[
            lh / 2 * CVPixelBufferGetBytesPerRow(labels) + lw / 2]
        CVPixelBufferUnlockBaseAddress(labels, .readOnly)
        guard id > 0 else { throw ObjectMeasure.Problem.noObject }

        let full = try found.generateScaledMaskForImage(forInstances: IndexSet(integer: Int(id)), from: handler)
        let step = 3
        let (m, mw, mh) = read(full, step)
        let (d, dw, dh) = read(depth, 1)
        return try ObjectMeasure(
            depth: d, dw: dw, dh: dh, mask: m.map { $0 > 0.5 }, mw: mw, mh: mh,
            fx: k[0][0], fy: k[1][1], cx: k[2][0], cy: k[2][1],
            imageW: Float(CVPixelBufferGetWidth(image)), imageH: Float(CVPixelBufferGetHeight(image))).measure()
    }

    /// Читає буфер Float32, беручи кожен step-й піксель.
    nonisolated private static func read(_ b: CVPixelBuffer, _ step: Int) -> ([Float], Int, Int) {
        CVPixelBufferLockBaseAddress(b, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
        let w = CVPixelBufferGetWidth(b) / step, h = CVPixelBufferGetHeight(b) / step
        let row = CVPixelBufferGetBytesPerRow(b), base = CVPixelBufferGetBaseAddress(b)!
        var out = [Float](repeating: 0, count: w * h)
        for y in 0..<h {
            let line = base.advanced(by: (y * step + step / 2) * row).assumingMemoryBound(to: Float.self)
            for x in 0..<w { out[y * w + x] = line[x * step + step / 2] }
        }
        return (out, w, h)
    }

    private func accept(_ result: Swift.Result<ObjectMeasure.Result, Error>, _ pose: simd_float4x4) {
        switch result {
        case .failure(let error):
            misses += 1
            guard misses > 4 else { return }
            history = []
            shapes = []
            switch error as? ObjectMeasure.Problem {
            case .tooClose: hint = "Відійди далі, предмет не вміщається"
            case .tilted: hint = "Тримай телефон рівно над предметом"
            case .noSurface: hint = "Поклади предмет на рівну поверхню"
            default: hint = "Не бачу предмета. Поклади його на однотонне тло"
            }
        case .success(let r):
            misses = 0
            hint = ""
            // Інший предмет під прицілом: починаємо усереднення заново.
            if let old = history.last, abs(old.length - r.length) > max(0.01, old.length * 0.25) { history = [] }
            history.append(r)
            if history.count > 9 { history.removeFirst() }
            func mid(_ key: KeyPath<ObjectMeasure.Result, Float>) -> Float {
                history.map { $0[keyPath: key] }.sorted()[history.count / 2]
            }
            let l = mm(mid(\.length)), w = mm(mid(\.width)), h = mm(mid(\.height))
            title = "\(l) × \(w) × \(h) мм"
            detail = "Довжина × ширина × висота. Площа зверху " + RoomReport.comma("%.1f см²", mid(\.area) * 10_000)
            let p = r.corners.map { c -> SIMD3<Float> in
                let v = pose * SIMD4<Float>(c.x, -c.y, -c.z, 1)
                return SIMD3<Float>(v.x, v.y, v.z)
            }
            let firstIsLong = simd_distance(p[0], p[1]) >= simd_distance(p[1], p[2])
            shapes = [
                .loop(p, "", .systemTeal),
                OverlayShape(points: [p[0], p[1]], edges: [(0, 1)], label: "\(firstIsLong ? l : w) мм", color: .systemTeal, active: true),
                OverlayShape(points: [p[1], p[2]], edges: [(0, 1)], label: "\(firstIsLong ? w : l) мм", color: .systemTeal, active: true),
            ]
        }
    }

    private func mm(_ v: Float) -> Int { Int((v * 1000).rounded()) }

    func save() {
        guard !history.isEmpty else { toast = "Ще немає вимірів"; return }
        do {
            let folder = try ScanStore.newFolder("Виміри предмета")
            try "\(title)\n\(detail)\n".write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
            try camera.snapshot().pngData()?.write(to: folder.appendingPathComponent("foto.png"))
            toast = "Збережено в «Мої скани»"
        } catch { toast = error.localizedDescription }
    }
}

struct MeasureObjectView: View {
    @StateObject private var model = MeasureObjectModel()
    var body: some View {
        MeasureScreen(camera: model.camera, title: model.title, detail: model.detail,
                      footnote: "Приблизно. Для точних деталей перевір штангенциркулем.",
                      hint: model.hint, toast: $model.toast, save: model.save)
            .onAppear { model.start() }
            .onDisappear { model.stop() }
    }
}
