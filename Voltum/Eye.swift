import ARKit
import SceneKit
import SwiftUI

/// Камера з планом поверх стін. Прив'язка живе разом із сеансом ARKit: між режимами й кімнатами її не треба повторювати.
@MainActor final class Eye: ObservableObject {
    struct Look: Equatable { var room = "", wall = 0, x = 0.0, h = 0.0, far = 0.0 }
    struct Bond { var uid: String, level: Int, tie: Tie, at: V3 }
    static let session = ARSession()
    static var bond: Bond?
    /// Показ без камери: кімната з плану замість справжньої.
    struct Demo { var room: String, wall: Int, back: Double, tied: Bool }
    static var demo: Demo?

    let site: Site
    let view: SCNView
    @Published private(set) var tie: Tie?
    @Published var level = 1
    @Published private(set) var room: Pack.Room?
    @Published private(set) var look: Look?
    /// Що заважає камері бачити простір.
    @Published private(set) var trouble = ""
    @Published private(set) var lost = false
    @Published private(set) var denied = false
    /// Кут під хрестиком: exact – його утворюють дві знайдені стіни.
    @Published private(set) var corner: (at: V3, exact: Bool)?
    @Published private(set) var first: V3?
    @Published private(set) var reach = 0.0
    /// Куди повернутися, щоб побачити вибрану точку.
    @Published private(set) var side = ""
    @Published private(set) var walked = 0.0
    var hunting = false { didSet { if !hunting { corner = nil; ball.isHidden = true } } }
    var selected: String? { didSet { if selected != oldValue { paint() } } }
    var wires = 1.0 { didSet { cables.opacity = wires; zones.opacity = wires } }
    var xray = false
    var torch = false { didSet { Torch.set(torch) } }

    private let root = SCNNode(), marks = SCNNode(), cables = SCNNode(), zones = SCNNode(), outline = SCNNode(), sizes = SCNNode(), ball = SCNNode(), thread = SCNNode()
    private let painter = Painter(), watch = Watch()
    private var timer: Timer?
    private var painted = "", framed = ""
    private let queue = DispatchQueue(label: "ua.voltum.foto", qos: .userInitiated)

    /// Де на екрані хрестик: вище середини, бо знизу картка.
    static let aim = CGPoint(x: 0.5, y: 0.4)

    init(_ site: Site) {
        self.site = site
        if Self.demo != nil { view = SCNView() } else {
            let v = ARSCNView()
            v.session = Self.session
            v.automaticallyUpdatesLighting = false
            view = v
        }
        view.scene = SCNScene()
        view.antialiasingMode = .multisampling2X
        view.delegate = painter
        for n in [root, ball, thread] { view.scene?.rootNode.addChildNode(n) }
        for n in [zones, cables, outline, sizes, marks] { root.addChildNode(n) }
        root.isHidden = true
        painter.sized = [sizes, thread]
        let s = SCNSphere(radius: 0.012)
        s.firstMaterial = Self.paint(UIColor(red: 0.12, green: 0.54, blue: 0.32, alpha: 1))
        ball.geometry = s
        ball.isHidden = true
        watch.failed = { [weak self] e in self?.denied = (e as? ARError)?.code == .cameraUnauthorized; self?.trouble = e.localizedDescription }
        if let b = Self.bond, b.uid == site.uid { tie = b.tie; level = b.level; place() }
        if let d = Self.demo { stage(d) }
    }

    func start() {
        timer?.invalidate()
        timer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.tick() } }
        guard Self.demo == nil else { tick(); return }
        guard ARWorldTrackingConfiguration.isSupported else { trouble = "Цей пристрій не вміє накладати план на камеру"; return }
        let c = ARWorldTrackingConfiguration()
        c.planeDetection = [.horizontal, .vertical]
        if ARWorldTrackingConfiguration.supportsSceneReconstruction(.mesh) { c.sceneReconstruction = .mesh }
        if let f = ARWorldTrackingConfiguration.recommendedVideoFormatForHighResolutionFrameCapturing { c.videoFormat = f }
        Self.session.delegate = watch
        // З прив'язкою ARKit сам упізнає місце; без неї починаємо з чистого аркуша.
        Self.session.run(c, options: tie == nil ? [.resetTracking, .removeExistingAnchors] : [])
    }
    func stop(pause: Bool = true) {
        timer?.invalidate()
        torch = false
        if Self.demo == nil, pause { Self.session.pause() }
    }

    // MARK: прив'язка

    private struct Ray { var from: V3, dir: V3 }
    private func ray() -> Ray? {
        if Self.demo != nil {
            guard let p = view.pointOfView else { return nil }
            let f = p.simdWorldFront, o = p.simdWorldPosition
            return Ray(from: V3(o), dir: V3(f))
        }
        guard let v = view as? ARSCNView, v.bounds.width > 0,
              let q = v.raycastQuery(from: CGPoint(x: v.bounds.width * Self.aim.x, y: v.bounds.height * Self.aim.y), allowing: .estimatedPlane, alignment: .any) else { return nil }
        return Ray(from: V3(q.origin), dir: V3(q.direction))
    }
    private func planes(near hit: V3) -> ([Tie.Plane], Double?) {
        var walls: [Tie.Plane] = [], floor: Double?
        for a in Self.session.currentFrame?.anchors ?? [] {
            guard let p = a as? ARPlaneAnchor else { continue }
            let c4 = p.transform * SIMD4<Float>(p.center, 1), c = V3(Double(c4.x), Double(c4.y), Double(c4.z)), n = p.transform.columns.1
            let size = Double(max(p.planeExtent.width, p.planeExtent.height)), d = c - hit, far = (d.x * d.x + d.y * d.y + d.z * d.z).squareRoot()
            if p.alignment == .vertical { if far < size / 2 + 1 { walls.append(Tie.Plane(p: c, n: V3(Double(n.x), Double(n.y), Double(n.z)))) } }
            else if p.classification == .floor || (size > 1 && c.y < hit.y + 0.15) { floor = min(floor ?? .infinity, c.y) }
        }
        return (walls, floor)
    }
    private func hunt() {
        guard let v = view as? ARSCNView, v.bounds.width > 0, let q = v.raycastQuery(from: CGPoint(x: v.bounds.width * Self.aim.x, y: v.bounds.height * Self.aim.y), allowing: .estimatedPlane, alignment: .any),
              let r = v.session.raycast(q).first else { corner = nil; ball.isHidden = true; return }
        let t = r.worldTransform.columns.3, hit = V3(Double(t.x), Double(t.y), Double(t.z)), (walls, floor) = planes(near: hit)
        // Плінтус чи меблі закривають низ кута – цілитися можна й вище, підлога вже відома.
        var low = hit
        if let floor, hit.y > floor { low.y = floor }
        let c = Tie.corner(low, walls, floor: floor)
        corner = c
        ball.simdPosition = SIMD3<Float>(c.at)
        ball.isHidden = false
        thread.childNodes.forEach { $0.removeFromParentNode() }
        if let first {
            let a = SIMD3<Float>(first), b = SIMD3<Float>(c.at)
            reach = Double(simd_distance(SIMD2(a.x, a.z), SIMD2(b.x, b.z)))
            thread.addChildNode(Self.bar(a, b, 0.004, Self.paint(.white)))
        }
    }
    func takeFirst() { first = corner?.at; UINotificationFeedbackGenerator().notificationOccurred(.success) }
    func forget() { first = nil; thread.childNodes.forEach { $0.removeFromParentNode() }; reach = 0 }
    /// Другий кут: повертає прив'язку, але не вмикає її, доки розміри не зійшлися.
    func close(_ w: Pack.Wall) -> Tie? { guard let first, let c = corner?.at else { return nil }; return Tie(a: w.a, b: w.b, wa: first, wb: c) }
    func accept(_ t: Tie, level: Int) {
        tie = t
        self.level = level
        hunting = false
        forget()
        Self.bond = Bond(uid: site.uid, level: level, tie: t, at: eye ?? .zero)
        walked = 0
        place()
        tick()
        UINotificationFeedbackGenerator().notificationOccurred(.success)
    }
    func untie() { tie = nil; Self.bond = nil; room = nil; look = nil; root.isHidden = true; painted = ""; framed = ""; forget() }
    /// Уточнює місце за одним кутом: поворот лишається, зсув виправляється. Повертає зсув або nil, коли кута поруч немає.
    func refine() -> Double? {
        guard var t = tie, let c = corner?.at else { return nil }
        let p = t.plan(c).at
        let all = site.pack.rooms.filter { $0.floor == level }.flatMap { r in r.walls.flatMap { [$0.a, $0.b] } }
        func far(_ q: Spot) -> Double { ((q.x - p.x) * (q.x - p.x) + (q.y - p.y) * (q.y - p.y)).squareRoot() }
        guard let q = all.min(by: { far($0) < far($1) }), far(q) < 0.6 else { return nil }
        let w = t.world(q, 0)
        t.t += Spot(c.x - w.x, c.z - w.z)
        t.floor = c.y
        let d = far(q)
        accept(t, level: level)
        return d
    }
    private var eye: V3? { view.pointOfView.map { V3($0.simdWorldPosition) } }
    private func place() {
        guard let t = tie else { root.isHidden = true; return }
        let c = Float(t.c), s = Float(t.s)
        root.simdTransform = simd_float4x4(SIMD4(c, 0, s, 0), SIMD4(0, 1, 0, 0), SIMD4(-s, 0, c, 0), SIMD4(Float(t.t.x), Float(t.floor), Float(t.t.y), 1))
        root.isHidden = false
    }

    // MARK: що бачить камера

    private func tick() {
        if Self.demo == nil {
            guard let f = Self.session.currentFrame else { return }
            let now: String, away: Bool
            switch f.camera.trackingState {
            case .normal: now = ""; away = false
            case .notAvailable: now = "Камера запускається"; away = true
            case .limited(.initializing): now = "Поводь телефоном трохи вбік"; away = true
            case .limited(.relocalizing): now = "Впізнаю кімнату: наведи туди, де камера вже була"; away = true
            case .limited(.excessiveMotion): now = "Веди телефон повільніше"; away = false
            case .limited(.insufficientFeatures): now = "Замало деталей або темно. Увімкни ліхтарик"; away = false
            case .limited: now = "Поводь телефоном трохи вбік"; away = false
            }
            if trouble != now { trouble = now }
            if lost != away { lost = away; root.isHidden = away || tie == nil }
        }
        if hunting { hunt() }
        guard let t = tie, !lost, let r = ray() else { if look != nil { look = nil }; return }
        let o = t.plan(r.from), d = t.plan(dir: r.dir)
        if let b = Self.bond { let v = r.from - b.at; let w = (v.x * v.x + v.z * v.z).squareRoot(); if abs(w - walked) > 0.5 { walked = w } }
        let here = site.pack.room(at: o.at, floor: level)
        if here?.id != room?.id { room = here }
        let l = here?.look(from: V3(o.at.x, o.at.y, o.h), dir: d).map { Look(room: here!.id, wall: $0.wall.id, x: $0.x, h: $0.h, far: $0.far) }
        if l != look { look = l }
        if let id = selected, let p = site.points.first(where: { $0.id == id }) {
            let w = t.world(p.at, p.h), q = view.projectPoint(SCNVector3(Float(w.x), Float(w.y), Float(w.z)))
            let inside = q.z > 0 && q.z < 1 && q.x > 0 && CGFloat(q.x) < view.bounds.width && q.y > 0 && CGFloat(q.y) < view.bounds.height
            var s = ""
            if !inside, let e = view.pointOfView {
                let v = SIMD3<Float>(Float(w.x), Float(w.y), Float(w.z)) - e.simdWorldPosition, f = e.simdWorldFront
                let a = atan2(f.x * v.z - f.z * v.x, f.x * v.x + f.z * v.z) * 180 / .pi
                s = abs(a) > 130 ? "позаду" : abs(a) < 20 ? (v.y > 0 ? "вище" : "нижче") : a > 0 ? "праворуч" : "ліворуч"
            }
            if s != side { side = s }
        } else if !side.isEmpty { side = "" }
        paint()
    }

    /// Перемальовує лише тоді, коли змінилося те, що видно.
    func paint() {
        guard tie != nil, let r = room else { return }
        let pts = site.points.filter { $0.room == r.id }, w = site.work
        let sign = r.id + "|" + (selected ?? "") + "|\(xray)|" + pts.map { "\($0.id)\($0.x)\($0.h)\(w.has($0.id, 0))" }.joined() + site.packHash
        if sign != painted {
            painted = sign
            clear(marks); clear(sizes)
            for p in pts { marks.addChildNode(marker(p, done: !xray && w.has(p.id, 0), on: p.id == selected)) }
            if let p = pts.first(where: { $0.id == selected }), !xray { dims(p, r) }
            if xray { for p in pts { let n = Self.label(p.name, UIColor(Tone.card), UIColor(Tone.ink)); n.simdPosition = Self.spot(seat(p, 0.02), p.h + 0.09); sizes.addChildNode(n) } }
            clear(cables); clear(zones)
            wire(r)
        }
        let f = "\(r.id)|\(look?.wall ?? -1)"
        if f != framed { framed = f; frame(r) }
    }
    private func clear(_ n: SCNNode) { n.childNodes.forEach { $0.removeFromParentNode() } }
    private func seat(_ p: Pack.Point, _ off: Double) -> Spot { site.pack.wall(p.room, p.wall).map { p.at + $0.inward * off } ?? p.at }
    static func spot(_ p: Spot, _ h: Double) -> SIMD3<Float> { SIMD3(Float(p.x), Float(h), Float(p.y)) }

    private func marker(_ p: Pack.Point, done: Bool, on: Bool) -> SCNNode {
        let g = SCNPlane(width: p.w + (on ? 0.02 : 0), height: p.t + (on ? 0.02 : 0)), m = SCNMaterial()
        m.lightingModel = .constant
        m.diffuse.contents = Self.stamp(p, done: done, on: on)
        m.isDoubleSided = true
        m.readsFromDepthBuffer = false
        g.firstMaterial = m
        let n = SCNNode(geometry: g)
        n.renderingOrder = on ? 30 : 20
        n.name = p.id
        if let w = site.pack.wall(p.room, p.wall) {
            let u = w.along, q = w.inward
            n.simdTransform = simd_float4x4(SIMD4(Float(u.x), 0, Float(u.y), 0), SIMD4(0, 1, 0, 0), SIMD4(Float(q.x), 0, Float(q.y), 0), SIMD4(Self.spot(p.at + q * 0.004, p.h), 1))
        } else {
            n.simdPosition = Self.spot(p.at, p.h)
            n.eulerAngles.x = .pi / 2
        }
        return n
    }
    /// Рамка приладу в натуральну величину з хрестом у центрі: по ньому й розмічають.
    private static func stamp(_ p: Pack.Point, done: Bool, on: Bool) -> UIImage {
        let pad = on ? 0.01 : 0, k = min(3000, 700 / max(p.w, p.t)), size = CGSize(width: (p.w + 2 * pad) * k, height: (p.t + 2 * pad) * k)
        let f = UIGraphicsImageRendererFormat()
        f.scale = 1
        return UIGraphicsImageRenderer(size: size, format: f).image { c in
            let all = CGRect(origin: .zero, size: size), unit = min(size.width, size.height)
            if on { UIColor(Tone.amber).setFill(); UIBezierPath(roundedRect: all, cornerRadius: unit * 0.16).fill() }
            let r = all.insetBy(dx: pad * k, dy: pad * k)
            (done ? UIColor(red: 0.12, green: 0.54, blue: 0.32, alpha: 0.9) : Tone.raw(p.color).withAlphaComponent(0.85)).setFill()
            let b = UIBezierPath(roundedRect: r, cornerRadius: unit * 0.12)
            b.fill()
            UIColor.white.setStroke()
            b.lineWidth = unit * 0.035
            b.stroke()
            let n = max(1, p.kind == "sock" || p.kind == "sw" ? p.places : 1), step = 0.071 * k
            for i in 0..<n {
                let x = all.midX + (Double(i) - Double(n - 1) / 2) * step, line = UIBezierPath(), a = min(step, unit) * 0.36
                line.move(to: CGPoint(x: x - a, y: all.midY)); line.addLine(to: CGPoint(x: x + a, y: all.midY))
                line.move(to: CGPoint(x: x, y: all.midY - a)); line.addLine(to: CGPoint(x: x, y: all.midY + a))
                line.lineWidth = max(3, unit * 0.022)
                line.stroke()
                UIBezierPath(arcCenter: CGPoint(x: x, y: all.midY), radius: a * 0.72, startAngle: 0, endAngle: 2 * .pi, clockwise: true).stroke()
            }
        }
    }

    /// Розміри вибраної точки: від підлоги й від ближчого кута.
    private func dims(_ p: Pack.Point, _ r: Pack.Room) {
        let m = Self.paint(.white)
        func line(_ a: SIMD3<Float>, _ b: SIMD3<Float>, _ text: String, _ at: Float = 0.5) {
            sizes.addChildNode(Self.bar(a, b, 0.0025, m))
            for e in [a, b] { let s = SCNSphere(radius: 0.009); s.firstMaterial = m; let n = SCNNode(geometry: s); n.simdPosition = e; sizes.addChildNode(n) }
            let l = Self.label(text, .white, UIColor(red: 0.11, green: 0.17, blue: 0.16, alpha: 1))
            l.simdPosition = a + (b - a) * at
            sizes.addChildNode(l)
        }
        if let w = site.pack.wall(p.room, p.wall) {
            let o = w.inward * 0.006, left = p.x <= w.length / 2
            line(Self.spot(p.at + o, p.h - p.t / 2), Self.spot(p.at + o, 0), Say.metres(p.h), 0.4)
            line(Self.spot(p.at + o, p.h), Self.spot((left ? w.a : w.b) + o, p.h), Say.metres(left ? p.x : w.length - p.x))
        } else { for q in r.feet(p.at) { line(Self.spot(p.at, p.h - 0.004), Self.spot(q.at, p.h - 0.004), Say.metres(q.far)) } }
    }

    private func wire(_ r: Pack.Room) {
        let fat = xray ? 0.007 : 0.004, red = Self.paint(UIColor(red: 0.86, green: 0.2, blue: 0.1, alpha: 0.34))
        for c in site.pack.cables where c.room == r.id {
            let m = Self.paint(Tone.raw(c.color).withAlphaComponent(0.95))
            for i in c.p.indices.dropFirst() {
                let a = c.p[i - 1], b = c.p[i], pa = Spot(a.x, a.y), pb = Spot(b.x, b.y)
                cables.addChildNode(Self.bar(Self.spot(pa, a.z), Self.spot(pb, b.z), fat, m))
                // П'ять сантиметрів від лінії не свердлимо: смугу видно на стіні.
                if xray, let w = r.walls.first(where: { w in
                    func off(_ q: Spot) -> Double { let v = q - w.a; return abs(v.x * w.inward.x + v.y * w.inward.y) }
                    func along(_ q: Spot) -> Double { let v = q - w.a; return v.x * w.along.x + v.y * w.along.y }
                    return off(pa) < 0.12 && off(pb) < 0.12 && along(pa) > -0.1 && along(pa) < w.length + 0.1 && along(pb) > -0.1 && along(pb) < w.length + 0.1
                }) {
                    let s = Self.spot(pa, a.z), e = Self.spot(pb, b.z), d = e - s, l = simd_length(d)
                    guard l > 0.01 else { continue }
                    let g = SCNBox(width: CGFloat(l) + 0.1, height: 0.1, length: 0.001, chamferRadius: 0)
                    g.firstMaterial = red
                    let n = SCNNode(geometry: g), x = d / l, z = SIMD3<Float>(Float(w.inward.x), 0, Float(w.inward.y)), y = simd_cross(z, x)
                    n.simdTransform = simd_float4x4(SIMD4(x, 0), SIMD4(y, 0), SIMD4(z, 0), SIMD4((s + e) / 2, 1))
                    zones.addChildNode(n)
                }
            }
        }
        cables.opacity = wires
        zones.opacity = wires
    }
    /// Білі лінії мають лягти на кути кімнати: так видно, чи прив'язка точна.
    private func frame(_ r: Pack.Room) {
        clear(outline)
        let soft = Self.paint(UIColor.white.withAlphaComponent(0.45)), hard = Self.paint(.white)
        for w in r.walls {
            let on = w.id == look?.wall, m = on ? hard : soft, t = on ? 0.003 : 0.002
            outline.addChildNode(Self.bar(Self.spot(w.a, 0), Self.spot(w.b, 0), t, m))
            outline.addChildNode(Self.bar(Self.spot(w.a, w.h), Self.spot(w.b, w.h), t, m))
            outline.addChildNode(Self.bar(Self.spot(w.a, 0), Self.spot(w.a, w.h), t, m))
            if on { outline.addChildNode(Self.bar(Self.spot(w.b, 0), Self.spot(w.b, w.h), t, m)) }
            for h in w.holes {
                let a = w.point(h.x), b = w.point(h.x + h.w)
                for (p, q) in [((a, h.bottom), (a, h.bottom + h.h)), ((b, h.bottom), (b, h.bottom + h.h)), ((a, h.bottom + h.h), (b, h.bottom + h.h)), ((a, h.bottom), (b, h.bottom))] { outline.addChildNode(Self.bar(Self.spot(p.0, p.1), Self.spot(q.0, q.1), t, m)) }
            }
        }
    }

    /// Точка плану під дотиком пальця.
    func touch(_ at: CGPoint) -> String? {
        guard let t = tie else { return nil }
        let l = site.points.filter { $0.room == room?.id }.compactMap { p -> (String, Double)? in
            let w = t.world(p.at, p.h), q = view.projectPoint(SCNVector3(Float(w.x), Float(w.y), Float(w.z)))
            return q.z > 0 && q.z < 1 ? (p.id, hypot(Double(q.x) - at.x, Double(q.y) - at.y)) : nil
        }
        return l.min { $0.1 < $1.1 }.flatMap { $0.1 < 44 ? $0.0 : nil }
    }

    // MARK: фото

    func shoot(_ done: @escaping @MainActor (Data?) -> Void) {
        guard Self.demo == nil else { done(view.snapshot().jpegData(compressionQuality: 0.8)); return }
        let q = queue
        Self.session.captureHighResolutionFrame { frame, _ in
            let image = (frame ?? Self.session.currentFrame)?.capturedImage
            q.async {
                let data = image.flatMap { b -> Data? in
                    let ci = CIImage(cvPixelBuffer: b).oriented(.right), k = min(1, 3200 / max(ci.extent.width, ci.extent.height))
                    return CIContext().jpegRepresentation(of: ci.transformed(by: CGAffineTransform(scaleX: k, y: k)), colorSpace: CGColorSpaceCreateDeviceRGB(),
                                                         options: [CIImageRepresentationOption(rawValue: kCGImageDestinationLossyCompressionQuality as String): 0.84])
                }
                DispatchQueue.main.async { MainActor.assumeIsolated { done(data) } }
            }
        }
    }

    // MARK: цеглинки сцени

    static func paint(_ c: UIColor) -> SCNMaterial {
        let m = SCNMaterial()
        m.lightingModel = .constant
        m.diffuse.contents = c
        m.isDoubleSided = true
        return m
    }
    static func bar(_ a: SIMD3<Float>, _ b: SIMD3<Float>, _ r: Double, _ m: SCNMaterial) -> SCNNode {
        var d = b - a
        let l = simd_length(d), n = SCNNode()
        guard l > 0.0005 else { return n }
        if d.y < 0 { d = -d }
        let g = SCNCylinder(radius: r, height: CGFloat(l))
        g.radialSegmentCount = 8
        g.heightSegmentCount = 1
        g.firstMaterial = m
        n.geometry = g
        n.simdPosition = (a + b) / 2
        n.simdOrientation = simd_quatf(from: SIMD3(0, 1, 0), to: d / l)
        return n
    }
    /// Підпис завжди повернутий до камери й однаковий на вигляд зблизька і здалеку.
    static func label(_ text: String, _ back: UIColor, _ ink: UIColor) -> SCNNode {
        let t = NSAttributedString(string: text, attributes: [.font: UIFont.systemFont(ofSize: 17, weight: .bold), .foregroundColor: ink]), z = t.size(), s = CGSize(width: ceil(z.width) + 18, height: ceil(z.height) + 9)
        let f = UIGraphicsImageRendererFormat()
        f.scale = 3
        let i = UIGraphicsImageRenderer(size: s, format: f).image { _ in back.setFill(); UIBezierPath(roundedRect: CGRect(origin: .zero, size: s), cornerRadius: 8).fill(); t.draw(at: CGPoint(x: 9, y: 4.5)) }
        let h = 0.036, g = SCNPlane(width: h * s.width / s.height, height: h), m = paint(.white)
        m.diffuse.contents = i
        m.readsFromDepthBuffer = false
        g.firstMaterial = m
        let n = SCNNode(geometry: g), c = SCNBillboardConstraint()
        c.freeAxes = .all
        n.constraints = [c]
        n.renderingOrder = 40
        n.name = "label"
        return n
    }

    /// Кімната з плану для показу без камери.
    private func stage(_ d: Demo) {
        guard let r = site.pack.room(d.room), let w = site.pack.wall(d.room, d.wall) else { return }
        level = r.floor
        let box = SCNNode()
        for q in r.walls {
            let g = SCNPlane(width: q.length, height: q.h), m = SCNMaterial(), n = SCNNode(geometry: g), u = q.along, i = q.inward
            m.diffuse.contents = UIColor(white: 0.72, alpha: 1)
            g.firstMaterial = m
            n.simdTransform = simd_float4x4(SIMD4(Float(u.x), 0, Float(u.y), 0), SIMD4(0, 1, 0, 0), SIMD4(Float(i.x), 0, Float(i.y), 0), SIMD4(Self.spot((q.a + q.b) / 2 - i * 0.01, q.h / 2), 1))
            box.addChildNode(n)
        }
        let f = SCNFloor()
        f.reflectivity = 0
        f.firstMaterial?.diffuse.contents = UIColor(white: 0.5, alpha: 1)
        box.addChildNode(SCNNode(geometry: f))
        view.scene?.rootNode.addChildNode(box)
        let cam = SCNNode(), lamp = SCNNode(), dim = SCNNode(), at = (w.a + w.b) / 2 + w.inward * d.back
        cam.camera = SCNCamera()
        cam.camera?.fieldOfView = 66
        cam.camera?.zNear = 0.05
        cam.simdPosition = Self.spot(at, 1.45)
        cam.simdLook(at: Self.spot((w.a + w.b) / 2, 1.1))
        lamp.light = SCNLight(); lamp.light?.type = .omni; lamp.light?.intensity = 700; lamp.simdPosition = Self.spot(at, 2.2)
        dim.light = SCNLight(); dim.light?.type = .ambient; dim.light?.intensity = 500
        for n in [cam, lamp, dim] { view.scene?.rootNode.addChildNode(n) }
        view.pointOfView = cam
        if d.tied { var t = Tie(); t.floor = 0; tie = t; place() } else { tie = nil }
    }
}

extension Pack.Room {
    /// Відстані від точки стелі до двох найближчих стін під прямим кутом.
    func feet(_ p: Spot) -> [(at: Spot, far: Double, wall: Pack.Wall)] {
        let all = walls.compactMap { w -> (at: Spot, far: Double, wall: Pack.Wall)? in
            let v = p - w.a, x = v.x * w.along.x + v.y * w.along.y, d = v.x * w.inward.x + v.y * w.inward.y
            return x > -0.01 && x < w.length + 0.01 && d > 0.01 ? (w.point(x), d, w) : nil
        }.sorted { $0.far < $1.far }
        guard let a = all.first else { return [] }
        return [a] + (all.first { abs($0.wall.along.x * a.wall.along.x + $0.wall.along.y * a.wall.along.y) < 0.5 }.map { [$0] } ?? [])
    }
}

/// Працює в потоці малювання: підписи не меншають здалеку й не затуляють усе зблизька.
final class Painter: NSObject, SCNSceneRendererDelegate, ARSCNViewDelegate {
    var sized: [SCNNode] = []
    func renderer(_ r: any SCNSceneRenderer, updateAtTime t: TimeInterval) {
        guard let e = r.pointOfView?.presentation.simdWorldPosition else { return }
        for s in sized { for n in s.childNodes where n.name == "label" { n.simdScale = SIMD3(repeating: min(8, max(0.25, simd_distance(e, n.simdWorldPosition)))) } }
    }
}
final class Watch: NSObject, ARSessionDelegate {
    var failed: (@MainActor (Error) -> Void)?
    func session(_ s: ARSession, didFailWithError e: Error) { DispatchQueue.main.async { MainActor.assumeIsolated { self.failed?(e) } } }
    func sessionShouldAttemptRelocalization(_ s: ARSession) -> Bool { true }
}
