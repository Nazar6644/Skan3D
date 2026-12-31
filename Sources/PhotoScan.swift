import SwiftUI
import AVFoundation
import RealityKit

final class PhotoScanModel: NSObject, ObservableObject, AVCapturePhotoCaptureDelegate {
    @Published var count = 0
    @Published var auto = false
    @Published var saving = false
    @Published var saved: String?
    @Published var error: String?
    @Published var torch = false
    @Published var macro = false
    @Published var progress: Double?
    @Published var askSize = false

    let session = AVCaptureSession()
    private let output = AVCapturePhotoOutput()
    private let queue = DispatchQueue(label: "ua.skan3d.camera")
    private var camera: AVCaptureDevice?
    private var builder: PhotogrammetrySession?
    private var result: URL?
    private let small: Bool
    private var folder: URL?
    private var written = 0
    private var timer: Timer?

    init(small: Bool) {
        self.small = small
        super.init()
    }

    func start() {
        AVCaptureDevice.requestAccess(for: .video) { ok in
            guard ok else {
                DispatchQueue.main.async { self.error = "Дозволь камеру: Параметри → Скан 3D → Камера." }
                return
            }
            self.queue.async { self.configure() }
        }
    }

    private func configure() {
        do {
            folder = try ScanStore.tempFolder("photos")
            session.beginConfiguration()
            session.sessionPreset = .photo
            if session.canAddOutput(output) { session.addOutput(output) }
            session.commitConfiguration()
            try useCamera(macro: false)
            session.startRunning()
        } catch {
            DispatchQueue.main.async { self.error = error.localizedDescription }
        }
    }

    /// Макро знімає надширокою камерою: вона фокусується з кількох сантиметрів.
    private func useCamera(macro: Bool) throws {
        let type: AVCaptureDevice.DeviceType = macro ? .builtInUltraWideCamera : .builtInWideAngleCamera
        guard let device = AVCaptureDevice.default(type, for: .video, position: .back) else {
            throw CocoaError(.featureUnsupported)
        }
        let input = try AVCaptureDeviceInput(device: device)
        session.beginConfiguration()
        session.inputs.forEach { session.removeInput($0) }
        if session.canAddInput(input) { session.addInput(input) }
        session.commitConfiguration()
        camera = device
        if small {
            try device.lockForConfiguration()
            device.videoZoomFactor = min(2, device.activeFormat.videoMaxZoomFactor)
            if device.isFocusModeSupported(.continuousAutoFocus) { device.focusMode = .continuousAutoFocus }
            device.unlockForConfiguration()
        }
    }

    func toggleMacro() {
        macro.toggle()
        torch = false
        let on = macro
        queue.async {
            do { try self.useCamera(macro: on) } catch {
                DispatchQueue.main.async { self.macro = false }
            }
        }
    }

    func toggleTorch() {
        torch.toggle()
        let on = torch
        queue.async { Torch.set(on, self.camera) }
    }

    /// Складає модель на телефоні. Якщо не вийде, фото лишаються у ZIP.
    @MainActor func build() async {
        if auto { toggleAuto() }
        guard let photos = folder else { return }
        progress = 0
        queue.async { self.session.stopRunning() }
        var created: URL?
        do {
            let out = try ScanStore.newFolder("Дрібний предмет")
            created = out
            let usdz = out.appendingPathComponent("model.usdz")
            var config = PhotogrammetrySession.Configuration()
            config.featureSensitivity = .high
            config.sampleOrdering = .sequential
            // Відкидає тло, тому предмет можна крутити перед нерухомим телефоном.
            config.isObjectMaskingEnabled = true
            let p = try PhotogrammetrySession(input: photos, configuration: config)
            builder = p
            var failure: Error?
            try p.process(requests: [.modelFile(url: usdz, detail: .reduced)])
            for try await event in p.outputs {
                switch event {
                case .requestProgress(_, let f): progress = f
                case .requestError(_, let e): failure = e
                case .processingCancelled:
                    try? FileManager.default.removeItem(at: out)
                    return
                default: break
                }
                if case .processingComplete = event { break }
            }
            builder = nil
            if let failure { throw failure }
            result = usdz
            progress = nil
            askSize = true
        } catch {
            builder = nil
            progress = nil
            var note = "Модель не склалася. Спробуй більше знімків, матовий предмет і рівне світло."
            if let created {
                do {
                    try ScanStore.zip(photos, to: created.appendingPathComponent("photos.zip"))
                    note += " Фото збережено у «Мої скани»."
                } catch { try? FileManager.default.removeItem(at: created) }
            }
            self.error = note
        }
    }

    @MainActor func finish(sizeMM: Float) async {
        guard let usdz = result else { return }
        let stl = usdz.deletingLastPathComponent().appendingPathComponent("model.stl")
        do {
            try await Converter.usdzToSTL(usdz, stl, largestSideMM: sizeMM)
            saved = "Збережено USDZ з кольором і STL у міліметрах для друку."
        } catch {
            saved = "Збережено USDZ. STL створити не вдалося: \(error.localizedDescription)"
        }
        askSize = false
    }

    func shoot() {
        queue.async {
            guard self.session.isRunning else { return }
            // JPEG, а не HEIC: його читають усі програми фотограмметрії на Windows.
            let settings = AVCapturePhotoSettings(format: [AVVideoCodecKey: AVVideoCodecType.jpeg])
            self.output.capturePhoto(with: settings, delegate: self)
        }
    }

    func toggleAuto() {
        auto.toggle()
        timer?.invalidate()
        timer = nil
        if auto {
            timer = Timer.scheduledTimer(withTimeInterval: 1.5, repeats: true) { [weak self] _ in self?.shoot() }
        }
    }

    func photoOutput(_ output: AVCapturePhotoOutput, didFinishProcessingPhoto photo: AVCapturePhoto, error: Error?) {
        guard error == nil, let data = photo.fileDataRepresentation() else { return }
        queue.async {
            guard let folder = self.folder else { return }
            let url = folder.appendingPathComponent(String(format: "IMG_%04d.jpg", self.written + 1))
            do {
                try data.write(to: url)
                self.written += 1
                let n = self.written
                DispatchQueue.main.async { self.count = n }
            } catch {
                DispatchQueue.main.async { self.error = error.localizedDescription }
            }
        }
    }

    func stop() {
        builder?.cancel()
        timer?.invalidate()
        timer = nil
        queue.async {
            if self.session.isRunning { self.session.stopRunning() }
            if let f = self.folder { try? FileManager.default.removeItem(at: f) }
            self.folder = nil
        }
    }

    func save() {
        if auto { toggleAuto() }
        saving = true
        queue.async {
            guard let photos = self.folder else { return }
            self.session.stopRunning()
            do {
                let folder = try ScanStore.newFolder("Фото")
                try ScanStore.zip(photos, to: folder.appendingPathComponent("photos.zip"))
                DispatchQueue.main.async { self.saved = "Збережено ZIP. Передай його на комп'ютер і відкрий фото в Meshroom." }
            } catch {
                DispatchQueue.main.async { self.error = error.localizedDescription }
            }
        }
    }
}

private struct CameraPreview: UIViewRepresentable {
    final class PreviewView: UIView {
        override class var layerClass: AnyClass { AVCaptureVideoPreviewLayer.self }
    }
    let session: AVCaptureSession
    func makeUIView(context: Context) -> PreviewView {
        let v = PreviewView()
        if let layer = v.layer as? AVCaptureVideoPreviewLayer {
            layer.session = session
            layer.videoGravity = .resizeAspectFill
        }
        return v
    }
    func updateUIView(_ uiView: PreviewView, context: Context) {}
}

struct PhotoScanView: View {
    let small: Bool
    @StateObject private var model: PhotoScanModel
    @Environment(\.dismiss) private var dismiss
    @State private var size = ""

    init(small: Bool) {
        self.small = small
        _model = StateObject(wrappedValue: PhotoScanModel(small: small))
    }

    private var sizeMM: Float? {
        Float(size.replacingOccurrences(of: ",", with: ".")).flatMap { $0 > 0 ? $0 : nil }
    }

    private var hint: String {
        if model.count >= 40 { return small ? "Фото достатньо. Можна складати модель" : "Фото достатньо. Можна зберігати" }
        return small ? "Знімай з усіх боків і зверху, щоразу трохи повертаючи. Треба 40–80 фото"
                     : "Обходь предмет, знімай з перекриттям. Треба 40–80 фото"
    }

    private var sizeForm: some View {
        VStack(spacing: 18) {
            Text("Модель готова").font(.title2.bold())
            Text("Виміряй найбільшу сторону предмета лінійкою, щоб STL мав правильний розмір.")
                .multilineTextAlignment(.center).foregroundStyle(.secondary)
            TextField("Розмір у міліметрах", text: $size)
                .keyboardType(.decimalPad).textFieldStyle(.roundedBorder).font(.title3)
            Button("Зберегти") { if let mm = sizeMM { Task { await model.finish(sizeMM: mm) } } }
                .buttonStyle(.borderedProminent).controlSize(.large).disabled(sizeMM == nil)
            Button("Без STL, лише USDZ") { dismiss() }
        }.padding(30)
    }

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else if model.askSize {
                sizeForm
            } else if let f = model.progress {
                VStack(spacing: 20) {
                    ProgressView(value: f) { Text("Складаю модель: \(Int(f * 100))%") }
                    Text("Не закривай додаток і не блокуй екран.").foregroundStyle(.secondary)
                    Button("Скасувати", role: .destructive) { dismiss() }
                }.padding(30)
            } else {
                CameraPreview(session: model.session).ignoresSafeArea()
                VStack(spacing: 14) {
                    HStack {
                        CloseButton { dismiss() }
                        TorchButton(on: model.torch) { model.toggleTorch() }
                        if small {
                            Button(model.macro ? "Макро увімк." : "Макро") { model.toggleMacro() }
                                .buttonStyle(.bordered).background(.ultraThinMaterial, in: Capsule())
                                .disabled(model.count > 0)
                        }
                        Spacer()
                        HintLabel(text: "\(model.count) фото")
                    }
                    Spacer()
                    HintLabel(text: hint)
                    HStack {
                        Button(model.auto ? "Стоп" : "Авто") { model.toggleAuto() }.buttonStyle(.bordered)
                        Button("Знімок") { model.shoot() }.buttonStyle(.bordered)
                        if small {
                            Button("Скласти") { Task { await model.build() } }
                                .buttonStyle(.borderedProminent).disabled(model.count < 20)
                        } else {
                            Button(model.saving ? "Пакую…" : "Зберегти") { model.save() }
                                .buttonStyle(.borderedProminent).disabled(model.count < 20)
                        }
                    }
                    .controlSize(.large).disabled(model.saving)
                }
                .padding()
            }
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            model.start()
        }
        .onDisappear {
            UIApplication.shared.isIdleTimerDisabled = false
            model.stop()
        }
    }
}
