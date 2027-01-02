import CryptoKit
import SwiftUI

/// Один об'єкт у телефоні: проєкт із комп'ютера або власний обхід і журнал робіт.
@MainActor final class Site: ObservableObject, Identifiable {
    let uid: String
    let dir: URL
    @Published private(set) var pack: Pack
    @Published private(set) var work: Work
    /// Підпис пакунка; порожній – об'єкт створено тут і комп'ютер його ще не бачив.
    private(set) var packHash = ""
    private(set) var workHash = ""
    /// Документи, які треба скласти на комп'ютері.
    @Published var ask: Set<String>
    /// Проєкт видалено на комп'ютері.
    @Published var lost = false
    @Published var changed: Date
    nonisolated var id: String { uid }

    init?(_ dir: URL) {
        self.dir = dir
        uid = dir.lastPathComponent
        guard let d = try? Data(contentsOf: dir.appendingPathComponent("proekt.json")), let p = Pack(d) else { return nil }
        pack = p
        packHash = Self.hash(d)
        let w = try? Data(contentsOf: dir.appendingPathComponent("robota.json"))
        work = w.flatMap { Work($0) } ?? Work(uid: uid)
        workHash = w.map(Self.hash) ?? ""
        let o = J((try? Data(contentsOf: dir.appendingPathComponent(".stan.json"))) ?? Data("{}".utf8))!
        ask = Set(o.names("ask"))
        lost = o.b("lost")
        if o.b("local") { packHash = "" }
        changed = (try? dir.appendingPathComponent("robota.json").resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate
            ?? (try? dir.appendingPathComponent("proekt.json").resourceValues(forKeys: [.contentModificationDateKey]))?.contentModificationDate ?? .distantPast
    }

    nonisolated static func hash(_ d: Data) -> String { SHA256.hash(data: d).prefix(8).map { String(format: "%02x", $0) }.joined() }

    /// Зміна журналу одразу лягає на диск: додаток можуть закрити будь-якої миті.
    func edit(_ change: (inout Work) -> Void) {
        var w = work
        change(&w)
        guard w != work else { return }
        keep(w)
    }
    private func keep(_ w: Work) {
        var w = w
        w.uid = uid
        let d = w.data
        do { try d.write(to: dir.appendingPathComponent("robota.json"), options: .atomic) } catch { SiteStore.shared.failure = "Не збережено: " + error.localizedDescription }
        work = w
        workHash = Self.hash(d)
        changed = Date()
    }
    func merge(_ o: Work) { var w = work; w.merge(o); if w != work || workHash.isEmpty { keep(w) } }

    func take(_ d: Data) -> Bool {
        guard let p = Pack(d), (try? d.write(to: dir.appendingPathComponent("proekt.json"), options: .atomic)) != nil else { return false }
        if local { let old = pack; edit { $0.carry(from: old, to: p) } }
        pack = p
        packHash = Self.hash(d)
        lost = false
        state(local: false)
        // Старі картинки планів більше не потрібні.
        let keep = Set(p.floors.map(\.image))
        for f in files where f.hasPrefix("plan") && !keep.contains(f) { try? FileManager.default.removeItem(at: dir.appendingPathComponent(f)) }
        objectWillChange.send()
        return true
    }
    /// Дозняті кімнати додаються до власного плану, доки комп'ютер його не перебрав.
    func extend(_ rooms: [Scanned], walk: String) {
        guard local, let old = try? Data(contentsOf: dir.appendingPathComponent("proekt.json")) else { return }
        let d = LocalPack.make(uid: uid, title: pack.title, walk: walk, rooms: rooms, old: old)
        guard let p = Pack(d), (try? d.write(to: dir.appendingPathComponent("proekt.json"), options: .atomic)) != nil else { return }
        pack = p
        changed = Date()
    }
    func state(local: Bool? = nil) {
        let o: [String: Any] = ["ask": Array(ask).sorted(), "lost": lost, "local": local ?? packHash.isEmpty]
        try? JSONSerialization.data(withJSONObject: o).write(to: dir.appendingPathComponent(".stan.json"), options: .atomic)
    }

    var files: [String] { (try? FileManager.default.contentsOfDirectory(atPath: dir.path)) ?? [] }
    func url(_ file: String) -> URL { dir.appendingPathComponent((file as NSString).lastPathComponent) }
    func has(_ file: String) -> Bool { !file.isEmpty && FileManager.default.fileExists(atPath: url(file).path) }

    // MARK: що показувати

    /// Точки з урахуванням правок на об'єкті.
    var points: [Pack.Point] { pack.points.map { pack.placed($0, work) } }
    var clashes: [(point: Pack.Point, move: Work.Move)] { pack.points.compactMap { p in if case .clash(let m) = work.shift(p) { return (p, m) }; return nil } }
    var stage: Int { work.stage(pack.points) }
    func count(_ s: Int) -> Int { work.count(pack.points, s) }
    var local: Bool { packHash.isEmpty }
    /// Фото до штукатурки на цій стіні.
    func shots(_ room: String, _ wall: Int) -> [Work.Photo] { work.photos.filter { $0.room == room && $0.wall == wall } }
}

@MainActor final class SiteStore: ObservableObject {
    static let shared = SiteStore()
    @Published private(set) var sites: [Site] = []
    @Published var failure: String?
    /// Коли востаннє комп'ютер щось забрав або приніс.
    @Published var last: Date?
    static let root = ScanStore.documents.appendingPathComponent("Об'єкти", isDirectory: true)

    private init() { load() }
    func load() {
        try? FileManager.default.createDirectory(at: Self.root, withIntermediateDirectories: true)
        let all = (try? FileManager.default.contentsOfDirectory(at: Self.root, includingPropertiesForKeys: nil, options: .skipsHiddenFiles)) ?? []
        sites = all.filter(\.hasDirectoryPath).compactMap { Site($0) }.sorted { $0.changed > $1.changed }
    }
    func site(_ uid: String) -> Site? { sites.first { $0.uid == uid } }

    /// Новий об'єкт, зібраний на телефоні: план є одразу, комп'ютер додасть електрику.
    func make(_ pack: Data, uid: String) throws -> Site {
        let dir = Self.root.appendingPathComponent(uid, isDirectory: true)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        try pack.write(to: dir.appendingPathComponent("proekt.json"), options: .atomic)
        try JSONSerialization.data(withJSONObject: ["local": true, "ask": [String]()] as [String: Any]).write(to: dir.appendingPathComponent(".stan.json"))
        guard let s = Site(dir) else { throw CocoaError(.fileReadCorruptFile) }
        s.edit { $0.uid = uid }
        sites.removeAll { $0.uid == uid }
        sites.insert(s, at: 0)
        return s
    }
    func remove(_ s: Site) {
        do { try FileManager.default.removeItem(at: s.dir) } catch { failure = "Не видалено: " + error.localizedDescription; return }
        sites.removeAll { $0.uid == s.uid }
        // Комп'ютер не повинен повернути те, що прибрали навмисне.
        var gone = UserDefaults.standard.stringArray(forKey: "skip") ?? []
        gone.append(s.uid)
        UserDefaults.standard.set(gone, forKey: "skip")
    }
    var skipped: [String] { UserDefaults.standard.stringArray(forKey: "skip") ?? [] }
    /// Повертає всі прибрані об'єкти під час наступного зв'язку.
    func restore() { UserDefaults.standard.removeObject(forKey: "skip"); objectWillChange.send() }

    // MARK: обмін із комп'ютером

    /// Стан для комп'ютера: що тут є і чого бракує.
    func state() -> Data {
        let list: [[String: Any]] = sites.map { ["uid": $0.uid, "pack": $0.packHash, "work": $0.workHash, "files": $0.files.filter { $0.hasPrefix("plan") || $0.hasPrefix("doc-") }, "ask": Array($0.ask).sorted()] }
            + skipped.map { ["uid": $0, "pack": "", "work": "", "files": [String](), "ask": [String](), "skip": true] }
        let o: [String: Any] = ["app": "voltum", "v": 1, "name": UIDevice.current.name, "projects": list]
        return (try? JSONSerialization.data(withJSONObject: o)) ?? Data()
    }
    func get(_ path: [String]) -> Data? {
        if path == ["state"] { return state() }
        if path.count == 2, path[1] == "work" { return site(path[0])?.work.data }
        return nil
    }
    func put(_ path: [String], _ file: URL) -> Bool {
        guard let first = path.first, !first.isEmpty, !first.hasPrefix("."), !first.contains("/") else { return false }
        last = Date()
        if path == ["list"] {
            guard let d = try? Data(contentsOf: file), let l = (try? JSONSerialization.jsonObject(with: d)) as? [[String: Any]] else { return false }
            let known = Set(l.compactMap { $0["uid"] as? String })
            for s in sites where !s.local { let gone = !known.contains(s.uid); if s.lost != gone { s.lost = gone; s.state() } }
            return true
        }
        guard path.count >= 2 else { return false }
        let dir = Self.root.appendingPathComponent(first, isDirectory: true)
        switch path[1] {
        case "pack":
            guard let d = try? Data(contentsOf: file), d.count < 60_000_000 else { return false }
            if let s = site(first) { return s.take(d) }
            guard Pack(d) != nil, (try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)) != nil,
                  (try? d.write(to: dir.appendingPathComponent("proekt.json"), options: .atomic)) != nil, let s = Site(dir) else { return false }
            s.edit { $0.uid = first }
            sites.insert(s, at: 0)
            return true
        case "work":
            guard let s = site(first), let d = try? Data(contentsOf: file), let w = Work(d) else { return false }
            s.merge(w)
            return true
        case "file":
            guard path.count == 3 else { return false }
            let name = (path[2] as NSString).lastPathComponent
            guard name.hasPrefix("plan") || name.hasPrefix("doc-") else { return false }
            let to = dir.appendingPathComponent(name)
            do {
                try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
                if FileManager.default.fileExists(atPath: to.path) { try FileManager.default.removeItem(at: to) }
                try FileManager.default.moveItem(at: file, to: to)
            } catch { return false }
            if let s = site(first), name.hasPrefix("doc-") {
                s.ask.remove(String(name.dropFirst(4).dropLast(4)))
                s.state()
                s.objectWillChange.send()
            }
            return true
        default: return false
        }
    }
    /// Фото й голос кожного об'єкта – для передачі на комп'ютер, разом з обходами кімнат.
    func scans() -> [Scan] {
        ScanStore.all() + sites.filter { !$0.lost }.map {
            Scan(folder: $0.dir, date: .distantPast, alias: "~" + $0.uid, only: { $0.hasPrefix("foto-") || $0.hasPrefix("golos-") })
        }
    }

    /// Сервер працює у своїй черзі, а дані живуть у головній.
    nonisolated static func connect() {
        ScanStore.root = ScanStore.documents.appendingPathComponent("Обходи", isDirectory: true)
        try? FileManager.default.createDirectory(at: ScanStore.root, withIntermediateDirectories: true)
        func main<T>(_ f: @MainActor () -> T) -> T { Thread.isMainThread ? MainActor.assumeIsolated(f) : DispatchQueue.main.sync { MainActor.assumeIsolated(f) } }
        WebServer.kind = ServerKind(port: 8081, service: "_voltum._tcp", title: "VOLTUM", scans: { main { shared.scans() } },
                                    get: { p in main { shared.get(p) } }, put: { p, f in main { shared.put(p, f) } })
    }
}
