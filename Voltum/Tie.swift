import Foundation

typealias V3 = SIMD3<Double>

/// Прив'язка плану до простору ARKit: поворот, зсув і рівень підлоги. Розміри не масштабуються, тому помилка видна одразу.
/// План: x праворуч, y донизу. ARKit: x, z у підлозі, y вгору; вид згори в них однаковий.
struct Tie: Equatable {
    var c = 1.0, s = 0.0, t = Spot.zero, floor = 0.0
    /// Наскільки виміряна відстань між кутами більша за планову, м.
    var gap = 0.0

    init() {}
    /// a, b – кути на плані; wa, wb – ті самі кути біля підлоги в кімнаті.
    init?(a: Spot, b: Spot, wa: V3, wb: V3) {
        let p = b - a, q = Spot(wb.x - wa.x, wb.z - wa.z)
        let lp = (p.x * p.x + p.y * p.y).squareRoot(), lq = (q.x * q.x + q.y * q.y).squareRoot()
        guard lp > 0.2, lq > 0.2 else { return nil }
        c = (p.x * q.x + p.y * q.y) / (lp * lq)
        s = (p.x * q.y - p.y * q.x) / (lp * lq)
        let mid = (a + b) / 2, to = Spot((wa.x + wb.x) / 2, (wa.z + wb.z) / 2)
        t = to - Spot(mid.x * c - mid.y * s, mid.x * s + mid.y * c)
        floor = (wa.y + wb.y) / 2
        gap = lq - lp
    }

    func world(_ p: Spot, _ h: Double) -> V3 { V3(p.x * c - p.y * s + t.x, floor + h, p.x * s + p.y * c + t.y) }
    func world(_ p: V3) -> V3 { world(Spot(p.x, p.y), p.z) }
    /// Напрям на плані у простір.
    func turn(_ d: Spot) -> V3 { V3(d.x * c - d.y * s, 0, d.x * s + d.y * c) }
    func plan(_ w: V3) -> (at: Spot, h: Double) {
        let q = Spot(w.x - t.x, w.z - t.y)
        return (Spot(q.x * c + q.y * s, -q.x * s + q.y * c), w.y - floor)
    }
    func plan(dir w: V3) -> V3 { V3(w.x * c + w.z * s, -w.x * s + w.z * c, w.y) }

    /// Площина стіни, яку знайшов ARKit.
    struct Plane { var p: V3, n: V3 }
    /// Уточнює кут: перетин двох стін і підлоги точніший за руку. exact – обидві стіни знайдено.
    static func corner(_ hit: V3, _ planes: [Plane], floor: Double?, reach: Double = 0.15) -> (at: V3, exact: Bool) {
        var out = hit
        if let floor, abs(floor - hit.y) < 0.25 { out.y = floor }
        let flat = planes.compactMap { q -> (n: Spot, d: Double)? in
            let l = (q.n.x * q.n.x + q.n.z * q.n.z).squareRoot()
            guard l > 0.9 else { return nil }
            let n = Spot(q.n.x / l, q.n.z / l)
            return (n, n.x * q.p.x + n.y * q.p.z)
        }.filter { abs($0.n.x * hit.x + $0.n.y * hit.z - $0.d) < reach }
        var best: (Double, Spot)?
        for i in flat.indices { for k in flat.indices where k > i {
            let a = flat[i], b = flat[k], det = a.n.x * b.n.y - a.n.y * b.n.x
            guard abs(det) > 0.5 else { continue }
            let p = Spot((a.d * b.n.y - b.d * a.n.y) / det, (a.n.x * b.d - b.n.x * a.d) / det)
            let d = ((p.x - hit.x) * (p.x - hit.x) + (p.y - hit.z) * (p.y - hit.z)).squareRoot()
            if d < reach * 1.5, d < best?.0 ?? .infinity { best = (d, p) }
        } }
        if let (_, p) = best { out.x = p.x; out.z = p.y; return (out, true) }
        if let q = flat.min(by: { abs($0.n.x * hit.x + $0.n.y * hit.z - $0.d) < abs($1.n.x * hit.x + $1.n.y * hit.z - $1.d) }) {
            let off = q.n.x * hit.x + q.n.y * hit.z - q.d
            out.x -= q.n.x * off; out.z -= q.n.y * off
        }
        return (out, false)
    }
}

extension Pack.Room {
    func holds(_ p: Spot) -> Bool {
        var on = false, j = poly.count - 1
        for i in poly.indices {
            let a = poly[i], b = poly[j]
            if (a.y > p.y) != (b.y > p.y), p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x { on.toggle() }
            j = i
        }
        return on
    }
    var middle: Spot {
        guard !poly.isEmpty else { return walls.first.map { ($0.a + $0.b) / 2 } ?? .zero }
        var s = 0.0, c = Spot.zero
        for i in poly.indices { let a = poly[i], b = poly[(i + 1) % poly.count], k = a.x * b.y - b.x * a.y; s += k; c += (a + b) * k }
        let m = abs(s) > 1e-6 ? c / (3 * s) : poly.reduce(.zero, +) / Double(poly.count)
        return holds(m) ? m : poly.reduce(.zero, +) / Double(poly.count)
    }
    /// Куди на стіні дивиться камера. dir – напрям на плані й угору.
    func look(from p: V3, dir d: V3) -> (wall: Pack.Wall, x: Double, h: Double, far: Double)? {
        var best: (wall: Pack.Wall, x: Double, h: Double, far: Double)?
        for w in walls {
            let u = w.along, n = w.inward, v = d.x * n.x + d.y * n.y
            // Дивимося на стіну зсередини: промінь іде проти нормалі.
            guard v < -1e-6 else { continue }
            let far = ((w.a.x - p.x) * n.x + (w.a.y - p.y) * n.y) / v
            guard far > 0 else { continue }
            let q = Spot(p.x + d.x * far, p.y + d.y * far) - w.a, x = q.x * u.x + q.y * u.y
            guard x > -0.05, x < w.length + 0.05, far < best?.far ?? .infinity else { continue }
            best = (w, min(max(0, x), w.length), p.z + d.z * far, far)
        }
        return best
    }
}

extension Pack {
    static func far(_ p: V3, _ a: V3, _ b: V3) -> Double {
        let v = b - a, l = v.x * v.x + v.y * v.y + v.z * v.z, q = p - a
        let k = l > 0 ? min(1, max(0, (q.x * v.x + q.y * v.y + q.z * v.z) / l)) : 0, d = q - v * k
        return (d.x * d.x + d.y * d.y + d.z * d.z).squareRoot()
    }
    /// Найближчий кабель до місця на стіні. Траса в площині стіни, тому відстань міряється по ній.
    func cable(near wall: Wall, _ x: Double, _ h: Double, in room: String) -> (far: Double, key: String)? {
        let p = wall.point(x), at = V3(p.x, p.y, h), n = wall.inward
        func off(_ q: V3) -> Double { abs((q.x - wall.a.x) * n.x + (q.y - wall.a.y) * n.y) }
        var best: (far: Double, key: String)?
        for c in cables where c.room == room { for i in c.p.indices.dropFirst() {
            let a = c.p[i - 1], b = c.p[i]
            guard off(a) < 0.12, off(b) < 0.12 else { continue }
            let d = Self.far(at, a, b)
            if d < best?.far ?? .infinity { best = (d, c.key) }
        } }
        return best
    }
    /// Які лінії видно на цій ділянці стіни.
    func keys(near wall: Wall, _ x: Double, _ h: Double, in room: String, reach: Double) -> [String] {
        let p = wall.point(x), at = V3(p.x, p.y, h), n = wall.inward
        var out: [(Double, String)] = []
        for c in cables where c.room == room { for i in c.p.indices.dropFirst() {
            let a = c.p[i - 1], b = c.p[i]
            guard abs((a.x - wall.a.x) * n.x + (a.y - wall.a.y) * n.y) < 0.12, abs((b.x - wall.a.x) * n.x + (b.y - wall.a.y) * n.y) < 0.12 else { continue }
            out.append((Self.far(at, a, b), c.key))
        } }
        var seen = Set<String>()
        return out.filter { $0.0 < reach }.sorted { $0.0 < $1.0 }.map(\.1).filter { seen.insert($0).inserted }
    }
    /// Кімната, де стоїть людина: спершу та, у чий контур вона потрапляє, інакше найближча.
    func room(at p: Spot, floor: Int) -> Room? {
        let l = rooms.filter { $0.floor == floor }
        return l.first { $0.holds(p) } ?? l.min { a, b in
            func d(_ r: Room) -> Double { r.walls.map { Self.far(V3(p.x, p.y, 0), V3($0.a.x, $0.a.y, 0), V3($0.b.x, $0.b.y, 0)) }.min() ?? .infinity }
            return d(a) < d(b)
        }
    }
}
