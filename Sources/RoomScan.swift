import SwiftUI
import RoomPlan
import SceneKit
import ARKit
import simd

final class RoomScanController: UIViewController, RoomCaptureViewDelegate, RoomCaptureSessionDelegate {
    var onResult: ((Result<CapturedRoom, Error>) -> Void)?
    private(set) var anchors: [ARMeshAnchor] = []
    private(set) var frames: [Keyframe] = []
    private let arSession = ARSession()
    private var roomView: RoomCaptureView!
    private var timer: Timer?
    private var lastPose: simd_float4x4?
    private var encoding = false
    private let queue = DispatchQueue(label: "ua.skan3d.frames", qos: .utility)
    private let context = CIContext()

    override func viewDidLoad() {
        super.viewDidLoad()
        roomView = RoomCaptureView(frame: view.bounds, arSession: arSession)
        roomView.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        roomView.delegate = self
        roomView.captureSession.delegate = self
        view.addSubview(roomView)
    }

    override func viewDidAppear(_ animated: Bool) {
        super.viewDidAppear(animated)
        roomView.captureSession.run(configuration: RoomCaptureSession.Configuration())
        timer = Timer.scheduledTimer(withTimeInterval: 0.4, repeats: true) { [weak self] _ in self?.collect() }
    }

    override func viewWillDisappear(_ animated: Bool) {
        super.viewWillDisappear(animated)
        timer?.invalidate()
        roomView.captureSession.stop()
    }

    func finish() {
        collect()
        timer?.invalidate()
        roomView.captureSession.stop()
    }

    /// RoomPlan запускає ARKit без сітки, тому після старту вмикаємо її додатково.
    func captureSession(_ session: RoomCaptureSession, didStartWith configuration: RoomCaptureSession.Configuration) {
        DispatchQueue.main.async {
            let c = (self.arSession.configuration as? ARWorldTrackingConfiguration) ?? ARWorldTrackingConfiguration()
            c.sceneReconstruction = .mesh
            self.arSession.run(c)
        }
    }

    /// Збирає сітку й кадри з різних ракурсів.
    private func collect() {
        guard let f = arSession.currentFrame else { return }
        let found = f.anchors.compactMap { $0 as? ARMeshAnchor }
        if !found.isEmpty { anchors = found }

        let pose = f.camera.transform
        if let last = lastPose {
            let d = simd_distance(pose.columns.3, last.columns.3)
            let turn = simd_dot(pose.columns.2, last.columns.2)
            if d < 0.35 && turn > 0.95 { return }
        }
        guard !encoding, frames.count < 160, case .normal = f.camera.trackingState else { return }
        encoding = true
        lastPose = pose
        let scale: Float = 0.5, image = f.capturedImage
        var k = f.camera.intrinsics
        k[0][0] *= scale; k[1][1] *= scale; k[2][0] *= scale; k[2][1] *= scale
        queue.async {
            let ci = CIImage(cvPixelBuffer: image).transformed(by: CGAffineTransform(scaleX: CGFloat(scale), y: CGFloat(scale)))
            let data = self.context.jpegRepresentation(of: ci, colorSpace: CGColorSpaceCreateDeviceRGB())
            DispatchQueue.main.async {
                self.encoding = false
                if let data {
                    self.frames.append(Keyframe(jpeg: data, pose: pose, intrinsics: k,
                                                width: Float(ci.extent.width), height: Float(ci.extent.height)))
                }
            }
        }
    }

    func captureView(shouldPresent roomDataForProcessing: CapturedRoomData, error: Error?) -> Bool { true }

    func captureView(didPresent processedResult: CapturedRoom, error: Error?) {
        if let error { onResult?(.failure(error)) } else { onResult?(.success(processedResult)) }
    }
}

@MainActor
final class RoomScanModel: ObservableObject {
    @Published var finishing = false
    @Published var progress = 0.0
    @Published var room: CapturedRoom?
    @Published var pieces: [RoomPiece] = []
    @Published var scene: SCNScene?
    @Published var error: String?
    @Published var saved: String?
    @Published var saving = false
    let controller = RoomScanController()
    private var panels: [RoomScene.Panel] = []

    init() {
        controller.onResult = { [weak self] result in
            DispatchQueue.main.async {
                guard let self, self.finishing, self.room == nil else { return }
                switch result {
                case .success(let room): self.analyze(room)
                case .failure(let e): self.error = e.localizedDescription
                }
            }
        }
    }

    func finish() {
        finishing = true
        controller.finish()
    }

    private func analyze(_ room: CapturedRoom) {
        let anchors = controller.anchors, frames = controller.frames
        let panels = Self.panels(room)
        self.panels = panels
        Task {
            let found = await Task.detached(priority: .userInitiated) { () -> [RoomPiece] in
                let pieces = Self.splitter(room).split(MeshScanModel.merge(anchors))
                return RoomVision.recognize(pieces, frames) { p in
                    DispatchQueue.main.async { self.progress = p }
                }
            }.value
            pieces = found
            rebuild()
            self.room = room
        }
    }

    func rebuild() { scene = RoomScene.make(panels: panels, pieces: pieces) }

    nonisolated private static func splitter(_ room: CapturedRoom) -> RoomSplitter {
        let bottoms = room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }
        let tops = room.walls.map { $0.transform.columns.3.y + $0.dimensions.y / 2 }
        let floor = room.floors.first
        return RoomSplitter(
            walls: room.walls.map { .init(transform: $0.transform, width: $0.dimensions.x, height: $0.dimensions.y) },
            boxes: room.objects.map { .init(name: RoomReport.name($0.category), transform: $0.transform, size: $0.dimensions) },
            floorY: floor?.transform.columns.3.y ?? bottoms.min() ?? -.infinity,
            ceilingY: tops.max() ?? .infinity,
            floor: floor.map { f in
                f.polygonCorners.map { c in
                    let w = f.transform * SIMD4<Float>(c.x, c.y, c.z, 1)
                    return SIMD2<Float>(w.x, w.z)
                }
            } ?? [])
    }

    private static func panels(_ room: CapturedRoom) -> [RoomScene.Panel] {
        func make(_ name: String, _ list: [CapturedRoom.Surface], _ color: UIColor, _ t: CGFloat) -> [RoomScene.Panel] {
            list.map { .init(name: name, transform: $0.transform, width: $0.dimensions.x, height: $0.dimensions.y, color: color, thickness: t) }
        }
        return make("Стіна", room.walls, UIColor(white: 0.9, alpha: 1), 0.02)
            + make("Підлога", room.floors, UIColor(white: 0.75, alpha: 1), 0.02)
            + make("Двері", room.doors, UIColor(red: 0.62, green: 0.43, blue: 0.27, alpha: 1), 0.05)
            + make("Вікно", room.windows, UIColor(red: 0.55, green: 0.78, blue: 0.9, alpha: 1), 0.05)
    }

    func save() {
        guard let room, !saving else { return }
        saving = true
        let pieces = pieces, panels = panels
        Task {
            do {
                try await Task.detached(priority: .userInitiated) {
                    let folder = try ScanStore.newFolder("Приміщення")
                    try room.export(to: folder.appendingPathComponent("room.usdz"), exportOptions: .parametric)
                    let full = RoomScene.make(panels: panels, pieces: pieces)
                    _ = full.write(to: folder.appendingPathComponent("room-full.usdz"), options: nil, delegate: nil, progressHandler: nil)
                    try RoomScene.obj(panels: panels, pieces: pieces)
                        .write(to: folder.appendingPathComponent("room-full.obj"), atomically: true, encoding: .utf8)
                    try RoomReport.text(room, pieces: pieces)
                        .write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
                }.value
                saved = "Збережено 3D-моделі та файл із розмірами. Повна кімната з формою речей: room-full."
            } catch {
                self.error = error.localizedDescription
            }
            saving = false
        }
    }
}

enum RoomReport {
    private static func m(_ v: Float) -> String { String(format: "%.2f м", v) }

    /// Площа багатокутника в просторі; не залежить від орієнтації осей.
    static func area(_ s: CapturedRoom.Surface) -> Float {
        let c = s.polygonCorners
        guard c.count >= 3 else { return s.dimensions.x * s.dimensions.y }
        var sum = SIMD3<Float>(repeating: 0)
        for i in 1..<(c.count - 1) { sum += simd_cross(c[i] - c[0], c[i + 1] - c[0]) }
        return simd_length(sum) / 2
    }

    static func m2(_ v: Float) -> String { String(format: "%.2f", v) }
    static func sq(_ v: Float) -> String { String(format: "%.1f м²", v) }

    static func totals(_ room: CapturedRoom) -> String {
        let walls = room.walls.map(area).reduce(0, +)
        guard walls > 0 else { return "" }
        let holes = (room.doors + room.windows + room.openings).map(area).reduce(0, +)
        var out = "Усі стіни \(sq(walls)), без прорізів \(sq(max(0, walls - holes)))"
        let floor = room.floors.map(area).reduce(0, +)
        if floor > 0 { out += ". Підлога \(sq(floor))" }
        return out
    }

    static func text(_ room: CapturedRoom, pieces: [RoomPiece]? = nil) -> String {
        var out = ["РОЗМІРИ ПРИМІЩЕННЯ", "Виміряно телефоном: перед ремонтом перевір рулеткою.", ""]
        let floor = room.floors.map(area).reduce(0, +)
        if floor > 0 { out.append("Площа підлоги: " + String(format: "%.1f м²", floor)) }
        if let h = room.walls.map(\.dimensions.y).max() { out.append("Висота: " + m(h)) }
        let sum = totals(room)
        if !sum.isEmpty { out.append(sum) }
        func add(_ title: String, _ list: [CapturedRoom.Surface]) {
            guard !list.isEmpty else { return }
            out += ["", title]
            for (i, s) in list.enumerated() {
                out.append("\(i + 1). ширина \(m(s.dimensions.x)), висота \(m(s.dimensions.y)), площа \(sq(area(s)))")
            }
        }
        add("Стіни", room.walls)
        add("Двері", room.doors)
        add("Вікна", room.windows)
        add("Прорізи", room.openings)
        if let pieces {
            if !pieces.isEmpty { out += ["", "Меблі та речі (ширина × висота × глибина)"] }
            for p in pieces { out.append("\(p.name): \(m(p.size.x)) × \(m(p.size.y)) × \(m(p.size.z))") }
        } else if !room.objects.isEmpty {
            out += ["", "Меблі та техніка (ширина × висота × глибина)"]
            for o in room.objects {
                let d = o.dimensions
                out.append("\(name(o.category)): \(m(d.x)) × \(m(d.y)) × \(m(d.z))")
            }
        }
        return out.joined(separator: "\n") + "\n"
    }

    static func name(_ c: CapturedRoom.Object.Category) -> String {
        switch c {
        case .bed: return "Ліжко"
        case .sofa: return "Диван"
        case .chair: return "Стілець"
        case .table: return "Стіл"
        case .storage: return "Шафа"
        case .refrigerator: return "Холодильник"
        case .stove: return "Плита"
        case .oven: return "Духовка"
        case .sink: return "Мийка"
        case .toilet: return "Унітаз"
        case .bathtub: return "Ванна"
        case .television: return "Телевізор"
        case .washerDryer: return "Пральна машина"
        case .dishwasher: return "Посудомийка"
        case .fireplace: return "Камін"
        case .stairs: return "Сходи"
        default: return "Інше"
        }
    }
}

private struct RoomContainer: UIViewControllerRepresentable {
    let controller: RoomScanController
    func makeUIViewController(context: Context) -> RoomScanController { controller }
    func updateUIViewController(_ vc: RoomScanController, context: Context) {}
}

struct RoomScanView: View {
    @StateObject private var model = RoomScanModel()
    @Environment(\.dismiss) private var dismiss

    /// Перегляд перед збереженням: назви можна виправити, зайве видалити.
    private var review: some View {
        NavigationStack {
            VStack(spacing: 0) {
                SceneView(scene: model.scene, options: [.allowsCameraControl, .autoenablesDefaultLighting])
                    .frame(height: 300)
                List {
                    Section("Знайдено предметів: \(model.pieces.count)") {
                        ForEach($model.pieces) { $piece in
                            HStack(spacing: 12) {
                                Circle().frame(width: 14, height: 14)
                                    .foregroundStyle(Color(RoomScene.color(model.pieces.firstIndex { $0.id == piece.id } ?? 0)))
                                VStack(alignment: .leading, spacing: 2) {
                                    TextField("Назва", text: $piece.name)
                                    Text(String(format: "%.2f × %.2f × %.2f м", piece.size.x, piece.size.y, piece.size.z)
                                         + (piece.hasShape ? "" : ", без точної форми"))
                                        .font(.caption).foregroundStyle(.secondary)
                                }
                            }
                        }
                        .onDelete { model.pieces.remove(atOffsets: $0); model.rebuild() }
                    }
                }
                .scrollDismissesKeyboard(.interactively)
            }
            .navigationTitle("Кімната").navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Закрити") { dismiss() } }
                ToolbarItem(placement: .confirmationAction) {
                    Button(model.saving ? "Зберігаю…" : "Зберегти") { model.save() }.disabled(model.saving)
                }
            }
        }
    }

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else if model.room != nil {
                review
            } else {
                RoomContainer(controller: model.controller).ignoresSafeArea()
                VStack {
                    HStack { CloseButton { dismiss() }; Spacer() }
                    Spacer()
                    if model.finishing {
                        ProgressView(model.progress > 0 ? "Впізнаю предмети: \(Int(model.progress * 100))%" : "Обробляю…")
                            .padding().background(.ultraThinMaterial, in: Capsule())
                    } else {
                        Button("Завершити") { model.finish() }.buttonStyle(.borderedProminent)
                    }
                }
                .controlSize(.large).padding()
            }
        }
        .onAppear { UIApplication.shared.isIdleTimerDisabled = true }
        .onDisappear { UIApplication.shared.isIdleTimerDisabled = false }
    }
}
