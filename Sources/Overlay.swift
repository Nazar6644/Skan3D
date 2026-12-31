import UIKit
import ARKit

/// Лінії й підписи поверх камери. Точки задано у світових координатах ARKit.
struct OverlayShape {
    var points: [SIMD3<Float>]
    var edges: [(Int, Int)]
    var label: String
    var color: UIColor
    var active = false

    static func loop(_ p: [SIMD3<Float>], _ label: String, _ color: UIColor) -> OverlayShape {
        OverlayShape(points: p, edges: p.indices.map { ($0, ($0 + 1) % p.count) }, label: label, color: color)
    }
}

final class OverlayView: UIView {
    private var shapes: [OverlayShape] = []
    private var camera: ARCamera?

    override init(frame: CGRect) {
        super.init(frame: frame)
        isOpaque = false
        isUserInteractionEnabled = false
        contentMode = .redraw
    }
    required init?(coder: NSCoder) { nil }

    func show(_ shapes: [OverlayShape], _ camera: ARCamera) {
        self.shapes = shapes
        self.camera = camera
        setNeedsDisplay()
    }

    static func project(_ p: SIMD3<Float>, _ camera: ARCamera, _ size: CGSize) -> CGPoint? {
        let v = camera.viewMatrix(for: .portrait) * SIMD4<Float>(p.x, p.y, p.z, 1)
        guard v.z < -0.05 else { return nil }
        return camera.projectPoint(p, orientation: .portrait, viewportSize: size)
    }

    override func draw(_ rect: CGRect) {
        guard let camera, let ctx = UIGraphicsGetCurrentContext() else { return }
        let view = camera.viewMatrix(for: .portrait)
        func depth(_ p: SIMD3<Float>) -> Float { -(view * SIMD4<Float>(p.x, p.y, p.z, 1)).z }
        for s in shapes {
            ctx.setStrokeColor(s.color.cgColor)
            ctx.setLineWidth(s.active ? 5 : 2)
            for (i, j) in s.edges {
                var a = s.points[i], b = s.points[j]
                let da = depth(a), db = depth(b), near: Float = 0.06
                if da < near && db < near { continue }
                // Обрізаємо частину лінії, що лежить позаду камери.
                if da < near { a = simd_mix(a, b, SIMD3<Float>(repeating: (near - da) / (db - da))) }
                if db < near { b = simd_mix(b, a, SIMD3<Float>(repeating: (near - db) / (da - db))) }
                ctx.move(to: camera.projectPoint(a, orientation: .portrait, viewportSize: bounds.size))
                ctx.addLine(to: camera.projectPoint(b, orientation: .portrait, viewportSize: bounds.size))
            }
            ctx.strokePath()
        }
        for s in shapes where !s.label.isEmpty {
            let center = s.points.reduce(SIMD3<Float>(repeating: 0), +) / Float(s.points.count)
            guard let c = Self.project(center, camera, bounds.size), bounds.contains(c) else { continue }
            let text = NSAttributedString(string: s.label, attributes: [
                .font: UIFont.monospacedDigitSystemFont(ofSize: s.active ? 18 : 14, weight: .semibold),
                .foregroundColor: UIColor.white])
            let t = text.size()
            let box = CGRect(x: c.x - t.width / 2 - 8, y: c.y - t.height / 2 - 4, width: t.width + 16, height: t.height + 8)
            UIColor.black.withAlphaComponent(0.65).setFill()
            UIBezierPath(roundedRect: box, cornerRadius: 8).fill()
            text.draw(at: CGPoint(x: box.minX + 8, y: box.minY + 4))
        }
    }
}

/// Камера ARKit з накладеними лініями та викликом на кожен кадр.
final class MeasureCameraView: UIView {
    let ar = ARSCNView()
    let overlay = OverlayView()
    var onFrame: ((ARFrame) -> Void)?
    private var link: CADisplayLink?

    override init(frame: CGRect) {
        super.init(frame: frame)
        for v in [ar, overlay] {
            v.frame = bounds
            v.autoresizingMask = [.flexibleWidth, .flexibleHeight]
            addSubview(v)
        }
    }
    required init?(coder: NSCoder) { nil }

    func startUpdates() {
        guard link == nil else { return }
        let l = CADisplayLink(target: self, selector: #selector(tick))
        l.preferredFrameRateRange = CAFrameRateRange(minimum: 20, maximum: 30, preferred: 30)
        l.add(to: .main, forMode: .common)
        link = l
    }
    func stopUpdates() {
        link?.invalidate()
        link = nil
    }
    @objc private func tick() {
        if let f = ar.session.currentFrame { onFrame?(f) }
    }

    func snapshot() -> UIImage {
        let photo = ar.snapshot()
        return UIGraphicsImageRenderer(bounds: bounds).image { ctx in
            photo.draw(in: bounds)
            overlay.layer.render(in: ctx.cgContext)
        }
    }
}
