import SwiftUI

/// Переводить метри плану в точки екрана.
struct PlanFrame: Equatable {
    var mid = Spot.zero, scale = 1.0, size = CGSize.zero, move = CGSize.zero
    init(_ rooms: [Pack.Room], _ size: CGSize, zoom: Double = 1, move: CGSize = .zero, pad: Double = 18) {
        let p = rooms.flatMap { r in r.poly + r.walls.flatMap { [$0.a, $0.b] } }
        var lo = Spot(.infinity, .infinity), hi = Spot(-.infinity, -.infinity)
        for q in p { lo = Spot(min(lo.x, q.x), min(lo.y, q.y)); hi = Spot(max(hi.x, q.x), max(hi.y, q.y)) }
        if p.isEmpty { lo = .zero; hi = Spot(4, 3) }
        mid = (lo + hi) / 2
        scale = max(1, min((size.width - 2 * pad) / max(0.5, hi.x - lo.x), (size.height - 2 * pad) / max(0.5, hi.y - lo.y))) * zoom
        self.size = size
        self.move = move
    }
    func px(_ p: Spot) -> CGPoint { CGPoint(x: size.width / 2 + move.width + (p.x - mid.x) * scale, y: size.height / 2 + move.height + (p.y - mid.y) * scale) }
    func at(_ p: CGPoint) -> Spot { Spot((p.x - size.width / 2 - move.width) / scale + mid.x, (p.y - size.height / 2 - move.height) / scale + mid.y) }
}

/// План поверху: стіни, отвори, меблі або знімок моделі згори, точки й нотатки.
struct PlanDrawing {
    var pack: Pack, floor: Int
    var image: UIImage?
    var points: [Pack.Point] = [], selected: String?, done: Set<String> = []
    var notes: [Work.Note] = [], pin: Spot?, hot: String?, names = true
    /// Стіна, біля якої стоїть людина: лівий і правий кути підписано.
    var edge: Pack.Wall?
    var rooms: [Pack.Room] { pack.rooms.filter { $0.floor == floor } }
    static let band = 0.12

    static func badge(_ f: PlanFrame) -> Double { min(15, max(7, f.scale * 0.17)) }

    func draw(_ ctx: GraphicsContext, _ f: PlanFrame) {
        func path(_ p: [Spot], closed: Bool = true) -> Path { var o = Path(); guard let a = p.first else { return o }; o.move(to: f.px(a)); p.dropFirst().forEach { o.addLine(to: f.px($0)) }; if closed { o.closeSubpath() }; return o }
        let all = rooms, line = StrokeStyle(lineWidth: max(3, 2 * Self.band * f.scale), lineCap: .square, lineJoin: .miter)
        for r in all where !r.yard {
            if r.poly.count > 2 { ctx.stroke(path(r.poly), with: .color(Tone.wall), style: line) }
            else { for w in r.walls { ctx.stroke(path([w.a, w.b], closed: false), with: .color(Tone.wall), style: line) } }
        }
        var ground = Path()
        for r in all where r.poly.count > 2 { ground.addPath(path(r.poly)) }
        ctx.fill(ground, with: .color(Tone.floor))
        let place = pack.floors.first { $0.id == floor }?.at ?? []
        if let image, place.count == 4 {
            var c = ctx
            c.clip(to: ground)
            let a = f.px(Spot(place[0], place[1])), b = f.px(Spot(place[0] + place[2], place[1] + place[3]))
            c.draw(Image(uiImage: image), in: CGRect(x: a.x, y: a.y, width: b.x - a.x, height: b.y - a.y))
        } else {
            for r in all { for t in r.things where t.corners.count > 2 && t.low < 1.4 {
                ctx.fill(path(t.corners), with: .color(Tone.thing)); ctx.stroke(path(t.corners), with: .color(Tone.soft.opacity(0.4)), lineWidth: 0.7)
            } }
        }
        if let hot, let r = pack.room(hot), r.floor == floor { ctx.fill(path(r.poly), with: .color(Tone.amber.opacity(0.18))); ctx.stroke(path(r.poly), with: .color(Tone.amber), lineWidth: 2) }
        var swung: [Spot] = []
        for r in all { for w in r.walls { for h in w.holes {
            let a = w.point(h.x), b = w.point(h.x + h.w), out = w.inward * -Self.band
            let gap = path([a, b, b + out, a + out])
            if h.kind == "windows" {
                ctx.fill(gap, with: .color(Tone.glass)); ctx.stroke(path([a + out / 2, b + out / 2], closed: false), with: .color(Tone.card), lineWidth: 1)
            } else {
                ctx.fill(gap, with: .color(Tone.floor))
                // Двері спільної стіни записано в обох кімнатах, а стулка одна.
                let mid = (a + b) / 2, twin = swung.contains { abs($0.x - mid.x) + abs($0.y - mid.y) < 0.4 }
                if h.kind == "doors", image == nil, !twin {
                    swung.append(mid)
                    let c = f.px(a), u = w.along, start = Angle(radians: atan2(u.y, u.x))
                    var arc = Path()
                    arc.move(to: f.px(b))
                    arc.addArc(center: c, radius: h.w * f.scale, startAngle: start, endAngle: start + .degrees(90), clockwise: false)
                    arc.addLine(to: c)
                    ctx.stroke(arc, with: .color(Tone.soft.opacity(0.55)), lineWidth: 0.8)
                }
            }
        } } }
        if names, f.scale > 24 {
            for r in all where r.poly.count > 2 {
                let t = ctx.resolve(Text(r.name).font(.caption2.weight(.semibold)).foregroundColor(Tone.ink)), z = t.measure(in: CGSize(width: 300, height: 60))
                let xs = r.poly.map(\.x), wide = ((xs.max() ?? 0) - (xs.min() ?? 0)) * f.scale
                guard z.width < wide - 6 else { continue }
                let c = f.px(r.middle), box = CGRect(x: c.x - z.width / 2 - 5, y: c.y - z.height / 2 - 2, width: z.width + 10, height: z.height + 4)
                ctx.fill(Path(roundedRect: box, cornerRadius: 5), with: .color(Tone.card.opacity(0.82)))
                ctx.draw(t, at: c)
            }
        }
        if let edge {
            ctx.stroke(path([edge.a, edge.b], closed: false), with: .color(Tone.amber), style: StrokeStyle(lineWidth: max(5, Self.band * f.scale), lineCap: .round))
            for (i, q) in [edge.a, edge.b].enumerated() {
                let c = f.px(q), d = 10.0
                ctx.fill(Path(ellipseIn: CGRect(x: c.x - d - 1.5, y: c.y - d - 1.5, width: 2 * d + 3, height: 2 * d + 3)), with: .color(.white))
                ctx.fill(Path(ellipseIn: CGRect(x: c.x - d, y: c.y - d, width: 2 * d, height: 2 * d)), with: .color(Tone.rail))
                ctx.draw(Text("\(i + 1)").font(.system(size: 12, weight: .bold)).foregroundColor(.white), at: c)
            }
        }
        let r = Self.badge(f)
        for p in points.sorted(by: { ($0.id == selected ? 1 : 0) < ($1.id == selected ? 1 : 0) }) { Self.badge(ctx, p, at: f.px(seat(p, r / f.scale)), r: p.id == selected ? r * 1.25 : r, on: p.id == selected, done: done.contains(p.id)) }
        for n in notes where pack.room(n.room)?.floor == floor { Self.flag(ctx, f.px(Spot(n.x, n.y)), client: n.client) }
        if let pin { Self.flag(ctx, f.px(pin), client: true, big: true) }
    }
    /// Значок стоїть трохи всередині кімнати, щоб його не різала стіна.
    func seat(_ p: Pack.Point, _ off: Double) -> Spot { pack.wall(p.room, p.wall).map { p.at + $0.inward * off } ?? p.at }

    static func badge(_ ctx: GraphicsContext, _ p: Pack.Point, at c: CGPoint, r: Double, on: Bool, done: Bool) {
        let box = CGRect(x: c.x - r, y: c.y - r, width: 2 * r, height: 2 * r), square = p.kind == "low" || p.kind == "box" || p.kind == "panel"
        func shape(_ k: Double) -> Path { let b = box.insetBy(dx: -k, dy: -k); return square ? Path(roundedRect: b, cornerRadius: r * 0.45) : Path(ellipseIn: b) }
        if on { ctx.fill(shape(3.5), with: .color(Tone.amber)) }
        ctx.fill(shape(1.2), with: .color(.white))
        ctx.fill(shape(0), with: .color(Color(Tone.raw(p.color))))
        let white = GraphicsContext.Shading.color(.white)
        switch p.kind {
        case "sock":
            for s in [-1.0, 1] { let d = r * 0.3; ctx.fill(Path(ellipseIn: CGRect(x: c.x + s * r * 0.38 - d / 2, y: c.y - d / 2, width: d, height: d)), with: white) }
        case "sw":
            ctx.stroke(Path(roundedRect: CGRect(x: c.x - r * 0.42, y: c.y - r * 0.5, width: r * 0.84, height: r), cornerRadius: r * 0.12), with: white, lineWidth: max(1, r * 0.13))
            var l = Path(); l.move(to: CGPoint(x: c.x, y: c.y - r * 0.5)); l.addLine(to: CGPoint(x: c.x, y: c.y + r * 0.5)); ctx.stroke(l, with: white, lineWidth: max(1, r * 0.13))
        default:
            let name = ["light": "lightbulb.fill", "low": "network", "box": "square.grid.2x2.fill", "panel": "bolt.fill"][p.kind] ?? "circle.fill"
            var i = ctx.resolve(Image(systemName: name)); i.shading = white
            let k = r * 1.05 / max(i.size.width, i.size.height)
            ctx.draw(i, in: CGRect(x: c.x - i.size.width * k / 2, y: c.y - i.size.height * k / 2, width: i.size.width * k, height: i.size.height * k))
        }
        if done {
            let q = CGPoint(x: c.x + r * 0.8, y: c.y - r * 0.8), d = max(3.2, r * 0.42)
            ctx.fill(Path(ellipseIn: CGRect(x: q.x - d - 1, y: q.y - d - 1, width: 2 * d + 2, height: 2 * d + 2)), with: white)
            ctx.fill(Path(ellipseIn: CGRect(x: q.x - d, y: q.y - d, width: 2 * d, height: 2 * d)), with: .color(Ink.good))
        }
    }
    static func flag(_ ctx: GraphicsContext, _ c: CGPoint, client: Bool, big: Bool = false) {
        let r = big ? 17.0 : 12.0
        var p = Path()
        p.addArc(center: CGPoint(x: c.x, y: c.y - 1.45 * r), radius: r, startAngle: .degrees(145), endAngle: .degrees(35), clockwise: false)
        p.addLine(to: c)
        p.closeSubpath()
        ctx.fill(p, with: .color(client ? Tone.amber : Tone.petrol))
        ctx.stroke(p, with: .color(.white), lineWidth: 1.5)
        var i = ctx.resolve(Image(systemName: "text.alignleft")); i.shading = .color(client ? Tone.onAmber : .white)
        ctx.draw(i, in: CGRect(x: c.x - r * 0.45, y: c.y - 1.45 * r - r * 0.38, width: r * 0.9, height: r * 0.76))
    }
}

/// План, який можна збільшувати двома пальцями й тягнути. Подвійний дотик повертає весь план.
struct PlanCanvas: View {
    let drawing: PlanDrawing
    var tap: ((Spot, PlanFrame) -> Void)?
    var hold: ((Spot) -> Void)?
    var focus: Spot?
    var pad = 18.0
    @State private var zoom = 1.0
    @State private var move = CGSize.zero
    @State private var zoom0: Double?
    @State private var move0: CGSize?
    @State private var at0: Spot?

    var body: some View {
        GeometryReader { g in
            let f = PlanFrame(drawing.rooms, g.size, zoom: zoom, move: move, pad: pad)
            Canvas { ctx, _ in drawing.draw(ctx, f) }
                .contentShape(Rectangle())
                .gesture(pull(g.size).simultaneously(with: pinch(g.size)))
                .simultaneousGesture(SpatialTapGesture(count: 2).onEnded { _ in withAnimation(.snappy) { zoom = 1; move = .zero } })
                .simultaneousGesture(SpatialTapGesture().onEnded { tap?(f.at($0.location), f) })
                .simultaneousGesture(LongPressGesture(minimumDuration: 0.45).sequenced(before: DragGesture(minimumDistance: 0)).onEnded { v in
                    if case .second(true, let d?) = v, let hold { UIImpactFeedbackGenerator(style: .medium).impactOccurred(); hold(f.at(d.startLocation)) }
                })
                .onChange(of: focus) { _, now in if let now { show(now, g.size) } }
                .onAppear { if let focus { show(focus, g.size) } }
        }
        .clipped()
        .accessibilityLabel("План, точок \(drawing.points.count)")
    }
    private func show(_ p: Spot, _ size: CGSize) {
        let base = PlanFrame(drawing.rooms, size, pad: pad), z = max(zoom, 2.2)
        withAnimation(.snappy) { zoom = z; move = CGSize(width: -(p.x - base.mid.x) * base.scale * z, height: -(p.y - base.mid.y) * base.scale * z) }
    }
    private func pull(_ size: CGSize) -> some Gesture {
        DragGesture(minimumDistance: 8).onChanged { v in
            if move0 == nil { move0 = move }
            guard zoom0 == nil, let m = move0 else { return }
            move = CGSize(width: m.width + v.translation.width, height: m.height + v.translation.height)
        }.onEnded { _ in move0 = nil; settle(size) }
    }
    private func pinch(_ size: CGSize) -> some Gesture {
        MagnifyGesture().onChanged { v in
            if zoom0 == nil { zoom0 = zoom; at0 = PlanFrame(drawing.rooms, size, zoom: zoom, move: move, pad: pad).at(v.startLocation) }
            guard let z = zoom0, let p = at0 else { return }
            zoom = min(14, max(0.7, z * v.magnification))
            // Місце під пальцями лишається під пальцями.
            let q = PlanFrame(drawing.rooms, size, zoom: zoom, move: .zero, pad: pad).px(p)
            move = CGSize(width: v.startLocation.x - q.x, height: v.startLocation.y - q.y)
        }.onEnded { _ in zoom0 = nil; at0 = nil; move0 = nil; settle(size) }
    }
    private func settle(_ size: CGSize) {
        withAnimation(.snappy) {
            if zoom <= 1 { zoom = 1; move = .zero; return }
            let x = size.width * zoom / 2, y = size.height * zoom / 2
            move = CGSize(width: min(x, max(-x, move.width)), height: min(y, max(-y, move.height)))
        }
    }
}

/// Картинка плану з диска; читається раз.
@MainActor enum PlanImages {
    private static let cache = NSCache<NSString, UIImage>()
    static func of(_ s: Site, _ floor: Int) -> UIImage? {
        guard let f = s.pack.floors.first(where: { $0.id == floor }), !f.image.isEmpty else { return nil }
        let u = s.url(f.image), k = u.path as NSString
        if let i = cache.object(forKey: k) { return i }
        guard let i = UIImage(contentsOfFile: u.path) else { return nil }
        cache.setObject(i, forKey: k)
        return i
    }
}
