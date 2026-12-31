import Foundation
import ModelIO
import RealityKit
import simd

enum ScanError: LocalizedError {
    case emptyMesh
    var errorDescription: String? { "У скані немає поверхні для збереження." }
}

struct TriangleMesh {
    var positions: [SIMD3<Float>] = []
    var indices: [UInt32] = []

    /// Бінарний STL у міліметрах, вісь Z вгору: слайсер відкриє в реальному розмірі.
    func writeSTL(to url: URL, millimetersPerUnit k: Float) throws {
        guard indices.count >= 3 else { throw ScanError.emptyMesh }
        func p(_ i: Int) -> SIMD3<Float> {
            let v = positions[Int(indices[i])]
            return SIMD3<Float>(v.x, -v.z, v.y) * k
        }
        let count = indices.count / 3
        var data = Data(count: 80)
        data.reserveCapacity(84 + count * 50)
        withUnsafeBytes(of: UInt32(count).littleEndian) { data.append(contentsOf: $0) }
        var rec = [Float](repeating: 0, count: 12)
        for t in 0..<count {
            let a = p(t * 3), b = p(t * 3 + 1), c = p(t * 3 + 2)
            let cr = simd_cross(b - a, c - a)
            let len = simd_length(cr)
            let n = len > 0 ? cr / len : SIMD3<Float>(0, 0, 1)
            var i = 0
            for v in [n, a, b, c] {
                rec[i] = v.x; rec[i + 1] = v.y; rec[i + 2] = v.z
                i += 3
            }
            rec.withUnsafeBytes { data.append(contentsOf: $0) }
            data.append(0); data.append(0)
        }
        try data.write(to: url, options: .atomic)
    }

    var largestSide: Float {
        guard var lo = positions.first else { return 0 }
        var hi = lo
        for v in positions { lo = simd_min(lo, v); hi = simd_max(hi, v) }
        return (hi - lo).max()
    }

    init() {}

    init(modelURL: URL) {
        let asset = MDLAsset(url: modelURL)
        let meshes = (asset.childObjects(of: MDLMesh.self) as? [MDLMesh]) ?? []
        for mesh in meshes {
            guard let attr = mesh.vertexAttributeData(
                forAttributeNamed: MDLVertexAttributePosition, as: .float3) else { continue }
            let m = MDLTransform.globalTransform(with: mesh, atTime: 0)
            let base = UInt32(positions.count)
            for i in 0..<mesh.vertexCount {
                let f = attr.dataStart.advanced(by: i * attr.stride).assumingMemoryBound(to: Float.self)
                let w = m * SIMD4<Float>(f[0], f[1], f[2], 1)
                positions.append(SIMD3<Float>(w.x, w.y, w.z))
            }
            let subs = (mesh.submeshes as? [MDLSubmesh]) ?? []
            for sub in subs {
                let buffer = sub.indexBuffer(asIndexType: .uInt32)
                let map = buffer.map()
                let idx = map.bytes.assumingMemoryBound(to: UInt32.self)
                switch sub.geometryType {
                case .triangles:
                    for i in 0..<(sub.indexCount / 3 * 3) { indices.append(base + idx[i]) }
                case .quads:
                    for q in 0..<(sub.indexCount / 4) {
                        for k in [0, 1, 2, 0, 2, 3] { indices.append(base + idx[q * 4 + k]) }
                    }
                default:
                    break
                }
            }
        }
    }
}

enum Converter {
    /// Реальний розмір моделі в метрах. RealityKit враховує одиниці USD, а ModelIO ні.
    @MainActor private static func realSize(of url: URL) -> Float? {
        guard let entity = try? Entity.load(contentsOf: url) else { return nil }
        return entity.visualBounds(relativeTo: nil).extents.max()
    }

    /// Для знімків без LiDAR: масштаб задає людина, вказавши найбільшу сторону.
    static func usdzToSTL(_ usdz: URL, _ stl: URL, largestSideMM: Float) async throws {
        try await Task.detached(priority: .userInitiated) {
            let mesh = TriangleMesh(modelURL: usdz)
            let raw = mesh.largestSide
            guard raw > 0 else { throw ScanError.emptyMesh }
            try mesh.writeSTL(to: stl, millimetersPerUnit: largestSideMM / raw)
        }.value
    }

    @MainActor static func usdzToSTL(_ usdz: URL, _ stl: URL) async throws {
        let real = realSize(of: usdz)
        try await Task.detached(priority: .userInitiated) {
            let mesh = TriangleMesh(modelURL: usdz)
            let raw = mesh.largestSide
            var k: Float = 1000
            if let real, real > 0, raw > 0 { k = real / raw * 1000 }
            try mesh.writeSTL(to: stl, millimetersPerUnit: k)
        }.value
    }
}
