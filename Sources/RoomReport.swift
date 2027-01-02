import Foundation
import RoomPlan
import simd

/// План і розміри кімнати текстом.
enum RoomReport {
    /// Дробова частина – через кому, як заведено в українській.
    static func comma(_ f: String, _ v: Float) -> String { String(format: f, v).replacingOccurrences(of: ".", with: ",") }
    private static func m(_ v: Float) -> String { comma("%.2f м", v) }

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

    static func m2(_ v: Float) -> String { comma("%.2f", v) }
    static func sq(_ v: Float) -> String { comma("%.1f м²", v) }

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
        if floor > 0 { out.append("Площа підлоги: " + sq(floor)) }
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
