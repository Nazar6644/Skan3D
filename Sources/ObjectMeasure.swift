import Foundation
import simd

/// Вимірює предмет, що лежить на поверхні: сама геометрія, без ARKit, щоб її можна було тестувати.
/// Система координат камери: x праворуч, y вниз, z уперед, метри.
struct ObjectMeasure {
    struct Result {
        var length: Float      // більша сторона, м
        var width: Float       // менша сторона, м
        var height: Float      // висота над поверхнею, м
        var area: Float        // площа контуру зверху, м²
        var corners: [SIMD3<Float>]
        var holes: [Hole] = []
    }
    /// Круглий отвір: центр, діаметр у метрах і коло для малювання.
    struct Hole { var center: SIMD3<Float>, d: Float, ring: [SIMD3<Float>] }
    enum Problem: Error { case noObject, tooClose, noSurface, tilted }

    /// Глибина (z у метрах) і маска можуть мати різну роздільність, але той самий кадр.
    var depth: [Float], dw: Int, dh: Int
    var mask: [Bool], mw: Int, mh: Int
    /// Параметри камери для зображення imageW × imageH.
    var fx: Float, fy: Float, cx: Float, cy: Float, imageW: Float, imageH: Float
    /// Яскравість зображення lumaW × lumaH; порожня – отворів не шукаємо.
    var luma: [UInt8] = [], lumaW = 0, lumaH = 0

    private func ray(_ x: Int, _ y: Int, _ w: Int, _ h: Int) -> SIMD3<Float> {
        let u = (Float(x) + 0.5) / Float(w) * imageW, v = (Float(y) + 0.5) / Float(h) * imageH
        return SIMD3<Float>((u - cx) / fx, (v - cy) / fy, 1)
    }

    func measure() throws -> Result {
        // 1. Контур маски. Якщо він торкається краю кадру, предмет видно не повністю.
        var border: [SIMD2<Int>] = []
        var count = 0
        for y in 0..<mh {
            for x in 0..<mw where mask[y * mw + x] {
                count += 1
                if x == 0 || y == 0 || x == mw - 1 || y == mh - 1 { throw Problem.tooClose }
                if !mask[y * mw + x - 1] || !mask[y * mw + x + 1] || !mask[(y - 1) * mw + x] || !mask[(y + 1) * mw + x] {
                    border.append(SIMD2<Int>(x, y))
                }
            }
        }
        guard count > 40 else { throw Problem.noObject }

        // 2. Маска в сітці глибини та інтегральна сума для швидких околів.
        var sum = [Int](repeating: 0, count: (dw + 1) * (dh + 1))
        for y in 0..<dh {
            for x in 0..<dw {
                let m = mask[min(mh - 1, (2 * y + 1) * mh / (2 * dh)) * mw + min(mw - 1, (2 * x + 1) * mw / (2 * dw))] ? 1 : 0
                sum[(y + 1) * (dw + 1) + x + 1] = m + sum[y * (dw + 1) + x + 1] + sum[(y + 1) * (dw + 1) + x] - sum[y * (dw + 1) + x]
            }
        }
        func around(_ x: Int, _ y: Int, _ r: Int) -> (hits: Int, total: Int) {
            let x0 = max(0, x - r), y0 = max(0, y - r), x1 = min(dw, x + r + 1), y1 = min(dh, y + r + 1)
            let s = sum[y1 * (dw + 1) + x1] - sum[y0 * (dw + 1) + x1] - sum[y1 * (dw + 1) + x0] + sum[y0 * (dw + 1) + x0]
            return (s, (x1 - x0) * (y1 - y0))
        }
        var ring: [SIMD3<Float>] = [], inner: [SIMD3<Float>] = [], anyInner: [SIMD3<Float>] = []
        for y in 0..<dh {
            for x in 0..<dw {
                let z = depth[y * dw + x]
                guard z.isFinite, z > 0.05, z < 3 else { continue }
                let p = ray(x, y, dw, dh) * z
                let near = around(x, y, 3)
                if near.hits == 0 {
                    if around(x, y, 14).hits > 0 { ring.append(p) }
                } else {
                    if near.hits == near.total { inner.append(p) }
                    if around(x, y, 0).hits == 1 { anyInner.append(p) }
                }
            }
        }
        if inner.count < 12 { inner = anyInner }
        guard ring.count > 60 else { throw Problem.noSurface }
        guard !inner.isEmpty else { throw Problem.noObject }

        // 3. Площина поверхні навколо предмета: z = a·x + b·y + c, з відкиданням викидів.
        var pts = ring
        var plane = SIMD3<Float>(0, 0, 0)
        for _ in 0..<4 {
            guard let fit = Self.fit(pts) else { throw Problem.noSurface }
            plane = fit
            let res = ring.map { abs(fit.x * $0.x + fit.y * $0.y + fit.z - $0.z) }
            let limit = max(0.002, 2.5 * res.sorted()[res.count / 2])
            pts = zip(ring, res).filter { $0.1 <= limit }.map(\.0)
            guard pts.count > 40 else { throw Problem.noSurface }
        }
        let norm = (plane.x * plane.x + plane.y * plane.y + 1).squareRoot()
        guard 1 / norm > cos(Float.pi * 25 / 180) else { throw Problem.tilted }

        // 4. Висота за глибиною.
        let heights = inner.map { (plane.x * $0.x + plane.y * $0.y + plane.z - $0.z) / norm }.sorted()
        let top = max(0, heights[min(heights.count - 1, heights.count * 9 / 10)])
        let mid = max(0, heights[heights.count / 2])

        // 5. Довжина й ширина за контуром: промені перетинають площину на висоті предмета.
        let c = plane.z - mid * norm
        func hit(_ x: Int, _ y: Int) -> SIMD3<Float> {
            let r = ray(x, y, mw, mh)
            return r * (c / (1 - plane.x * r.x - plane.y * r.y))
        }
        let n = SIMD3<Float>(plane.x, plane.y, -1) / norm
        let e1 = simd_normalize(SIMD3<Float>(1, 0, plane.x)), e2 = simd_cross(n, e1)
        let origin = SIMD3<Float>(0, 0, c)
        let flat = border.map { b -> SIMD2<Float> in
            let p = hit(b.x, b.y) - origin
            return SIMD2<Float>(simd_dot(p, e1), simd_dot(p, e2))
        }
        var best: (area: Float, lo: SIMD2<Float>, hi: SIMD2<Float>, angle: Float) = (.infinity, .zero, .zero, 0)
        for deg in 0..<90 {
            let a = Float(deg) * .pi / 180, ca = cos(a), sa = sin(a)
            var lo = SIMD2<Float>(repeating: .infinity), hi = SIMD2<Float>(repeating: -.infinity)
            for p in flat {
                let q = SIMD2<Float>(p.x * ca + p.y * sa, -p.x * sa + p.y * ca)
                lo = simd_min(lo, q); hi = simd_max(hi, q)
            }
            let s = hi - lo
            if s.x * s.y < best.area { best = (s.x * s.y, lo, hi, a) }
        }
        // Центри крайніх пікселів лежать усередині предмета: додаємо по пів пікселя з боків.
        let px = c * (imageW / Float(mw) / fx + imageH / Float(mh) / fy) / 2
        let size = best.hi - best.lo + SIMD2<Float>(repeating: px)
        let ca = cos(best.angle), sa = sin(best.angle)
        let corners = [SIMD2<Float>(best.lo.x, best.lo.y), SIMD2<Float>(best.hi.x, best.lo.y),
                       SIMD2<Float>(best.hi.x, best.hi.y), SIMD2<Float>(best.lo.x, best.hi.y)].map { q -> SIMD3<Float> in
            let x = q.x * ca - q.y * sa, y = q.x * sa + q.y * ca
            return origin + e1 * x + e2 * y
        }
        let pixelArea = c * c * (imageW / Float(mw) / fx) * (imageH / Float(mh) / fy) * norm
        // 6. Отвори: знайдені на зображенні кола переносимо на площину верху предмета.
        let holes = luma.isEmpty ? [] : HoleFinder.find(luma, lumaW, lumaH, mask: mask, mw, mh).map { q -> Hole in
            func spot(_ x: Float, _ y: Float) -> SIMD3<Float> {
                let r = SIMD3<Float>((x / Float(lumaW) * imageW - cx) / fx, (y / Float(lumaH) * imageH - cy) / fy, 1)
                return r * (c / (1 - plane.x * r.x - plane.y * r.y))
            }
            let p = spot(q.x, q.y), d = q.d / Float(lumaW) * imageW / fx * p.z
            return Hole(center: p, d: d, ring: (0..<28).map { let a = Float($0) / 28 * 2 * .pi; return p + (e1 * cos(a) + e2 * sin(a)) * d / 2 })
        }
        return Result(length: max(size.x, size.y), width: min(size.x, size.y), height: top,
                      area: Float(count) * pixelArea, corners: corners, holes: holes)
    }

    /// Найменші квадрати, розв'язок за Крамером.
    private static func fit(_ p: [SIMD3<Float>]) -> SIMD3<Float>? {
        var m = simd_double3x3(0), r = SIMD3<Double>(0, 0, 0)
        for q in p {
            let v = SIMD3<Double>(Double(q.x), Double(q.y), 1)
            m += simd_double3x3(columns: (v * v.x, v * v.y, v))
            r += v * Double(q.z)
        }
        guard abs(m.determinant) > 1e-12 else { return nil }
        let s = m.inverse * r
        return SIMD3<Float>(Float(s.x), Float(s.y), Float(s.z))
    }
}
