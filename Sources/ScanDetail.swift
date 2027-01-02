import SwiftUI
import QuickLook
import SceneKit
import SceneKit.ModelIO
import ModelIO
import ImageIO

extension Scan {
    /// «Предмет 2026-12-31 12-00-00» → «Предмет».
    var kind: String { name.count > 20 ? String(name.dropLast(20)) : name }
    var model: URL? {
        let f = files
        for n in ["room-full.usdz", "model.usdz", "room.usdz"] { if let u = f.first(where: { $0.lastPathComponent == n }) { return u } }
        return f.first { $0.pathExtension == "stl" }
    }
    var picture: URL? { files.first { $0.pathExtension == "png" } }
}

enum ModelLoader {
    static func scene(_ url: URL) -> SCNScene? {
        let scene: SCNScene
        if url.pathExtension == "stl" {
            scene = SCNScene(mdlAsset: MDLAsset(url: url))
            // STL збережено віссю Z вгору, а SceneKit малює віссю Y вгору.
            scene.rootNode.childNodes.forEach { $0.eulerAngles.x = -.pi / 2 }
        } else {
            guard let s = try? SCNScene(url: url) else { return nil }
            scene = s
        }
        let (c, r) = scene.rootNode.boundingSphere
        let camera = SCNNode()
        camera.camera = SCNCamera()
        camera.camera?.automaticallyAdjustsZRange = true
        camera.camera?.fieldOfView = 40
        let d = max(r, 0.001) * 3
        camera.position = SCNVector3(c.x + d * 0.5, c.y + d * 0.62, c.z + d * 0.72)
        scene.rootNode.addChildNode(camera)
        camera.look(at: c)
        camera.name = "camera"
        scene.background.contents = UIColor.clear
        return scene
    }

    /// Мініатюра; лежить прихованим файлом поруч зі сканом.
    static func thumbnail(_ scan: Scan) -> UIImage? {
        if let p = scan.picture, let i = UIImage(contentsOfFile: p.path) { return i.preparingThumbnail(of: CGSize(width: 400, height: 400 * i.size.height / i.size.width)) }
        let cache = scan.folder.appendingPathComponent(".mini.png")
        if let i = UIImage(contentsOfFile: cache.path) { return i }
        guard let url = scan.model, let scene = scene(url), let device = MTLCreateSystemDefaultDevice() else { return nil }
        let r = SCNRenderer(device: device)
        r.scene = scene
        r.autoenablesDefaultLighting = true
        r.pointOfView = scene.rootNode.childNode(withName: "camera", recursively: false)
        let image = r.snapshot(atTime: 0, with: CGSize(width: 400, height: 400), antialiasingMode: .multisampling4X)
        try? image.pngData()?.write(to: cache)
        return image
    }
}

struct LibraryView: View {
    let goScan: () -> Void
    let link: () -> Void
    @State private var scans: [Scan] = []
    @State private var doomed: Scan?
    @State private var failure: String?

    var body: some View {
        NavigationStack {
            Group {
                if scans.isEmpty {
                    VStack(spacing: 18) {
                        Image(systemName: "viewfinder").font(.system(size: 52, weight: .light)).foregroundStyle(Ink.petrol)
                        Text("Тут з'являться твої скани").font(.title3.bold()).foregroundStyle(Ink.ink)
                        Button("Зробити перший скан", action: goScan).buttonStyle(TapeButton())
                    }.frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    ScrollView {
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 150), spacing: 14)], spacing: 20) {
                            ForEach(scans) { scan in
                                NavigationLink { ScanDetailView(scan: scan) } label: { ScanCard(scan: scan) }
                                    .contextMenu { Button("Видалити", systemImage: "trash", role: .destructive) { doomed = scan } }
                            }
                        }.padding(20)
                    }
                }
            }
            .background(Ink.paper.ignoresSafeArea())
            .navigationTitle("Мої скани")
            .toolbar { ToolbarItem(placement: .topBarTrailing) { LinkPill(open: link) } }
        }
        .onAppear(perform: reload)
        .onReceive(NotificationCenter.default.publisher(for: .scansChanged)) { _ in reload() }
        .confirmationDialog("Видалити скан із телефона?", isPresented: Binding(get: { doomed != nil }, set: { if !$0 { doomed = nil } }),
                            titleVisibility: .visible) {
            Button("Видалити", role: .destructive) {
                do { if let d = doomed { try FileManager.default.removeItem(at: d.folder) } } catch { failure = error.localizedDescription }
                reload()
            }
        } message: { Text("Копія на комп'ютері залишиться, якщо її вже передано.") }
        .alert("Скан не видалено", isPresented: Binding(get: { failure != nil }, set: { if !$0 { failure = nil } })) { Button("Зрозуміло") {} } message: { Text(failure ?? "") }
    }
    private func reload() { scans = ScanStore.all() }
}

struct ScanCard: View {
    let scan: Scan
    @State private var image: UIImage?
    @State private var size: String?
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            ZStack {
                GraphPaper()
                if let image { Image(uiImage: image).resizable().scaledToFit().padding(scan.picture == nil ? 6 : 0) }
                else { Image(systemName: scan.kind == WebServer.inbox ? "tray.and.arrow.down" : "doc").font(.title).foregroundStyle(Ink.soft) }
            }
            .aspectRatio(1, contentMode: .fit).clipShape(RoundedRectangle(cornerRadius: 12))
            VStack(alignment: .leading, spacing: 1) {
                Text(scan.kind).font(.headline).foregroundStyle(Ink.ink).lineLimit(1)
                Text(size ?? scan.date.formatted(.dateTime.day().month().hour().minute().locale(Locale(identifier: "uk")))).font(.subheadline).foregroundStyle(Ink.soft).lineLimit(1)
            }
        }
        .task(id: scan.id) {
            let s = scan
            (image, size) = await Task.detached(priority: .utility) { (ModelLoader.thumbnail(s), ModelSize.read(s).map { ModelSize.text($0) }) }.value
        }
    }
}

struct PhotoThumb: View {
    let url: URL
    @State private var image: UIImage?
    var body: some View {
        ZStack { Ink.line; if let image { Image(uiImage: image).resizable().scaledToFill() } }
            .frame(width: 90, height: 120).clipShape(RoundedRectangle(cornerRadius: 6))
            .task {
                let u = url
                image = await Task.detached(priority: .utility) { () -> UIImage? in
                    let o = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 360] as [CFString: Any]
                    guard let s = CGImageSourceCreateWithURL(u as CFURL, nil), let c = CGImageSourceCreateThumbnailAtIndex(s, 0, o as CFDictionary) else { return nil }
                    return UIImage(cgImage: c)
                }.value
            }
    }
}

struct ScanDetailView: View {
    @State var scan: Scan
    @State private var preview: URL?
    @State private var scene: SCNScene?
    @State private var size: SIMD3<Float>?
    @State private var naming = false
    @State private var name = ""
    @State private var failure: String?

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                if scan.model != nil {
                    ZStack {
                        GraphPaper()
                        if let scene {
                            SceneView(scene: scene, pointOfView: scene.rootNode.childNode(withName: "camera", recursively: false),
                                      options: [.allowsCameraControl, .autoenablesDefaultLighting])
                        } else { ProgressView() }
                    }.frame(height: 320)
                } else if let p = scan.picture, let i = UIImage(contentsOfFile: p.path) {
                    Image(uiImage: i).resizable().scaledToFit()
                }
                if let size { PrintCard(scan: scan, raw: size) }
                VStack(spacing: 0) {
                    let shots = scan.files.filter { $0.lastPathComponent.hasPrefix("foto-") }
                    if !shots.isEmpty {
                        VStack(alignment: .leading, spacing: 10) {
                            Text("Фото: \(shots.count)").foregroundStyle(Ink.ink).padding(.horizontal, 20)
                            ScrollView(.horizontal, showsIndicators: false) {
                                LazyHStack(spacing: 8) { ForEach(shots, id: \.path) { u in Button { preview = u } label: { PhotoThumb(url: u) } } }.padding(.horizontal, 20)
                            }.frame(height: 120)
                        }.padding(.vertical, 14)
                        Divider().padding(.leading, 20)
                    }
                    ForEach(scan.files.filter { !$0.lastPathComponent.hasPrefix("foto-") }, id: \.path) { file in
                        HStack(spacing: 12) {
                            Button { preview = file } label: {
                                VStack(alignment: .leading, spacing: 2) {
                                    Text(Self.purpose(file)).foregroundStyle(Ink.ink)
                                    Text(file.lastPathComponent + ", " + Self.size(file)).font(.subheadline).foregroundStyle(Ink.soft)
                                }.frame(maxWidth: .infinity, alignment: .leading)
                            }.disabled(["zip", "s3d", "dxf", "bin", "json"].contains(file.pathExtension))
                            ShareLink(item: file) { Image(systemName: "square.and.arrow.up").frame(width: 44, height: 44) }
                                .accessibilityLabel("Поділитися")
                        }
                        .padding(.vertical, 6).padding(.horizontal, 20)
                        Divider().padding(.leading, 20)
                    }
                }.background(Ink.sheet)
            }
        }
        .background(Ink.paper.ignoresSafeArea())
        .navigationTitle(scan.kind).navigationBarTitleDisplayMode(.inline)
        .toolbar { ToolbarItem(placement: .topBarTrailing) { Button("Назвати", systemImage: "pencil") { name = scan.kind; naming = true } } }
        .alert("Назва", isPresented: $naming) {
            TextField("Наприклад, Кухоль", text: $name)
            Button("Зберегти") { rename() }
            Button("Скасувати", role: .cancel) {}
        }
        .alert("Не вийшло", isPresented: Binding(get: { failure != nil }, set: { if !$0 { failure = nil } })) { Button("Зрозуміло") {} } message: { Text(failure ?? "") }
        .quickLookPreview($preview)
        .task(id: scan.id) {
            let s = scan
            size = await Task.detached(priority: .userInitiated) { ModelSize.read(s) }.value
            guard let u = scan.model, scene == nil else { return }
            scene = await Task.detached { ModelLoader.scene(u) }.value
        }
    }

    private func rename() {
        let stamp = scan.folder.lastPathComponent.suffix(20)
        do {
            try ScanStore.rename(scan, name)
            if let s = ScanStore.all().first(where: { $0.folder.lastPathComponent.hasSuffix(stamp) }) { scan = s }
            NotificationCenter.default.post(name: .scansChanged, object: nil)
        } catch { failure = error.localizedDescription }
    }

    static func purpose(_ f: URL) -> String {
        switch f.lastPathComponent {
        case "room-full.usdz": return "Кімната з формою речей"
        case "room.usdz": return "Кімната, спрощена"
        case "plan.pdf": return "План для друку"
        case "plan.dxf": return "План для FreeCAD і AutoCAD"
        case "kimnata.json": return "Кімната для програми Windows"
        case "glybyna.bin": return "Глибина до фото"
        case "rozmiry.txt": return "Розміри текстом"
        case "foto.png": return "Фото з розмірами"
        default: break
        }
        switch f.pathExtension {
        case "stl": return "Модель для друку"
        case "usdz": return "Модель у кольорі"
        case "obj": return "Модель для Blender"
        case "zip": return "Архів фото"
        case "s3d": return "Запис для комп'ютера"
        default: return "Файл"
        }
    }
    static func size(_ f: URL) -> String {
        ByteCountFormatter.string(fromByteCount: Int64((try? f.resourceValues(forKeys: [.fileSizeKey]))?.fileSize ?? 0), countStyle: .file)
    }
}
