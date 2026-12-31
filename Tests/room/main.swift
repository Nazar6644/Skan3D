import Foundation
import SceneKit
import Vision
import simd
// Уявна кімната 4 × 5 × 2,7 м: стіл, який знає RoomPlan, і крісло, якого він не бачить.
var mesh = TriangleMesh()
func quad(_ o: SIMD3<Float>, _ u: SIMD3<Float>, _ v: SIMD3<Float>) {
    let step: Float = 0.05, nu = Int((simd_length(u) / step).rounded(.up)), nv = Int((simd_length(v) / step).rounded(.up))
    let base = UInt32(mesh.positions.count)
    for i in 0...nu { for j in 0...nv { mesh.positions.append(o + u * (Float(i) / Float(nu)) + v * (Float(j) / Float(nv))) } }
    for i in 0..<nu { for j in 0..<nv {
        let a = base + UInt32(i * (nv + 1) + j), b = a + UInt32(nv + 1)
        mesh.indices += [a, b, a + 1, b, b + 1, a + 1]
    } }
}
func solid(_ lo: SIMD3<Float>, _ s: SIMD3<Float>) {
    let x = SIMD3<Float>(s.x, 0, 0), y = SIMD3<Float>(0, s.y, 0), z = SIMD3<Float>(0, 0, s.z)
    quad(lo, x, y); quad(lo + z, x, y); quad(lo, z, y); quad(lo + x, z, y); quad(lo, x, z); quad(lo + y, x, z)
}
solid([-2, 0, -2.5], [4, 2.7, 5])
solid([-1.5, 0, -1.5], [1.2, 0.75, 0.7])
solid([0.6, 0, 0.8], [0.8, 0.45, 0.8]); solid([0.6, 0.45, 1.45], [0.8, 0.5, 0.15])
func at(_ p: SIMD3<Float>, _ yaw: Float) -> simd_float4x4 {
    var m = simd_float4x4(simd_quatf(angle: yaw, axis: [0, 1, 0]))
    m.columns.3 = SIMD4<Float>(p.x, p.y, p.z, 1)
    return m
}
let walls: [RoomSplitter.Wall] = [
    .init(transform: at([0, 1.35, -2.5], 0), width: 4, height: 2.7), .init(transform: at([0, 1.35, 2.5], .pi), width: 4, height: 2.7),
    .init(transform: at([-2, 1.35, 0], .pi / 2), width: 5, height: 2.7), .init(transform: at([2, 1.35, 0], -.pi / 2), width: 5, height: 2.7)]
let pieces = RoomSplitter(walls: walls, boxes: [.init(name: "Стіл", transform: at([-0.9, 0.375, -1.15], 0), size: [1.2, 0.75, 0.7])],
                          floorY: 0, ceilingY: 2.7, floor: [[-2, -2.5], [2, -2.5], [2, 2.5], [-2, 2.5]]).split(mesh)
for p in pieces { print("ROOM", p.name, p.size, p.hasShape, p.mesh.indices.count / 3) }
var ok = pieces.count == 2 && pieces[0].hasShape && pieces[0].known && !pieces[1].known
if ok { let s = pieces[1].size; ok = abs(max(s.x, s.z) - 0.8) < 0.1 && abs(s.y - 0.95) < 0.12 }
// Проєкція: точка перед камерою має потрапити в центр кадру.
let k = Keyframe(jpeg: Data(), pose: matrix_identity_float4x4, intrinsics: simd_float3x3([700, 0, 0], [0, 700, 0], [480, 360, 1]), width: 960, height: 720)
if let (r, seen) = RoomVision.rect([[-0.2, -0.1, -2], [0.2, 0.3, -2]], k) {
    ok = ok && seen > 0.99 && abs(r.midX - 480) < 1 && abs(r.midY - 325) < 1
} else { ok = false }
let known = Set(try VNClassifyImageRequest().supportedIdentifiers())
let bad = RoomVision.names.keys.filter { !known.contains($0) }
print("ROOM unknown labels", bad)
let panel = RoomScene.Panel(name: "Стіна", transform: walls[0].transform, width: 4, height: 2.7, color: .white, thickness: 0.02)
let url = URL(fileURLWithPath: "/tmp/room-full.usdz")
print("ROOM usdz", RoomScene.make(panels: [panel], pieces: pieces).write(to: url, options: nil, delegate: nil, progressHandler: nil))
let back = TriangleMesh(modelURL: url), obj = RoomScene.obj(panels: [panel], pieces: pieces)
try obj.write(toFile: "/tmp/room.obj", atomically: true, encoding: .utf8)
let objBack = TriangleMesh(modelURL: URL(fileURLWithPath: "/tmp/room.obj"))
print("ROOM usdz tris", back.indices.count / 3, "size", back.largestSide, "obj tris", objBack.indices.count / 3, "size", objBack.largestSide)
ok = ok && bad.isEmpty && back.indices.count > 0 && objBack.indices.count / 3 == pieces.map { $0.mesh.indices.count / 3 }.reduce(12, +)
print(ok ? "ROOM TEST OK" : "ROOM TEST FAILED")
exit(ok ? 0 : 1)
