import SwiftUI
import AVFoundation

final class PhotoScanModel: NSObject, ObservableObject, AVCapturePhotoCaptureDelegate {
    @Published var count = 0
    @Published var auto = false
    @Published var saving = false
    @Published var saved: String?
    @Published var error: String?

    let session = AVCaptureSession()
    private let output = AVCapturePhotoOutput()
    private let queue = DispatchQueue(label: "ua.skan3d.camera")
    private var folder: URL?
    private var written = 0
    private var timer: Timer?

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
            guard let camera = AVCaptureDevice.default(.builtInWideAngleCamera, for: .video, position: .back) else {
                throw CocoaError(.featureUnsupported)
            }
            let input = try AVCaptureDeviceInput(device: camera)
            session.beginConfiguration()
            session.sessionPreset = .photo
            if session.canAddInput(input) { session.addInput(input) }
            if session.canAddOutput(output) { session.addOutput(output) }
            session.commitConfiguration()
            session.startRunning()
        } catch {
            DispatchQueue.main.async { self.error = error.localizedDescription }
        }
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
    @StateObject private var model = PhotoScanModel()
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        ZStack {
            if let text = model.saved {
                ResultView(title: "Готово", message: text, ok: true) { dismiss() }
            } else if let text = model.error {
                ResultView(title: "Не вийшло", message: text, ok: false) { dismiss() }
            } else {
                CameraPreview(session: model.session).ignoresSafeArea()
                VStack(spacing: 14) {
                    HStack {
                        CloseButton { dismiss() }
                        Spacer()
                        HintLabel(text: "\(model.count) фото")
                    }
                    Spacer()
                    HintLabel(text: model.count < 40 ? "Обходь предмет, знімай з перекриттям. Треба 40–80 фото"
                                                     : "Фото достатньо. Можна зберігати")
                    HStack {
                        Button(model.auto ? "Стоп" : "Авто") { model.toggleAuto() }.buttonStyle(.bordered)
                        Button("Знімок") { model.shoot() }.buttonStyle(.bordered)
                        Button(model.saving ? "Пакую…" : "Зберегти") { model.save() }
                            .buttonStyle(.borderedProminent).disabled(model.count < 20)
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
