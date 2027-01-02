import SwiftUI

struct RootView: View {
    @State var tab = 0
    @State var linking = false
    @ObservedObject private var server = WebServer.shared
    var body: some View {
        TabView(selection: $tab) {
            StartView(link: { linking = true }).tabItem { Label("Сканувати", systemImage: "viewfinder") }.tag(0)
            LibraryView(goScan: { tab = 0 }, link: { linking = true }).tabItem { Label("Мої скани", systemImage: "square.grid.2x2") }.tag(1)
        }
        .tint(Ink.petrol)
        .sheet(isPresented: $linking) { TransferView() }
        // Доки йде передача, екран не гасне: інакше iOS обірве зв'язок.
        .onChange(of: server.sending == nil) { _, idle in Awake.set("send", !idle) }
    }
}

struct StartView: View {
    let link: () -> Void
    @State private var mode: ScanMode?
    var body: some View {
        // Усе вміщається на екран; гортання вмикається лише з дуже великим шрифтом.
        ViewThatFits(in: .vertical) {
            content
            ScrollView { content }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(Ink.paper.ignoresSafeArea())
        .fullScreenCover(item: $mode) { ScanFlow(mode: $0) }
        .onChange(of: mode) { _, now in
            if now == nil { NotificationCenter.default.post(name: .scansChanged, object: nil) }
        }
    }

    private var content: some View {
        VStack(alignment: .leading, spacing: 18) {
            HStack {
                Text("Скан 3D").font(.largeTitle.bold()).foregroundStyle(Ink.ink).accessibilityAddTraits(.isHeader)
                Spacer()
                LinkPill(open: link)
            }.padding(.horizontal, 20)
            Text("Якого розміру річ?").font(.title3.bold()).foregroundStyle(Ink.ink).padding(.horizontal, 20)
            TapePicker { mode = $0 }
            VStack(alignment: .leading, spacing: 12) {
                Text("Лише виміряти").font(.title3.bold()).foregroundStyle(Ink.ink)
                HStack(spacing: 12) {
                    measure(.measureObject)
                    measure(.measureRoom)
                }
            }.padding(.horizontal, 20)
            Button { mode = .photos } label: {
                HStack(spacing: 14) {
                    Image(systemName: ScanMode.photos.icon).foregroundStyle(Ink.petrol)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(ScanMode.photos.title).foregroundStyle(Ink.ink)
                        Text(ScanMode.photos.detail).font(.subheadline).foregroundStyle(Ink.soft).multilineTextAlignment(.leading)
                    }
                }
            }.padding(.horizontal, 20)
        }
        .padding(.vertical, 14)
    }

    private func measure(_ m: ScanMode) -> some View {
        Button { mode = m } label: {
            HStack(spacing: 10) {
                Image(systemName: m.icon).font(.title2).foregroundStyle(Ink.petrol)
                Text(m.title).font(.headline).foregroundStyle(Ink.ink)
            }
            .frame(maxWidth: .infinity, minHeight: 36).padding(12)
            .background(Ink.sheet, in: RoundedRectangle(cornerRadius: 12))
        }
        .disabled(!m.isAvailable).opacity(m.isAvailable ? 1 : 0.5)
        .accessibilityLabel("Виміряти: \(m.title)")
    }
}

/// Режими на стрічці рулетки: вибираєш за розміром речі.
struct TapePicker: View {
    let pick: (ScanMode) -> Void
    private let row: CGFloat = 78
    var body: some View {
        ZStack(alignment: .topLeading) {
            Canvas { ctx, size in
                ctx.fill(Path(CGRect(origin: .zero, size: size)), with: .color(Ink.tape))
                var p = Path()
                let step = row / 10
                for (i, y) in stride(from: 0.0, through: size.height, by: step).enumerated() {
                    let len: CGFloat = i % 10 == 0 ? size.width : i % 5 == 0 ? 22 : 12
                    p.move(to: .init(x: size.width - len, y: y)); p.addLine(to: .init(x: size.width, y: y))
                }
                ctx.stroke(p, with: .color(Ink.onTape), lineWidth: 1.5)
            }
            .frame(width: 84)
            .accessibilityHidden(true)
            VStack(spacing: 0) {
                ForEach(ScanMode.tape) { m in
                    Button { pick(m) } label: {
                        HStack(spacing: 0) {
                            Text(m.from).font(.number(24)).foregroundStyle(Ink.onTape)
                                .frame(width: 62, alignment: .leading).padding(.leading, 10).padding(.trailing, 28)
                            VStack(alignment: .leading, spacing: 3) {
                                Text(m.title).font(.headline).foregroundStyle(Ink.ink)
                                Text(m.isAvailable ? m.detail : "Потрібен iPhone Pro з LiDAR").font(.subheadline).foregroundStyle(Ink.soft)
                                    .multilineTextAlignment(.leading).lineLimit(2)
                            }
                            Spacer(minLength: 8)
                        }
                        .padding(.trailing, 16).frame(height: row).contentShape(Rectangle())
                    }
                    .disabled(!m.isAvailable)
                    .overlay(alignment: .top) { Rectangle().fill(Ink.line).frame(height: 1).padding(.leading, 84) }
                    .accessibilityLabel("\(m.title), від \(m.from). \(m.detail)")
                }
            }
        }
        .frame(height: row * CGFloat(ScanMode.tape.count))
        .background(Ink.sheet)
    }
}
