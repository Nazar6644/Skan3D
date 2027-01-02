import ARKit
import simd

/// Сітка й глибина LiDAR у простому вигляді: спільне для скану речей і кімнат.
enum LidarMesh {
    static func merge(_ anchors: [ARMeshAnchor]) -> TriangleMesh {
        var out = TriangleMesh()
        for a in anchors {
            let g = a.geometry
            let base = UInt32(out.positions.count)
            let vp = g.vertices.buffer.contents().advanced(by: g.vertices.offset)
            for i in 0..<g.vertices.count {
                let f = vp.advanced(by: i * g.vertices.stride).assumingMemoryBound(to: Float.self)
                let w = a.transform * SIMD4<Float>(f[0], f[1], f[2], 1)
                out.positions.append(SIMD3<Float>(w.x, w.y, w.z))
            }
            guard g.faces.bytesPerIndex == 4 else { continue }
            let ip = g.faces.buffer.contents().assumingMemoryBound(to: UInt32.self)
            for i in 0..<(g.faces.count * g.faces.indexCountPerPrimitive) {
                out.indices.append(base + ip[i])
            }
        }
        return out
    }

    static func depth(_ b: CVPixelBuffer) -> ([UInt16], Int, Int) {
        CVPixelBufferLockBaseAddress(b, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(b, .readOnly) }
        let w = CVPixelBufferGetWidth(b), h = CVPixelBufferGetHeight(b), row = CVPixelBufferGetBytesPerRow(b)
        var out = [UInt16](repeating: 0, count: w * h)
        for y in 0..<h {
            let line = CVPixelBufferGetBaseAddress(b)!.advanced(by: y * row).assumingMemoryBound(to: Float.self)
            for x in 0..<w where line[x].isFinite && line[x] > 0 && line[x] < 60 { out[y * w + x] = UInt16(line[x] * 1000) }
        }
        return (out, w, h)
    }
}
