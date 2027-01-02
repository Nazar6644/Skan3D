import SwiftUI

private struct Sight: UIViewRepresentable {
    let eye: Eye
    func makeUIView(context: Context) -> UIView { eye.view }
    func updateUIView(_ v: UIView, context: Context) {}
}

/// Камера на об'єкті: розмітка, що в стіні, приховані роботи. Прив'язка спільна для всіх режимів.
struct CameraScreen: View {
    @ObservedObject var site: Site
    let aim: CameraAim
    /// Для обходу: прив'язку підтверджено, сеанс камери йде далі.
    var ready: (() -> Void)?
    @State private var handed = false
    @StateObject private var eye: Eye
    @State private var job: CameraJob
    @State private var wallRoom = ""
    @State private var wallId = 0
    @State private var choosing = false
    @State private var fixing = false
    @State private var doubt: Tie?
    @State private var flash = ""
    @State private var picked: String?
    @State private var wires = true
    @State private var depth = 0.85
    @State private var editing: Pack.Point?
    @State private var busy = false
    @State private var shot: Shot?
    @State private var gallery = false
    @State private var torch = false
    @Environment(\.dismiss) private var dismiss
    @Environment(\.openURL) private var openURL

    struct Shot: Identifiable { let id = UUID(); var data: Data; var look: Eye.Look? }

    init(site: Site, aim: CameraAim, ready: (() -> Void)? = nil) {
        self.site = site
        self.aim = aim
        self.ready = ready
        _eye = StateObject(wrappedValue: Eye(site))
        _job = State(initialValue: aim.job)
        _picked = State(initialValue: aim.point)
        // Починаємо зі стіни вибраної точки, інакше з найдовшої стіни найбільшої кімнати.
        let p = aim.point.flatMap { site.pack.point($0) }
        let r = p.flatMap { site.pack.room($0.room) } ?? site.pack.rooms.filter { !$0.yard }.max { $0.area < $1.area } ?? site.pack.rooms.first
        let w = p.flatMap { site.pack.wall($0.room, $0.wall) } ?? r?.walls.max { $0.length < $1.length }
        _wallRoom = State(initialValue: r?.id ?? "")
        _wallId = State(initialValue: w?.id ?? 0)
    }

    private var wall: Pack.Wall? { site.pack.wall(wallRoom, wallId) }
    private var tying: Bool { eye.tie == nil && (job != .hidden || eye.first != nil || wantsTie) }
    @State private var wantsTie = false

    var body: some View {
        watched
            .sheet(isPresented: $choosing) { WallPicker(site: site, room: $wallRoom, wall: $wallId) { eye.forget() } }
            .sheet(item: $editing) { p in PlaceEditor(site: site, point: p, look: eye.look) { eye.paint() }.presentationDetents([.height(430)]) }
            .sheet(isPresented: $gallery) { Before(site: site, room: eye.look?.room ?? "", wall: eye.look?.wall ?? -1) }
            .fullScreenCover(item: $shot) { s in HiddenForm(site: site, shot: s.data, look: s.look, room: eye.room?.id ?? eye.look?.room ?? wallRoom) { say("Фото збережено") } }
    }
    private var watched: some View {
        screen
            .environment(\.colorScheme, .light)
            .statusBarHidden()
            .onAppear { Awake.set("camera", true); eye.xray = job == .xray; eye.wires = job == .xray ? depth : 1; eye.selected = picked; eye.hunting = tying; eye.start() }
            .onDisappear { Awake.set("camera", false); eye.stop(pause: !handed) }
            .onChange(of: tying || fixing) { _, on in eye.hunting = on }
            .onChange(of: picked) { _, id in eye.selected = id }
            .onChange(of: job) { _, j in eye.xray = j == .xray; eye.wires = j == .xray ? depth : wires ? 1 : 0; eye.paint() }
            .onChange(of: depth) { _, v in if job == .xray { eye.wires = v } }
            .onChange(of: wires) { _, v in if job == .mark { eye.wires = v ? 1 : 0 } }
            .onChange(of: torch) { _, v in eye.torch = v }
            .onChange(of: eye.look?.wall) { _, _ in near() }
    }
    private var screen: some View {
        GeometryReader { g in
            ZStack {
                Color.black.ignoresSafeArea()
                Sight(eye: eye).ignoresSafeArea()
                    .onTapGesture(coordinateSpace: .local) { at in if let id = eye.touch(at) { pick(id) } }
                if eye.denied { refused } else {
                    Cross(color: crossColor, on: tying || fixing || job != .mark).position(cross(g))
                    VStack(spacing: 10) {
                        top
                        message
                        Spacer()
                        lower
                    }.padding(.horizontal, 12).padding(.top, 6).padding(.bottom, 8)
                }
            }
        }
    }
    private func cross(_ g: GeometryProxy) -> CGPoint {
        let high = g.size.height + g.safeAreaInsets.top + g.safeAreaInsets.bottom
        return CGPoint(x: g.size.width * Eye.aim.x, y: high * Eye.aim.y - g.safeAreaInsets.top)
    }
    @ViewBuilder private var message: some View {
        if !eye.trouble.isEmpty { Pill(text: eye.trouble, icon: "exclamationmark.triangle") }
        else if !flash.isEmpty { Pill(text: flash, icon: "checkmark") }
        else if job == .mark, !eye.side.isEmpty, !tying, !fixing { Pill(text: "Точка \(eye.side)", icon: Self.arrows[eye.side] ?? "arrow.uturn.down") }
    }
    private static let arrows = ["праворуч": "arrow.right", "ліворуч": "arrow.left", "вище": "arrow.up", "нижче": "arrow.down"]
    @ViewBuilder private var lower: some View {
        if tying { tieCard } else if fixing { fixCard } else {
            switch job { case .xray: xrayCard; case .hidden: hiddenCard; case .walk: walkCard; default: markCard }
        }
    }

    private func say(_ t: String) { flash = t; DispatchQueue.main.asyncAfter(deadline: .now() + 2.6) { if flash == t { flash = "" } } }
    private func pick(_ id: String) { withAnimation(.snappy) { picked = id } }
    /// Нічого не вибрано – беремо найближчу до хрестика точку цієї стіни.
    private func near() {
        guard job == .mark, picked == nil, let l = eye.look else { return }
        picked = site.points.filter { $0.room == l.room && $0.wall == l.wall }.min { hypot($0.x - l.x, $0.h - l.h) < hypot($1.x - l.x, $1.h - l.h) }?.id
    }

    // MARK: верх

    private var top: some View {
        HStack(alignment: .top, spacing: 10) {
            Round(icon: "xmark", label: "Закрити") { dismiss() }
            VStack(spacing: 1) { Text(title).font(.headline).lineLimit(1); if !sub.isEmpty { Text(sub).font(.footnote).lineLimit(1).opacity(0.85) } }
                .foregroundStyle(.white).padding(.horizontal, 12).frame(maxWidth: .infinity, minHeight: 46).background(.black.opacity(0.62), in: RoundedRectangle(cornerRadius: 14))
            Menu {
                if eye.tie != nil, job != .walk {
                    Button("Уточнити за кутом", systemImage: "scope") { fixing = true }
                    Button("Прив'язати заново", systemImage: "arrow.counterclockwise") { eye.untie(); wantsTie = true }
                    if job != .mark, !site.pack.points.isEmpty { Button("Розмітити точки", systemImage: "scope") { job = .mark; near() } }
                    if job != .xray, !site.pack.cables.isEmpty { Button("Що в стіні", systemImage: "eye") { job = .xray } }
                    if job != .hidden { Button("Зняти приховані роботи", systemImage: "camera") { job = .hidden } }
                    if job == .mark { Toggle("Показувати кабелі", isOn: $wires) }
                }
                Toggle("Ліхтарик", isOn: $torch)
            } label: { Image(systemName: "ellipsis").font(.headline).foregroundStyle(.white).frame(width: 46, height: 46).background(.black.opacity(0.62), in: Circle()) }.accessibilityLabel("Інші дії")
        }
    }
    private var title: String { tying ? "Прив'язка до кімнати" : fixing ? "Уточнення" : job == .xray ? "Що в стіні" : eye.room?.name ?? (job == .hidden ? "Приховані роботи" : job == .walk ? "Прив'язка" : "Розмітка") }
    private var sub: String {
        if tying { return eye.first == nil ? "Кут 1 з 2" : "Кут 2 з 2" }
        if fixing { return eye.room?.name ?? "" }
        if job == .xray { return eye.room?.name ?? "" }
        if job == .hidden || job == .walk { return wallName ?? "" }
        guard let l = eye.look else { return eye.walked > 8 ? "Уточни за кутом: пройдено \(Int(eye.walked)) м" : "" }
        let p = site.points.filter { $0.room == l.room && $0.wall == l.wall }
        return p.isEmpty ? "На цій стіні точок немає" : "Розмічено \(site.work.count(p, 0)) з \(p.count) на цій стіні"
    }
    private var wallName: String? { eye.look.flatMap { l in site.pack.wall(l.room, l.wall).map { "Стіна \($0.no), \(Say.metres(l.x)) від лівого кута" } } }
    private var crossColor: Color {
        if tying || fixing { return eye.corner?.exact == true ? Color(red: 0.35, green: 0.85, blue: 0.5) : Tone.amber }
        if job == .xray, let d = danger { return d.far < 0.05 ? Color(red: 1, green: 0.35, blue: 0.2) : d.far < 0.15 ? Tone.amber : Color(red: 0.35, green: 0.85, blue: 0.5) }
        return .white
    }
    private var refused: some View {
        VStack(spacing: 16) {
            Nothing(icon: "camera", title: "Камера вимкнена для VOLTUM", text: "Дозволь її в параметрах телефона, щоб бачити точки на стіні.")
            Button("Відкрити параметри") { if let u = URL(string: UIApplication.openSettingsURLString) { openURL(u) } }.buttonStyle(MainButton())
            Button("Закрити") { dismiss() }.buttonStyle(SideButton())
        }.padding(20).background(Tone.card, in: RoundedRectangle(cornerRadius: 20)).padding(20)
    }

    // MARK: прив'язка

    @ViewBuilder private var tieCard: some View {
        if let d = doubt, let w = wall {
            VStack(alignment: .leading, spacing: 10) {
                Text("Розмір стіни не збігся").font(.title3.bold()).foregroundStyle(Tone.ink)
                Text("На плані ця стіна \(Say.metres(w.length)), а тут вийшло \(Say.metres(w.length + d.gap)). Схоже, це інша стіна або хрестик стояв не на куті.").foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
                HStack(spacing: 10) {
                    Button("Усе одно так") { doubt = nil; finish(d) }.buttonStyle(SideButton())
                    Button("Ще раз") { doubt = nil; eye.forget() }.buttonStyle(MainButton())
                }
            }.card()
        } else if let w = wall {
            VStack(spacing: 12) {
                HStack(spacing: 13) {
                    Button { choosing = true } label: {
                        PlanThumb(drawing: PlanDrawing(pack: only(wallRoom), floor: site.pack.room(wallRoom)?.floor ?? 1, names: false, edge: w)).frame(width: 104, height: 92).background(Tone.paper, in: RoundedRectangle(cornerRadius: 12))
                    }.accessibilityLabel("Вибрати іншу стіну")
                    VStack(alignment: .leading, spacing: 4) {
                        Text(eye.first == nil ? "Лівий кут, 1" : "Правий кут, 2").font(.title3.bold()).foregroundStyle(Tone.ink)
                        Text(eye.first == nil ? "Стань обличчям до жовтої стіни. Наведи хрестик на її лівий кут біля підлоги" : "Тепер на правий кут цієї ж стіни. Має бути \(Say.metres(w.length)), зараз \(Say.metres(eye.reach))").font(.subheadline).foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
                        HStack(spacing: 18) {
                            Button(eye.first == nil ? "Інша стіна" : "Спочатку") { if eye.first == nil { choosing = true } else { eye.forget() } }
                            if job == .hidden { Button("Без прив'язки") { wantsTie = false; eye.forget() } }
                        }.font(.subheadline.weight(.semibold)).foregroundStyle(Tone.petrol).frame(minHeight: 30)
                    }.frame(maxWidth: .infinity, alignment: .leading)
                }
                Button(eye.corner?.exact == true ? "Є кут, знайдено точно" : "Є кут") {
                    if eye.first == nil { eye.takeFirst(); return }
                    guard let t = eye.close(w) else { eye.forget(); return }
                    if abs(t.gap) > max(0.05, w.length * 0.02) { doubt = t } else { finish(t) }
                }.buttonStyle(MainButton()).disabled(eye.corner == nil || eye.lost)
            }.card(14)
        } else { Nothing(icon: "square.dashed", title: "На плані немає стін", text: "Спершу обміряй кімнати або відкрий проєкт із комп'ютера.").card() }
    }
    private func only(_ id: String) -> Pack { var p = site.pack; p.rooms = p.rooms.filter { $0.id == id }; return p }
    private func finish(_ t: Tie) {
        eye.accept(t, level: site.pack.room(wallRoom)?.floor ?? 1)
        wantsTie = false
        say("Стіна збіглася, різниця \(Say.one(abs(t.gap) * 100)) см")
        near()
    }
    private var fixCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text("Наведи на будь-який кут").font(.title3.bold()).foregroundStyle(Tone.ink)
            Text("Біля підлоги, у цій самій кімнаті. План зсунеться на своє місце, а поворот лишиться.").font(.subheadline).foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 10) {
                Button("Скасувати") { fixing = false }.buttonStyle(SideButton())
                Button("Є кут") { if let d = eye.refine() { fixing = false; say("Зсунуто на \(Say.one(d * 100)) см") } else { say("Кута на плані поруч немає. Прив'яжи заново") } }.buttonStyle(MainButton()).disabled(eye.corner == nil)
            }
        }.card()
    }

    private var walkCard: some View {
        VStack(alignment: .leading, spacing: 10) {
            Text(eye.lost ? "Впізнаю кімнату" : "Кімната на місці?").font(.title3.bold()).foregroundStyle(Tone.ink)
            Text(eye.lost ? "Наведи камеру туди, де вона вже була, або прив'яжи заново." : "Білі лінії мають лежати на кутах стін. Якщо так, починай обхід і йди в нову кімнату, не вимикаючи камери.").font(.subheadline).foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 10) {
                Button("Заново") { eye.untie() }.buttonStyle(SideButton())
                Button("Так, починаю") { handed = true; ready?(); dismiss() }.buttonStyle(MainButton()).disabled(eye.lost)
            }
        }.card()
    }

    // MARK: розмітка

    private var order: [Pack.Point] {
        guard let r = eye.room else { return [] }
        let n = Dictionary(r.walls.map { ($0.id, $0.no) }, uniquingKeysWith: { a, _ in a })
        return site.points.filter { $0.room == r.id }.sorted { ($0.wall < 0 ? 999 : n[$0.wall] ?? 0, $0.x, $0.h) < ($1.wall < 0 ? 999 : n[$1.wall] ?? 0, $1.x, $1.h) }
    }
    private func step(_ d: Int) {
        let l = order
        guard !l.isEmpty else { return }
        let i = l.firstIndex { $0.id == picked }
        pick(l[((i ?? (d > 0 ? -1 : 0)) + d + l.count) % l.count].id)
    }
    @ViewBuilder private var markCard: some View {
        if let p = site.points.first(where: { $0.id == picked }) {
            let done = site.work.has(p.id, 0), w = site.pack.wall(p.room, p.wall)
            VStack(alignment: .leading, spacing: 11) {
                HStack(spacing: 10) {
                    RoundedRectangle(cornerRadius: 3).fill(Color(Tone.raw(p.color))).frame(width: 7, height: 40)
                    VStack(alignment: .leading, spacing: 1) { Text(p.name).font(.headline).foregroundStyle(Tone.ink).lineLimit(1); Text(p.room == eye.room?.id || eye.room == nil ? site.pack.feed(p) : "Це в іншій кімнаті: \(site.pack.room(p.room)?.name ?? "")").font(.subheadline).foregroundStyle(Tone.soft).lineLimit(1) }
                    Spacer()
                    if w != nil { Button { editing = p } label: { Image(systemName: "arrow.up.and.down.and.arrow.left.and.right").font(.headline).foregroundStyle(Tone.petrol).frame(width: 44, height: 44).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 12)) }.accessibilityLabel("Посунути точку") }
                }
                HStack(spacing: 10) {
                    if let w { box("Від підлоги", p.h); box(p.x <= w.length / 2 ? "Від лівого кута" : "Від правого кута", min(p.x, w.length - p.x)) }
                    else if let r = site.pack.room(p.room) { ForEach(r.feet(p.at), id: \.wall.id) { f in box("Від стіни \(f.wall.no)", f.far) } }
                }
                HStack(spacing: 10) {
                    arrow("chevron.left", "Попередня точка", -1)
                    Button(done ? "Розмічено" : "Позначити готовим") {
                        site.edit { $0.set(p.id, 0, !done) }
                        eye.paint()
                        if !done { UINotificationFeedbackGenerator().notificationOccurred(.success); let l = order; if let i = l.firstIndex(where: { $0.id == p.id }), let n = (l[(i + 1)...] + l[..<i]).first(where: { !site.work.has($0.id, 0) }) { pick(n.id) } }
                    }.buttonStyle(MainButton(done: done))
                    arrow("chevron.right", "Наступна точка", 1)
                }
            }.card(14)
        } else {
            VStack(spacing: 10) {
                Text(order.isEmpty ? "У цій кімнаті точок немає. Перейди в іншу: прив'язка діє на весь поверх." : "Торкнись точки на стіні або гортай їх по черзі.").foregroundStyle(Tone.ink).multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
                if !order.isEmpty { Button("Перша точка") { step(1) }.buttonStyle(MainButton()) }
            }.card()
        }
    }
    private func box(_ t: String, _ v: Double) -> some View {
        VStack(alignment: .leading, spacing: 1) { Text(t).font(.footnote).foregroundStyle(Tone.soft).lineLimit(1).minimumScaleFactor(0.8); Text(Say.metres(v)).font(.title2.bold()).monospacedDigit().foregroundStyle(Tone.ink) }
            .padding(.horizontal, 12).padding(.vertical, 8).frame(maxWidth: .infinity, alignment: .leading).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 12))
    }
    private func arrow(_ i: String, _ l: String, _ d: Int) -> some View {
        Button { step(d) } label: { Image(systemName: i).font(.headline).foregroundStyle(Tone.petrol).frame(width: 52, height: 54).background(Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 13)) }.accessibilityLabel(l)
    }

    // MARK: що в стіні

    private var danger: (far: Double, key: String)? { eye.look.flatMap { l in site.pack.wall(l.room, l.wall).flatMap { site.pack.cable(near: $0, l.x, l.h, in: l.room) } } }
    private var xrayCard: some View {
        let d = danger, l = d.flatMap { site.pack.line($0.key) }, name = l?.title ?? "слабкострумова лінія", close = (d?.far ?? 9) < 0.05
        let shots = eye.look.map { site.shots($0.room, $0.wall).count } ?? 0
        return VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: close ? "bolt.fill" : d == nil ? "viewfinder" : "checkmark").font(.title2).foregroundStyle(close ? Ink.bad : Tone.petrol).frame(width: 30)
                VStack(alignment: .leading, spacing: 2) {
                    Text(eye.look == nil ? "Наведи хрестик на стіну" : d == nil ? "Кабелів на цій стіні немає" : close ? "Тут кабель. Не свердли" : "До кабелю \(Int((d!.far * 100).rounded())) см").font(.headline).foregroundStyle(close ? Ink.bad : Tone.ink)
                    Text(d == nil ? "Перевір шукачем проводки: план показує лише те, що в проєкті." : "Не свердли в червоній смузі. Перед свердлінням вимкни: \(name.lowercased()). Точність до 2 см.").font(.subheadline).foregroundStyle(Tone.soft).fixedSize(horizontal: false, vertical: true)
                }
            }
            VStack(spacing: 2) {
                HStack { Text("Стіна"); Spacer(); Text("Кабелі") }.font(.footnote).foregroundStyle(Tone.soft)
                Slider(value: $depth).tint(Tone.amber).accessibilityLabel("Видимість кабелів")
            }
            Button { gallery = true } label: { Label(shots > 0 ? "Фото до штукатурки: \(shots)" : "Фото цієї стіни ще немає", systemImage: "photo.on.rectangle") }.buttonStyle(SideButton()).disabled(shots == 0)
        }.card(14)
    }

    // MARK: приховані роботи

    private var hiddenCard: some View {
        VStack(spacing: 12) {
            Text(eye.tie == nil ? "Фото можна прив'язати до стіни за двома кутами або вибрати стіну вручну після знімка." : wallName ?? "Наведи камеру на стіну").font(.subheadline).foregroundStyle(Tone.ink).multilineTextAlignment(.center).fixedSize(horizontal: false, vertical: true)
            HStack(spacing: 10) {
                if eye.tie == nil { Button("Прив'язати") { wantsTie = true }.buttonStyle(SideButton()) }
                Button { take() } label: { if busy { ProgressView().tint(Tone.onAmber) } else { Label("Зняти", systemImage: "camera.fill") } }.buttonStyle(MainButton()).disabled(busy || !eye.trouble.isEmpty && eye.lost)
            }
        }.card(14)
    }
    private func take() {
        busy = true
        let l = eye.look
        eye.shoot { d in
            busy = false
            guard let d else { say("Фото не вийшло, спробуй ще раз"); return }
            shot = Shot(data: d, look: l)
        }
    }
}

private struct Cross: View {
    let color: Color, on: Bool
    var body: some View {
        ZStack {
            Circle().strokeBorder(color, lineWidth: 4).frame(width: 54, height: 54)
            Rectangle().fill(.white).frame(width: 24, height: 2.5)
            Rectangle().fill(.white).frame(width: 2.5, height: 24)
        }.shadow(color: .black.opacity(0.5), radius: 4).opacity(on ? 1 : 0.45).scaleEffect(on ? 1 : 0.55).allowsHitTesting(false).accessibilityHidden(true)
    }
}
struct Round: View {
    let icon: String, label: String
    let tap: () -> Void
    var body: some View {
        Button(action: tap) { Image(systemName: icon).font(.headline).foregroundStyle(.white).frame(width: 46, height: 46).background(.black.opacity(0.62), in: Circle()) }.accessibilityLabel(label)
    }
}
struct Pill: View {
    let text: String, icon: String
    var body: some View { Label(text, systemImage: icon).font(.subheadline.weight(.semibold)).foregroundStyle(.white).multilineTextAlignment(.center).padding(.horizontal, 14).padding(.vertical, 9).background(.black.opacity(0.7), in: Capsule()).transition(.opacity) }
}

/// Біля якої стіни стоїть людина.
struct WallPicker: View {
    @ObservedObject var site: Site
    @Binding var room: String
    @Binding var wall: Int
    let done: () -> Void
    @State private var level: Int?
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        let floors = Set(site.pack.rooms.map(\.floor)).sorted(), now = level ?? site.pack.room(room)?.floor ?? 1, w = site.pack.wall(room, wall)
        VStack(spacing: 12) {
            HStack { VStack(alignment: .leading) { Text("Біля якої ти стіни?").font(.title2.bold()).foregroundStyle(Tone.ink); Text("Торкнись стіни, обидва кути якої добре видно").font(.subheadline).foregroundStyle(Tone.soft) }; Spacer() }
            if floors.count > 1 { HStack { ForEach(floors, id: \.self) { f in Chip(title: f == -1 ? "Двір" : "\(f) поверх", on: f == now) { level = f } }; Spacer() } }
            PlanCanvas(drawing: PlanDrawing(pack: site.pack, floor: now, image: PlanImages.of(site, now), edge: site.pack.room(room)?.floor == now ? w : nil), tap: { at, _ in
                guard let r = site.pack.room(at: at, floor: now) else { return }
                let q = V3(at.x, at.y, 0)
                if let n = r.walls.min(by: { Pack.far(q, V3($0.a.x, $0.a.y, 0), V3($0.b.x, $0.b.y, 0)) < Pack.far(q, V3($1.a.x, $1.a.y, 0), V3($1.b.x, $1.b.y, 0)) }) { room = r.id; wall = n.id; done(); UISelectionFeedbackGenerator().selectionChanged() }
            })
            if let w, let r = site.pack.room(room) { Text("\(r.name), стіна \(w.no), довжина \(Say.metres(w.length))").font(.headline).foregroundStyle(Tone.ink) }
            Button("Це вона") { dismiss() }.buttonStyle(MainButton())
        }.padding(20).background(Tone.paper.ignoresSafeArea())
    }
}

/// Нове місце точки: рулеткою на об'єкті або туди, куди дивиться хрестик.
struct PlaceEditor: View {
    @ObservedObject var site: Site
    let point: Pack.Point
    let look: Eye.Look?
    let done: () -> Void
    @State private var h = ""
    @State private var x = ""
    @State private var right = false
    @Environment(\.dismiss) private var dismiss
    private var wall: Pack.Wall? { site.pack.wall(point.room, point.wall) }
    private var base: Pack.Point { site.pack.point(point.id) ?? point }
    var body: some View {
        let len = wall?.length ?? 0, vh = Say.number(h), vx = Say.number(x), good = vh.map { $0 >= 0 && $0 <= (wall?.h ?? 3) } ?? false && vx.map { $0 >= 0 && $0 <= len } ?? false
        VStack(alignment: .leading, spacing: 14) {
            Text(point.name).font(.title2.bold()).foregroundStyle(Tone.ink).lineLimit(1)
            HStack(spacing: 10) { field("Від підлоги, м", $h); field(right ? "Від правого кута, м" : "Від лівого кута, м", $x) }
            if let l = look, l.room == point.room, l.wall == point.wall {
                Button { h = Say.m(l.h); x = Say.m(right ? len - l.x : l.x) } label: { Label("Туди, куди дивиться хрестик", systemImage: "scope") }.buttonStyle(SideButton())
            }
            if case .none = site.work.shift(base) {} else { Button("Повернути, як на комп'ютері") { site.edit { $0.stop[point.id] = max(Work.now, $0.moves[point.id]?.t ?? 0) }; done(); dismiss() }.buttonStyle(SideButton()) }
            Text("План на комп'ютері оновиться сам, довжина кабелю перерахується.").font(.footnote).foregroundStyle(Tone.soft)
            HStack(spacing: 10) {
                Button("Скасувати") { dismiss() }.buttonStyle(SideButton())
                Button("Посунути") { if let vh, let vx { site.edit { $0.move(base, x: right ? len - vx : vx, h: vh) }; done(); dismiss() } }.buttonStyle(MainButton()).disabled(!good)
            }
        }
        .padding(20).frame(maxHeight: .infinity, alignment: .top).background(Tone.paper.ignoresSafeArea())
        .onAppear { right = point.x > len / 2; h = Say.m(point.h); x = Say.m(right ? len - point.x : point.x) }
    }
    private func field(_ t: String, _ v: Binding<String>) -> some View {
        VStack(alignment: .leading, spacing: 4) {
            Text(t).font(.footnote).foregroundStyle(Tone.soft)
            HStack(spacing: 4) {
                nudge("minus", v, -0.01)
                TextField("0,00", text: v).keyboardType(.decimalPad).multilineTextAlignment(.center).font(.title3.bold()).monospacedDigit().foregroundStyle(Tone.ink)
                nudge("plus", v, 0.01)
            }.padding(5).background(Tone.card, in: RoundedRectangle(cornerRadius: 13))
        }
    }
    private func nudge(_ i: String, _ v: Binding<String>, _ d: Double) -> some View {
        Button { v.wrappedValue = Say.m(max(0, (Say.number(v.wrappedValue) ?? 0) + d)) } label: { Image(systemName: i).font(.headline).foregroundStyle(Tone.petrol).frame(width: 40, height: 44) }.accessibilityLabel(d > 0 ? "Більше на сантиметр" : "Менше на сантиметр")
    }
}

/// Фото до штукатурки цієї стіни.
struct Before: View {
    @ObservedObject var site: Site
    let room: String, wall: Int
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        let l = site.shots(room, wall).reversed() as [Work.Photo]
        VStack(spacing: 12) {
            HStack { Text("До штукатурки").font(.title2.bold()).foregroundStyle(Tone.ink); Spacer(); Button("Готово") { dismiss() }.font(.headline).frame(minHeight: 44) }
            ScrollView { VStack(spacing: 16) { ForEach(l) { p in
                VStack(alignment: .leading, spacing: 5) {
                    if let i = UIImage(contentsOfFile: site.url(p.file).path) { Image(uiImage: i).resizable().scaledToFit().clipShape(RoundedRectangle(cornerRadius: 16)) }
                    Text([p.x > 0 ? "\(Say.metres(p.x)) від лівого кута" : "", Say.when(p.t), p.text].filter { !$0.isEmpty }.joined(separator: ", ")).font(.subheadline).foregroundStyle(Tone.soft)
                }
            } } }
        }.padding(20).background(Tone.paper.ignoresSafeArea())
    }
}

/// Фото прихованих робіт: стіна, групи, акт.
struct HiddenForm: View {
    @ObservedObject var site: Site
    let shot: Data
    let look: Eye.Look?
    let saved: () -> Void
    @State private var room: String
    @State private var wall: Int
    @State private var groups: Set<String>
    @State private var act = true
    @State private var stage: Int
    @State private var text = ""
    @Environment(\.dismiss) private var dismiss

    init(site: Site, shot: Data, look: Eye.Look?, room: String, saved: @escaping () -> Void) {
        self.site = site; self.shot = shot; self.look = look; self.saved = saved
        let r = look?.room ?? room
        _room = State(initialValue: r)
        _wall = State(initialValue: look?.wall ?? -1)
        let k = look.flatMap { l in site.pack.wall(l.room, l.wall).map { site.pack.keys(near: $0, l.x, l.h, in: l.room, reach: max(0.5, l.far * 0.4)) } } ?? []
        _groups = State(initialValue: Set(k))
        _stage = State(initialValue: min(2, site.pack.points.isEmpty ? 1 : max(1, site.stage)))
    }
    private var keys: [(key: String, name: String, color: String)] {
        var seen = Set<String>(), out: [(String, String, String)] = []
        for p in site.pack.points where p.room == room && !p.key.isEmpty && seen.insert(p.key).inserted { if let l = site.pack.line(p.key) { out.append((p.key, l.title + (l.no > 0 ? ", " + l.name.lowercased() : ""), l.color)) } }
        // Транзитні лінії цієї стіни.
        for k in groups where seen.insert(k).inserted { out.append((k, site.pack.line(k)?.title ?? "Слабкострумова", site.pack.line(k)?.color ?? "#0b6470")) }
        return out.sorted { (groups.contains($0.0) ? 0 : 1, $0.1) < (groups.contains($1.0) ? 0 : 1, $1.1) }.map { (key: $0.0, name: $0.1, color: $0.2) }
    }
    var body: some View {
        let r = site.pack.room(room), w = site.pack.wall(room, wall), l = groups.count == 1 ? groups.first.flatMap { site.pack.line($0) } : nil
        VStack(spacing: 0) {
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if let i = UIImage(data: shot) { Image(uiImage: i).resizable().scaledToFill().frame(maxWidth: .infinity).frame(height: 330).clipped() }
                    VStack(alignment: .leading, spacing: 14) {
                        HStack(spacing: 10) {
                            Menu { ForEach(site.pack.rooms) { x in Button(x.name) { if room != x.id { room = x.id; wall = -1; groups = [] } } } } label: { choice(r?.name ?? "Кімната") }
                            Menu { Button("Без стіни") { wall = -1 }; ForEach(r?.walls ?? []) { x in Button("Стіна \(x.no), \(Say.metres(x.length))") { wall = x.id } } } label: { choice(w.map { "Стіна \($0.no)" } ?? "Без стіни") }
                        }
                        if !keys.isEmpty { Flow(spacing: 8) { ForEach(keys, id: \.key) { k in Chip(title: k.name, on: groups.contains(k.key)) { if groups.contains(k.key) { groups.remove(k.key) } else { groups.insert(k.key) } } } } }
                        if l != nil || (look != nil && look?.wall == wall) {
                            VStack(spacing: 9) {
                                if let l, !l.cable.isEmpty { fact("Кабель", l.cable) }
                                if let k = look, k.wall == wall, let w { fact(k.x <= w.length / 2 ? "Від лівого кута" : "Від правого кута", Say.metres(min(k.x, w.length - k.x))); fact("Висота", Say.metres(k.h)) }
                            }.card(14)
                        }
                        Picker("Етап", selection: $stage) { Text("Штроба").tag(1); Text("Кабель").tag(2); Text("Прилади").tag(3) }.pickerStyle(.segmented)
                        TextField("Підпис, якщо треба", text: $text).padding(12).background(Tone.card, in: RoundedRectangle(cornerRadius: 12))
                        Toggle("Додати до акта прихованих робіт", isOn: $act).tint(Tone.petrol).foregroundStyle(Tone.ink)
                    }.padding(.horizontal, 20)
                }.padding(.bottom, 12)
            }.ignoresSafeArea(edges: .top)
            HStack(spacing: 10) {
                Button("Перезняти") { dismiss() }.buttonStyle(SideButton())
                Button("Зберегти фото", action: save).buttonStyle(MainButton())
            }.padding(.horizontal, 20).padding(.vertical, 8)
        }.background(Tone.paper.ignoresSafeArea())
    }
    private func choice(_ t: String) -> some View {
        HStack { Text(t).font(.headline).lineLimit(1); Spacer(); Image(systemName: "chevron.up.chevron.down").font(.footnote.bold()) }.foregroundStyle(Tone.ink).padding(.horizontal, 13).frame(minHeight: 48).background(Tone.card, in: RoundedRectangle(cornerRadius: 12))
    }
    private func fact(_ a: String, _ b: String) -> some View { HStack { Text(a).foregroundStyle(Tone.soft); Spacer(); Text(b).bold().monospacedDigit().foregroundStyle(Tone.ink) }.font(.subheadline) }
    private func save() {
        let id = Work.newId(), f = "foto-\(id).jpg"
        do { try shot.write(to: site.url(f), options: .atomic) } catch { SiteStore.shared.failure = "Фото не збережено: " + error.localizedDescription; return }
        let same = look?.room == room && look?.wall == wall
        site.edit { $0.put(Work.Photo(id: id, file: f, room: room, text: text.trimmingCharacters(in: .whitespacesAndNewlines), wall: wall, stage: stage, x: same ? look!.x : 0, h: same ? look!.h : 0, hidden: act, groups: groups.sorted())) }
        saved()
        dismiss()
    }
}

/// Плашки в кілька рядків.
struct Flow: Layout {
    var spacing = 8.0
    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize { walk(proposal.width ?? 320, subviews) { _, _, _ in } }
    func placeSubviews(in b: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) { _ = walk(b.width, subviews) { s, p, z in s.place(at: CGPoint(x: b.minX + p.x, y: b.minY + p.y), proposal: ProposedViewSize(z)) } }
    private func walk(_ width: CGFloat, _ l: Subviews, _ put: (LayoutSubview, CGPoint, CGSize) -> Void) -> CGSize {
        var x = 0.0, y = 0.0, row = 0.0
        for s in l {
            var z = s.sizeThatFits(.unspecified)
            z.width = min(z.width, width)
            if x > 0, x + z.width > width { x = 0; y += row + spacing; row = 0 }
            put(s, CGPoint(x: x, y: y), z)
            x += z.width + spacing
            row = max(row, z.height)
        }
        return CGSize(width: width, height: y + row)
    }
}
