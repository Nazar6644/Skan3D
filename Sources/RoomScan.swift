import SwiftUI
import RoomPlan
import simd

final class RoomScanController: UIViewController, RoomCaptureViewDelegate {
    var onResult: ((Result<CapturedRoom, Error>) -> Void)?
    private var roomView: RoomCaptureView!

    override func viewDidLoad() {
        super.viewDidLoad()
        roomView = RoomCaptureView(frame: view.bounds)
        roomView.autoresizingMask = [.flexibleWidth, .flexibleHeight]
        roomView.delegate = self
        view.addSubview(roomView)
    }

    override func viewDidAppear(_ animated: Bool) {
        super.viewDidAppear(animated)
        roomView.captureSession.run(configuration: RoomCaptureSession.Configuration())
    }

    override func viewWillDisappear(_ animated: Bool) {
        super.viewWillDisappear(animated)
        roomView.captureSession.stop()
    }

    func finish() { roomView.captureSession.stop() }

    func captureView(shouldPresent roomDataForProcessing: CapturedRoomData, error: Error?) -> Bool { true }

    func captureView(didPresent processedResult: CapturedRoom, error: Error?) {
        if let error { onResult?(.failure(error)) } else { onResult?(.success(processedResult)) }
    }
}

@MainActor
final class RoomScanModel: ObservableObject {
    @Published var finishing = false
    @Published var room: CapturedRoom?
    @Published var error: String?
    @Published var saved: String?
    let controller = RoomScanController()

    init() {
        controller.onResult = { [weak self] result in
            DispatchQueue.main.async {
                guard let self, self.finishing else { return }
                switch result {
                case .success(let room): self.room = room
                case .failure(let e): self.error = e.localizedDescription
                }
            }
        }
    }

    func finish() {
        finishing = true
        controller.finish()
    }

    func save() {
        guard let room else { return }
        do {
            let folder = try ScanStore.newFolder("Приміщення")
            try room.export(to: folder.appendingPathComponent("room.usdz"), exportOptions: .parametric)
            let report = RoomReport.text(room)
            try report.write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
            saved = "Збережено модель USDZ і файл із розмірами."
        } catch {
            self.error = error.localizedDescription
        }
    }
}

enum RoomReport {
    private static func m(_ v: Float) -> String { String(format: "%.2f м", v) }

    /// Площа багатокутника в просторі; не залежить від орієнтації осей.
    static func area(_ s: CapturedRoom.Surface) -> Float {
        let c = s.polygonCorners
        guard c.count >= 3 else { return s.dimensions.x * s.dimensions.y }
        var sum = SIMD3<Float>(repeating: 0)
        for i in 1..<(c.count - 1) { sum += simd_cross(c[i] - c[0], c[i + 1] - c[0]) }
        return simd_length(sum) / 2
    }

    static func m2(_ v: Float) -> String { String(format: "%.2f", v) }
    static func sq(_ v: Float) -> String { String(format: "%.1f м²", v) }

    static func totals(_ room: CapturedRoom) -> String {
        let walls = room.walls.map(area).reduce(0, +)
        guard walls > 0 else { return "" }
        let holes = (room.doors + room.windows + room.openings).map(area).reduce(0, +)
        var out = "Усі стіни \(sq(walls)), без прорізів \(sq(max(0, walls - holes)))"
        let floor = room.floors.map(area).reduce(0, +)
        if floor > 0 { out += ". Підлога \(sq(floor))" }
        return out
    }

    static func text(_ room: CapturedRoom) -> String {
        var out = ["РОЗМІРИ ПРИМІЩЕННЯ", "Виміряно телефоном: перед ремонтом перевір рулеткою.", ""]
        let floor = room.floors.map(area).reduce(0, +)
        if floor > 0 { out.append("Площа підлоги: " + String(format: "%.1f м²", floor)) }
        if let h = room.walls.map(\.dimensions.y).max() { out.append("Висота: " + m(h)) }
        let sum = totals(room)
        if !sum.isEmpty { out.append(sum) }
        func add(_ title: String, _ list: [CapturedRoom.Surface]) {
            guard !list.isEmpty else { return }
            out += ["", title]
            for (i, s) in list.enumerated() {
                out.append("\(i + 1). ширина \(m(s.dimensions.x)), висота \(m(s.dimensions.y)), площа \(sq(area(s)))")
            }
        }
        add("Стіни", room.walls)
        add("Двері", room.doors)
        add("Вікна", room.windows)
        add("Прорізи", room.openings)
        if !room.objects.isEmpty {
            out += ["", "Меблі та техніка (ширина × висота × глибина)"]
            for o in room.objects {
                let d = o.dimensions
                out.append("\(name(o.category)): \(m(d.x)) × \(m(d.y)) × \(m(d.z))")
            }
        }
        return out.joined(separator: "\n") + "\n"
    }

    static func name(_ c: CapturedRoom.Object.Category) -> String {
        switch c {
        case .bed: return "Ліжко"
        case .sofa: return "Диван"
        case .chair: return "Стілець"
        case .table: return "Стіл"
        case .storage: return "Шафа"
        case .refrigerator: return "Холодильник"
        case .stove: return "Плита"
        case .oven: return "Духовка"
        case .sink: return "Мийка"
        case .toilet: return "Унітаз"
        case .bathtub: return "Ванна"
        case .television: return "Телевізор"
        case .washerDryer: return "Пральна машина"
        case .dishwasher: return "Посудомийка"
        case .fireplace: return "Камін"
        case .stairs: return "Сходи"
        default: return "Інше"
        }
    }
}

private struct RoomContainer: UIViewControllerRepresentable {
    let controller: RoomScanController
    func makeUIViewController(context: Context) -> RoomScanController { controller }
    func updateUIViewController(_ vc: RoomScanController, context: Context) {}
}

struct RoomScanView: View {
    @StateObject private var model = RoomScanModel()
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else {
                RoomContainer(controller: model.controller).ignoresSafeArea()
                VStack {
                    HStack { CloseButton { dismiss() }; Spacer() }
                    Spacer()
                    if model.room != nil {
                        Button("Зберегти") { model.save() }.buttonStyle(.borderedProminent)
                    } else if model.finishing {
                        ProgressView("Обробляю…").padding().background(.ultraThinMaterial, in: Capsule())
                    } else {
                        Button("Завершити") { model.finish() }.buttonStyle(.borderedProminent)
                    }
                }
                .controlSize(.large).padding()
            }
        }
        .onAppear { UIApplication.shared.isIdleTimerDisabled = true }
        .onDisappear { UIApplication.shared.isIdleTimerDisabled = false }
    }
}
