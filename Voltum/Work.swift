import Foundation

/// Журнал робіт об'єкта. Формат спільний із Windows/Site.cs; злиття не залежить від порядку, тому позначки з телефона й комп'ютера не губляться.
struct Work: Equatable {
    struct Value: Equatable { var v = "", t: Int64 = 0 }
    struct Note: Identifiable, Equatable { var id = "", room = "", text = "", voice = "", t: Int64 = 0, x = 0.0, y = 0.0, client = false, photos: [String] = [] }
    struct Photo: Identifiable, Equatable { var id = "", file = "", room = "", text = "", t: Int64 = 0, wall = -1, stage = 0, x = 0.0, h = 0.0, hidden = false, groups: [String] = [] }
    /// Точку посунули на об'єкті: h – висота, x – від лівого кута; bh, bx – де вона стояла.
    struct Move: Equatable { var h = 0.0, x = 0.0, bh = 0.0, bx = 0.0, t: Int64 = 0 }
    struct Field: Identifiable { var id = "", name = "", unit = "", low = true, limit = 0.0 }

    static let stages = ["Розмітка", "Штроби", "Кабель", "Прилади", "Перевірка"]
    static let jobs = ["Розмітка точок", "Штроби й підрозетники", "Прокладання кабелю", "Встановлення приладів", "Перевірка й виміри"]

    var uid = ""
    var done: [String: [Int64]] = [:], bought: [String: Int64] = [:], closed: [String: Int64] = [:]
    var meas: [String: Value] = [:], notes: [Note] = [], photos: [Photo] = [], moves: [String: Move] = [:]
    var stop: [String: Int64] = [:], gone: [String: Int64] = [:]

    static var now: Int64 { Int64(Date().timeIntervalSince1970 * 1000) }
    static func newId() -> String { String(UUID().uuidString.replacingOccurrences(of: "-", with: "").lowercased().prefix(16)) }

    init(uid: String = "") { self.uid = uid }
    init?(_ data: Data) {
        guard let j = J(data) else { return nil }
        uid = j.s("uid")
        func times(_ k: String) -> [String: Int64] { j.map(k).compactMapValues { ($0 as? NSNumber)?.int64Value } }
        for (k, v) in j.map("done") { done[k] = (v as? [Any] ?? []).map { ($0 as? NSNumber)?.int64Value ?? 0 } }
        bought = times("bought"); closed = times("closed"); stop = times("stop"); gone = times("gone")
        for (k, v) in j.map("meas") { if let x = (v as? [String: Any]).map({ J($0) }) { meas[k] = Value(v: x.s("v"), t: x.l("t")) } }
        for (k, v) in j.map("moves") { if let x = (v as? [String: Any]).map({ J($0) }) { moves[k] = Move(h: x.d("h"), x: x.d("x"), bh: x.d("bh"), bx: x.d("bx"), t: x.l("t")) } }
        notes = j.all("notes").map { Note(id: $0.s("id"), room: $0.s("room"), text: $0.s("text"), voice: $0.s("voice"), t: $0.l("t"), x: $0.d("x"), y: $0.d("y"), client: $0.b("client"), photos: $0.names("photos")) }
        photos = j.all("photos").map { Photo(id: $0.s("id"), file: $0.s("file"), room: $0.s("room"), text: $0.s("text"), t: $0.l("t"), wall: $0.i("wall", -1), stage: $0.i("stage"), x: $0.d("x"), h: $0.d("h"), hidden: $0.b("hidden"), groups: $0.names("groups")) }
        tidy()
    }

    /// Однаковий зміст дає однаковий файл: за ним комп'ютер бачить, чи щось змінилося.
    var data: Data {
        let o: [String: Any] = [
            "v": 1, "uid": uid, "done": done, "bought": bought, "closed": closed, "stop": stop, "gone": gone,
            "meas": meas.mapValues { ["v": $0.v, "t": $0.t] as [String: Any] },
            "moves": moves.mapValues { ["h": $0.h, "x": $0.x, "bh": $0.bh, "bx": $0.bx, "t": $0.t] as [String: Any] },
            "notes": notes.map { ["id": $0.id, "room": $0.room, "text": $0.text, "voice": $0.voice, "t": $0.t, "x": $0.x, "y": $0.y, "client": $0.client, "photos": $0.photos] as [String: Any] },
            "photos": photos.map { ["id": $0.id, "file": $0.file, "room": $0.room, "text": $0.text, "t": $0.t, "wall": $0.wall, "stage": $0.stage, "x": $0.x, "h": $0.h, "hidden": $0.hidden, "groups": $0.groups] as [String: Any] },
        ]
        return (try? JSONSerialization.data(withJSONObject: o, options: [.sortedKeys, .withoutEscapingSlashes])) ?? Data()
    }

    private static func later(_ a: Int64, _ b: Int64) -> Int64 { abs(b) > abs(a) || (abs(a) == abs(b) && b > a) ? b : a }
    private static func join(_ to: inout [String: Int64], _ from: [String: Int64]) { to.merge(from, uniquingKeysWith: later) }

    mutating func merge(_ o: Work) {
        for (k, v) in o.done {
            let mine = done[k] ?? []
            done[k] = Self.stages.indices.map { Self.later($0 < mine.count ? mine[$0] : 0, $0 < v.count ? v[$0] : 0) }
        }
        Self.join(&bought, o.bought); Self.join(&closed, o.closed); Self.join(&stop, o.stop); Self.join(&gone, o.gone)
        // Дві зміни в ту саму мить: обидва боки мають вибрати одне й те саме.
        meas.merge(o.meas) { a, b in a.t < b.t || (a.t == b.t && Array(a.v.utf16).lexicographicallyPrecedes(Array(b.v.utf16))) ? b : a }
        moves.merge(o.moves) { a, b in a.t < b.t ? b : a }
        for n in o.notes { if let i = notes.firstIndex(where: { $0.id == n.id }) { if notes[i].t < n.t { notes[i] = n } } else { notes.append(n) } }
        for p in o.photos { if let i = photos.firstIndex(where: { $0.id == p.id }) { if photos[i].t < p.t { photos[i] = p } } else { photos.append(p) } }
        tidy()
    }
    private mutating func tidy() {
        for (k, v) in done where v.count != Self.stages.count { done[k] = Self.stages.indices.map { $0 < v.count ? v[$0] : 0 } }
        notes.removeAll { (gone[$0.id] ?? .min) >= $0.t }
        photos.removeAll { (gone[$0.id] ?? .min) >= $0.t }
        notes.sort { ($0.t, $0.id) < ($1.t, $1.id) }
        photos.sort { ($0.t, $0.id) < ($1.t, $1.id) }
    }

    // MARK: етапи

    func has(_ point: String, _ stage: Int) -> Bool { (done[point].map { stage < $0.count && $0[stage] > 0 }) ?? false }
    mutating func set(_ point: String, _ stage: Int, _ on: Bool) {
        var a = done[point] ?? []
        while a.count < Self.stages.count { a.append(0) }
        if (a[stage] > 0) != on { a[stage] = on ? Self.now : -Self.now }
        done[point] = a
    }
    func count(_ points: [Pack.Point], _ stage: Int) -> Int { points.reduce(0) { $0 + (has($1.id, stage) ? 1 : 0) } }
    /// Етап, на якому зараз робота: перший не завершений.
    func stage(_ points: [Pack.Point]) -> Int { Self.stages.indices.first { count(points, $0) < points.count } ?? Self.stages.count - 1 }

    // MARK: нотатки, покупки, фото

    func shut(_ note: String) -> Bool { (closed[note] ?? 0) > 0 }
    mutating func shut(_ note: String, _ on: Bool) { closed[note] = on ? Self.now : -Self.now }
    func has(bought name: String) -> Bool { (bought[name] ?? 0) > 0 }
    mutating func buy(_ name: String, _ on: Bool) { bought[name] = on ? Self.now : -Self.now }
    mutating func drop(_ id: String) { gone[id] = Self.now; tidy() }
    mutating func put(_ n: Note) { var n = n; n.t = Self.now; notes.removeAll { $0.id == n.id }; notes.append(n); tidy() }
    mutating func put(_ p: Photo) { var p = p; p.t = Self.now; photos.removeAll { $0.id == p.id }; photos.append(p); tidy() }

    // MARK: виміри

    static func fields(_ l: Pack.Line) -> [Field] {
        var f = [Field(id: "ln", name: "Ізоляція L–N", unit: "МОм", low: true, limit: 0.5), Field(id: "lpe", name: "Ізоляція L–PE", unit: "МОм", low: true, limit: 0.5), Field(id: "npe", name: "Ізоляція N–PE", unit: "МОм", low: true, limit: 0.5),
                 Field(id: "loop", name: "Петля «фаза – нуль»", unit: "Ом", low: false, limit: l.loop)]
        if l.rcd { f += [Field(id: "rcdt", name: "ПЗВ, час вимикання", unit: "мс", low: false, limit: 300), Field(id: "rcdi", name: "ПЗВ, струм вимикання", unit: "мА", low: false, limit: Double(l.leak > 0 ? l.leak : 30))] }
        return f
    }
    func value(_ line: String, _ field: String) -> String { meas[line + "|" + field]?.v ?? "" }
    mutating func measure(_ line: String, _ field: String, _ v: String) { if value(line, field) != v { meas[line + "|" + field] = Value(v: v, t: Self.now) } }
    /// nil – не виміряно, інакше чи в межах.
    static func verdict(_ v: String, _ f: Field) -> Bool? {
        guard let n = Say.number(v) else { return nil }
        let over = v.hasPrefix(">")
        return f.low ? n >= f.limit || (over && n >= f.limit * 0.999) : !over && n <= f.limit
    }
    /// true – усе виміряно й у межах, false – щось погано, nil – ще не все.
    func state(_ l: Pack.Line) -> Bool? {
        let all = Self.fields(l).map { Self.verdict(value(l.key, $0.id), $0) }
        if all.contains(false) { return false }
        return all.contains { $0 == nil } ? nil : true
    }

    // MARK: посунуті точки

    enum Shift: Equatable { case none, waiting(Move), clash(Move) }
    /// Чи точку посунуто на об'єкті й чи не змінив її тим часом комп'ютер.
    func shift(_ p: Pack.Point) -> Shift {
        guard let m = moves[p.id], (stop[p.id] ?? 0) < m.t else { return .none }
        if abs(p.x - m.x) < 0.002, abs(p.h - m.h) < 0.002 { return .none }
        return abs(p.x - m.bx) < 0.003 && abs(p.h - m.bh) < 0.003 ? .waiting(m) : .clash(m)
    }
    mutating func move(_ p: Pack.Point, x: Double, h: Double) {
        let r = { (v: Double) in (v * 1000).rounded() / 1000 }
        if abs(p.x - x) < 0.001, abs(p.h - h) < 0.001 { if moves[p.id] != nil { stop[p.id] = Self.now }; return }
        moves[p.id] = Move(h: r(h), x: r(x), bh: p.h, bx: p.x, t: max(Self.now, (stop[p.id] ?? 0) + 1))
    }
    /// Рішення про розбіжність: mine – лишити місце з телефона.
    mutating func settle(_ p: Pack.Point, mine: Bool) {
        guard let m = moves[p.id] else { return }
        if mine { move(p, x: m.x, h: m.h) } else { stop[p.id] = m.t }
    }
}

extension Pack {
    /// Точка там, де вона стоїть насправді: з урахуванням правок на об'єкті.
    func placed(_ p: Point, _ w: Work) -> Point {
        let m: Work.Move
        switch w.shift(p) { case .none: return p; case .waiting(let x), .clash(let x): m = x }
        var q = p
        q.h = m.h; q.x = m.x
        if let wall = wall(p.room, p.wall) { q.at = wall.point(m.x) }
        return q
    }
}
