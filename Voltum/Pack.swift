import Foundation

typealias Spot = SIMD2<Double>

/// Поблажливе читання JSON: бракує поля чи з'явилося нове – додаток працює далі.
struct J {
    let o: [String: Any]
    init(_ o: [String: Any]) { self.o = o }
    init?(_ d: Data) {
        // Файл із Windows може починатися з позначки порядку байтів.
        let clean = d.starts(with: [0xEF, 0xBB, 0xBF]) ? Data(d.dropFirst(3)) : d
        guard let x = (try? JSONSerialization.jsonObject(with: clean)) as? [String: Any] else { return nil }
        o = x
    }
    func s(_ k: String) -> String { o[k] as? String ?? "" }
    func d(_ k: String) -> Double { (o[k] as? NSNumber)?.doubleValue ?? 0 }
    func i(_ k: String, _ def: Int = 0) -> Int { (o[k] as? NSNumber)?.intValue ?? def }
    func l(_ k: String) -> Int64 { (o[k] as? NSNumber)?.int64Value ?? 0 }
    func b(_ k: String) -> Bool { (o[k] as? NSNumber)?.boolValue ?? false }
    func all(_ k: String) -> [J] { (o[k] as? [Any] ?? []).compactMap { ($0 as? [String: Any]).map { J($0) } } }
    func nums(_ k: String) -> [Double] { (o[k] as? [Any] ?? []).map { ($0 as? NSNumber)?.doubleValue ?? 0 } }
    func names(_ k: String) -> [String] { (o[k] as? [Any] ?? []).compactMap { $0 as? String } }
    func map(_ k: String) -> [String: Any] { o[k] as? [String: Any] ?? [:] }
    func at(_ k: String) -> Spot { let n = nums(k); return n.count > 1 ? Spot(n[0], n[1]) : .zero }
}

/// Проєкт, який склала програма на комп'ютері (Windows/Site.cs). Координати плану – метри, x праворуч, y донизу, спільні для поверху.
struct Pack {
    struct Client { var name = "", phone = "", address = "", contract = "", start = "", end = "" }
    /// walk – спільні координати першого обходу чи креслення на цьому поверсі: до них можна прив'язати нову кімнату.
    struct Floor: Identifiable { var id: Int; var name = "", image = "", at: [Double] = [], walk = "" }
    /// kind: doors, windows, openings. x – від лівого кута стіни.
    struct Hole { var kind = "", x = 0.0, w = 0.0, bottom = 0.0, h = 0.0 }
    /// a→b – зліва направо, якщо дивитися з кімнати.
    struct Wall: Identifiable {
        var id = 0, no = 0, a = Spot.zero, b = Spot.zero, h = 2.7, stuff = "", holes: [Hole] = []
        var length: Double { let v = b - a; return (v.x * v.x + v.y * v.y).squareRoot() }
        var along: Spot { let l = length; return l > 0 ? (b - a) / l : Spot(1, 0) }
        /// Усередину кімнати.
        var inward: Spot { let u = along; return Spot(-u.y, u.x) }
        func point(_ x: Double) -> Spot { a + along * x }
    }
    struct Thing { var name = "", corners: [Spot] = [], h = 0.0, low = 0.0 }
    struct Room: Identifiable { var id = "", name = "", floor = 1, area = 0.0, h = 2.7, yard = false, poly: [Spot] = [], walls: [Wall] = [], things: [Thing] = [] }
    /// kind: sock, sw, light, low, box, panel, other. wall = -1 – стеля.
    struct Point: Identifiable {
        var id = "", room = "", wall = -1, x = 0.0, h = 0.0, at = Spot.zero, name = "", kind = "", group = 0, key = "", color = "#0b6470", cable = "", places = 1, w = 0.08, t = 0.08, note = "", ip = 20
    }
    struct Line: Identifiable {
        var id: String { key }
        var no = 0, key = "", name = "", color = "", curve = "", device = "", cable = "", length = 0.0, board = 0, dark: [String] = [], count = 0, loop = 0.0, calc = 0.0, rcd = false, leak = 0, lay = ""
    }
    struct Cable { var group = 0, key = "", room = "", color = "", p: [SIMD3<Double>] = [] }
    struct Mod: Identifiable { var id = 0, rail = 0, pos = 0, w = 1, short = "", amp = "", name = "", what = "", no = 0, key = "", color = "" }
    struct Board: Identifiable { var id = 0, name = "", rails = 1, per = 12, place = "", mods: [Mod] = [] }
    struct Item: Identifiable { var id: String { name }; var name = "", count = "", unit = "" }
    struct Doc: Identifiable { var id = "", group = "", name = "", what = "" }

    var version = 1, uid = "", title = "", type = "flat", client = Client()
    var floors: [Floor] = [], rooms: [Room] = [], points: [Point] = [], lines: [Line] = [], cables: [Cable] = [], boards: [Board] = [], bill: [Item] = [], docs: [Doc] = []

    init() {}
    init?(_ data: Data) {
        guard let j = J(data), j.s("format") == "voltum-phone" else { return nil }
        version = j.i("v", 1); uid = j.s("uid"); title = j.s("title"); type = j.s("kind")
        let c = J(j.map("client"))
        client = Client(name: c.s("name"), phone: c.s("phone"), address: c.s("address"), contract: c.s("contract"), start: c.s("start"), end: c.s("end"))
        func spots(_ n: [Double]) -> [Spot] { stride(from: 0, to: n.count - 1, by: 2).map { Spot(n[$0], n[$0 + 1]) } }
        floors = j.all("floors").map { Floor(id: $0.i("no", 1), name: $0.s("name"), image: $0.s("image"), at: $0.nums("at"), walk: $0.s("walk")) }
        rooms = j.all("rooms").map { r in
            Room(id: r.s("id"), name: r.s("name"), floor: r.i("floor", 1), area: r.d("area"), h: r.d("h"), yard: r.b("yard"), poly: spots(r.nums("poly")),
                 walls: r.all("walls").map { w in
                     Wall(id: w.i("id"), no: w.i("no"), a: w.at("a"), b: w.at("b"), h: w.d("h"), stuff: w.s("stuff"),
                          holes: w.all("holes").map { Hole(kind: $0.s("k"), x: $0.d("x"), w: $0.d("w"), bottom: $0.d("b"), h: $0.d("h")) })
                 },
                 things: r.all("things").map { Thing(name: $0.s("n"), corners: spots($0.nums("c")), h: $0.d("h"), low: $0.d("low")) })
        }
        points = j.all("points").map {
            Point(id: $0.s("id"), room: $0.s("room"), wall: $0.i("wall", -1), x: $0.d("x"), h: $0.d("h"), at: $0.at("at"), name: $0.s("n"), kind: $0.s("k"), group: $0.i("g"), key: $0.s("key"),
                  color: $0.s("c"), cable: $0.s("cab"), places: max(1, $0.i("places", 1)), w: $0.d("w"), t: $0.d("t"), note: $0.s("note"), ip: $0.i("ip", 20))
        }
        lines = j.all("lines").map {
            Line(no: $0.i("no"), key: $0.s("key"), name: $0.s("n"), color: $0.s("c"), curve: $0.s("curve"), device: $0.s("dev"), cable: $0.s("cab"), length: $0.d("len"), board: $0.i("board"),
                 dark: $0.names("dark"), count: $0.i("count"), loop: $0.d("loop"), calc: $0.d("calc"), rcd: $0.b("rcd"), leak: $0.i("leak"), lay: $0.s("lay"))
        }
        cables = j.all("cables").map { c in
            let n = c.nums("p")
            return Cable(group: c.i("g"), key: c.s("key"), room: c.s("r"), color: c.s("c"), p: stride(from: 0, to: n.count - 2, by: 3).map { SIMD3(n[$0], n[$0 + 1], n[$0 + 2]) })
        }
        boards = j.all("boards").map { b in
            Board(id: b.i("id"), name: b.s("n"), rails: max(1, b.i("rails", 1)), per: max(1, b.i("per", 12)), place: b.s("where"), mods: b.all("mods").map {
                Mod(id: $0.i("id"), rail: $0.i("r"), pos: $0.i("p"), w: max(1, $0.i("w", 1)), short: $0.s("s"), amp: $0.s("a"), name: $0.s("n"), what: $0.s("d"), no: $0.i("no"), key: $0.s("key"), color: $0.s("c"))
            })
        }
        bill = j.all("bill").map { Item(name: $0.s("n"), count: $0.s("q"), unit: $0.s("u")) }
        docs = j.all("docs").map { Doc(id: $0.s("id"), group: $0.s("g"), name: $0.s("n"), what: $0.s("w")) }
    }

    func room(_ id: String) -> Room? { rooms.first { $0.id == id } }
    func wall(_ room: String, _ id: Int) -> Wall? { self.room(room)?.walls.first { $0.id == id } }
    func line(_ key: String) -> Line? { key.isEmpty ? nil : lines.first { $0.key == key } }
    func point(_ id: String) -> Point? { points.first { $0.id == id } }

    /// Силовий кабель, метрів.
    var metres: Int { Int(lines.reduce(0) { $0 + $1.length }.rounded()) }
    var groups: Int { lines.filter { $0.count > 0 }.count }
}

/// Слова й числа так, як їх пишуть українською.
enum Say {
    static func m(_ v: Double) -> String { String(format: "%.2f", v).replacingOccurrences(of: ".", with: ",") }
    static func one(_ v: Double) -> String { String(format: "%.1f", v).replacingOccurrences(of: ".", with: ",") }
    static func metres(_ v: Double) -> String { m(v) + " м" }
    static func many(_ n: Int, _ a: String, _ b: String, _ c: String) -> String {
        let d = n % 100, e = n % 10
        return "\(n) " + (d > 10 && d < 20 ? c : e == 1 ? a : (2...4).contains(e) ? b : c)
    }
    static func rooms(_ n: Int) -> String { many(n, "кімната", "кімнати", "кімнат") }
    static func floors(_ n: Int) -> String { many(n, "поверх", "поверхи", "поверхів") }
    static func points(_ n: Int) -> String { many(n, "точка", "точки", "точок") }
    static func number(_ s: String) -> Double? { Double(s.trimmingCharacters(in: CharacterSet(charactersIn: "> \u{a0}")).replacingOccurrences(of: ",", with: ".")) }
}
