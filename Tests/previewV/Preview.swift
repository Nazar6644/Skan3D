import SwiftUI

/// Екрани VOLTUM з вигаданим проєктом, без камери й комп'ютера.
@main
struct PreviewV: App {
    let screen = UserDefaults.standard.string(forKey: "screen") ?? "home"
    init() {
        if screen != "empty" { MainActor.assumeIsolated { Self.fill() } }
        SiteStore.connect()
    }
    @MainActor private var site: Site { SiteStore.shared.sites[0] }
    /// Стіна з найбільшою кількістю точок – її й показуємо.
    @MainActor private var rich: (room: String, wall: Int, point: Pack.Point) {
        let p = site.pack.points.filter { $0.wall >= 0 && $0.kind != "panel" }, g = Dictionary(grouping: p) { "\($0.room)|\($0.wall)" }.values.max { $0.count < $1.count }!
        return (g[0].room, g[0].wall, g.sorted { $0.x < $1.x }[g.count / 2])
    }
    @MainActor private func camera(_ job: CameraJob, tied: Bool) -> some View {
        Eye.demo = Eye.Demo(room: rich.room, wall: rich.wall, back: 2.3, tied: tied)
        if job == .mark, tied { site.edit { $0.set(rich.point.id, 0, false) } }
        return CameraScreen(site: site, aim: CameraAim(job: job, point: job == .mark && tied ? rich.point.id : nil))
    }
    var body: some Scene {
        WindowGroup {
            switch screen {
            case "plan": HomeScreen(path: [.site(site.uid)])
            case "point": Held { PlanScreen(site: site, selected: .constant(rich.point.id), line: .constant(nil), back: {}, link: {}, mark: { _ in }) }
            case "jobs": HomeScreen(path: [.site(site.uid)], tab: .jobs)
            case "board": HomeScreen(path: [.site(site.uid)], tab: .board)
            case "more": HomeScreen(path: [.site(site.uid)], tab: .more)
            case "measure": HomeScreen(path: [.site(site.uid), .measure(site.uid, site.pack.lines.filter { $0.count > 0 }[1].key)])
            case "notes": HomeScreen(path: [.site(site.uid), .notes(site.uid)])
            case "docs": HomeScreen(path: [.site(site.uid), .docs(site.uid)])
            case "client": HomeScreen(path: [.site(site.uid), .client(site.uid)])
            case "note": NoteScreen(site: site, note: site.work.notes[0])
            case "link": LinkScreen()
            case "menu": CameraMenu(site: site) { _ in }
            case "wall": WallPicker(site: site, room: .constant(rich.room), wall: .constant(rich.wall)) {}
            case "tie": camera(.mark, tied: false)
            case "mark": camera(.mark, tied: true)
            case "xray": camera(.xray, tied: true)
            case "hidden": HiddenForm(site: site, shot: Self.photo(), look: Eye.Look(room: rich.room, wall: rich.wall, x: rich.point.x, h: rich.point.h, far: 1.4), room: rich.room) {}
            case "place": PlaceEditor(site: site, point: rich.point, look: Eye.Look(room: rich.room, wall: rich.wall, x: 1, h: 1, far: 2)) {}
            default: HomeScreen()
            }
        }
    }
    static func photo() -> Data {
        UIGraphicsImageRenderer(size: CGSize(width: 900, height: 1200)).image { c in
            UIColor(white: 0.66, alpha: 1).setFill(); c.fill(CGRect(x: 0, y: 0, width: 900, height: 1200))
            UIColor(white: 0.32, alpha: 1).setFill(); c.fill(CGRect(x: 430, y: 0, width: 46, height: 900))
            UIColor.orange.setFill(); c.cgContext.fillEllipse(in: CGRect(x: 405, y: 860, width: 96, height: 96))
        }.jpegData(compressionQuality: 0.8)!
    }
    @MainActor static func fill() {
        ScanStore.root = ScanStore.documents.appendingPathComponent("Обходи", isDirectory: true)
        let dir = ScanStore.documents.appendingPathComponent("Об'єкти/demo", isDirectory: true)
        try? FileManager.default.removeItem(at: dir)
        try! FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        let data = try! Data(contentsOf: Bundle.main.url(forResource: "demo", withExtension: "json")!), pack = Pack(data)!
        try! data.write(to: dir.appendingPathComponent("proekt.json"))
        var w = Work(uid: "demo")
        for (i, p) in pack.points.enumerated() { w.set(p.id, 0, i % 3 != 1); w.set(p.id, 1, true); if i % 5 != 0 { w.set(p.id, 2, true) } }
        for i in pack.bill.prefix(2) { w.buy(i.name, true) }
        let l = pack.lines.filter { $0.count > 0 }
        for (i, v) in ["500", ">500", "480"].enumerated() { w.measure(l[1].key, ["ln", "lpe", "npe"][i], v) }
        for (i, v) in ["500", "500", "0,2"].enumerated() { w.measure(l[0].key, ["ln", "lpe", "npe"][i], v) }
        for f in Work.fields(l[2]) { w.measure(l[2].key, f.id, f.low ? "500" : Say.m(f.limit * 0.6)) }
        let r = pack.rooms.filter { !$0.yard }.max { $0.area < $1.area }!, photo = "foto-demo1.jpg"
        try! Self.photo().write(to: dir.appendingPathComponent(photo))
        w.put(Work.Note(id: "n1", room: r.id, text: "Клієнт просить ще одну розетку біля холодильника", x: r.middle.x, y: r.middle.y, client: true, photos: [photo]))
        w.put(Work.Note(id: "n2", room: pack.rooms[0].id, text: "У штробі арматура: обійти ліворуч на 10 см", x: pack.rooms[0].middle.x, y: pack.rooms[0].middle.y))
        w.put(Work.Photo(id: "p1", file: photo, room: r.id, wall: r.walls[0].id, stage: 1, x: 1, h: 1.2, hidden: true, groups: [l[1].key]))
        if let p = pack.points.first(where: { $0.wall >= 0 && $0.kind == "sock" }) { var old = p; old.h += 0.15; w.move(old, x: p.x + 0.1, h: p.h + 0.3) }
        try! w.data.write(to: dir.appendingPathComponent("robota.json"))
    }
}
struct Held<V: View>: View {
    @ViewBuilder let view: V
    var body: some View { view.background(Tone.paper.ignoresSafeArea()) }
}
/// RoomPlan у симуляторі немає.
struct WalkScreen: View {
    let site: Site?, done: (String) -> Void
    init(site: Site?, done: @escaping (String) -> Void) { self.site = site; self.done = done }
    var body: some View { Text("Обхід") }
}
