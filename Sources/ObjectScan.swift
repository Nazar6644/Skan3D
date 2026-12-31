import SwiftUI
import RealityKit

@MainActor
final class ObjectScanModel: ObservableObject {
    enum Stage: Equatable {
        case preparing, ready, detecting, capturing, finishing
        case building(Double)
        case done(String)
        case failed(String)
    }

    @Published var stage: Stage = .preparing
    @Published var session: ObjectCaptureSession?
    @Published var hint = ""
    @Published var shots = 0
    @Published var passDone = false

    private var images: URL?
    private var tasks: [Task<Void, Never>] = []
    private var builder: PhotogrammetrySession?

    func start() {
        guard session == nil, stage == .preparing else { return }
        do {
            let dir = try ScanStore.tempFolder("images")
            images = dir
            let s = ObjectCaptureSession()
            session = s
            observe(s)
            s.start(imagesDirectory: dir, configuration: ObjectCaptureSession.Configuration())
        } catch {
            stage = .failed(error.localizedDescription)
        }
    }

    private func observe(_ s: ObjectCaptureSession) {
        tasks.append(Task { [weak self] in
            for await state in s.stateUpdates {
                guard let self else { return }
                switch state {
                case .ready: self.stage = .ready
                case .detecting: self.stage = .detecting
                case .capturing: self.stage = .capturing
                case .finishing: self.stage = .finishing
                case .completed:
                    self.beginBuild()
                    return
                case .failed(let error):
                    self.session = nil
                    self.stage = .failed("Сканування зупинилось: \(error.localizedDescription) Спробуй режим «Вільний скан».")
                    return
                default: break
                }
            }
        })
        tasks.append(Task { [weak self] in
            for await f in s.feedbackUpdates {
                guard let self else { return }
                if f.contains(.environmentTooDark) || f.contains(.environmentLowLight) { self.hint = "Замало світла. Увімкни ліхтарик угорі" }
                else if f.contains(.movingTooFast) { self.hint = "Рухайся повільніше" }
                else if f.contains(.objectTooClose) { self.hint = "Відійди трохи далі" }
                else if f.contains(.objectTooFar) { self.hint = "Підійди ближче" }
                else if f.contains(.outOfFieldOfView) { self.hint = "Тримай предмет у центрі" }
                else { self.hint = "" }
            }
        })
        tasks.append(Task { [weak self] in
            while !Task.isCancelled {
                try? await Task.sleep(nanoseconds: 400_000_000)
                guard let self, let s = self.session else { return }
                self.shots = s.numberOfShotsTaken
                self.passDone = s.userCompletedScanPass
            }
        })
    }

    func detect() {
        guard let session else { return }
        if !session.startDetecting() { hint = "Наведи центр екрана на предмет" }
    }

    func cancel() {
        builder?.cancel()
        session?.cancel()
        session = nil
        tasks.forEach { $0.cancel() }
        tasks = []
        if let images { try? FileManager.default.removeItem(at: images) }
    }

    /// Спершу звільняємо камеру та її пам'ять, потім рахуємо модель.
    private func beginBuild() {
        stage = .building(0)
        session = nil
        tasks.forEach { $0.cancel() }
        tasks = [Task { [weak self] in await self?.build() }]
    }

    private func build() async {
        guard let images else { return }
        var created: URL?
        do {
            let folder = try ScanStore.newFolder("Предмет")
            created = folder
            let usdz = folder.appendingPathComponent("model.usdz")
            let p = try PhotogrammetrySession(input: images, configuration: PhotogrammetrySession.Configuration())
            builder = p
            var failure: Error?
            try p.process(requests: [.modelFile(url: usdz, detail: .reduced)])
            for try await output in p.outputs {
                switch output {
                case .requestProgress(_, let fraction): stage = .building(fraction)
                case .requestError(_, let error): failure = error
                case .processingCancelled:
                    try? FileManager.default.removeItem(at: folder)
                    return
                default: break
                }
                if case .processingComplete = output { break }
            }
            builder = nil
            if let failure { throw failure }
            var note = "Файл USDZ з кольором збережено."
            do {
                try await Converter.usdzToSTL(usdz, folder.appendingPathComponent("model.stl"))
                note = "Збережено USDZ з кольором і STL у міліметрах для друку."
            } catch {
                note += " STL створити не вдалося: \(error.localizedDescription)"
            }
            try? FileManager.default.removeItem(at: images)
            stage = .done(note)
        } catch {
            builder = nil
            if let created { try? FileManager.default.removeItem(at: created) }
            stage = .failed("Модель не склалася: \(error.localizedDescription) Спробуй більше знімків і рівне світло.")
        }
    }
}

struct ObjectScanView: View {
    @StateObject private var model = ObjectScanModel()
    @Environment(\.dismiss) private var dismiss
    @State private var torch = false

    var body: some View {
        ZStack {
            switch model.stage {
            case .building(let f):
                VStack(spacing: 20) {
                    ProgressView(value: f) { Text("Складаю модель: \(Int(f * 100))%") }
                    Text("Не закривай додаток і не блокуй екран.").foregroundStyle(.secondary)
                    Button("Скасувати", role: .destructive, action: close)
                }.padding(30)
            case .done(let text):
                ResultView(title: "Готово", message: text, ok: true, close: close)
            case .failed(let text):
                ResultView(title: "Не вийшло", message: text, ok: false, close: close)
            default:
                camera
            }
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            model.start()
        }
        .onDisappear { UIApplication.shared.isIdleTimerDisabled = false }
    }

    private func close() {
        model.cancel()
        dismiss()
    }

    private var camera: some View {
        ZStack {
            if let s = model.session { ObjectCaptureView(session: s).ignoresSafeArea() }
            VStack(spacing: 14) {
                HStack {
                    CloseButton(action: close)
                    TorchButton(on: torch) { torch.toggle(); Torch.set(torch) }
                    Spacer()
                    if model.shots > 0 { HintLabel(text: "\(model.shots) фото") }
                }
                Spacer()
                HintLabel(text: model.hint.isEmpty ? defaultHint : model.hint)
                controls
            }
            .padding()
        }
    }

    private var defaultHint: String {
        switch model.stage {
        case .ready: return "Наведи камеру на предмет"
        case .detecting: return "Підтягни рамку під розмір предмета"
        case .capturing:
            return model.passDone ? "Коло пройдено. Зніми ще з іншої висоти або завершуй"
                                  : "Повільно обходь предмет по колу"
        case .finishing: return "Зберігаю знімки…"
        default: return "Готую камеру…"
        }
    }

    @ViewBuilder private var controls: some View {
        switch model.stage {
        case .ready:
            Button("Далі") { model.detect() }.buttonStyle(.borderedProminent).controlSize(.large)
        case .detecting:
            HStack {
                Button("Заново") { model.session?.resetDetection() }.buttonStyle(.bordered)
                Button("Почати знімати") { model.session?.startCapturing() }.buttonStyle(.borderedProminent)
            }.controlSize(.large)
        case .capturing:
            VStack(spacing: 10) {
                if model.passDone {
                    HStack {
                        Button("Ще коло") { model.session?.beginNewScanPass() }
                        Button("Перевернув предмет") { model.session?.beginNewScanPassAfterFlip() }
                    }.buttonStyle(.bordered)
                }
                Button("Завершити") { model.session?.finish() }
                    .buttonStyle(.borderedProminent).disabled(model.shots < 20)
            }.controlSize(.large)
        default:
            EmptyView()
        }
    }
}
