import Foundation

/// Кімната, обміряна телефоном, у координатах плану: x праворуч, y донизу, метри.
struct Scanned {
    struct Wall { var a: Spot, b: Spot, h: Double }
    /// kind: doors, windows, openings; low – від підлоги.
    struct Hole { var kind: String, at: Spot, w: Double, low: Double, h: Double }
    struct Thing { var name: String, corners: [Spot], h: Double, low: Double }
    var dir = "", name = "", floor = 1, area = 0.0
    var walls: [Wall] = [], holes: [Hole] = [], things: [Thing] = [], outline: [Spot] = []

    /// Контур підлоги; якщо RoomPlan його не дав – ланцюжок зі стін.
    var poly: [Spot] {
        if outline.count > 2 { return Self.clean(outline) }
        var left = walls
        guard !left.isEmpty else { return [] }
        let f = left.removeFirst()
        var out = [f.a, f.b]
        while let (i, flip) = left.indices.flatMap({ [($0, false), ($0, true)] }).min(by: { Self.far(out.last!, $0.1 ? left[$0.0].b : left[$0.0].a) < Self.far(out.last!, $1.1 ? left[$1.0].b : left[$1.0].a) }) {
            let w = left.remove(at: i)
            out.append(flip ? w.b : w.a); out.append(flip ? w.a : w.b)
        }
        return Self.clean(out)
    }
    static func far(_ a: Spot, _ b: Spot) -> Double { let d = a - b; return (d.x * d.x + d.y * d.y).squareRoot() }
    /// Без повторів і за годинниковою стрілкою на плані, тоді «усередину» завжди з того самого боку.
    static func clean(_ p: [Spot]) -> [Spot] {
        var o: [Spot] = []
        for q in p where o.last.map({ far($0, q) > 0.02 }) ?? true { o.append(q) }
        while o.count > 1, far(o[0], o[o.count - 1]) < 0.02 { o.removeLast() }
        var s = 0.0
        for i in o.indices { let a = o[i], b = o[(i + 1) % o.count]; s += a.x * b.y - b.x * a.y }
        return s < 0 ? o.reversed() : o
    }
}

/// План для телефона, зібраний без комп'ютера: кімнати, стіни й прорізи без електрики. Формат той самий, що й у Windows/Site.cs.
enum LocalPack {
    private static func r(_ v: Double) -> Double { (v * 1000).rounded() / 1000 }
    private static func r(_ p: Spot) -> [Double] { [r(p.x), r(p.y)] }

    static func room(_ s: Scanned) -> [String: Any] {
        let poly = s.poly, shape = Pack.Room(poly: poly)
        var list: [(a: Spot, b: Spot, h: Double)] = s.walls.map { w in
            let l = Scanned.far(w.a, w.b), u = l > 0 ? (w.b - w.a) / l : Spot(1, 0), mid = (w.a + w.b) / 2
            // Зліва направо з кімнати: усередину дивиться (-u.y, u.x).
            return shape.holds(mid + Spot(-u.y, u.x) * 0.12) || !shape.holds(mid - Spot(-u.y, u.x) * 0.12) ? (w.a, w.b, w.h) : (w.b, w.a, w.h)
        }
        let c = shape.middle
        list.sort { atan2((($0.a + $0.b) / 2 - c).y, (($0.a + $0.b) / 2 - c).x) < atan2((($1.a + $1.b) / 2 - c).y, (($1.a + $1.b) / 2 - c).x) }
        var holes = [[[String: Any]]](repeating: [], count: list.count)
        for h in s.holes {
            let near = list.indices.map { i -> (Int, Double, Double) in
                let w = list[i], l = max(0.01, Scanned.far(w.a, w.b)), u = (w.b - w.a) / l, v = h.at - w.a, x = v.x * u.x + v.y * u.y
                return (i, abs(v.x * -u.y + v.y * u.x) + max(0, -x) + max(0, x - l), x)
            }.min { $0.1 < $1.1 }
            guard let n = near, n.1 < 0.5 else { continue }
            holes[n.0].append(["k": h.kind, "x": r(n.2 - h.w / 2), "w": r(h.w), "b": r(max(0, h.low)), "h": r(h.h)])
        }
        let high = list.map(\.h).max() ?? 2.7
        return ["id": s.dir, "name": s.name, "floor": s.floor, "area": r(s.area), "h": r(high), "yard": false, "poly": poly.flatMap { r($0) },
                "walls": list.indices.map { i in ["id": i, "no": i + 1, "a": r(list[i].a), "b": r(list[i].b), "h": r(list[i].h), "stuff": "", "holes": holes[i]] as [String: Any] },
                "things": s.things.map { ["n": $0.name, "c": $0.corners.flatMap { r($0) }, "h": r($0.h), "low": r($0.low)] as [String: Any] }]
    }

    /// old – попередній власний план: нові кімнати додаються до нього.
    static func make(uid: String, title: String, walk: String, rooms: [Scanned], old: Data? = nil) -> Data {
        var o = old.flatMap { (try? JSONSerialization.jsonObject(with: $0)) as? [String: Any] } ?? ["format": "voltum-phone", "v": 1, "kind": "flat", "client": [String: Any](), "points": [Any](), "lines": [Any](), "cables": [Any](), "boards": [Any](), "bill": [Any](), "docs": [Any]()]
        o["uid"] = uid
        o["title"] = title
        let all = (o["rooms"] as? [[String: Any]] ?? []) + rooms.map(room)
        o["rooms"] = all
        var floors = o["floors"] as? [[String: Any]] ?? []
        for f in Set(all.compactMap { $0["floor"] as? Int }).sorted() where !floors.contains(where: { $0["no"] as? Int == f }) { floors.append(["no": f, "name": f == -1 ? "Двір" : "\(f) поверх", "walk": walk]) }
        o["floors"] = floors
        return (try? JSONSerialization.data(withJSONObject: o, options: [.sortedKeys, .withoutEscapingSlashes])) ?? Data()
    }
}

extension Work {
    /// Комп'ютер перерахував стіни обміряної кімнати: фото лишаються на тих самих стінах, навіть якщо номери інші.
    mutating func carry(from a: Pack, to b: Pack) {
        for i in photos.indices where photos[i].wall >= 0 {
            guard let old = a.wall(photos[i].room, photos[i].wall), let room = b.room(photos[i].room) else { continue }
            let p = old.point(photos[i].x > 0 ? photos[i].x : old.length / 2), n = old.inward
            func off(_ w: Pack.Wall) -> Double { Pack.far(V3(p.x, p.y, 0), V3(w.a.x, w.a.y, 0), V3(w.b.x, w.b.y, 0)) }
            guard let w = room.walls.filter({ $0.inward.x * n.x + $0.inward.y * n.y > 0.8 }).min(by: { off($0) < off($1) }), off(w) < 0.4 else { photos[i].wall = -1; photos[i].t = Self.now; continue }
            let v = p - w.a, x = v.x * w.along.x + v.y * w.along.y
            guard w.id != photos[i].wall || abs(x - photos[i].x) > 0.02 else { continue }
            photos[i].wall = w.id
            if photos[i].x > 0 { photos[i].x = min(w.length, max(0, x)) }
            photos[i].t = Self.now
        }
    }
}
