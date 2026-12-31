import SwiftUI
import RoomPlan
import SceneKit
import ARKit
import ImageIO
import simd

final class RoomScanController: UIViewController, RoomCaptureViewDelegate, RoomCaptureSessionDelegate {
    var onResult: ((Result<CapturedRoom, Error>) -> Void)?
    private(set) var anchors: [ARMeshAnchor] = []
    private(set) var photos: [RoomPhoto] = []
    var onMap: ((PhotoMap) -> Void)?
    var onSnap: ((String) -> Void)?
    static let limit = 140
    private var walls: [PhotoMap.Wall] = []
    private var picker = PhotoPicker()
    private var ticks = 0
    private var writing = 0
    private let shots = (try? ScanStore.tempFolder("foto")) ?? FileManager.default.temporaryDirectory
    private let arSession = ARSession()
    private var roomView: RoomCaptureView!
    private var timer: Timer?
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
        timer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in self?.collect() }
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
            if ARWorldTrackingConfiguration.supportsFrameSemantics(.sceneDepth) { c.frameSemantics.insert(.sceneDepth) }
            self.arSession.run(c)
        }
    }

    /// Живий план від RoomPlan: за ним видно, які стіни ще без фото.
    func captureSession(_ session: RoomCaptureSession, didUpdate room: CapturedRoom) {
        let w = Self.walls(room)
        DispatchQueue.main.async { self.walls = w }
    }

    static func walls(_ room: CapturedRoom) -> [PhotoMap.Wall] {
        room.walls.map { .init(transform: $0.transform, width: $0.dimensions.x, height: $0.dimensions.y) }
    }

    /// Збирає сітку й різкі фото з різних ракурсів.
    private func collect() {
        guard let f = arSession.currentFrame else { return }
        ticks += 1
        if ticks % 5 == 0 {
            let found = f.anchors.compactMap { $0 as? ARMeshAnchor }
            if !found.isEmpty { anchors = found }
            onMap?(PhotoMap(walls: walls, photos: photos, camera: f.camera.transform))
        }
        guard case .normal = f.camera.trackingState else { return }
        let want = picker.want(f.camera.transform, time: f.timestamp, exposure: Float(f.camera.exposureDuration), focal: f.camera.intrinsics[0][0])
        if want, writing < 3, photos.count < Self.limit { store(f, blur: picker.blur, note: "") }
    }

    /// Фото важливого місця на вимогу: у найвищій якості, яку дає камера.
    func snap(_ note: String) {
        arSession.captureHighResolutionFrame { [weak self] frame, _ in
            DispatchQueue.main.async {
                guard let self, let f = frame ?? self.arSession.currentFrame else { return }
                self.store(f, blur: 0, note: note)
            }
        }
    }

    private func store(_ f: ARFrame, blur: Float, note: String) {
        writing += 1
        let image = f.capturedImage, k = f.camera.intrinsics, pose = f.camera.transform
        let map = f.sceneDepth?.depthMap ?? arSession.currentFrame?.sceneDepth?.depthMap
        let url = shots.appendingPathComponent(UUID().uuidString + ".jpg")
        queue.async {
            // Пікселі лишаються як у камері, а позначка орієнтації повертає фото для перегляду.
            let ci = CIImage(cvPixelBuffer: image).settingProperties([kCGImagePropertyOrientation as String: 6])
            let quality = [CIImageRepresentationOption(rawValue: kCGImageDestinationLossyCompressionQuality as String): 0.82]
            var photo: RoomPhoto?
            if let data = self.context.jpegRepresentation(of: ci, colorSpace: CGColorSpaceCreateDeviceRGB(), options: quality),
               (try? data.write(to: url)) != nil {
                var p = RoomPhoto(url: url, pose: pose, k: SIMD4<Float>(k[0][0], k[1][1], k[2][0], k[2][1]),
                                  size: SIMD2<Float>(Float(ci.extent.width), Float(ci.extent.height)), blur: blur, note: note)
                if let map {
                    let (d, w, h) = LaptopScanModel.depth(map)
                    p.depth = d; p.depthWidth = w; p.depthHeight = h
                    let z = Float(d[h / 2 * w + w / 2]) / 1000
                    if !note.isEmpty, z > 0.1 {
                        let q = pose * SIMD4<Float>(0, 0, -z, 1)
                        p.at = SIMD3<Float>(q.x, q.y, q.z)
                    }
                }
                photo = p
            }
            DispatchQueue.main.async {
                self.writing -= 1
                if let photo { self.photos.append(photo) }
                if !note.isEmpty { self.onSnap?(photo == nil ? "Фото не збереглося, спробуй ще раз" : "\(note): фото збережено") }
            }
        }
    }

    /// Кадри для розпізнавання речей беруться з тих самих фото.
    var frames: [Keyframe] {
        photos.compactMap { p in
            guard let d = try? Data(contentsOf: p.url, options: .mappedIfSafe) else { return nil }
            return Keyframe(jpeg: d, pose: p.pose, intrinsics: simd_float3x3([p.k.x, 0, 0], [0, p.k.y, 0], [p.k.z, p.k.w, 1]), width: p.size.x, height: p.size.y)
        }
    }

    /// Виконує дію, щойно останнє фото записано на диск.
    func settled(_ done: @escaping () -> Void) {
        queue.async { DispatchQueue.main.async(execute: done) }
    }

    func cleanup() { try? FileManager.default.removeItem(at: shots) }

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
    @Published var plan: CGImage?
    @Published var error: String?
    @Published var saved: String?
    @Published var saving = false
    @Published var map = PhotoMap()
    @Published var flash: String?
    @Published var name = ""
    @Published var object = UserDefaults.standard.string(forKey: "object") ?? ""
    let controller = RoomScanController()
    private var panels: [RoomScene.Panel] = []

    init() {
        controller.onMap = { [weak self] in self?.map = $0 }
        controller.onSnap = { [weak self] text in
            self?.flash = text
            DispatchQueue.main.asyncAfter(deadline: .now() + 2.5) { if self?.flash == text { self?.flash = nil } }
        }
        controller.onResult = { [weak self] result in
            DispatchQueue.main.async {
                guard let self, self.finishing, self.room == nil else { return }
                switch result {
                case .success(let room): self.controller.settled { self.analyze(room) }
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
            self.room = room
            rebuild()
        }
    }

    func rebuild() {
        scene = RoomScene.make(panels: panels, pieces: pieces)
        plan = room.flatMap { RoomReport.plan($0, pieces).image() }
    }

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

    private static func file(_ room: CapturedRoom, _ pieces: [RoomPiece], object: String, name: String) -> RoomFile {
        func s(_ l: [CapturedRoom.Surface]) -> [RoomFile.Surface] { l.map { .init(t: RoomFile.flat($0.transform), w: $0.dimensions.x, h: $0.dimensions.y) } }
        var f = RoomFile()
        f.object = object.trimmingCharacters(in: .whitespaces)
        f.name = name.trimmingCharacters(in: .whitespaces)
        f.created = ISO8601DateFormatter().string(from: Date())
        f.walls = s(room.walls); f.doors = s(room.doors); f.windows = s(room.windows); f.openings = s(room.openings)
        f.floorY = room.floors.first?.transform.columns.3.y
            ?? room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }.min() ?? 0
        f.things = pieces.map { p in
            .init(name: p.name, center: [p.center.x, p.center.y, p.center.z], axis: [p.axis.x, p.axis.y, p.axis.z], size: [p.size.x, p.size.y, p.size.z])
        }
        return f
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
        UserDefaults.standard.set(object, forKey: "object")
        let file = Self.file(room, pieces, object: object, name: name), walls = RoomScanController.walls(room), shots = controller.photos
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
                    let plan = RoomReport.plan(room, pieces)
                    try plan.pdf().write(to: folder.appendingPathComponent("plan.pdf"))
                    try plan.dxf().write(to: folder.appendingPathComponent("plan.dxf"), atomically: true, encoding: .utf8)
                    try RoomReport.text(room, pieces: pieces)
                        .write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
                    try file.write(to: folder, photos: PhotoMap.choose(shots, walls: walls))
                }.value
                controller.cleanup()
                saved = "Збережено кімнату, план, розміри й фото стін. " + (WebServer.shared.paired ? "На ноутбук усе піде саме, коли він буде поруч." : "З'єднай телефон із ноутбуком, щоб відкрити кімнату там.")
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

    static func plan(_ room: CapturedRoom, _ pieces: [RoomPiece]? = nil) -> Plan2D {
        func l(_ s: [CapturedRoom.Surface]) -> [Plan2D.Line] { s.map { Plan2D.line($0.transform, $0.dimensions.x) } }
        var p = Plan2D(walls: l(room.walls), doors: l(room.doors), windows: l(room.windows), openings: l(room.openings))
        if let pieces {
            p.items = pieces.map { x in
                let z = SIMD3<Float>(-x.axis.z, 0, x.axis.x)
                return .init(name: x.name, corners: [(-1, -1), (1, -1), (1, 1), (-1, 1)].map { k in
                    let q = x.center + x.axis * (Float(k.0) * x.size.x / 2) + z * (Float(k.1) * x.size.z / 2)
                    return SIMD2<Float>(q.x, -q.z)
                })
            }
        } else {
            p.items = room.objects.map { o in
                .init(name: name(o.category), corners: [(-1, -1), (1, -1), (1, 1), (-1, 1)].map { k in
                    let q = o.transform * SIMD4<Float>(Float(k.0) * o.dimensions.x / 2, 0, Float(k.1) * o.dimensions.z / 2, 1)
                    return SIMD2<Float>(q.x, -q.z)
                })
            }
        }
        p.area = room.floors.map(area).reduce(0, +)
        p.height = room.walls.map(\.dimensions.y).max() ?? 0
        return p.leveled()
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

    private var review: some View {
        RoomReview(scene: model.scene, plan: model.plan, pieces: $model.pieces, saving: model.saving,
                   changed: model.rebuild, save: model.save, close: { model.controller.cleanup(); dismiss() },
                   object: $model.object, name: $model.name,
                   note: "Фото: \(model.map.count), стін на фото \(Int(model.map.share * 100))%")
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
                    HStack(alignment: .top) {
                        CloseButton { model.controller.cleanup(); dismiss() }
                        Spacer()
                        if !model.finishing { MiniMap(map: model.map) }
                    }
                    Spacer()
                    if model.finishing {
                        ProgressView(model.progress > 0 ? "Впізнаю предмети: \(Int(model.progress * 100))%" : "Обробляю…")
                            .padding().background(.ultraThinMaterial, in: Capsule())
                    } else {
                        RoomScanBar(map: model.map, flash: model.flash, snap: model.controller.snap, finish: model.finish)
                    }
                }
                .padding()
            }
        }
        .onAppear { UIApplication.shared.isIdleTimerDisabled = true }
        .onDisappear { UIApplication.shared.isIdleTimerDisabled = false }
    }
}
