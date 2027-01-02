import RoomPlan
import SwiftUI
import simd

private struct WalkCamera: UIViewControllerRepresentable {
    let controller: WalkController
    func makeUIViewController(context: Context) -> WalkController { controller }
    func updateUIViewController(_ c: WalkController, context: Context) {}
}

/// Обхід об'єкта: кімната за кімнатою без зупинок, потім перегляд плану.
struct WalkScreen: View {
    let done: (String) -> Void
    @StateObject private var walk: Walk
    @State private var asking = false
    @State private var quitting = false
    @State private var tying = false
    @State private var tied = false
    @Environment(\.dismiss) private var dismiss

    init(site: Site?, done: @escaping (String) -> Void) {
        self.done = done
        _walk = StateObject(wrappedValue: Walk(site))
    }

    var body: some View {
        ZStack {
            if !RoomCaptureSession.isSupported {
                VStack(spacing: 14) { Nothing(icon: "iphone.slash", title: "Потрібен iPhone Pro з LiDAR", text: "Обмірювання кімнат працює на телефонах із лазерним далекоміром."); Button("Закрити") { dismiss() }.buttonStyle(SideButton()) }.padding(20).frame(maxHeight: .infinity).background(Tone.paper)
            } else {
                switch walk.phase {
                case .intro: intro
                case .review, .saving: WalkReview(walk: walk, save: { walk.save { uid in dismiss(); done(uid) } }, close: { quitting = true })
                default: camera
                }
            }
        }
        .onAppear { Awake.set("walk", true); if walk.site == nil, RoomCaptureSession.isSupported { walk.start(tied: false) } }
        .onDisappear { Awake.set("walk", false) }
        .fullScreenCover(isPresented: $tying, onDismiss: { if tied { walk.start(tied: true) } }) { if let s = walk.site { CameraScreen(site: s, aim: CameraAim(job: .walk), ready: { tied = true }) } }
        .alert("Не вийшло", isPresented: Binding(get: { walk.error != nil }, set: { if !$0 { walk.error = nil } })) { Button("Зрозуміло") {} } message: { Text(walk.error ?? "") }
        .confirmationDialog(walk.rooms.isEmpty ? "Закрити обхід?" : "Закрити обхід без збереження? Знято кімнат: \(walk.rooms.count)", isPresented: $quitting, titleVisibility: .visible) {
            if !walk.rooms.isEmpty, walk.phase != .review { Button("До перегляду й збереження") { walk.review() } }
            Button("Закрити без збереження", role: .destructive) { walk.quit(); dismiss() }
        }
    }

    private var intro: some View {
        VStack(alignment: .leading, spacing: 14) {
            Head(title: "Обміряти кімнати", sub: walk.site?.pack.title ?? "", back: { dismiss() })
            Spacer()
            Nothing(icon: "viewfinder", title: "Куди стануть нові кімнати?", text: walk.anchored ? "Прив'яжися до кімнати, яка вже є на плані, і пройди з увімкненою камерою в нову. Вона сама стане на своє місце." : "На плані немає кімнат зі спільними координатами, тому нові стануть поруч. Розставити їх можна на комп'ютері.")
            Spacer()
            if walk.anchored {
                Button("Прив'язатися до плану") { tying = true }.buttonStyle(MainButton())
                Button("Зняти окремо") { walk.start(tied: false) }.buttonStyle(SideButton())
            } else { Button("Почати") { walk.start(tied: false) }.buttonStyle(MainButton()) }
        }.padding(20).background(Tone.paper.ignoresSafeArea())
    }

    private var camera: some View {
        ZStack {
            Color.black.ignoresSafeArea()
            WalkCamera(controller: walk.controller).ignoresSafeArea()
            VStack(spacing: 10) {
                HStack(spacing: 10) {
                    Round(icon: "xmark", label: "Закрити") { quitting = true }
                    VStack(spacing: 1) { Text(walk.site?.pack.title ?? "Новий об'єкт").font(.headline).lineLimit(1); Text(walk.phase == .between ? "Камера ввімкнена, можна йти далі" : walk.map.advice.isEmpty ? "Веди камеру вздовж стін" : walk.map.advice).font(.footnote).lineLimit(1).minimumScaleFactor(0.8) }
                        .foregroundStyle(.white).padding(.horizontal, 12).frame(maxWidth: .infinity, minHeight: 46).background(.black.opacity(0.62), in: RoundedRectangle(cornerRadius: 14))
                }
                if !walk.flash.isEmpty { Pill(text: walk.flash, icon: "camera") }
                Spacer()
                HStack { WalkMap(rooms: walk.rooms, map: walk.phase == .scanning ? walk.map : PhotoMap()); Spacer() }
                card
            }.padding(.horizontal, 12).padding(.top, 6).padding(.bottom, 8).environment(\.colorScheme, .light)
        }.statusBarHidden()
    }

    @ViewBuilder private var card: some View {
        switch walk.phase {
        case .closing:
            HStack(spacing: 14) { ProgressView(); Text("Складаю кімнату. Тримай камеру ввімкненою").foregroundStyle(Tone.ink) }.card()
        case .between:
            if let r = walk.rooms.last { Between(walk: walk, room: r) }
        default:
            VStack(alignment: .leading, spacing: 11) {
                HStack(alignment: .firstTextBaseline) {
                    Text("Кімната \(walk.rooms.count + 1)").font(.title3.bold()).foregroundStyle(Tone.ink)
                    Spacer()
                    Text(walk.map.strips.isEmpty ? "" : "стін на фото \(Int((walk.map.share * 100).rounded()))%").font(.subheadline).monospacedDigit().foregroundStyle(Tone.soft)
                }
                Text("Пройди вздовж усіх стін. Щит, стояк чи лічильник зніми окремим фото.").font(.subheadline).foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
                HStack(spacing: 10) {
                    Menu { ForEach(RoomScanBar.notes, id: \.self) { n in Button(n) { walk.controller.snap(n) } } } label: {
                        Text("Фото місця").font(.headline).foregroundStyle(Tone.petrol).padding(.horizontal, 15).frame(minHeight: 54).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 13))
                    }
                    Button("Кімната готова") { if walk.map.share < 0.7 { asking = true } else { walk.close() } }.buttonStyle(MainButton())
                }
                if !walk.rooms.isEmpty { Button("Завершити обхід без цієї кімнати") { walk.review() }.font(.subheadline.weight(.semibold)).foregroundStyle(Tone.petrol).frame(maxWidth: .infinity, minHeight: 36) }
            }.card(14)
            .confirmationDialog("На фото лише \(Int(walk.map.share * 100))% стін", isPresented: $asking, titleVisibility: .visible) {
                Button("Усе одно готова") { walk.close() }
                Button("Знімати далі", role: .cancel) {}
            } message: { Text("Жовті ділянки на мініплані ще без фото. Дозняти зараз швидше, ніж їхати вдруге.") }
        }
    }
}

/// Кімнату складено: назва, поверх і що далі.
private struct Between: View {
    @ObservedObject var walk: Walk
    @ObservedObject var room: WalkRoom
    static let names = ["Вітальня", "Кухня", "Спальня", "Дитяча", "Ванна", "Санвузол", "Коридор", "Передпокій", "Кабінет", "Гардероб", "Комора", "Балкон", "Котельня", "Гараж", "Сходи"]
    var body: some View {
        VStack(alignment: .leading, spacing: 11) {
            HStack(spacing: 10) {
                TextField("Назва кімнати", text: $room.name).font(.title3.bold()).foregroundStyle(Tone.ink).submitLabel(.done).padding(.horizontal, 12).frame(minHeight: 46).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 12))
                Menu { ForEach(Self.names, id: \.self) { n in Button(n) { room.name = n } } } label: { Image(systemName: "list.bullet").font(.headline).foregroundStyle(Tone.petrol).frame(width: 46, height: 46).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 12)) }.accessibilityLabel("Готові назви")
            }
            HStack {
                Text("\(RoomReport.sq(room.area)), стін \(room.room.walls.count)").monospacedDigit()
                Spacer()
                Stepper("Поверх \(room.floor)", value: $room.floor, in: 1...9).fixedSize()
            }.font(.subheadline).foregroundStyle(Tone.soft)
            Button("Наступна кімната") { walk.next() }.buttonStyle(MainButton())
            HStack(spacing: 10) {
                Button("Перезняти цю") { walk.again() }.buttonStyle(SideButton())
                Button("Завершити обхід") { walk.review() }.buttonStyle(SideButton())
            }
        }.card(14)
    }
}

/// Мініплан обходу: зелені кімнати готові, у поточній видно, які стіни вже на фото.
struct WalkMap: View {
    let rooms: [WalkRoom]
    let map: PhotoMap
    var body: some View {
        Canvas { ctx, size in
            let done = rooms.map { r in r.room.floors.first.map { f in f.polygonCorners.map { let p = f.transform * SIMD4<Float>($0.x, $0.y, $0.z, 1); return SIMD2<Float>(p.x, p.z) } } ?? [] }
            let live = map.strips.flatMap { [$0.a, $0.b] }, all = done.flatMap { $0 } + live + (live.isEmpty ? [] : [map.eye])
            guard !all.isEmpty else { ctx.draw(Text("План").font(.footnote).foregroundColor(.white.opacity(0.7)), at: CGPoint(x: size.width / 2, y: size.height / 2)); return }
            let w = rooms.last?.room.walls.max { $0.dimensions.x < $1.dimensions.x }?.transform.columns.0, turn = w.map { -atan2($0.z, $0.x) } ?? 0, c = cos(turn), s = sin(turn)
            func t(_ p: SIMD2<Float>) -> SIMD2<Float> { SIMD2(p.x * c - p.y * s, p.x * s + p.y * c) }
            let q = all.map(t), lo = q.reduce(SIMD2<Float>(repeating: .infinity), simd_min), hi = q.reduce(SIMD2<Float>(repeating: -.infinity), simd_max), k = min((size.width - 18) / CGFloat(max(1.5, hi.x - lo.x)), (size.height - 18) / CGFloat(max(1.5, hi.y - lo.y))), mid = (lo + hi) / 2
            func P(_ p: SIMD2<Float>) -> CGPoint { let v = t(p) - mid; return CGPoint(x: size.width / 2 + CGFloat(v.x) * k, y: size.height / 2 + CGFloat(v.y) * k) }
            for poly in done where poly.count > 2 {
                var p = Path(); p.move(to: P(poly[0])); poly.dropFirst().forEach { p.addLine(to: P($0)) }; p.closeSubpath()
                ctx.fill(p, with: .color(Color(red: 0.16, green: 0.62, blue: 0.4))); ctx.stroke(p, with: .color(.white), lineWidth: 1.5)
            }
            for x in map.strips { var p = Path(); p.move(to: P(x.a)); p.addLine(to: P(x.b)); ctx.stroke(p, with: .color(x.seen ? .white : Tone.amber), style: StrokeStyle(lineWidth: x.seen ? 4 : 3, dash: x.seen ? [] : [4, 3])) }
            if !live.isEmpty {
                let e = P(map.eye), f0 = t(map.look), f = CGPoint(x: CGFloat(f0.x), y: CGFloat(f0.y))
                var a = Path(); a.move(to: CGPoint(x: e.x + f.x * 10, y: e.y + f.y * 10)); a.addLine(to: CGPoint(x: e.x - f.x * 6 - f.y * 6, y: e.y - f.y * 6 + f.x * 6)); a.addLine(to: CGPoint(x: e.x - f.x * 6 + f.y * 6, y: e.y - f.y * 6 - f.x * 6)); a.closeSubpath()
                ctx.fill(a, with: .color(Tone.amber))
            }
        }
        .frame(width: 118, height: 132).background(.black.opacity(0.62), in: RoundedRectangle(cornerRadius: 14))
        .accessibilityLabel("Готових кімнат \(rooms.count)")
    }
}

/// Перегляд обходу перед збереженням.
struct WalkReview: View {
    @ObservedObject var walk: Walk
    let save: () -> Void, close: () -> Void
    @State private var level: Int?
    var body: some View {
        let pack = walk.draft(), floors = Set(walk.rooms.map(\.floor)).sorted(), now = level ?? floors.first ?? 1
        VStack(spacing: 12) {
            Head(title: walk.site == nil ? "Новий об'єкт" : "Нові кімнати", sub: "\(Say.rooms(walk.rooms.count)), \(RoomReport.sq(walk.rooms.map(\.area).reduce(0, +)))", back: close)
            ScrollView {
                VStack(alignment: .leading, spacing: 12) {
                    if walk.site == nil { TextField("Назва об'єкта, наприклад Садова 5", text: $walk.object).font(.title3.weight(.semibold)).padding(14).background(Tone.card, in: RoundedRectangle(cornerRadius: 14)) }
                    if floors.count > 1 { HStack { ForEach(floors, id: \.self) { f in Chip(title: "\(f) поверх", on: f == now) { level = f } } } }
                    PlanCanvas(drawing: PlanDrawing(pack: pack, floor: now)).frame(height: 300).background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
                    VStack(spacing: 0) { ForEach(walk.rooms) { r in RoomRow(room: r) { walk.objectWillChange.send() } remove: { walk.remove(r) }; if r.id != walk.rooms.last?.id { Tone.line.frame(height: 1) } } }.background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
                    Text("Розміри з телефона бувають неточні на 1–3 см. Головні стіни перевір рулеткою: у програмі на комп'ютері їх можна уточнити.").font(.footnote).foregroundStyle(Tone.soft)
                }
            }
            Button(action: save) { if walk.phase == .saving { HStack(spacing: 10) { ProgressView().tint(Tone.onAmber); Text("Зберігаю") } } else { Text("Зберегти") } }.buttonStyle(MainButton()).disabled(walk.phase == .saving)
        }.padding(.horizontal, 20).padding(.vertical, 8).background(Tone.paper.ignoresSafeArea())
    }
}
private struct RoomRow: View {
    @ObservedObject var room: WalkRoom
    let changed: () -> Void, remove: () -> Void
    var body: some View {
        HStack(spacing: 10) {
            TextField("Назва", text: $room.name).font(.headline).foregroundStyle(Tone.ink).onSubmit(changed)
            Text(RoomReport.sq(room.area)).font(.subheadline).monospacedDigit().foregroundStyle(Tone.soft)
            Menu {
                Picker("Поверх", selection: Binding(get: { room.floor }, set: { room.floor = $0; changed() })) { ForEach(1..<6) { Text("\($0) поверх").tag($0) } }
                Button("Прибрати кімнату", systemImage: "trash", role: .destructive, action: remove)
            } label: { Image(systemName: "ellipsis").foregroundStyle(Tone.petrol).frame(width: 44, height: 44) }.accessibilityLabel("Дії з кімнатою")
        }.padding(.leading, 16).padding(.trailing, 6).frame(minHeight: 52)
    }
}
