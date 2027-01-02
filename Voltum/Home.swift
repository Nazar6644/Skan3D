import SwiftUI

/// Куди можна перейти всередині додатка.
enum Route: Hashable {
    case site(String), measure(String, String), notes(String), photos(String), docs(String), client(String)
    var uid: String { switch self { case .site(let u), .measure(let u, _), .notes(let u), .photos(let u), .docs(let u), .client(let u): return u } }
}

/// Об'єкти: те, що є на телефоні, працює і без зв'язку.
struct HomeScreen: View {
    @ObservedObject private var store = SiteStore.shared
    @ObservedObject private var server = WebServer.shared
    @State var path: [Route] = []
    var tab: SiteScreen.Tab = .plan
    @State var linking = false
    @State private var walking = false
    @State private var doomed: Site?

    var body: some View {
        NavigationStack(path: $path) {
            VStack(spacing: 0) {
                Head(title: "Об'єкти", link: { linking = true }).padding(.horizontal, 20).padding(.top, 6)
                ScrollView {
                    VStack(spacing: 14) {
                        if store.sites.isEmpty {
                            Nothing(icon: "house.and.flag", title: "Тут будуть твої об'єкти",
                                    text: server.paired ? "Відкрий VOLTUM на комп'ютері: проєкти прийдуть самі. Або обміряй новий об'єкт просто зараз." : "З'єднай телефон із VOLTUM на комп'ютері, і проєкти прийдуть самі. Або обміряй новий об'єкт просто зараз.")
                            if !server.paired { Button("З'єднати з комп'ютером") { linking = true }.buttonStyle(SideButton(on: true)) }
                        }
                        ForEach(store.sites) { s in
                            NavigationLink(value: Route.site(s.uid)) { SiteCard(site: s) }.buttonStyle(.plain)
                                .contextMenu { Button("Прибрати з телефона", systemImage: "trash", role: .destructive) { doomed = s } }
                        }
                        if !store.skipped.isEmpty { Button("Повернути прибрані об'єкти: \(store.skipped.count)") { store.restore() }.font(.subheadline).foregroundStyle(Tone.petrol).padding(.top, 6) }
                    }
                    .padding(.horizontal, 20).padding(.vertical, 12)
                }
                VStack(spacing: 8) {
                    Button { walking = true } label: { Label("Новий об'єкт", systemImage: "plus") }.buttonStyle(MainButton())
                    Text("Можна почати тут, без комп'ютера: план з'явиться після обходу кімнат").font(.footnote).foregroundStyle(Tone.soft).multilineTextAlignment(.center)
                }.padding(.horizontal, 20).padding(.bottom, 10)
            }
            .background(Tone.paper.ignoresSafeArea())
            .toolbar(.hidden, for: .navigationBar)
            .navigationDestination(for: Route.self) { r in
                if let s = store.site(r.uid) {
                    Group {
                        switch r {
                        case .site: SiteScreen(site: s, tab: tab)
                        case .measure(_, let key): MeasureScreen(site: s, key: key)
                        case .notes: NotesScreen(site: s)
                        case .photos: PhotosScreen(site: s)
                        case .docs: DocsScreen(site: s)
                        case .client: ClientScreen(site: s)
                        }
                    }
                    .background(Tone.paper.ignoresSafeArea()).toolbar(.hidden, for: .navigationBar)
                } else {
                    VStack { Nothing(icon: "questionmark.folder", title: "Об'єкта вже немає", text: "Його прибрали з телефона."); Button("До списку") { path = [] }.buttonStyle(SideButton()).padding(20) }
                }
            }
        }
        .tint(Tone.petrol)
        .sheet(isPresented: $linking) { LinkScreen() }
        .fullScreenCover(isPresented: $walking) { WalkScreen(site: nil) { uid in path = [.site(uid)] } }
        .confirmationDialog("Прибрати «\(doomed?.pack.title ?? "")» з телефона?", isPresented: Binding(get: { doomed != nil }, set: { if !$0 { doomed = nil } }), titleVisibility: .visible) {
            Button("Прибрати", role: .destructive) { if let d = doomed { store.remove(d) } }
        } message: { Text(doomed?.local == true ? "Комп'ютер цього об'єкта ще не отримав: план, нотатки й фото зникнуть назавжди." : "На комп'ютері все лишиться. Непереданих змін і фото з телефона вже не повернути.") }
        .alert("Не вийшло", isPresented: Binding(get: { store.failure != nil }, set: { if !$0 { store.failure = nil } })) { Button("Зрозуміло") {} } message: { Text(store.failure ?? "") }
        // Доки йде передача, екран не гасне: інакше iOS обірве зв'язок.
        .onChange(of: server.sending == nil) { _, idle in Awake.set("send", !idle) }
    }
}

struct SiteCard: View {
    @ObservedObject var site: Site
    var body: some View {
        let p = site.pack, n = p.points.count, stage = site.stage, floors = Set(p.rooms.map(\.floor)).count
        VStack(alignment: .leading, spacing: 0) {
            if let f = p.rooms.map(\.floor).min() {
                PlanThumb(drawing: PlanDrawing(pack: p, floor: f == -1 && floors > 1 ? 1 : f, image: PlanImages.of(site, f), names: false)).frame(height: 168).padding(.top, 10)
            }
            VStack(alignment: .leading, spacing: 9) {
                HStack(alignment: .firstTextBaseline) {
                    Text(p.title).font(.title3.bold()).foregroundStyle(Tone.ink).lineLimit(2)
                    Spacer()
                    Text("\(Say.rooms(p.rooms.count)), \(Say.floors(floors))").font(.footnote).foregroundStyle(Tone.soft)
                }
                if n > 0 {
                    Text("\(Say.points(n)), \(Say.many(p.groups, "група", "групи", "груп")), \(p.metres) м кабелю").font(.subheadline).foregroundStyle(Tone.ink)
                    Bar(share: Double(site.count(stage)) / Double(n))
                    HStack {
                        Text(Work.jobs[stage]).foregroundStyle(Tone.soft)
                        Spacer()
                        Text("\(site.count(stage)) з \(n)").monospacedDigit().foregroundStyle(Tone.soft)
                    }.font(.footnote)
                } else {
                    Text(site.local ? "Обміряно на телефоні. Електрику додаси на комп'ютері" : "Точок на плані ще немає").font(.subheadline).foregroundStyle(Tone.soft)
                }
                if site.lost { Label("На комп'ютері проєкт видалено", systemImage: "exclamationmark.triangle").font(.footnote).foregroundStyle(Ink.bad) }
                if !site.clashes.isEmpty { Label("Одне місце змінили двічі: \(site.clashes.count)", systemImage: "arrow.triangle.branch").font(.footnote).foregroundStyle(Ink.bad) }
            }.padding(16)
        }
        .background(Tone.card, in: RoundedRectangle(cornerRadius: 20))
        .accessibilityElement(children: .combine)
    }
}

/// Нерухомий маленький план.
struct PlanThumb: View {
    let drawing: PlanDrawing
    var body: some View { Canvas { ctx, size in drawing.draw(ctx, PlanFrame(drawing.rooms, size, pad: 10)) }.accessibilityHidden(true) }
}

/// Об'єкт: чотири розділи й камера посередині.
struct SiteScreen: View {
    enum Tab: String { case plan, jobs, board, more }
    @ObservedObject var site: Site
    @State var tab: Tab = .plan
    @State private var linking = false
    @State private var camera = false
    @State private var aim: CameraAim?
    @State private var picked: String?
    @State private var line: String?
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        VStack(spacing: 0) {
            Group {
                switch tab {
                case .plan: PlanScreen(site: site, selected: $picked, line: $line, back: { dismiss() }, link: { linking = true }, mark: { aim = CameraAim(job: .mark, point: $0) })
                case .jobs: JobsScreen(site: site, back: { dismiss() }, link: { linking = true })
                case .board: BoardScreen(site: site, back: { dismiss() }, link: { linking = true }, show: { line = $0; picked = nil; tab = .plan })
                case .more: MoreScreen(site: site, back: { dismiss() }, link: { linking = true })
                }
            }.frame(maxWidth: .infinity, maxHeight: .infinity)
            bottom
        }
        .sheet(isPresented: $linking) { LinkScreen() }
        .sheet(isPresented: $camera) { CameraMenu(site: site) { job in camera = false; DispatchQueue.main.asyncAfter(deadline: .now() + 0.35) { aim = CameraAim(job: job) } }.presentationDetents([.large]) }
        .fullScreenCover(item: $aim) { a in
            switch a.job {
            case .walk: WalkScreen(site: site) { _ in }
            case .note: NoteScreen(site: site, note: nil)
            default: CameraScreen(site: site, aim: a)
            }
        }
    }

    private var bottom: some View {
        HStack(alignment: .center, spacing: 0) {
            item(.plan, "План", "square.split.bottomrightquarter")
            item(.jobs, "Роботи", "checklist")
            Button { camera = true } label: {
                Image(systemName: "camera.fill").font(.title2).foregroundStyle(Tone.onAmber).frame(width: 62, height: 62).background(Tone.amber, in: Circle()).shadow(color: .black.opacity(0.22), radius: 7, y: 3)
            }.offset(y: -12).accessibilityLabel("Камера")
            item(.board, "Щит", "slider.vertical.3")
            item(.more, "Ще", "ellipsis")
        }
        .padding(.horizontal, 8).padding(.top, 4)
        .background(alignment: .top) { Tone.card.overlay(alignment: .top) { Tone.line.frame(height: 1) }.ignoresSafeArea(edges: .bottom) }
    }
    private func item(_ t: Tab, _ name: String, _ icon: String) -> some View {
        Button { tab = t } label: {
            VStack(spacing: 3) { Image(systemName: icon).font(.system(size: 21, weight: tab == t ? .semibold : .regular)).frame(height: 25); Text(name).font(.caption.weight(tab == t ? .semibold : .medium)) }
                .foregroundStyle(tab == t ? Tone.petrol : Tone.soft).frame(maxWidth: .infinity, minHeight: 54).contentShape(Rectangle())
        }.accessibilityAddTraits(tab == t ? .isSelected : [])
    }
}

enum CameraJob { case mark, hidden, xray, walk, note }
struct CameraAim: Identifiable { let id = UUID(); var job: CameraJob; var point: String? }

/// П'ять справ для камери.
struct CameraMenu: View {
    @ObservedObject var site: Site
    let go: (CameraJob) -> Void
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        VStack(alignment: .leading, spacing: 11) {
            HStack {
                Text("Що робимо?").font(.title.bold()).foregroundStyle(Tone.ink)
                Spacer()
                Button { dismiss() } label: { Image(systemName: "xmark").font(.headline).foregroundStyle(Tone.ink).frame(width: 44, height: 44).background(Tone.card, in: Circle()) }.accessibilityLabel("Закрити")
            }.padding(.bottom, 4)
            ScrollView {
                VStack(spacing: 11) {
                    row(.mark, "scope", "Розмітити точки", site.pack.points.isEmpty ? "Точок ще немає: їх ставлять на плані в комп'ютері" : "Розетки, вимикачі й кабелі видно на стіні на своїх висотах", !site.pack.points.isEmpty)
                    row(.hidden, "camera", "Зняти приховані роботи", "Фото штроби прив'язується до стіни й групи, стає в акт")
                    row(.xray, "eye", "Подивитись, що в стіні", site.pack.cables.isEmpty ? "Траси з'являться, коли комп'ютер порахує електрику" : "Після штукатурки: де йде кабель і де не можна свердлити", !site.pack.cables.isEmpty)
                    row(.walk, "viewfinder", "Обміряти кімнати", "Обхід без зупинок: кімнати самі стають на свої місця")
                    row(.note, "note.text", "Зробити нотатку", "Фото, голос або текст у потрібному місці плану")
                }
            }
        }
        .padding(20).background(Tone.paper.ignoresSafeArea())
    }
    private func row(_ j: CameraJob, _ icon: String, _ title: String, _ text: String, _ on: Bool = true) -> some View {
        Button { go(j) } label: {
            HStack(spacing: 15) {
                Image(systemName: icon).font(.title2).foregroundStyle(Tone.petrol).frame(width: 52, height: 52).background(Tone.paper, in: RoundedRectangle(cornerRadius: 14))
                VStack(alignment: .leading, spacing: 3) {
                    Text(title).font(.headline).foregroundStyle(Tone.ink)
                    Text(text).font(.subheadline).foregroundStyle(Tone.soft).multilineTextAlignment(.leading).fixedSize(horizontal: false, vertical: true)
                }
                Spacer(minLength: 0)
            }.padding(16).background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
        }.disabled(!on).opacity(on ? 1 : 0.55)
    }
}
