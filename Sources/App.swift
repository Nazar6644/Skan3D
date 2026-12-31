import SwiftUI
import RealityKit
import RoomPlan
import ARKit

@main
struct Skan3DApp: App {
    var body: some SwiftUI.Scene {
        WindowGroup { HomeView().tint(.teal) }
    }
}

enum ScanMode: String, Identifiable, CaseIterable {
    case object, room, mesh, photos
    var id: String { rawValue }

    var title: String {
        switch self {
        case .object: return "Предмет"
        case .room: return "Приміщення"
        case .mesh: return "Вільний скан"
        case .photos: return "Фото для комп'ютера"
        }
    }
    var detail: String {
        switch self {
        case .object: return "Детальна модель з кольором. Обійди предмет навколо."
        case .room: return "Стіни, двері, вікна, меблі та розміри."
        case .mesh: return "Швидка груба форма великих об'єктів: авто, меблі, двір."
        case .photos: return "Серія фото, з якої модель рахує комп'ютер. Для будь-якого iPhone."
        }
    }
    var icon: String {
        switch self {
        case .object: return "cube"
        case .room: return "house"
        case .mesh: return "viewfinder"
        case .photos: return "camera"
        }
    }
    @MainActor var isAvailable: Bool {
        switch self {
        case .object: return ObjectCaptureSession.isSupported && PhotogrammetrySession.isSupported
        case .room: return RoomCaptureSession.isSupported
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
                Section("Новий скан") {
                    ForEach(ScanMode.allCases) { m in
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
            .toolbar {
                Button { transferring = true } label: { Label("На комп'ютер", systemImage: "laptopcomputer.and.arrow.down") }
                    .disabled(scans.isEmpty)
            }
            .sheet(isPresented: $transferring) { TransferView() }
        }
        .fullScreenCover(item: $mode, onDismiss: reload) { m in
            switch m {
            case .object: ObjectScanView()
            case .room: RoomScanView()
            case .mesh: MeshScanView()
            case .photos: PhotoScanView()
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
