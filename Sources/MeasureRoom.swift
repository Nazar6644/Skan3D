import SwiftUI
import ARKit
import RoomPlan

@MainActor
final class MeasureRoomModel: NSObject, ObservableObject, RoomCaptureSessionDelegate {
    @Published var title = "Наведи камеру на стіну й повільно веди вбік"
    @Published var detail = ""
    @Published var totals = ""
    @Published var hint = ""
    @Published var toast: String?

    let camera = MeasureCameraView(frame: .zero)
    private var capture: RoomCaptureSession?
    private var room: CapturedRoom?
    private var lastPanel = Date.distantPast

    func start() {
        let s = RoomCaptureSession(arSession: camera.ar.session)
        s.delegate = self
        s.run(configuration: RoomCaptureSession.Configuration())
        capture = s
        camera.onFrame = { [weak self] f in self?.update(f) }
        camera.startUpdates()
    }

    func stop() {
        camera.stopUpdates()
        capture?.stop()
        capture = nil
    }

    nonisolated func captureSession(_ session: RoomCaptureSession, didUpdate room: CapturedRoom) {
        DispatchQueue.main.async { self.room = room }
    }

    nonisolated func captureSession(_ session: RoomCaptureSession, didProvide instruction: RoomCaptureSession.Instruction) {
        let text: String
        switch instruction {
        case .moveCloseToWall: text = "Підійди ближче до стіни"
        case .moveAwayFromWall: text = "Відійди від стіни"
        case .slowDown: text = "Рухайся повільніше"
        case .turnOnLight: text = "Замало світла"
        case .lowTexture: text = "Наведи на місце з меблями чи дверима"
        default: text = ""
        }
        DispatchQueue.main.async { self.hint = text }
    }

    private struct Item { var shape: OverlayShape; var title: String; var detail: String }

    private func corners(_ s: CapturedRoom.Surface) -> [SIMD3<Float>] {
        let x = s.dimensions.x / 2, y = s.dimensions.y / 2
        return [(-x, -y), (x, -y), (x, y), (-x, y)].map { p in
            let w = s.transform * SIMD4<Float>(p.0, p.1, 0, 1)
            return SIMD3<Float>(w.x, w.y, w.z)
        }
    }

    private func items(_ room: CapturedRoom) -> [Item] {
        var out: [Item] = []
        let holes = room.doors + room.windows + room.openings
        func add(_ name: String, _ list: [CapturedRoom.Surface], _ color: UIColor) {
            for s in list {
                let size = "\(RoomReport.m2(s.dimensions.x)) × \(RoomReport.m2(s.dimensions.y)) м"
                let area = RoomReport.area(s)
                var detail = "Площа \(RoomReport.sq(area))"
                if name == "Стіна" {
                    let cut = holes.filter { $0.parentIdentifier == s.identifier }.map(RoomReport.area).reduce(0, +)
                    if cut > 0 { detail += ", без прорізів \(RoomReport.sq(max(0, area - cut)))" }
                }
                out.append(Item(shape: .loop(corners(s), size, color), title: "\(name): \(size)", detail: detail))
            }
        }
        add("Стіна", room.walls, .systemTeal)
        add("Двері", room.doors, .systemOrange)
        add("Вікно", room.windows, .systemYellow)
        add("Проріз", room.openings, .systemPink)
        for o in room.objects {
            let d = o.dimensions / 2
            let p = [(-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1), (-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)].map { k -> SIMD3<Float> in
                let w = o.transform * SIMD4<Float>(Float(k.0) * d.x, Float(k.1) * d.y, Float(k.2) * d.z, 1)
                return SIMD3<Float>(w.x, w.y, w.z)
            }
            let name = RoomReport.name(o.category)
            let size = "\(RoomReport.m2(o.dimensions.x)) × \(RoomReport.m2(o.dimensions.y)) × \(RoomReport.m2(o.dimensions.z)) м"
            out.append(Item(shape: OverlayShape(points: p, edges: [(0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 7), (7, 4), (0, 4), (1, 5), (2, 6), (3, 7)],
                                                label: name, color: .systemGreen),
                            title: "\(name): \(size)", detail: "Ширина × висота × глибина"))
        }
        return out
    }

    private func update(_ frame: ARFrame) {
        guard let room else { return }
        var list = items(room)
        // Активне те, що під прицілом у центрі; якщо їх кілька, найменше на екрані (вікно, а не стіна).
        let size = camera.bounds.size, center = CGPoint(x: size.width / 2, y: size.height / 2)
        var pick: (Int, CGFloat)?
        for (i, item) in list.enumerated() {
            let p = item.shape.points.compactMap { OverlayView.project($0, frame.camera, size) }
            guard p.count == item.shape.points.count, let f = p.first else { continue }
            let inside: Bool, area: CGFloat
            if p.count == 4 {
                let path = UIBezierPath()
                path.move(to: f)
                p.dropFirst().forEach { path.addLine(to: $0) }
                path.close()
                inside = path.contains(center)
                area = abs(p.indices.map { p[$0].x * p[($0 + 1) % 4].y - p[($0 + 1) % 4].x * p[$0].y }.reduce(0, +)) / 2
            } else {
                let xs = p.map(\.x), ys = p.map(\.y)
                let box = CGRect(x: xs.min()!, y: ys.min()!, width: xs.max()! - xs.min()!, height: ys.max()! - ys.min()!)
                inside = box.contains(center)
                area = box.width * box.height
            }
            if inside, area < (pick?.1 ?? .infinity) { pick = (i, area) }
        }
        if let i = pick?.0 { list[i].shape.active = true }
        camera.overlay.show(list.map(\.shape), frame.camera)

        guard Date().timeIntervalSince(lastPanel) > 0.25 else { return }
        lastPanel = Date()
        if let i = pick?.0 {
            title = list[i].title
            detail = list[i].detail
        }
        totals = RoomReport.totals(room)
    }

    func save() {
        guard let room, !room.walls.isEmpty else { toast = "Ще немає вимірів"; return }
        do {
            let folder = try ScanStore.newFolder("Виміри кімнати")
            try RoomReport.text(room).write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
            let plan = RoomReport.plan(room)
            try plan.pdf().write(to: folder.appendingPathComponent("plan.pdf"))
            try plan.dxf().write(to: folder.appendingPathComponent("plan.dxf"), atomically: true, encoding: .utf8)
            try camera.snapshot().pngData()?.write(to: folder.appendingPathComponent("foto.png"))
            try RoomFile(room).write(to: folder, photos: [])
            toast = "Збережено в «Мої скани»"
        } catch { toast = error.localizedDescription }
    }
}

struct MeasureCamera: UIViewRepresentable {
    let view: MeasureCameraView
    func makeUIView(context: Context) -> MeasureCameraView { view }
    func updateUIView(_ uiView: MeasureCameraView, context: Context) {}
}

/// Спільний екран для обох режимів вимірювання.
struct MeasureScreen: View {
    let camera: MeasureCameraView
    let title: String
    let detail: String
    let footnote: String
    let hint: String
    @Binding var toast: String?
    let save: () -> Void
    @Environment(\.dismiss) private var dismiss
    @State private var torch = false

    var body: some View {
        ZStack {
            MeasureCamera(view: camera).ignoresSafeArea()
            Image(systemName: "plus").font(.title.weight(.light)).foregroundStyle(.white).shadow(radius: 2)
                .ignoresSafeArea().accessibilityHidden(true)
            VStack(spacing: 12) {
                HStack {
                    CloseButton { dismiss() }
                    TorchButton(on: torch) { torch.toggle(); Torch.set(torch) }
                    Spacer()
                }
                if !hint.isEmpty { HintLabel(text: hint) }
                Spacer()
                VStack(alignment: .leading, spacing: 6) {
                    Text(title).font(.number(26)).minimumScaleFactor(0.7)
                    if !detail.isEmpty { Text(detail).monospacedDigit() }
                    if !footnote.isEmpty { Text(footnote).font(.subheadline).foregroundStyle(.secondary) }
                    Button(action: save) { Text(toast ?? "Зберегти виміри").frame(maxWidth: .infinity) }.buttonStyle(TapeButton())
                }
                .frame(maxWidth: .infinity, alignment: .leading).padding()
                .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 18))
            }
            .padding()
        }
        .onAppear { Awake.set("scan", true) }
        .onDisappear { Awake.set("scan", false) }
        .task(id: toast) {
            guard toast != nil else { return }
            try? await Task.sleep(nanoseconds: 2_000_000_000)
            if !Task.isCancelled { toast = nil }
        }
    }
}

struct MeasureRoomView: View {
    @StateObject private var model = MeasureRoomModel()
    var body: some View {
        MeasureScreen(camera: model.camera, title: model.title, detail: model.detail,
                      footnote: model.totals, hint: model.hint, toast: $model.toast, save: model.save)
            .onAppear { model.start() }
            .onDisappear { model.stop() }
    }
}
