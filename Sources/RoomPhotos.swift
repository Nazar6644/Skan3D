import Foundation
import simd

/// Фото під час сканування кімнати: звідки зняте, що видно і з якою глибиною.
struct RoomPhoto {
    var url: URL
    var pose: simd_float4x4
    var k: SIMD4<Float>             // fx fy cx cy у пікселях фото
    var size: SIMD2<Float>
    var blur: Float                 // очікуване змазування, пікселів
    var note = ""                   // порожньо для автоматичних
    var at: SIMD3<Float>?           // місце, куди наводили камеру
    var depth: [UInt16] = []        // міліметри, рядками
    var depthWidth = 0
    var depthHeight = 0

    var eye: SIMD3<Float> { let c = pose.columns.3; return SIMD3<Float>(c.x, c.y, c.z) }

    /// Піксель, у який потрапляє точка кімнати.
    func pixel(_ p: SIMD3<Float>) -> SIMD2<Float>? {
        let q = pose.inverse * SIMD4<Float>(p.x, p.y, p.z, 1)
        guard q.z < -0.1 else { return nil }
        let u = SIMD2<Float>(k.x * q.x / -q.z + k.z, -k.y * q.y / -q.z + k.w)
        return u.x >= 0 && u.y >= 0 && u.x < size.x && u.y < size.y ? u : nil
    }

    /// Наскільки добре видно точку стіни: ближче й пряміше краще, 0 – не видно.
    func worth(_ p: SIMD3<Float>, _ normal: SIMD3<Float>) -> Float {
        let v = eye - p, d = simd_length(v)
        guard d > 0.3, d < 6 else { return 0 }
        let facing = abs(simd_dot(v, normal)) / d
        guard facing > 0.3, let u = pixel(p) else { return 0 }
        let edge = min(min(u.x, size.x - u.x) / size.x, min(u.y, size.y - u.y) / size.y)
        return facing / max(d * d, 0.8) * min(1, 0.2 + edge * 8) / (1 + blur / 3)
    }
}

/// Вирішує, коли зробити фото: телефон зрушив і кадр не змазаний.
struct PhotoPicker {
    private var last: (pose: simd_float4x4, time: Double)?
    private var taken: simd_float4x4?
    private var wait = 0.0
    private(set) var blur: Float = 0

    /// Змазування в пікселях за час витримки.
    static func blur(_ a: simd_float4x4, _ b: simd_float4x4, seconds: Float, exposure: Float, focal: Float) -> Float {
        guard seconds > 0 else { return 0 }
        func angle(_ x: SIMD4<Float>, _ y: SIMD4<Float>) -> Float { acos(min(1, max(-1, simd_dot(x, y)))) }
        let turn = max(angle(a.columns.2, b.columns.2), angle(a.columns.0, b.columns.0) * 0.5)
        return (turn + simd_distance(a.columns.3, b.columns.3) / 2) / seconds * exposure * focal
    }

    mutating func want(_ pose: simd_float4x4, time: Double, exposure: Float, focal: Float) -> Bool {
        defer { last = (pose, time) }
        guard let last, time > last.time else { return false }
        blur = Self.blur(last.pose, pose, seconds: Float(time - last.time), exposure: exposure, focal: focal)
        if let taken {
            let moved = simd_distance(pose.columns.3, taken.columns.3), turned = simd_dot(pose.columns.2, taken.columns.2)
            guard moved > 0.35 || turned < 0.96 else { wait = time; return false }
        }
        if wait == 0 { wait = time }
        // Чекаємо на різкий кадр, але не довше за півтори секунди.
        guard blur < 3 || (time - wait > 1.5 && blur < 10) else { return false }
        taken = pose
        wait = time
        return true
    }
}

/// Що вже сфотографовано: малюється на мініплані.
struct PhotoMap {
    struct Wall { var transform: simd_float4x4; var width: Float; var height: Float }
    struct Strip { var a: SIMD2<Float>, b: SIMD2<Float>; var seen: Bool }

    var strips: [Strip] = []
    var share: Float = 0
    var count = 0
    var eye = SIMD2<Float>.zero
    var look = SIMD2<Float>(0, -1)
    var advice = ""

    static let step: Float = 0.3

    static func points(_ w: Wall, column i: Int, of n: Int) -> [SIMD3<Float>] {
        let x = (Float(i) + 0.5) / Float(n) * w.width - w.width / 2
        return [Float(-0.3), 0, 0.3].map { let p = w.transform * SIMD4<Float>(x, $0 * w.height, 0, 1); return SIMD3<Float>(p.x, p.y, p.z) }
    }

    init() {}

    init(walls: [Wall], photos: [RoomPhoto], camera: simd_float4x4) {
        count = photos.count
        eye = SIMD2<Float>(camera.columns.3.x, camera.columns.3.z)
        let f = SIMD2<Float>(-camera.columns.2.x, -camera.columns.2.z)
        look = simd_length(f) > 0.05 ? simd_normalize(f) : SIMD2<Float>(0, -1)
        var gap: (n: Int, mid: SIMD2<Float>)?
        for w in walls where w.width > 0.2 {
            let n = max(1, Int((w.width / Self.step).rounded()))
            let nrm = SIMD3<Float>(w.transform.columns.2.x, w.transform.columns.2.y, w.transform.columns.2.z)
            func edge(_ i: Int) -> SIMD2<Float> {
                let p = w.transform * SIMD4<Float>(Float(i) / Float(n) * w.width - w.width / 2, 0, 0, 1)
                return SIMD2<Float>(p.x, p.z)
            }
            var run = 0
            for i in 0..<n {
                let hit = Self.points(w, column: i, of: n).filter { p in photos.contains { $0.worth(p, nrm) > 0 } }.count
                strips.append(Strip(a: edge(i), b: edge(i + 1), seen: hit >= 2))
                run = hit >= 2 ? 0 : run + 1
                if run > gap?.n ?? 0 { gap = (run, (edge(i + 1) + edge(i + 1 - run)) / 2) }
            }
        }
        share = strips.isEmpty ? 0 : Float(strips.filter(\.seen).count) / Float(strips.count)
        advice = Self.advise(gap.map { $0.mid }, eye, look, share, walls.count)
    }

    static func advise(_ gap: SIMD2<Float>?, _ eye: SIMD2<Float>, _ look: SIMD2<Float>, _ share: Float, _ walls: Int) -> String {
        if walls < 2 { return "Іди колом уздовж стін, камеру тримай на протилежну стіну" }
        guard let gap, share < 0.95 else { return "Усі стіни на фото" }
        let v = gap - eye
        guard simd_length(v) > 0.1 else { return "Відійди від стіни на крок" }
        // Вид згори: x праворуч, z донизу, тому додатний кут – поворот праворуч.
        let a = atan2(look.x * v.y - look.y * v.x, simd_dot(look, v)) * 180 / .pi
        if abs(a) < 30 { return "Наведи на стіну попереду" }
        if abs(a) > 135 { return "Розвернись: позаду стіна без фото" }
        return a > 0 ? "Стіна без фото праворуч" : "Стіна без фото ліворуч"
    }

    /// Для передачі лишаємо найкращі фото кожної ділянки стін і всі зроблені вручну.
    static func choose(_ photos: [RoomPhoto], walls: [Wall], limit: Int = 80) -> [RoomPhoto] {
        guard photos.count > limit else { return photos }
        var keep = Set(photos.indices.filter { !photos[$0].note.isEmpty })
        for rank in 0..<3 {
            for w in walls {
                let n = max(1, Int((w.width / step).rounded()))
                let nrm = SIMD3<Float>(w.transform.columns.2.x, w.transform.columns.2.y, w.transform.columns.2.z)
                for i in 0..<n {
                    for p in points(w, column: i, of: n) {
                        let best = photos.indices.map { ($0, photos[$0].worth(p, nrm)) }.filter { $0.1 > 0 }.sorted { $0.1 > $1.1 }
                        if best.count > rank, keep.count < limit { keep.insert(best[rank].0) }
                    }
                }
            }
        }
        // Решта місць – рівномірно, щоб було видно й середину кімнати.
        let rest = photos.indices.filter { !keep.contains($0) }, free = limit - keep.count
        if free > 0 { for i in 0..<min(free, rest.count) { keep.insert(rest[i * rest.count / min(free, rest.count)]) } }
        return keep.sorted().map { photos[$0] }
    }
}

/// Опис кімнати для програми Windows: стіни, прорізи, речі та прив'язані фото.
struct RoomFile: Codable {
    struct Surface: Codable { var t: [Float]; var w: Float; var h: Float }
    struct Thing: Codable { var name: String; var center: [Float]; var axis: [Float]; var size: [Float] }
    struct Photo: Codable {
        var file: String, t: [Float], k: [Float], w: Int, h: Int, blur: Float, note: String, at: [Float]?
        var depth: Int?             // зсув у glybyna.bin
        var dw: Int?, dh: Int?
    }
    var format = "skan3d-room", version = 1
    var object = "", name = "", created = ""
    /// Обхід зі спільними координатами та об'єкт у телефоні; nil – кімнату знято окремо.
    var walk: String?, site: String?, floor: Int?
    var floorY: Float = 0
    var walls: [Surface] = [], doors: [Surface] = [], windows: [Surface] = [], openings: [Surface] = []
    var things: [Thing] = []
    var photos: [Photo] = []

    static func flat(_ m: simd_float4x4) -> [Float] { (0..<4).flatMap { c in (0..<4).map { m[c][$0] } } }

    /// Пише фото, глибину й опис. Опис іде останнім: за ним програма впізнає повну кімнату.
    func write(to folder: URL, photos list: [RoomPhoto]) throws {
        var out = self
        out.photos = []
        var depth = Data()
        for (i, p) in list.enumerated() {
            let file = String(format: "foto-%03d.jpg", i + 1)
            try FileManager.default.copyItem(at: p.url, to: folder.appendingPathComponent(file))
            var q = Photo(file: file, t: Self.flat(p.pose), k: [p.k.x, p.k.y, p.k.z, p.k.w], w: Int(p.size.x), h: Int(p.size.y),
                          blur: p.blur, note: p.note, at: p.at.map { [$0.x, $0.y, $0.z] })
            if !p.depth.isEmpty {
                q.depth = depth.count; q.dw = p.depthWidth; q.dh = p.depthHeight
                p.depth.withUnsafeBytes { depth.append(contentsOf: $0) }
            }
            out.photos.append(q)
        }
        if !depth.isEmpty { try depth.write(to: folder.appendingPathComponent("glybyna.bin")) }
        let e = JSONEncoder()
        e.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        try e.encode(out).write(to: folder.appendingPathComponent("kimnata.json"), options: .atomic)
    }
}
