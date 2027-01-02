import ARKit
import ImageIO
import RoomPlan
import SceneKit
import SwiftUI
import simd

/// Обхід кімнат одним сеансом ARKit: координати спільні, тому кімнати самі стоять на своїх місцях.
final class WalkController: UIViewController, RoomCaptureViewDelegate, RoomCaptureSessionDelegate {
    var onData: ((Result<CapturedRoomData, Error>) -> Void)?
    var onMap: ((PhotoMap) -> Void)?
    var onSnap: ((String) -> Void)?
    private(set) var anchors: [ARMeshAnchor] = []
    private(set) var photos: [RoomPhoto] = []
    static let limit = 140
    private var walls: [PhotoMap.Wall] = []
    private var picker = PhotoPicker()
    private var ticks = 0, writing = 0
    private let shots = (try? ScanStore.tempFolder("foto")) ?? FileManager.default.temporaryDirectory
    private let arSession: ARSession
    private var roomView: RoomCaptureView!
    private var timer: Timer?
    private var wanted = false, running = false, waiting = false
    private let queue = DispatchQueue(label: "ua.voltum.frames", qos: .utility)
    private let context = CIContext()

    init(_ session: ARSession) { arSession = session; super.init(nibName: nil, bundle: nil) }
    required init?(coder: NSCoder) { fatalError("немає в інтерфейсі") }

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
        timer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in self?.collect() }
        if wanted { begin() }
    }
    override func viewWillDisappear(_ animated: Bool) {
        super.viewWillDisappear(animated)
        timer?.invalidate()
        if running { roomView.captureSession.stop() }
        arSession.pause()
    }

    /// Починає нову кімнату; сеанс ARKit той самий.
    func begin() {
        wanted = true
        guard isViewLoaded, view.window != nil else { return }
        photos = []
        walls = []
        picker = PhotoPicker()
        running = true
        roomView.captureSession.run(configuration: RoomCaptureSession.Configuration())
    }
    func end() {
        collect()
        waiting = true
        running = false
        roomView.captureSession.stop(pauseARSession: false)
    }
    /// Кидає кімнату, не чекаючи результату.
    func drop() { waiting = false; if running { running = false; roomView.captureSession.stop(pauseARSession: false) } }

    func captureSession(_ session: RoomCaptureSession, didStartWith configuration: RoomCaptureSession.Configuration) {
        // RoomPlan запускає ARKit без сітки, тому після старту вмикаємо її додатково.
        DispatchQueue.main.async {
            let c = (self.arSession.configuration as? ARWorldTrackingConfiguration) ?? ARWorldTrackingConfiguration()
            c.sceneReconstruction = .mesh
            if ARWorldTrackingConfiguration.supportsFrameSemantics(.sceneDepth) { c.frameSemantics.insert(.sceneDepth) }
            self.arSession.run(c)
        }
    }
    func captureSession(_ session: RoomCaptureSession, didUpdate room: CapturedRoom) {
        let w = room.walls.map { PhotoMap.Wall(transform: $0.transform, width: $0.dimensions.x, height: $0.dimensions.y) }
        DispatchQueue.main.async { if self.running { self.walls = w } }
    }
    func captureSession(_ session: RoomCaptureSession, didEndWith data: CapturedRoomData, error: Error?) { finish(data, error) }
    /// Готову кімнату складаємо самі: вікно результату RoomPlan зупиняло б обхід.
    func captureView(shouldPresent data: CapturedRoomData, error: Error?) -> Bool { finish(data, error); return false }
    func captureView(didPresent processedResult: CapturedRoom, error: Error?) {}
    private func finish(_ data: CapturedRoomData, _ error: Error?) {
        DispatchQueue.main.async {
            if !self.waiting {
                // Дзвінок чи згортання додатка обірвали зйомку посеред кімнати.
                guard self.running, error != nil else { return }
                self.running = false
                self.onData?(.failure(Broken()))
                return
            }
            self.waiting = false
            self.onData?(error.map { .failure($0) } ?? .success(data))
        }
    }

    struct Broken: LocalizedError { var errorDescription: String? { "Зйомку кімнати перервано. Зніми її ще раз. Якщо далі кімнати стануть не на свої місця, заверши цей обхід і почни новий." } }

    private func collect() {
        guard running || waiting, let f = arSession.currentFrame else { return }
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
            if let data = self.context.jpegRepresentation(of: ci, colorSpace: CGColorSpaceCreateDeviceRGB(), options: quality), (try? data.write(to: url)) != nil {
                var p = RoomPhoto(url: url, pose: pose, k: SIMD4<Float>(k[0][0], k[1][1], k[2][0], k[2][1]), size: SIMD2<Float>(Float(ci.extent.width), Float(ci.extent.height)), blur: blur, note: note)
                if let map {
                    let (d, w, h) = LidarMesh.depth(map)
                    p.depth = d; p.depthWidth = w; p.depthHeight = h
                    let z = Float(d[h / 2 * w + w / 2]) / 1000
                    if !note.isEmpty, z > 0.1 { let q = pose * SIMD4<Float>(0, 0, -z, 1); p.at = SIMD3<Float>(q.x, q.y, q.z) }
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
    func settled(_ done: @escaping () -> Void) { queue.async { DispatchQueue.main.async(execute: done) } }
    func cleanup() { try? FileManager.default.removeItem(at: shots) }
}

/// Знята кімната обходу. Речі впізнаються у фоні, поки людина йде далі.
@MainActor final class WalkRoom: ObservableObject, Identifiable {
    nonisolated let id = UUID()
    @Published var name: String
    @Published var floor: Int
    @Published fileprivate(set) var ready = false
    let room: CapturedRoom, photos: [RoomPhoto], seen: Float
    fileprivate(set) var pieces: [RoomPiece] = []
    /// Контур підлоги згори.
    var outline: [SIMD2<Float>] {
        guard let f = room.floors.first else { return [] }
        return f.polygonCorners.map { let p = f.transform * SIMD4<Float>($0.x, $0.y, $0.z, 1); return SIMD2(p.x, p.z) }
    }
    var area: Float { room.floors.map(RoomReport.area).reduce(0, +) }

    init(_ room: CapturedRoom, _ name: String, _ floor: Int, _ photos: [RoomPhoto], _ anchors: [ARMeshAnchor], seen: Float) {
        self.room = room; self.name = name; self.floor = floor; self.photos = photos; self.seen = seen
        let frames = photos
        Task {
            pieces = await Task.detached(priority: .utility) { () -> [RoomPiece] in
                let near = Self.near(anchors, room)
                let keys = frames.compactMap { p -> Keyframe? in
                    guard let d = try? Data(contentsOf: p.url, options: .mappedIfSafe) else { return nil }
                    return Keyframe(jpeg: d, pose: p.pose, intrinsics: simd_float3x3([p.k.x, 0, 0], [0, p.k.y, 0], [p.k.z, p.k.w, 1]), width: p.size.x, height: p.size.y)
                }
                return RoomVision.recognize(Self.splitter(room).split(LidarMesh.merge(near)), keys) { _ in }
            }.value
            ready = true
        }
    }
    /// Сітка всієї квартири велика, кімнаті потрібна лише своя частина.
    nonisolated private static func near(_ l: [ARMeshAnchor], _ room: CapturedRoom) -> [ARMeshAnchor] {
        let p = room.walls.flatMap { w -> [SIMD3<Float>] in [Float(-1), 1].map { let q = w.transform * SIMD4<Float>($0 * w.dimensions.x / 2, 0, 0, 1); return SIMD3(q.x, q.y, q.z) } }
        guard !p.isEmpty else { return l }
        let lo = p.reduce(SIMD3<Float>(repeating: .infinity), simd_min) - SIMD3(1.2, 2.5, 1.2), hi = p.reduce(SIMD3<Float>(repeating: -.infinity), simd_max) + SIMD3(1.2, 2.5, 1.2)
        return l.filter { let c = $0.transform.columns.3; return c.x > lo.x && c.y > lo.y && c.z > lo.z && c.x < hi.x && c.y < hi.y && c.z < hi.z }
    }
    nonisolated private static func splitter(_ room: CapturedRoom) -> RoomSplitter {
        let bottoms = room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }, tops = room.walls.map { $0.transform.columns.3.y + $0.dimensions.y / 2 }, floor = room.floors.first
        return RoomSplitter(
            walls: room.walls.map { .init(transform: $0.transform, width: $0.dimensions.x, height: $0.dimensions.y) },
            boxes: room.objects.map { .init(name: RoomReport.name($0.category), transform: $0.transform, size: $0.dimensions) },
            floorY: floor?.transform.columns.3.y ?? bottoms.min() ?? -.infinity, ceilingY: tops.max() ?? .infinity,
            floor: floor.map { f in f.polygonCorners.map { let w = f.transform * SIMD4<Float>($0.x, $0.y, $0.z, 1); return SIMD2<Float>(w.x, w.z) } } ?? [])
    }
    var floorY: Float { room.floors.first?.transform.columns.3.y ?? room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }.min() ?? 0 }

    /// Як назвав би кімнату майстер: за призначенням від RoomPlan, сантехнікою або формою.
    static func guess(_ room: CapturedRoom) -> String {
        for s in room.sections {
            switch s.label {
            case .bathroom: return "Ванна"
            case .bedroom: return "Спальня"
            case .kitchen: return "Кухня"
            case .livingRoom: return "Вітальня"
            case .diningRoom: return "Їдальня"
            default: break
            }
        }
        let has = { (c: CapturedRoom.Object.Category) in room.objects.contains { $0.category == c } }
        if has(.bathtub) { return "Ванна" }
        if has(.toilet) { return "Санвузол" }
        if has(.stove) || has(.refrigerator) { return "Кухня" }
        if has(.bed) { return "Спальня" }
        if has(.sofa) || has(.television) { return "Вітальня" }
        let l = room.walls.map(\.dimensions.x).sorted(by: >)
        if let a = l.first, let f = room.floors.first { let s = RoomReport.area(f); if a > 0, s / a < 1.8, s > 2 { return "Коридор" } }
        return "Кімната"
    }
}

/// Перехід із координат ARKit у координати плану.
enum Bake {
    /// Спільний поворот усього обходу: найдовші стіни стають рівно.
    static func level(_ rooms: [CapturedRoom]) -> simd_float4x4 {
        var x: Float = 0, y: Float = 0
        for w in rooms.flatMap(\.walls) {
            // Чотирикратний кут: паралельні й перпендикулярні стіни тягнуть в один бік.
            let a = atan2(w.transform.columns.0.z, w.transform.columns.0.x) * 4, k = w.dimensions.x * w.dimensions.x
            x += cos(a) * k; y += sin(a) * k
        }
        return simd_float4x4(simd_quatf(angle: atan2(y, x) / 4, axis: SIMD3(0, 1, 0)))
    }
    /// Місце, вже прив'язане до готового плану.
    static func plan(_ t: Tie) -> simd_float4x4 {
        let c = Float(t.c), s = Float(t.s)
        return simd_float4x4(SIMD4(c, 0, s, 0), SIMD4(0, 1, 0, 0), SIMD4(-s, 0, c, 0), SIMD4(Float(t.t.x), Float(t.floor), Float(t.t.y), 1)).inverse
    }
    static func turn(_ f: RoomFile, _ m: simd_float4x4) -> RoomFile {
        func q(_ t: [Float]) -> [Float] { RoomFile.flat(m * simd_float4x4(SIMD4(t[0], t[1], t[2], t[3]), SIMD4(t[4], t[5], t[6], t[7]), SIMD4(t[8], t[9], t[10], t[11]), SIMD4(t[12], t[13], t[14], t[15]))) }
        func s(_ l: [RoomFile.Surface]) -> [RoomFile.Surface] { l.map { .init(t: q($0.t), w: $0.w, h: $0.h) } }
        func v(_ p: [Float], _ w: Float) -> [Float] { let r = m * SIMD4(p[0], p[1], p[2], w); return [r.x, r.y, r.z] }
        var o = f
        o.walls = s(f.walls); o.doors = s(f.doors); o.windows = s(f.windows); o.openings = s(f.openings)
        o.floorY = f.floorY + m.columns.3.y
        o.things = f.things.map { .init(name: $0.name, center: v($0.center, 1), axis: v($0.axis, 0), size: $0.size) }
        return o
    }
    static func turn(_ p: RoomPhoto, _ m: simd_float4x4) -> RoomPhoto {
        var o = p
        o.pose = m * p.pose
        o.at = p.at.map { let r = m * SIMD4($0, 1); return SIMD3(r.x, r.y, r.z) }
        return o
    }
    /// Та сама кімната для плану на телефоні.
    static func scanned(_ r: CapturedRoom, _ f: RoomFile, _ m: simd_float4x4, dir: String, name: String, floor: Int, area: Float) -> Scanned {
        func ends(_ s: RoomFile.Surface) -> (Spot, Spot) {
            let c = Spot(Double(s.t[12]), Double(s.t[14])), u = Spot(Double(s.t[0]), Double(s.t[2])), w = Double(s.w) / 2
            return (c - u * w, c + u * w)
        }
        var o = Scanned(dir: dir, name: name, floor: floor, area: Double(area))
        o.walls = f.walls.map { let e = ends($0); return .init(a: e.0, b: e.1, h: Double($0.h)) }
        for (k, l) in [("doors", f.doors), ("windows", f.windows), ("openings", f.openings)] { o.holes += l.map { .init(kind: k, at: Spot(Double($0.t[12]), Double($0.t[14])), w: Double($0.w), low: Double($0.t[13] - $0.h / 2 - f.floorY), h: Double($0.h)) } }
        if let g = r.floors.first { o.outline = g.polygonCorners.map { let p = m * g.transform * SIMD4<Float>($0.x, $0.y, $0.z, 1); return Spot(Double(p.x), Double(p.z)) } }
        o.things = f.things.map { t in
            let x = Spot(Double(t.axis[0]), Double(t.axis[2])) * Double(t.size[0]) / 2, z = Spot(Double(-t.axis[2]), Double(t.axis[0])) * Double(t.size[2]) / 2, c = Spot(Double(t.center[0]), Double(t.center[2]))
            return .init(name: t.name, corners: [c - x - z, c + x - z, c + x + z, c - x + z], h: Double(t.size[1]), low: Double(t.center[1] - t.size[1] / 2 - f.floorY))
        }
        return o
    }
}

@MainActor final class Walk: ObservableObject {
    enum Phase: Equatable { case intro, scanning, closing, between, review, saving }
    @Published var phase: Phase
    @Published private(set) var rooms: [WalkRoom] = []
    @Published private(set) var map = PhotoMap()
    @Published var flash = ""
    @Published var error: String?
    @Published var object = ""
    let site: Site?
    /// Прив'язка до готового плану: нові кімнати стануть на свої місця.
    private(set) var tie: Tie?
    private(set) var level = 1
    private(set) var controller: WalkController
    private var base: Float?

    init(_ site: Site?) {
        self.site = site
        controller = WalkController(ARSession())
        phase = site == nil ? .scanning : .intro
        object = site?.pack.title ?? ""
        level = site?.pack.floors.map(\.id).filter { $0 > 0 }.min() ?? 1
    }
    /// Чи є до чого прив'язувати нову кімнату.
    var anchored: Bool { site?.pack.floors.contains { !$0.walk.isEmpty } ?? false }

    func start(tied: Bool) {
        if tied, let b = Eye.bond, b.uid == site?.uid {
            tie = b.tie; level = b.level; base = Float(b.tie.floor)
            controller = WalkController(Eye.session)
        }
        controller.onMap = { [weak self] in self?.map = $0 }
        controller.onSnap = { [weak self] t in self?.say(t) }
        controller.onData = { [weak self] r in
            guard let self else { return }
            switch r { case .failure(let e): self.fail(e.localizedDescription); case .success(let d): self.controller.settled { self.build(d) } }
        }
        phase = .scanning
        controller.begin()
    }
    func say(_ t: String) { flash = t; DispatchQueue.main.asyncAfter(deadline: .now() + 2.5) { if self.flash == t { self.flash = "" } } }
    private func fail(_ t: String) { error = t; phase = rooms.isEmpty ? .scanning : .between; if rooms.isEmpty { controller.begin() } }

    func close() { phase = .closing; controller.end() }
    private func build(_ d: CapturedRoomData) {
        let shots = controller.photos, mesh = controller.anchors, seen = map.share
        Task {
            do {
                let room = try await RoomBuilder(options: [.beautifyObjects]).capturedRoom(from: d)
                guard room.walls.count > 1 else { fail("Стін замало. Пройди вздовж кожної стіни ще раз."); return }
                let y = room.floors.first?.transform.columns.3.y ?? room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }.min() ?? 0
                if base == nil { base = y }
                // Підлога вище чи нижче на пів поверху й більше – це вже інший поверх.
                var f = level + Int(((y - base!) / 2.9).rounded())
                if f < 1 { f = level }
                let r = WalkRoom(room, fresh(WalkRoom.guess(room)), f, shots, mesh, seen: seen)
                rooms.append(r)
                phase = .between
                UINotificationFeedbackGenerator().notificationOccurred(.success)
            } catch { fail(error.localizedDescription) }
        }
    }
    /// Друга спальня стає «Спальня 2».
    private func fresh(_ n: String) -> String {
        let used = Set(rooms.map(\.name) + (site?.pack.rooms.map(\.name) ?? []))
        if n != "Кімната", !used.contains(n) { return n }
        var i = n == "Кімната" ? 1 : 2
        while used.contains("\(n) \(i)") { i += 1 }
        return "\(n) \(i)"
    }
    func next() { phase = .scanning; controller.begin() }
    func again() { if let r = rooms.popLast() { _ = r }; next() }
    func remove(_ r: WalkRoom) { rooms.removeAll { $0.id == r.id }; if rooms.isEmpty { next() } }
    /// Останню кімнату не знято: завершуємо з тим, що є.
    func review() { controller.drop(); phase = .review }
    func quit() { controller.drop(); controller.cleanup() }

    /// Кімнати в координатах плану – для перегляду й збереження.
    private func baked() -> [(room: WalkRoom, file: RoomFile, turn: simd_float4x4)] {
        let m = tie.map(Bake.plan) ?? Bake.level(rooms.map(\.room))
        return rooms.map { ($0, Bake.turn(RoomFile($0.room, $0.pieces, object: object, name: $0.name), m), m) }
    }
    func draft() -> Pack {
        Pack(LocalPack.make(uid: "", title: object, walk: "", rooms: baked().map { Bake.scanned($0.room.room, $0.file, $0.turn, dir: $0.room.id.uuidString, name: $0.room.name, floor: $0.room.floor, area: $0.room.area) })) ?? Pack()
    }

    func save(_ done: @escaping (String) -> Void) {
        phase = .saving
        Task {
            // Речі ще впізнаються – чекаємо, щоб не загубити меблі.
            while rooms.contains(where: { !$0.ready }) { try? await Task.sleep(nanoseconds: 200_000_000) }
            let uid = site?.uid ?? Work.newId(), known = tie == nil ? nil : site?.pack.floors.first { $0.id == level }?.walk, walk = known ?? Work.newId()
            let title = object.trimmingCharacters(in: .whitespaces).isEmpty ? "Новий об'єкт" : object.trimmingCharacters(in: .whitespaces)
            let jobs = baked().map { b in
                (file: b.file, turn: b.turn, photos: b.room.photos, room: b.room.room, pieces: b.room.pieces, name: b.room.name, floor: b.room.floor, area: b.room.area)
            }
            do {
                let scans = try await Task.detached(priority: .userInitiated) { () -> [Scanned] in
                    try jobs.map { j in
                        let dir = try ScanStore.newFolder("Приміщення")
                        do {
                            let plan = RoomReport.plan(j.room, j.pieces)
                            try plan.dxf().write(to: dir.appendingPathComponent("plan.dxf"), atomically: true, encoding: .utf8)
                            try RoomReport.text(j.room, pieces: j.pieces).write(to: dir.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
                            var f = j.file
                            f.object = title; f.name = j.name.trimmingCharacters(in: .whitespaces); f.walk = walk; f.site = uid; f.floor = j.floor
                            let walls = f.walls.map { PhotoMap.Wall(transform: simd_float4x4(SIMD4($0.t[0], $0.t[1], $0.t[2], $0.t[3]), SIMD4($0.t[4], $0.t[5], $0.t[6], $0.t[7]), SIMD4($0.t[8], $0.t[9], $0.t[10], $0.t[11]), SIMD4($0.t[12], $0.t[13], $0.t[14], $0.t[15])), width: $0.w, height: $0.h) }
                            try f.write(to: dir, photos: PhotoMap.choose(j.photos.map { Bake.turn($0, j.turn) }, walls: walls))
                            return Bake.scanned(j.room, f, j.turn, dir: dir.lastPathComponent, name: f.name, floor: j.floor, area: j.area)
                        } catch { try? FileManager.default.removeItem(at: dir); throw error }
                    }
                }.value
                if let site { site.extend(scans, walk: walk) } else { _ = try SiteStore.shared.make(LocalPack.make(uid: uid, title: title, walk: walk, rooms: scans), uid: uid) }
                controller.cleanup()
                done(uid)
            } catch {
                self.error = error.localizedDescription
                phase = .review
            }
        }
    }
}
