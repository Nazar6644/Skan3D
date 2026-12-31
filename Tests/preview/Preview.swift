import SceneKit
import SwiftUI
import simd

@main
struct PreviewApp: App {
    let screen = UserDefaults.standard.string(forKey: "screen") ?? "home"
    init() { if screen == "library" || screen == "detail" { Self.fill() } }
    var body: some Scene {
        WindowGroup {
            switch screen {
            case "library": RootView(tab: 1)
            case "laptop": RootView(tab: 2)
            case "guide": GuideView(mode: .room, start: {}, close: {})
            case "detail": NavigationStack { ScanDetailView(scan: ScanStore.all()[0]) }
            case "review": Review(plan: false)
            case "plan": Review(plan: true)
            case "record": Record()
            case "scan": RoomBar()
            default: RootView()
            }
        }
    }
    static func chair() -> TriangleMesh {
        var m = TriangleMesh()
        func b(_ lo: SIMD3<Float>, _ s: SIMD3<Float>) {
            var c: [SIMD3<Float>] = []
            for x in [Float(0), s.x] { for y in [Float(0), s.y] { for z in [Float(0), s.z] { c.append(lo + SIMD3<Float>(x, y, z)) } } }
            let base = UInt32(m.positions.count), q = TriangleMesh.box(c)
            m.positions += q.positions; m.indices += q.indices.map { $0 + base }
        }
        b([0, 0.15, 0], [0.8, 0.27, 0.8]); b([0, 0.42, 0], [0.8, 0.5, 0.16]); b([0, 0.42, 0.16], [0.13, 0.2, 0.64]); b([0.67, 0.42, 0.16], [0.13, 0.2, 0.64])
        for x in [Float(0.05), 0.69] { for z in [Float(0.05), 0.69] { b([x, 0, z], [0.06, 0.15, 0.06]) } }
        return m
    }
    static func fill() {
        guard ScanStore.all().isEmpty else { return }
        for n in ["Предмет", "Вільний скан", "Дрібний предмет", "Виміри кімнати"] {
            let f = try! ScanStore.newFolder(n)
            if n == "Виміри кімнати" {
                try? UIImage(cgImage: demoPlan().image()!).pngData()?.write(to: f.appendingPathComponent("foto.png"))
                try? demoPlan().pdf().write(to: f.appendingPathComponent("plan.pdf"))
            } else { try? chair().writeSTL(to: f.appendingPathComponent("model.stl"), millimetersPerUnit: 1000) }
        }
    }
}
extension ScanMode { var isAvailable: Bool { true } }
struct ScanScreen: View { let mode: ScanMode; var body: some View { Text(mode.title) } }
struct Record: View {
    var body: some View {
        ZStack {
            LinearGradient(colors: [.gray, .brown], startPoint: .top, endPoint: .bottom).ignoresSafeArea()
            VStack { HStack { CloseButton {}; TorchButton(on: false) {}; Spacer(); HintLabel(text: "214 з 900, 58 МБ") }; Spacer()
                HintLabel(text: "Повільно веди камерою, знімай кожне місце з кількох боків"); ShutterButton(recording: true, label: "") {} }.padding()
        }
    }
}
struct RoomBar: View {
    var map: PhotoMap {
        var m = PhotoMap()
        let p: [SIMD2<Float>] = [[0, 0], [5, 0], [5, 3.6], [0, 3.6], [0, 0]]
        for i in 0..<4 { for j in 0..<10 {
            let a = p[i] + (p[i + 1] - p[i]) * Float(j) / 10, b = p[i] + (p[i + 1] - p[i]) * Float(j + 1) / 10
            m.strips.append(.init(a: a, b: b, seen: i < 2 || (i == 2 && j < 4)))
        } }
        m.share = 0.6; m.count = 27; m.eye = [2.2, 1.6]; m.look = simd_normalize([1, -0.6])
        m.advice = PhotoMap.advise([1, 3.6], m.eye, m.look, 0.6, 4)
        return m
    }
    var body: some View {
        ZStack {
            LinearGradient(colors: [.gray, .brown], startPoint: .top, endPoint: .bottom).ignoresSafeArea()
            VStack { HStack(alignment: .top) { CloseButton {}; Spacer(); MiniMap(map: map) }; Spacer(); RoomScanBar(map: map, flash: nil, snap: { _ in }, finish: {}) }.padding()
        }
    }
}
struct Review: View {
    let plan: Bool
    @State var pieces: [RoomPiece] = {
        let m = PreviewApp.chair()
        return [("Крісло", SIMD3<Float>(0.8, 0.92, 0.8)), ("Диван", SIMD3<Float>(2.1, 0.85, 0.9)), ("Кімнатна рослина", SIMD3<Float>(0.4, 1.1, 0.4))].map {
            RoomPiece(name: $0.0, mesh: m, center: .zero, axis: [1, 0, 0], size: $0.1, known: true, hasShape: true) }
    }()
    var body: some View {
        RoomReview(scene: RoomScene.make(panels: [], pieces: [pieces[0]]), plan: demoPlan().image(), pieces: $pieces, saving: false, changed: {}, save: {}, close: {}, object: .constant("Садова 5"), name: .constant("Вітальня"), note: "Фото: 46, стін на фото 92%", showPlan: plan)
    }
}
