import Foundation
import simd

/// Запис кадрів для ноутбука: колір, глибина LiDAR і положення камери.
/// Формат (little-endian): "S3D1", далі кадри:
/// 16 × Float32 поза за стовпцями; fx fy cx cy Float32 для JPEG; UInt32: ширина й висота JPEG,
/// ширина й висота глибини, байти JPEG; JPEG; глибина UInt16 у міліметрах; довіра UInt8 (0…2).
final class FrameWriter {
    private let handle: FileHandle
    let url: URL

    init(url: URL) throws {
        self.url = url
        try Data("S3D1".utf8).write(to: url)
        handle = try FileHandle(forWritingTo: url)
        try handle.seekToEnd()
    }

    func add(pose: simd_float4x4, k: SIMD4<Float>, width: Int, height: Int, jpeg: Data,
             depth: [UInt16], confidence: [UInt8], depthWidth: Int, depthHeight: Int) throws {
        var out = Data(capacity: 100 + jpeg.count + depth.count * 3)
        let c = pose.columns
        for v in [c.0, c.1, c.2, c.3, k] {
            for i in 0..<4 { withUnsafeBytes(of: v[i].bitPattern.littleEndian) { out.append(contentsOf: $0) } }
        }
        for n in [width, height, depthWidth, depthHeight, jpeg.count] {
            withUnsafeBytes(of: UInt32(n).littleEndian) { out.append(contentsOf: $0) }
        }
        out.append(jpeg)
        depth.withUnsafeBytes { out.append(contentsOf: $0) }
        out.append(contentsOf: confidence)
        try handle.write(contentsOf: out)
    }

    func close() throws { try handle.close() }
}
