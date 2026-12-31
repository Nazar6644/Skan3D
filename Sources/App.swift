import SwiftUI
import RealityKit
import RoomPlan
import ARKit
import AVFoundation

@main
struct Skan3DApp: App {
    @Environment(\.scenePhase) private var phase

    var body: some SwiftUI.Scene {
        WindowGroup { HomeView().tint(.teal) }
            .onChange(of: phase) { _, now in
                // iOS зупиняє мережу у фоні, тому після повернення вмикаємо зв'язок знову.
                if now == .background { WebServer.shared.stop() }
                if now == .active, WebServer.shared.paired { WebServer.shared.start() }
            }
    }
}

enum ScanMode: String, Identifiable, CaseIterable {
    case measureRoom, measureObject, object, small, room, mesh, laptop, photos
    static let measuring: [ScanMode] = [.measureRoom, .measureObject]
    static let scanning: [ScanMode] = [.object, .small, .room, .mesh, .laptop, .photos]
    var id: String { rawValue }

    var title: String {
        switch self {
        case .measureRoom: return "Виміряти кімнату"
        case .measureObject: return "Виміряти предмет"
        case .object: return "Предмет"
        case .small: return "Дрібний предмет"
        case .room: return "Приміщення"
        case .mesh: return "Вільний скан"
        case .laptop: return "Скан для ноутбука"
        case .photos: return "Фото для комп'ютера"
        }
    }
    var detail: String {
        switch self {
        case .measureRoom: return "Розміри й площа стін, вікон, дверей і меблів просто на екрані."
        case .measureObject: return "Довжина, ширина й висота дрібної речі в міліметрах."
        case .object: return "Від розміру кухля й більше. Обходиш навколо, модель у кольорі."
        case .small: return "Кілька сантиметрів. Знімаєш зблизька, предмет можна крутити."
        case .room: return "Стіни, двері, вікна й речі з їхньою формою. ШІ сам підписує предмети."
        case .mesh: return "Швидка груба форма великих об'єктів: авто, меблі, двір."
        case .laptop: return "Телефон лише записує, а детальну кольорову модель складає ноутбук."
        case .photos: return "Серія фото, з якої модель рахує комп'ютер. Для будь-якого iPhone."
        }
    }
    var icon: String {
        switch self {
        case .measureRoom: return "ruler"
        case .measureObject: return "ruler.fill"
        case .object: return "cube"
        case .small: return "camera.macro"
        case .room: return "house"
        case .mesh: return "viewfinder"
        case .laptop: return "laptopcomputer"
        case .photos: return "camera"
        }
    }
    @MainActor var isAvailable: Bool {
        switch self {
        case .object: return ObjectCaptureSession.isSupported && PhotogrammetrySession.isSupported
        case .measureRoom: return RoomCaptureSession.isSupported
        case .measureObject: return ARWorldTrackingConfiguration.supportsFrameSemantics(.sceneDepth)
        case .small: return PhotogrammetrySession.isSupported
        case .room: return RoomCaptureSession.isSupported
        case .laptop: return ARWorldTrackingConfiguration.supportsFrameSemantics(.sceneDepth)
        case .mesh: return ARWorldTrackingConfiguration.supportsSceneReconstruction(.mesh)
        case .photos: return true
        }
    }
}

struct HomeView: View {
    @State private var mode: ScanMode?
    @State private var scans: [Scan] = []
    @State private var transferring = false

    var body: some View {
        NavigationStack {
            List {
                Section("Вимірювання") {
                    ForEach(ScanMode.measuring) { m in
                        Button { mode = m } label: { row(m) }
                            .disabled(!m.isAvailable)
                    }
                }
                Section("Новий скан") {
                    ForEach(ScanMode.scanning) { m in
                        Button { mode = m } label: { row(m) }
                            .disabled(!m.isAvailable)
                    }
                }
                Section("Мої скани") {
                    if scans.isEmpty {
                        Text("Тут з'являться готові скани.").foregroundStyle(.secondary)
                    }
                    ForEach(scans) { scan in
                        NavigationLink {
                            ScanDetailView(scan: scan)
                        } label: {
                            VStack(alignment: .leading) {
                                Text(scan.name)
                                Text(scan.date, format: .dateTime.day().month().hour().minute())
                                    .font(.caption).foregroundStyle(.secondary)
                            }
                        }
                    }
                    .onDelete { offsets in
                        offsets.forEach { try? FileManager.default.removeItem(at: scans[$0].folder) }
                        reload()
                    }
                }
            }
            .navigationTitle("Скан 3D")
            .onAppear(perform: reload)
            .onReceive(NotificationCenter.default.publisher(for: .scansChanged)) { _ in reload() }
            .toolbar {
                Button { transferring = true } label: { Label("На комп'ютер", systemImage: "laptopcomputer.and.arrow.down") }
            }
            .sheet(isPresented: $transferring) { TransferView() }
        }
        .fullScreenCover(item: $mode, onDismiss: reload) { m in
            switch m {
            case .measureRoom: MeasureRoomView()
            case .measureObject: MeasureObjectView()
            case .object: ObjectScanView()
            case .room: RoomScanView()
            case .mesh: MeshScanView()
            case .laptop: LaptopScanView()
            case .small: PhotoScanView(small: true)
            case .photos: PhotoScanView(small: false)
            }
        }
    }

    private func reload() { scans = ScanStore.all() }

    private func row(_ m: ScanMode) -> some View {
        HStack(spacing: 14) {
            Image(systemName: m.icon).font(.title2).frame(width: 36)
            VStack(alignment: .leading, spacing: 2) {
                Text(m.title).font(.headline)
                Text(m.isAvailable ? m.detail : "Цей iPhone не підтримує: потрібна Pro-модель з LiDAR.")
                    .font(.subheadline).foregroundStyle(.secondary)
            }
        }
        .padding(.vertical, 4)
    }
}

/// Підсвітка для сканування в темряві.
enum Torch {
    static func set(_ on: Bool, _ device: AVCaptureDevice? = AVCaptureDevice.default(.builtInWideAngleCamera, for: .video, position: .back)) {
        guard let device, device.hasTorch, (try? device.lockForConfiguration()) != nil else { return }
        if on { try? device.setTorchModeOn(level: 0.5) } else { device.torchMode = .off }
        device.unlockForConfiguration()
    }
}

struct TorchButton: View {
    let on: Bool
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            Image(systemName: on ? "flashlight.on.fill" : "flashlight.off.fill").font(.headline)
                .frame(width: 44, height: 44)
                .background(.ultraThinMaterial, in: Circle())
        }
        .accessibilityLabel(on ? "Вимкнути ліхтарик" : "Увімкнути ліхтарик")
    }
}

/// Спільна кругла кнопка закриття для екранів сканування.
struct CloseButton: View {
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            Image(systemName: "xmark").font(.headline)
                .frame(width: 44, height: 44)
                .background(.ultraThinMaterial, in: Circle())
        }
        .accessibilityLabel("Закрити")
    }
}

struct HintLabel: View {
    let text: String
    var body: some View {
        Text(text).font(.headline).multilineTextAlignment(.center)
            .padding(.horizontal, 16).padding(.vertical, 10)
            .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 14))
    }
}

/// Екран «готово / помилка» після сканування.
struct ResultView: View {
    let title: String
    let message: String
    let ok: Bool
    let close: () -> Void
    var body: some View {
        VStack(spacing: 18) {
            Image(systemName: ok ? "checkmark.circle.fill" : "exclamationmark.triangle.fill")
                .font(.system(size: 60)).foregroundStyle(ok ? Color.green : Color.orange)
            Text(title).font(.title2.bold())
            Text(message).multilineTextAlignment(.center).foregroundStyle(.secondary)
            Button("Закрити", action: close).buttonStyle(.borderedProminent).controlSize(.large)
        }
        .padding(30)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color(.systemBackground))
    }
}
