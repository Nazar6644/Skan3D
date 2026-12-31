import Foundation
import simd
// Малює уявну коробку відомого розміру так, як її бачить LiDAR, і перевіряє виміри.
var seed: UInt64 = 7
func noise(_ a: Float) -> Float {
    seed = seed &* 6364136223846793005 &+ 1442695040888963407
    return (Float(seed >> 40) / Float(1 << 24) * 2 - 1) * a
}
func check(_ size: SIMD3<Float>, eye: SIMD3<Float>, turn: Float) throws -> Bool {
    let f = simd_normalize(-eye), right = SIMD3<Float>(1, 0, 0), down = simd_normalize(simd_cross(f, right))
    func cast(_ x: Float, _ y: Float) -> (Float, Bool) {
        let d0 = right * x + down * y + f
        func rot(_ v: SIMD3<Float>) -> SIMD3<Float> {
            SIMD3<Float>(v.x * cos(turn) + v.y * sin(turn), -v.x * sin(turn) + v.y * cos(turn), v.z)
        }
        let o = rot(eye), d = rot(d0)
        let lo = SIMD3<Float>(-size.x / 2, -size.y / 2, 0), hi = SIMD3<Float>(size.x / 2, size.y / 2, size.z)
        let t1 = (lo - o) / d, t2 = (hi - o) / d
        let a = simd_min(t1, t2).max(), b = simd_max(t1, t2).min()
        return a < b && a > 0 ? (a, true) : (-o.z / d.z, false)
    }
    let fx: Float = 1400, W = 1920, H = 1440, mw = 640, mh = 480, dw = 256, dh = 192
    var mask = [Bool](), depth = [Float]()
    for y in 0..<mh { for x in 0..<mw {
        mask.append(cast(((Float(x) + 0.5) * 3 - 960) / fx, ((Float(y) + 0.5) * 3 - 720) / fx).1) } }
    for y in 0..<dh { for x in 0..<dw {
        depth.append(cast(((Float(x) + 0.5) * 7.5 - 960) / fx, ((Float(y) + 0.5) * 7.5 - 720) / fx).0 + noise(0.002)) } }
    let r = try ObjectMeasure(depth: depth, dw: dw, dh: dh, mask: mask, mw: mw, mh: mh,
                              fx: fx, fy: fx, cx: 960, cy: 720, imageW: Float(W), imageH: Float(H)).measure()
    let want = [max(size.x, size.y), min(size.x, size.y), size.z], got = [r.length, r.width, r.height]
    print("MEASURE want", want.map { Int(($0 * 1000).rounded()) }, "got", got.map { ($0 * 10000).rounded() / 10 },
          "area", (r.area * 1e5).rounded() / 10, "cm2")
    return zip(want, got).allSatisfy { abs($0 - $1) < max(0.003, $0 * 0.05) }
}
var ok = true
ok = try check([0.08, 0.05, 0.03], eye: [0, 0, 0.40], turn: 0.4) && ok
ok = try check([0.12, 0.04, 0.02], eye: [0, -0.05, 0.40], turn: 0) && ok
ok = try check([0.03, 0.02, 0.01], eye: [0.02, 0, 0.28], turn: 1.0) && ok
ok = try check([0.20, 0.15, 0.002], eye: [0, 0, 0.50], turn: 0.2) && ok
print(ok ? "MEASURE TEST OK" : "MEASURE TEST FAILED")
exit(ok ? 0 : 1)
