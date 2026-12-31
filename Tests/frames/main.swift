import Foundation
import simd
let w = try FrameWriter(url: URL(fileURLWithPath: "/tmp/t.s3d"))
var pose = matrix_identity_float4x4
pose.columns.3 = SIMD4<Float>(1, 2, 3, 1)
for i in 0..<2 {
    try w.add(pose: pose, k: SIMD4<Float>(700, 701, 480, 360), width: 960, height: 720, jpeg: Data([1, 2, 3, UInt8(i)]),
              depth: [1000, 2000, 3000, 4000, 5000, 6000], confidence: [0, 1, 2, 2, 1, 0], depthWidth: 3, depthHeight: 2)
}
try w.close()
