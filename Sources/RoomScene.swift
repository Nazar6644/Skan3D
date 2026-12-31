import Foundation
import SceneKit
import simd
#if canImport(UIKit)
import UIKit
typealias PlatformColor = UIColor
#else
import AppKit
typealias PlatformColor = NSColor
#endif

/// Збирає 3D-сцену кімнати й записує її у файли.
enum RoomScene {
    struct Panel { var name: String; var transform: simd_float4x4; var width: Float; var height: Float; var color: PlatformColor; var thickness: CGFloat }

    static func color(_ i: Int) -> PlatformColor {
        PlatformColor(hue: CGFloat((Double(i) * 0.618).truncatingRemainder(dividingBy: 1)), saturation: 0.55, brightness: 0.85, alpha: 1)
    }

    static func make(panels: [Panel], pieces: [RoomPiece]) -> SCNScene {
        let scene = SCNScene()
        for (i, p) in panels.enumerated() {
            let box = SCNBox(width: CGFloat(p.width), height: CGFloat(p.height), length: p.thickness, chamferRadius: 0)
            box.firstMaterial = material(p.color)
            let node = SCNNode(geometry: box)
            node.name = "\(p.name)_\(i + 1)"
            node.simdTransform = p.transform
            scene.rootNode.addChildNode(node)
        }
        for (i, p) in pieces.enumerated() where !p.mesh.indices.isEmpty {
            let node = SCNNode(geometry: geometry(p.mesh, color(i)))
            node.name = "Object_\(i + 1)"
            scene.rootNode.addChildNode(node)
        }
        return scene
    }

    private static func material(_ c: PlatformColor) -> SCNMaterial {
        let m = SCNMaterial()
        m.diffuse.contents = c
        m.isDoubleSided = true
        return m
    }

    private static func geometry(_ m: TriangleMesh, _ c: PlatformColor) -> SCNGeometry {
        var normals = [SIMD3<Float>](repeating: .zero, count: m.positions.count)
        for t in 0..<(m.indices.count / 3) {
            let i = (0..<3).map { Int(m.indices[t * 3 + $0]) }
            let n = simd_cross(m.positions[i[1]] - m.positions[i[0]], m.positions[i[2]] - m.positions[i[0]])
            i.forEach { normals[$0] += n }
        }
        func v(_ p: SIMD3<Float>) -> SCNVector3 { SCNVector3(p.x, p.y, p.z) }
        let g = SCNGeometry(
            sources: [SCNGeometrySource(vertices: m.positions.map(v)),
                      SCNGeometrySource(normals: normals.map { v(simd_length($0) > 0 ? simd_normalize($0) : SIMD3<Float>(0, 1, 0)) })],
            elements: [SCNGeometryElement(indices: m.indices, primitiveType: .triangles)])
        g.materials = [material(c)]
        return g
    }

    static func panelMesh(_ p: Panel) -> TriangleMesh {
        let x = p.width / 2, y = p.height / 2, z = Float(p.thickness) / 2
        var c: [SIMD3<Float>] = []
        for a in [-x, x] { for b in [-y, y] { for d in [-z, z] {
            let w = p.transform * SIMD4<Float>(a, b, d, 1)
            c.append(SIMD3<Float>(w.x, w.y, w.z))
        } } }
        return .box(c)
    }

    /// OBJ з назвами: у Blender кожен предмет стане окремим об'єктом.
    static func obj(panels: [Panel], pieces: [RoomPiece]) -> String {
        var out = "# Скан 3D, метри, вісь Y вгору\n", base: UInt32 = 1
        func add(_ name: String, _ m: TriangleMesh) {
            out += "o \(name.replacingOccurrences(of: " ", with: "_"))\n"
            for p in m.positions { out += "v \(p.x) \(p.y) \(p.z)\n" }
            for t in stride(from: 0, to: m.indices.count - 2, by: 3) {
                out += "f \(m.indices[t] + base) \(m.indices[t + 1] + base) \(m.indices[t + 2] + base)\n"
            }
            base += UInt32(m.positions.count)
        }
        for (i, p) in panels.enumerated() { add("\(p.name) \(i + 1)", panelMesh(p)) }
        for (i, p) in pieces.enumerated() { add("\(p.name) \(i + 1)", p.mesh) }
        return out
    }
}
