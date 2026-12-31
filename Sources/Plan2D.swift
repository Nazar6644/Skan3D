import CoreGraphics
import CoreText
import Foundation
import simd

/// План кімнати згори: метри, y вгору. Малюється в PDF і PNG, зберігається в DXF.
struct Plan2D {
    struct Line { var a: SIMD2<Float>, b: SIMD2<Float>; var length: Float { simd_distance(a, b) } }
    struct Item { var name: String; var corners: [SIMD2<Float>] }
    var walls: [Line] = [], doors: [Line] = [], windows: [Line] = [], openings: [Line] = []
    var items: [Item] = []
    var area: Float = 0
    var height: Float = 0

    /// Відрізок поверхні RoomPlan у проєкції згори.
    static func line(_ t: simd_float4x4, _ width: Float) -> Line {
        let c = SIMD2<Float>(t.columns.3.x, -t.columns.3.z)
        var d = SIMD2<Float>(t.columns.0.x, -t.columns.0.z)
        d = simd_length(d) > 0 ? simd_normalize(d) : SIMD2<Float>(1, 0)
        return Line(a: c - d * width / 2, b: c + d * width / 2)
    }

    /// Повертає план так, щоб найдовша стіна лежала рівно.
    func leveled() -> Plan2D {
        guard let w = walls.max(by: { $0.length < $1.length }) else { return self }
        let v = w.b - w.a, a = -atan2(v.y, v.x), c = cos(a), s = sin(a)
        func r(_ p: SIMD2<Float>) -> SIMD2<Float> { SIMD2<Float>(p.x * c - p.y * s, p.x * s + p.y * c) }
        func l(_ x: [Line]) -> [Line] { x.map { Line(a: r($0.a), b: r($0.b)) } }
        var o = self
        o.walls = l(walls); o.doors = l(doors); o.windows = l(windows); o.openings = l(openings)
        o.items = items.map { Item(name: $0.name, corners: $0.corners.map(r)) }
        return o
    }

    private var bounds: (lo: SIMD2<Float>, hi: SIMD2<Float>) {
        let p = walls.flatMap { [$0.a, $0.b] } + items.flatMap(\.corners)
        return (p.reduce(SIMD2<Float>(repeating: .infinity), simd_min), p.reduce(SIMD2<Float>(repeating: -.infinity), simd_max))
    }

    /// Розмірна лінія зовні стіни: два кінці та напрям назовні.
    private func dimension(_ w: Line, _ offset: Float) -> (Line, SIMD2<Float>) {
        let (lo, hi) = bounds, mid = (lo + hi) / 2, d = simd_normalize(w.b - w.a)
        var n = SIMD2<Float>(-d.y, d.x)
        if simd_dot(n, (w.a + w.b) / 2 - mid) < 0 { n = -n }
        return (Line(a: w.a + n * offset, b: w.b + n * offset), n)
    }

    private static func num(_ v: Float) -> String { String(format: "%.2f", v).replacingOccurrences(of: ".", with: ",") }

    // MARK: DXF

    /// DXF R12 у міліметрах: відкривається у FreeCAD, LibreCAD, AutoCAD.
    func dxf() -> String {
        var o = "0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n"
        let layers = [("STINY", 7), ("DVERI", 30), ("VIKNA", 4), ("PROREZY", 8), ("MEBLI", 3), ("ROZMIRY", 2)]
        o += "0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n\(layers.count)\n"
        for l in layers { o += "0\nLAYER\n2\n\(l.0)\n70\n0\n62\n\(l.1)\n6\nCONTINUOUS\n" }
        o += "0\nENDTAB\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n"
        func f(_ v: Float) -> String { String(format: "%.1f", v * 1000) }
        func line(_ a: SIMD2<Float>, _ b: SIMD2<Float>, _ l: String) {
            o += "0\nLINE\n8\n\(l)\n10\n\(f(a.x))\n20\n\(f(a.y))\n30\n0.0\n11\n\(f(b.x))\n21\n\(f(b.y))\n31\n0.0\n"
        }
        func text(_ s: String, _ p: SIMD2<Float>, _ h: Float, _ deg: Float, _ l: String) {
            o += "0\nTEXT\n8\n\(l)\n10\n\(f(p.x))\n20\n\(f(p.y))\n30\n0.0\n40\n\(f(h))\n1\n\(s)\n50\n\(String(format: "%.1f", deg))\n72\n1\n11\n\(f(p.x))\n21\n\(f(p.y))\n31\n0.0\n"
        }
        for w in walls {
            line(w.a, w.b, "STINY")
            guard w.length > 0.3 else { continue }
            let (d, n) = dimension(w, 0.35), v = simd_normalize(d.b - d.a)
            line(d.a, d.b, "ROZMIRY")
            for (p, q) in [(d.a, w.a), (d.b, w.b)] {
                line(q + n * 0.05, p + n * 0.08, "ROZMIRY")
                let t = (v + n) * 0.05
                line(p - t, p + t, "ROZMIRY")
            }
            var deg = atan2(v.y, v.x) * 180 / .pi
            if deg > 90.5 { deg -= 180 } else if deg < -89.5 { deg += 180 }
            text(String(Int((w.length * 1000).rounded())), (d.a + d.b) / 2 + n * 0.06, 0.12, deg, "ROZMIRY")
        }
        for (list, l) in [(doors, "DVERI"), (windows, "VIKNA"), (openings, "PROREZY")] {
            for s in list {
                let v = simd_normalize(s.b - s.a), n = SIMD2<Float>(-v.y, v.x) * 0.05
                line(s.a - n, s.b - n, l); line(s.a + n, s.b + n, l); line(s.a - n, s.a + n, l); line(s.b - n, s.b + n, l)
            }
        }
        for i in items where i.corners.count > 2 {
            for k in i.corners.indices { line(i.corners[k], i.corners[(k + 1) % i.corners.count], "MEBLI") }
            text(Self.latin(i.name), i.corners.reduce(.zero, +) / Float(i.corners.count), 0.09, 0, "MEBLI")
        }
        return o + "0\nENDSEC\n0\nEOF\n"
    }

    /// У DXF R12 немає кирилиці, тому назви пишемо латинкою.
    static func latin(_ s: String) -> String {
        let m: [Character: String] = ["а": "a", "б": "b", "в": "v", "г": "h", "ґ": "g", "д": "d", "е": "e", "є": "ie", "ж": "zh", "з": "z", "и": "y",
            "і": "i", "ї": "i", "й": "i", "к": "k", "л": "l", "м": "m", "н": "n", "о": "o", "п": "p", "р": "r", "с": "s", "т": "t", "у": "u",
            "ф": "f", "х": "kh", "ц": "ts", "ч": "ch", "ш": "sh", "щ": "shch", "ю": "iu", "я": "ia", "ь": "", "'": "", "’": ""]
        let t = s.lowercased().map { m[$0] ?? ($0.isASCII && !$0.isNewline ? String($0) : "") }.joined()
        return t.prefix(1).uppercased() + t.dropFirst()
    }

    // MARK: Малюнок

    private static let ink = CGColor(red: 0.07, green: 0.19, blue: 0.23, alpha: 1)
    private static let soft = CGColor(red: 0.29, green: 0.4, blue: 0.43, alpha: 1)
    private static let petrol = CGColor(red: 0.04, green: 0.37, blue: 0.41, alpha: 1)

    private static func text(_ c: CGContext, _ s: String, _ p: CGPoint, _ size: CGFloat, bold: Bool = false, angle: CGFloat = 0, color: CGColor = ink, center: Bool = true, halo: Bool = false) {
        let font = CTFontCreateUIFontForLanguage(bold ? .emphasizedSystem : .system, size, nil)!
        let str = CFAttributedStringCreate(nil, s as CFString, [kCTFontAttributeName: font, kCTForegroundColorAttributeName: color] as CFDictionary)!
        let line = CTLineCreateWithAttributedString(str), w = CGFloat(CTLineGetTypographicBounds(line, nil, nil, nil))
        c.saveGState()
        c.translateBy(x: p.x, y: p.y)
        c.rotate(by: angle)
        if halo {
            c.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 0.85))
            c.fill(CGRect(x: -w / 2 - 2, y: -size * 0.3, width: w + 4, height: size * 1.15))
        }
        c.textMatrix = .identity
        c.textPosition = CGPoint(x: center ? -w / 2 : 0, y: 0)
        CTLineDraw(line, c)
        c.restoreGState()
    }

    /// Стандартний масштаб, у якому план вміщається на аркуші.
    private func scale(_ page: CGSize) -> (Int, CGSize) {
        let (lo, hi) = bounds, s = hi - lo + SIMD2<Float>(repeating: 1.1)
        for n in [20, 25, 50, 75, 100, 150, 200, 500] {
            let k = 72 / 0.0254 / CGFloat(n)
            if CGFloat(s.x) * k <= page.width - 60, CGFloat(s.y) * k <= page.height - 150 { return (n, CGSize(width: k, height: k)) }
        }
        return (1000, CGSize(width: 2.83, height: 2.83))
    }

    private var page: CGSize {
        let (lo, hi) = bounds
        return hi.x - lo.x > hi.y - lo.y ? CGSize(width: 842, height: 595) : CGSize(width: 595, height: 842)
    }

    private func draw(_ c: CGContext, _ page: CGSize, date: Date) {
        c.setFillColor(CGColor(red: 1, green: 1, blue: 1, alpha: 1))
        c.fill(CGRect(origin: .zero, size: page))
        let (n, ks) = scale(page), k = ks.width, (lo, hi) = bounds, mid = (lo + hi) / 2
        let origin = CGPoint(x: page.width / 2, y: (page.height + 60) / 2)
        func P(_ p: SIMD2<Float>) -> CGPoint { CGPoint(x: origin.x + CGFloat(p.x - mid.x) * k, y: origin.y + CGFloat(p.y - mid.y) * k) }
        func stroke(_ l: Line, _ w: CGFloat, _ col: CGColor, cap: CGLineCap = .butt) {
            c.setStrokeColor(col); c.setLineWidth(w); c.setLineCap(cap)
            c.move(to: P(l.a)); c.addLine(to: P(l.b)); c.strokePath()
        }
        for i in items where i.corners.count > 2 {
            c.move(to: P(i.corners[0])); i.corners.dropFirst().forEach { c.addLine(to: P($0)) }; c.closePath()
            c.setFillColor(CGColor(red: 0.89, green: 0.93, blue: 0.92, alpha: 1)); c.setStrokeColor(Self.soft); c.setLineWidth(0.7)
            c.drawPath(using: .fillStroke)
        }
        for w in walls { stroke(w, 5, Self.ink, cap: .square) }
        let white = CGColor(red: 1, green: 1, blue: 1, alpha: 1)
        for d in doors + openings { stroke(d, 6.5, white); stroke(d, 1, Self.soft) }
        for w in windows { stroke(w, 6.5, white); stroke(w, 4.5, Self.petrol); stroke(w, 2.5, white) }
        for (list, tag) in [(doors, "двері "), (windows, "вікно "), (openings, "проріз ")] {
            for s in list where s.length > 0.3 {
                let m = (s.a + s.b) / 2, v = simd_normalize(s.b - s.a)
                var nrm = SIMD2<Float>(-v.y, v.x); if simd_dot(nrm, mid - m) < 0 { nrm = -nrm }
                var a = CGFloat(atan2(v.y, v.x)); if a > .pi / 2 + 0.01 { a -= .pi } else if a < -.pi / 2 + 0.01 { a += .pi }
                let q = P(m), off = nrm.y > 0.3 || (abs(nrm.y) <= 0.3 && nrm.x < 0) ? CGFloat(6) : CGFloat(13)
                Self.text(c, tag + Self.num(s.length), CGPoint(x: q.x + CGFloat(nrm.x) * off, y: q.y + CGFloat(nrm.y) * off), 7.5, angle: a, color: Self.soft)
            }
        }
        for w in walls where w.length > 0.3 {
            let off = Float(22 / k), (d, nn) = dimension(w, off), v = simd_normalize(d.b - d.a), t = (v + nn) * Float(3.5 / k)
            stroke(d, 0.6, Self.ink)
            for (p, q) in [(d.a, w.a), (d.b, w.b)] {
                stroke(Line(a: q + nn * Float(5 / k), b: p + nn * Float(4 / k)), 0.4, Self.soft)
                stroke(Line(a: p - t, b: p + t), 1.2, Self.ink)
            }
            var a = CGFloat(atan2(v.y, v.x)); if a > .pi / 2 + 0.01 { a -= .pi } else if a < -.pi / 2 + 0.01 { a += .pi }
            let up = CGPoint(x: -sin(a), y: cos(a)), m = P((d.a + d.b) / 2)
            Self.text(c, Self.num(w.length), CGPoint(x: m.x + up.x * 4, y: m.y + up.y * 4), 11, bold: true, angle: a, halo: true)
        }
        for i in items where !i.corners.isEmpty {
            let m = P(i.corners.reduce(.zero, +) / Float(i.corners.count))
            Self.text(c, i.name, CGPoint(x: m.x, y: m.y - 3), 8, color: Self.ink)
        }
        // Основний напис
        c.setStrokeColor(Self.ink); c.setLineWidth(1); c.move(to: CGPoint(x: 30, y: 62)); c.addLine(to: CGPoint(x: page.width - 30, y: 62)); c.strokePath()
        let df = DateFormatter(); df.locale = Locale(identifier: "uk_UA"); df.dateFormat = "d MMMM yyyy"
        Self.text(c, "План приміщення", CGPoint(x: 30, y: 40), 15, bold: true, center: false)
        var info = "Масштаб 1:\(n) на аркуші A4. Розміри в метрах."
        if area > 0 { info += " Площа підлоги \(String(format: "%.1f", area).replacingOccurrences(of: ".", with: ",")) м²." }
        if height > 0 { info += " Висота \(Self.num(height)) м." }
        Self.text(c, info, CGPoint(x: 30, y: 25), 9, color: Self.soft, center: false)
        Self.text(c, "\(df.string(from: date)). Виміряно телефоном: перед ремонтом перевір рулеткою.", CGPoint(x: 30, y: 13), 9, color: Self.soft, center: false)
    }

    func pdf(date: Date = Date()) -> Data {
        let data = NSMutableData()
        var box = CGRect(origin: .zero, size: page)
        guard !walls.isEmpty, let consumer = CGDataConsumer(data: data), let c = CGContext(consumer: consumer, mediaBox: &box, nil) else { return Data() }
        c.beginPDFPage(nil); draw(c, page, date: date); c.endPDFPage(); c.closePDF()
        return data as Data
    }

    func image(scale s: CGFloat = 2, date: Date = Date()) -> CGImage? {
        guard !walls.isEmpty, let c = CGContext(data: nil, width: Int(page.width * s), height: Int(page.height * s), bitsPerComponent: 8, bytesPerRow: 0,
                                                space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
        c.scaleBy(x: s, y: s)
        draw(c, page, date: date)
        return c.makeImage()
    }
}
