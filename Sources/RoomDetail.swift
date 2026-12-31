import Foundation
import simd

/// Окремий предмет у кімнаті з його справжньою формою.
struct RoomPiece: Identifiable {
    var id = UUID()
    var name: String
    var mesh: TriangleMesh
    var center: SIMD3<Float>
    var axis: SIMD3<Float>          // горизонтальний напрям ширини
    var size: SIMD3<Float>          // ширина, висота, глибина, м
    var known: Bool                 // знайдено RoomPlan (інакше лише за формою)
    var hasShape: Bool

    var corners: [SIMD3<Float>] {
        let z = SIMD3<Float>(-axis.z, 0, axis.x), h = size / 2
        var out: [SIMD3<Float>] = []
        for x in [-h.x, h.x] { for y in [-h.y, h.y] { for d in [-h.z, h.z] {
            out.append(center + axis * x + SIMD3<Float>(0, y, 0) + z * d)
        } } }
        return out
    }
}

/// Ділить сітку LiDAR на предмети: відкидає стіни, підлогу й стелю, решту групує.
struct RoomSplitter {
    struct Wall { var transform: simd_float4x4; var width: Float; var height: Float }
    struct Box { var name: String; var transform: simd_float4x4; var size: SIMD3<Float> }

    var walls: [Wall]
    var boxes: [Box]
    var floorY: Float
    var ceilingY: Float
    var floor: [SIMD2<Float>]       // контур підлоги (x, z); порожній, якщо невідомий

    func split(_ mesh: TriangleMesh) -> [RoomPiece] {
        let wallInv = walls.map { ($0, $0.transform.inverse) }
        let boxInv = boxes.map { ($0, $0.transform.inverse) }
        let order = boxes.indices.sorted { volume(boxes[$0]) < volume(boxes[$1]) }
        var inBox = [[Int]](repeating: [], count: boxes.count)
        var rest: [SIMD3<Int32>: [Int]] = [:]
        let voxel: Float = 0.06

        for t in 0..<(mesh.indices.count / 3) {
            let c = (mesh.positions[Int(mesh.indices[t * 3])] + mesh.positions[Int(mesh.indices[t * 3 + 1])]
                     + mesh.positions[Int(mesh.indices[t * 3 + 2])]) / 3
            if c.y < floorY + 0.05 || c.y > ceilingY - 0.1 { continue }
            let p = SIMD4<Float>(c.x, c.y, c.z, 1)
            var wall = Float.infinity
            for (w, inv) in wallInv {
                let q = inv * p
                if abs(q.x) < w.width / 2 + 0.1, abs(q.y) < w.height / 2 + 0.2 { wall = min(wall, abs(q.z)) }
            }
            if wall < 0.04 { continue }
            if let b = order.first(where: { i in
                let q = boxInv[i].1 * p, h = boxes[i].size / 2 + SIMD3<Float>(repeating: 0.06)
                return abs(q.x) < h.x && abs(q.y) < h.y && abs(q.z) < h.z
            }) {
                inBox[b].append(t)
            } else if wall > 0.08, floor.count < 3 || Self.inside(SIMD2<Float>(c.x, c.z), floor) {
                let v = c / voxel
                rest[SIMD3<Int32>(Int32(v.x.rounded(.down)), Int32(v.y.rounded(.down)), Int32(v.z.rounded(.down))), default: []].append(t)
            }
        }

        var out: [RoomPiece] = []
        for (i, b) in boxes.enumerated() {
            let x = b.transform.columns.0, o = b.transform.columns.3
            var axis = SIMD3<Float>(x.x, 0, x.z)
            axis = simd_length(axis) > 0.01 ? simd_normalize(axis) : SIMD3<Float>(1, 0, 0)
            let real = inBox[i].count >= 30
            var piece = RoomPiece(name: b.name, mesh: TriangleMesh(), center: SIMD3<Float>(o.x, o.y, o.z),
                                  axis: axis, size: b.size, known: true, hasShape: real)
            piece.mesh = real ? mesh.subset(inBox[i]).smoothed() : .box(piece.corners)
            out.append(piece)
        }
        for tris in Self.groups(rest) where tris.count >= 40 {
            let m = mesh.subset(tris).smoothed()
            guard let piece = Self.fit(m), piece.size.max() > 0.2, piece.size.y > 0.1 else { continue }
            out.append(piece)
        }
        return out
    }

    private func volume(_ b: Box) -> Float { b.size.x * b.size.y * b.size.z }

    /// З'єднує сусідні комірки в окремі предмети.
    private static func groups(_ cells: [SIMD3<Int32>: [Int]]) -> [[Int]] {
        var left = Set(cells.keys), out: [[Int]] = []
        while let start = left.first {
            left.remove(start)
            var stack = [start], tris: [Int] = []
            while let c = stack.popLast() {
                tris += cells[c]!
                for x in Int32(-1)...1 { for y in Int32(-1)...1 { for z in Int32(-1)...1 {
                    let n = SIMD3<Int32>(c.x + x, c.y + y, c.z + z)
                    if left.remove(n) != nil { stack.append(n) }
                } } }
            }
            out.append(tris)
        }
        return out.sorted { $0.count > $1.count }
    }

    /// Найтісніша вертикальна коробка навколо предмета.
    private static func fit(_ m: TriangleMesh) -> RoomPiece? {
        guard let first = m.positions.first else { return nil }
        var y0 = first.y, y1 = first.y
        for p in m.positions { y0 = min(y0, p.y); y1 = max(y1, p.y) }
        var best: (area: Float, axis: SIMD3<Float>, lo: SIMD2<Float>, hi: SIMD2<Float>)?
        for deg in stride(from: 0, to: 90, by: 3) {
            let a = Float(deg) * .pi / 180
            let ax = SIMD3<Float>(cos(a), 0, sin(a)), az = SIMD3<Float>(-ax.z, 0, ax.x)
            var lo = SIMD2<Float>(repeating: .infinity), hi = -lo
            for p in m.positions {
                let q = SIMD2<Float>(simd_dot(p, ax), simd_dot(p, az))
                lo = simd_min(lo, q); hi = simd_max(hi, q)
            }
            let s = hi - lo
            if s.x * s.y < best?.area ?? .infinity { best = (s.x * s.y, ax, lo, hi) }
        }
        guard let b = best else { return nil }
        let az = SIMD3<Float>(-b.axis.z, 0, b.axis.x), mid = (b.lo + b.hi) / 2, s = b.hi - b.lo
        return RoomPiece(name: "Невідомий предмет", mesh: m,
                         center: b.axis * mid.x + az * mid.y + SIMD3<Float>(0, (y0 + y1) / 2, 0),
                         axis: b.axis, size: SIMD3<Float>(s.x, y1 - y0, s.y), known: false, hasShape: true)
    }

    static func inside(_ p: SIMD2<Float>, _ poly: [SIMD2<Float>]) -> Bool {
        var hit = false
        var j = poly.count - 1
        for i in poly.indices {
            let a = poly[i], b = poly[j]
            if (a.y > p.y) != (b.y > p.y), p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x { hit.toggle() }
            j = i
        }
        return hit
    }
}

extension TriangleMesh {
    /// Частина сітки; вершини, що збігаються на стиках, зшиваються.
    func subset(_ tris: [Int]) -> TriangleMesh {
        var out = TriangleMesh(), seen: [SIMD3<Int32>: UInt32] = [:]
        for t in tris {
            var ids: [UInt32] = []
            for k in 0..<3 {
                let p = positions[Int(indices[t * 3 + k])], q = p * 500
                let key = SIMD3<Int32>(Int32(q.x.rounded()), Int32(q.y.rounded()), Int32(q.z.rounded()))
                if let i = seen[key] { ids.append(i) } else {
                    let i = UInt32(out.positions.count)
                    seen[key] = i
                    out.positions.append(p)
                    ids.append(i)
                }
            }
            if ids[0] != ids[1], ids[1] != ids[2], ids[0] != ids[2] { out.indices += ids }
        }
        return out
    }

    /// Згладжування Таубіна: прибирає шум, майже не зменшуючи предмет.
    func smoothed() -> TriangleMesh {
        var m = self
        for factor in [Float(0.5), -0.53, 0.5, -0.53] {
            var sum = [SIMD3<Float>](repeating: .zero, count: m.positions.count)
            var n = [Float](repeating: 0, count: m.positions.count)
            for t in 0..<(m.indices.count / 3) {
                let i = (0..<3).map { Int(m.indices[t * 3 + $0]) }
                for k in 0..<3 {
                    sum[i[k]] += m.positions[i[(k + 1) % 3]] + m.positions[i[(k + 2) % 3]]
                    n[i[k]] += 2
                }
            }
            for i in m.positions.indices where n[i] > 0 { m.positions[i] += (sum[i] / n[i] - m.positions[i]) * factor }
        }
        return m
    }

    static func box(_ c: [SIMD3<Float>]) -> TriangleMesh {
        var m = TriangleMesh()
        m.positions = c
        m.indices = [0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3]
        return m
    }
}
