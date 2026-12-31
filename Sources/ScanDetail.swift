import SwiftUI
import QuickLook
import SceneKit
import SceneKit.ModelIO
import ModelIO

struct ScanDetailView: View {
    let scan: Scan
    @State private var preview: URL?

    var body: some View {
        List(scan.files, id: \.path) { file in
            HStack {
                if file.pathExtension == "stl" {
                    NavigationLink { STLView(url: file) } label: { label(file) }
                } else if ["zip", "s3d"].contains(file.pathExtension) {
                    label(file)
                } else {
                    Button { preview = file } label: { label(file) }
                }
                Spacer()
                ShareLink(item: file) { Image(systemName: "square.and.arrow.up") }
                    .buttonStyle(.borderless)
                    .accessibilityLabel("Поділитися")
            }
        }
        .navigationTitle(scan.name)
        .navigationBarTitleDisplayMode(.inline)
        .quickLookPreview($preview)
    }

    private func label(_ file: URL) -> some View {
        let bytes = (try? file.resourceValues(forKeys: [.fileSizeKey]))?.fileSize ?? 0
        return VStack(alignment: .leading) {
            Text(file.lastPathComponent)
            Text(ByteCountFormatter.string(fromByteCount: Int64(bytes), countStyle: .file))
                .font(.caption).foregroundStyle(.secondary)
        }
    }
}

struct STLView: View {
    let url: URL
    @State private var scene: SCNScene?

    var body: some View {
        Group {
            if let scene {
                SceneView(scene: scene, options: [.allowsCameraControl, .autoenablesDefaultLighting])
            } else {
                ProgressView()
            }
        }
        .navigationTitle(url.lastPathComponent)
        .task {
            let s = SCNScene(mdlAsset: MDLAsset(url: url))
            // STL збережено віссю Z вгору, а SceneKit малює віссю Y вгору.
            s.rootNode.childNodes.forEach { $0.eulerAngles.x = -.pi / 2 }
            scene = s
        }
    }
}
