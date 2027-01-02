import Foundation
// Спільний проєкт: файли, які написала програма Windows, читає телефон; прив'язка плану до кімнати.
func need(_ ok: Bool, _ what: String) { print((ok ? "ok " : "FAIL ") + what); if !ok { exit(1) } }
let dir = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "Tests/site"
func read(_ n: String) -> Data { FileManager.default.contents(atPath: dir + "/" + n) ?? Data() }
guard let pack = Pack(read("proekt.json")) else { need(false, "пакунок не читається"); exit(1) }
need(pack.rooms.count == 3 && pack.points.count > 15 && pack.lines.count > 5 && pack.cables.count > 20 && pack.boards.first!.mods.count > 5, "пакунок: кімнат \(pack.rooms.count), точок \(pack.points.count), трас \(pack.cables.count)")
need(pack.points.filter { $0.wall >= 0 }.allSatisfy { p in let w = pack.wall(p.room, p.wall)!, q = w.point(p.x); return abs(q.x - p.at.x) + abs(q.y - p.at.y) < 0.01 }, "точки стоять на своїх стінах")
for r in pack.rooms { for w in r.walls { let m = w.point(w.length / 2) + w.inward * 0.1; need(r.holds(m), "нормаль стіни \(w.no) дивиться в кімнату \(r.name)"); } }
need(pack.rooms.allSatisfy { $0.holds($0.middle) }, "середина кімнати всередині")

// Журнал: читання, запис без утрат, злиття.
guard let w0 = Work(read("robota.json")) else { need(false, "журнал не читається"); exit(1) }
need(w0.notes.count > 0 && w0.photos.count > 0 && w0.done.count > 0 && w0.meas.count > 0, "журнал з комп'ютера: нотаток \(w0.notes.count), фото \(w0.photos.count)")
need(Work(w0.data) == w0 && Work(w0.data)!.data == w0.data, "запис і читання без утрат")
var a = w0, b = w0
let p = pack.points.first { $0.kind == "sock" && $0.wall >= 0 }!, line = pack.line(p.key)!
a.set(p.id, 3, true); b.set(p.id, 4, true); b.put(Work.Note(id: "x", room: p.room, text: "нова")); a.measure(line.key, "ln", ">500"); a.drop(w0.photos[0].id)
var ab = a, ba = b; ab.merge(b); ba.merge(a)
need(ab == ba && ab.has(p.id, 3) && ab.has(p.id, 4) && ab.photos.count == w0.photos.count - 1, "злиття з двох боків однакове")
var again = ab; again.merge(a); need(again == ab && again.data == ab.data, "повторне злиття нічого не міняє")
let f = Work.fields(line)
need(Work.verdict(">500", f[0]) == true && Work.verdict("0,2", f[0]) == false && Work.verdict("1,44", f[3]) == true && Work.verdict("1,5", f[3]) == false && Work.verdict("", f[0]) == nil && Work.verdict(">300", f[4]) == false, "висновки вимірів")

// Посунута точка.
var m = Work(uid: "m"); need(m.shift(p) == .none, "точка на місці")
m.move(p, x: p.x + 0.2, h: p.h + 0.15)
if case .waiting(let q) = m.shift(p) { need(abs(q.h - p.h - 0.15) < 0.001 && q.bh == p.h, "рух чекає на комп'ютер") } else { need(false, "рух загубився") }
need(abs(pack.placed(p, m).at.x - pack.wall(p.room, p.wall)!.point(p.x + 0.2).x) < 0.001, "точка на плані посунулася")
var other = p; other.h = p.h + 0.5
if case .clash = m.shift(other) { need(true, "розбіжність помічено") } else { need(false, "розбіжність") }
var mine = m; mine.settle(other, mine: true); if case .waiting(let q) = mine.shift(other) { need(q.bh == other.h && abs(q.h - p.h - 0.15) < 0.001, "лишаємо місце з телефона") } else { need(false, "рішення: телефон") }
m.settle(other, mine: false); need(m.shift(other) == .none, "лишаємо місце з комп'ютера")

// Прив'язка: кімната повернута й зсунута, телефон почав не з кута.
let room = pack.room(p.room)!, wall = pack.wall(p.room, p.wall)!
for (turn, shift) in [(0.0, V3(0, 0, 0)), (1.1, V3(3, -1.4, 2)), (-2.7, V3(-5, 0.2, 9))] {
    func real(_ q: Spot, _ h: Double) -> V3 { V3(q.x * cos(turn) - q.y * sin(turn) + shift.x, h + shift.y, q.x * sin(turn) + q.y * cos(turn) + shift.z) }
    let t = Tie(a: wall.a, b: wall.b, wa: real(wall.a, 0), wb: real(wall.b, 0))!
    func d(_ x: V3, _ y: V3) -> Double { let v = x - y; return (v.x * v.x + v.y * v.y + v.z * v.z).squareRoot() }
    need(pack.points.allSatisfy { d(t.world($0.at, $0.h), real($0.at, $0.h)) < 1e-6 } && abs(t.gap) < 1e-9, "прив'язка, поворот \(turn)")
    let back = t.plan(real(room.middle, 1.5)); need(abs(back.at.x - room.middle.x) < 1e-6 && abs(back.h - 1.5) < 1e-6 && pack.room(at: back.at, floor: room.floor)?.id == room.id, "камера на плані")
    // Камера дивиться на точку з середини кімнати.
    let eye = real(room.middle, 1.5), v = real(p.at, p.h) - eye, hit = room.look(from: V3(back.at.x, back.at.y, back.h), dir: t.plan(dir: v))
    need(hit?.wall.id == wall.id && abs(hit!.x - p.x) < 1e-6 && abs(hit!.h - p.h) < 1e-6, "погляд влучає в стіну й точку")
    // Руку ведуть неточно: площини стін і підлоги виправляють кут.
    let i = room.walls.firstIndex { $0.id == wall.id }!, prev = room.walls.first { abs($0.b.x - wall.a.x) + abs($0.b.y - wall.a.y) < 0.01 }!
    _ = i
    let planes = [wall, prev].map { q in Tie.Plane(p: real(q.point(q.length / 2), 1), n: real(q.inward, 0) - real(.zero, 0)) }
    let c = Tie.corner(real(wall.a, 0) + V3(0.06, 0.05, -0.05), planes, floor: shift.y); need(c.exact && d(c.at, real(wall.a, 0)) < 1e-6, "кут за площинами стін")
    let one = Tie.corner(real(wall.a, 0) + V3(0.03, 0.02, 0.02), [planes[0]], floor: shift.y); need(!one.exact, "одна стіна – кут неточний")
}
let near = pack.cable(near: wall, p.x, p.h + 0.3, in: p.room); need(near != nil && near!.far < 0.02, "над розеткою кабель: \(near.map { Say.m($0.far) } ?? "ні")")
need((pack.cable(near: wall, min(wall.length, p.x + 0.9), 1.2, in: p.room)?.far ?? 1) > 0.3, "збоку вільно")
need(pack.keys(near: wall, p.x, p.h, in: p.room, reach: 0.6).contains(p.key), "лінії біля фото")
need(Say.rooms(8) == "8 кімнат" && Say.rooms(2) == "2 кімнати" && Say.rooms(21) == "21 кімната" && Say.points(11) == "11 точок" && Say.m(0.3) == "0,30", "слова й числа")

// Обхід без комп'ютера: Г-подібна кімната, стіни в довільному порядку й напрямку.
let l: [Spot] = [Spot(0, 0), Spot(5, 0), Spot(5, 3), Spot(2, 3), Spot(2, 5), Spot(0, 5)]
var s1 = Scanned(dir: "Приміщення 1", name: "Вітальня", floor: 1, area: 19)
for (i, k) in [3, 0, 5, 1, 4, 2].enumerated() { let a = l[k], b = l[(k + 1) % 6]; s1.walls.append(.init(a: i % 2 == 0 ? a : b, b: i % 2 == 0 ? b : a, h: 2.7)) }
s1.holes = [.init(kind: "windows", at: Spot(1.5, 0.05), w: 1.2, low: 0.9, h: 1.4), .init(kind: "doors", at: Spot(4.97, 2), w: 0.9, low: 0, h: 2.05)]
s1.outline = l.reversed()
var s2 = Scanned(dir: "Приміщення 2", name: "Коридор", floor: 2, area: 4); s2.walls = [.init(a: Spot(5.1, 0), b: Spot(7.1, 0), h: 2.7), .init(a: Spot(7.1, 2), b: Spot(7.1, 0), h: 2.7), .init(a: Spot(5.1, 2), b: Spot(7.1, 2), h: 2.7), .init(a: Spot(5.1, 0), b: Spot(5.1, 2), h: 2.7)]
let made = LocalPack.make(uid: "n1", title: "Садова 5", walk: "w9", rooms: [s1]), one = Pack(made)!, two = Pack(LocalPack.make(uid: "n1", title: "Садова 5", walk: "w9", rooms: [s2], old: made))!
need(one.rooms.count == 1 && two.rooms.count == 2 && two.floors.map(\.id) == [1, 2] && two.floors[0].walk == "w9" && two.title == "Садова 5", "власний план росте")
for r in two.rooms { for w in r.walls { need(r.holds((w.a + w.b) / 2 + w.inward * 0.1), "стіна \(w.no) дивиться всередину: \(r.name)") } }
let lr = two.rooms[0], win = lr.walls.first { $0.holes.contains { $0.kind == "windows" } }!, door = lr.walls.first { $0.holes.contains { $0.kind == "doors" } }!
need(abs(win.point(win.holes[0].x + 0.6).x - 1.5) < 0.01 && win.holes[0].bottom == 0.9 && abs(door.point(door.holes[0].x + 0.45).y - 2) < 0.01 && Set(lr.walls.map(\.no)).count == 6, "вікно й двері на своїх стінах")
need(abs(two.rooms[1].poly.count - 4) == 0, "контур зі стін: \(two.rooms[1].poly.count)")
// Комп'ютер дав тим самим стінам інші номери: фото лишається на своїй.
var np = two; np.rooms[0].walls = two.rooms[0].walls.reversed().enumerated().map { i, w in var q = w; q.id = i; return q }
var j = Work(uid: "n1"); j.put(Work.Photo(id: "f", file: "foto-f.jpg", room: lr.id, wall: win.id, x: 1.2, h: 1)); j.carry(from: two, to: np)
let nw = np.wall(lr.id, j.photos[0].wall)!; need(nw.no == win.no && abs(j.photos[0].x - 1.2) < 0.01, "фото на тій самій стіні")
print("SITE TEST OK")
