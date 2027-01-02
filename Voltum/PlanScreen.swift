import SwiftUI

/// План поверху з точками. Дотик – подробиці точки, довгий дотик – нотатка в цьому місці.
struct PlanScreen: View {
    @ObservedObject var site: Site
    @Binding var selected: String?
    /// Показати лише одну групу: прийшли зі щита.
    @Binding var line: String?
    let back: () -> Void, link: () -> Void, mark: (String) -> Void
    @State private var kind = "sock"
    @State private var floor: Int?
    @State private var focus: Spot?
    @State private var draft: Work.Note?

    static let kinds = [("sock", "Розетки"), ("light", "Світло"), ("sw", "Вимикачі"), ("low", "Слабкострумові")]
    private var floors: [Pack.Floor] {
        let have = Set(site.pack.rooms.map(\.floor))
        let named = site.pack.floors.filter { have.contains($0.id) }
        return named.isEmpty ? have.sorted().map { Pack.Floor(id: $0, name: $0 == -1 ? "Двір" : "\($0) поверх") } : named
    }
    private var level: Int { floor ?? floors.first { $0.id > 0 }?.id ?? floors.first?.id ?? 1 }

    private func fits(_ p: Pack.Point) -> Bool {
        if let line { return p.key == line }
        switch kind {
        case "": return true
        case "sock": return p.kind == "sock" || p.kind == "box" || p.kind == "panel" || p.kind == "other"
        default: return p.kind == kind || p.kind == "panel"
        }
    }

    var body: some View {
        let pack = site.pack, here = Set(pack.rooms.filter { $0.floor == level }.map(\.id)), stage = site.stage
        let shown = site.points.filter { here.contains($0.room) && fits($0) }
        let open = site.work.notes.filter { !site.work.shut($0.id) }
        VStack(spacing: 10) {
            Head(title: pack.title, sub: pack.points.isEmpty ? Say.rooms(pack.rooms.count) : "\(Work.jobs[stage]): \(site.count(stage)) з \(pack.points.count)", back: back, link: link).padding(.horizontal, 20)
            chips
            PlanCanvas(drawing: PlanDrawing(pack: pack, floor: level, image: PlanImages.of(site, level), points: shown, selected: selected, done: Set(shown.filter { site.work.has($0.id, stage) }.map(\.id)), notes: open),
                       tap: { at, f in pick(at, f, shown, open) }, hold: { note($0) }, focus: focus)
                .overlay(alignment: .topTrailing) { if floors.count > 1 { levels } }
            if let p = shown.first(where: { $0.id == selected }) { card(p, stage) }
            else { Text(pack.points.isEmpty ? "Затисни місце на плані, щоб зробити нотатку" : "Торкнись точки, щоб побачити подробиці. Затисни місце на плані, щоб зробити нотатку").font(.footnote).foregroundStyle(Tone.soft).multilineTextAlignment(.center).padding(.horizontal, 30).padding(.bottom, 18) }
        }
        .padding(.top, 6)
        .onAppear {
            if line == nil, !site.pack.points.contains(where: { $0.kind == kind }) { kind = "" }
            if let p = selected.flatMap({ site.pack.point($0) }), !fits(p) { kind = "" }
            come(selected)
        }
        .onChange(of: line) { _, _ in come(nil) }
        .fullScreenCover(item: $draft) { NoteScreen(site: site, note: $0) }
    }

    /// Показує поверх, де стоїть вибране.
    private func come(_ id: String?) {
        let p = id.flatMap { i in site.points.first { $0.id == i } } ?? line.flatMap { k in site.points.first { $0.key == k } }
        if let p, let r = site.pack.room(p.room) { floor = r.floor }
    }

    private var chips: some View {
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 8) {
                if let line {
                    Button { self.line = nil } label: {
                        HStack(spacing: 8) { Text(site.pack.line(line)?.title ?? "Група"); Image(systemName: "xmark").font(.caption.bold()) }
                            .font(.subheadline.weight(.semibold)).foregroundStyle(Tone.onPetrol).padding(.horizontal, 14).frame(minHeight: 42).background(Tone.petrol, in: RoundedRectangle(cornerRadius: 12))
                    }.accessibilityLabel("Показати всі групи")
                } else if !site.pack.points.isEmpty {
                    ForEach(Self.kinds.filter { k in site.pack.points.contains { $0.kind == k.0 } }, id: \.0) { k in
                        Chip(title: k.1, on: kind == k.0) { kind = kind == k.0 ? "" : k.0; selected = nil }
                    }
                    Chip(title: "Усе", on: kind.isEmpty) { kind = "" }
                }
            }.padding(.horizontal, 20)
        }
    }
    private var levels: some View {
        VStack(spacing: 6) {
            ForEach(floors.reversed()) { f in
                Button { floor = f.id; selected = nil } label: {
                    Text(f.id == -1 ? "Двір" : "\(f.id)").font(.headline).foregroundStyle(f.id == level ? Tone.onPetrol : Tone.ink)
                        .frame(minWidth: 44, minHeight: 44).padding(.horizontal, f.id == -1 ? 8 : 0).background(f.id == level ? Tone.petrol : Tone.card, in: RoundedRectangle(cornerRadius: 12))
                }.accessibilityLabel(f.name.isEmpty ? "Поверх \(f.id)" : f.name)
            }
        }.padding(.trailing, 14)
    }

    private func card(_ p: Pack.Point, _ stage: Int) -> some View {
        let done = site.work.has(p.id, stage)
        return VStack(spacing: 10) {
            HStack(spacing: 13) {
                RoundedRectangle(cornerRadius: 3).fill(Tone.group(p.color)).frame(width: 7)
                VStack(alignment: .leading, spacing: 2) {
                    Text(p.name).font(.headline).foregroundStyle(Tone.ink).lineLimit(2)
                    Text(site.pack.where_(p)).font(.subheadline).foregroundStyle(Tone.soft)
                    Text(site.pack.feed(p)).font(.subheadline).foregroundStyle(Tone.soft)
                    if !p.note.isEmpty { Text(p.note).font(.footnote).foregroundStyle(Tone.soft).lineLimit(2) }
                    if case .waiting = site.work.shift(original(p)) { Text("Місце змінено на об'єкті").font(.footnote.weight(.semibold)).foregroundStyle(Tone.petrol) }
                    if case .clash = site.work.shift(original(p)) { Text("Місце змінили й на комп'ютері. Вибери правильне у «Зв'язку»").font(.footnote.weight(.semibold)).foregroundStyle(Ink.bad) }
                }.frame(maxWidth: .infinity, alignment: .leading)
                if p.kind != "panel" {
                    Button { mark(p.id) } label: {
                        VStack(spacing: 5) { Image(systemName: "scope").font(.title3); Text("На стіні").font(.footnote.weight(.semibold)) }
                            .foregroundStyle(Tone.onPetrol).frame(width: 86, height: 70).background(Tone.petrol, in: RoundedRectangle(cornerRadius: 14))
                    }
                }
            }.fixedSize(horizontal: false, vertical: true)
                Button { site.edit { $0.set(p.id, stage, !done) } } label: {
                HStack(spacing: 10) { Tick(on: done); Text(Work.facts[stage]).font(.subheadline.weight(.medium)).foregroundStyle(Tone.ink); Spacer() }.frame(minHeight: 40).contentShape(Rectangle())
            }.accessibilityAddTraits(done ? .isSelected : [])
        }
        .padding(14).background(Tone.card, in: RoundedRectangle(cornerRadius: 18)).padding(.horizontal, 12).padding(.bottom, 18)
    }
    private func original(_ p: Pack.Point) -> Pack.Point { site.pack.point(p.id) ?? p }

    private func pick(_ at: Spot, _ f: PlanFrame, _ shown: [Pack.Point], _ notes: [Work.Note]) {
        let q = f.px(at), draw = PlanDrawing(pack: site.pack, floor: level), off = PlanDrawing.badge(f) / f.scale
        func far(_ p: CGPoint) -> Double { hypot(p.x - q.x, p.y - q.y) }
        if let n = notes.filter({ site.pack.room($0.room)?.floor == level }).map({ n -> (Work.Note, Double) in let c = f.px(Spot(n.x, n.y)); return (n, far(CGPoint(x: c.x, y: c.y - 17))) }).min(by: { $0.1 < $1.1 }), n.1 < 22 { draft = n.0; return }
        let best = shown.map { ($0.id, far(f.px(draw.seat($0, off)))) }.min { $0.1 < $1.1 }
        withAnimation(.snappy) { selected = best.flatMap { $0.1 < 30 ? $0.0 : nil } }
    }
    private func note(_ at: Spot) {
        guard let r = site.pack.room(at: at, floor: level) else { return }
        draft = Work.Note(id: Work.newId(), room: r.id, x: at.x, y: at.y)
    }
}

struct Tick: View {
    let on: Bool
    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 7).fill(on ? Ink.good : .clear)
            if on { Image(systemName: "checkmark").font(.system(size: 13, weight: .bold)).foregroundStyle(Tone.card) } else { RoundedRectangle(cornerRadius: 7).strokeBorder(Tone.soft.opacity(0.7), lineWidth: 1.6) }
        }.frame(width: 26, height: 26).accessibilityHidden(true)
    }
}

extension Work {
    /// Що означає позначка кожного етапу.
    static let facts = ["Місце розмічено", "Підрозетник чи вивід готовий", "Кабель прокладено", "Прилад установлено", "Перевірено"]
}
extension Pack.Line {
    var title: String { no > 0 ? "Група \(no)" : name }
}
extension Pack {
    func where_(_ p: Point) -> String {
        let r = room(p.room)?.name ?? ""
        return p.wall < 0 ? (r.isEmpty ? "стеля" : r + ", стеля") : (r.isEmpty ? "" : r + ", ") + "висота \(Say.metres(p.h))"
    }
    func feed(_ p: Point) -> String {
        let l = line(p.key), cable = p.cable.isEmpty ? l?.cable ?? "" : p.cable
        let g = l.map { $0.no > 0 ? "Група \($0.no)" : $0.name } ?? (p.kind == "low" ? "Слабкострумова" : "")
        return [g, cable.isEmpty ? "" : "кабель " + cable].filter { !$0.isEmpty }.joined(separator: ", ")
    }
}
