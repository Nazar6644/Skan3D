import SwiftUI

/// Щит: який апарат що вимикає, що виміряно.
struct BoardScreen: View {
    @ObservedObject var site: Site
    let back: () -> Void, link: () -> Void, show: (String) -> Void
    @State private var which: Int?
    @State private var picked: Int?

    var body: some View {
        let boards = site.pack.boards, b = boards.first { $0.id == which } ?? boards.first
        VStack(alignment: .leading, spacing: 12) {
            Head(title: "Щит", sub: b.map { "\($0.name), \(Say.many($0.rails, "ряд", "ряди", "рядів")) по \($0.per) модулів" } ?? site.pack.title, back: back, link: link).padding(.horizontal, 20)
            if boards.count > 1 {
                ScrollView(.horizontal, showsIndicators: false) { HStack(spacing: 8) { ForEach(boards) { x in Chip(title: x.name, on: x.id == b?.id) { which = x.id; picked = nil } } }.padding(.horizontal, 20) }
            }
            if let b, !b.mods.isEmpty {
                ScrollView { BoardView(board: b, picked: $picked, state: { m in site.pack.line(m.key).flatMap { site.work.state($0) } }).padding(.horizontal, 20) }
                if let m = b.mods.first(where: { $0.id == picked }) { card(m) }
                else { Text("Торкнись апарата, щоб побачити, що він вимикає").font(.footnote).foregroundStyle(Tone.soft).frame(maxWidth: .infinity).padding(.bottom, 20) }
            } else {
                Spacer()
                Nothing(icon: "slider.vertical.3", title: "Щита ще немає", text: "Програма на комп'ютері складе його з груп і автоматів.")
                Spacer()
            }
        }
        .padding(.top, 6)
        .onAppear { if picked == nil { picked = b?.mods.first { !$0.key.isEmpty }?.id } }
    }

    private func card(_ m: Pack.Mod) -> some View {
        let l = site.pack.line(m.key)
        return VStack(alignment: .leading, spacing: 5) {
            HStack(spacing: 9) {
                if l != nil { RoundedRectangle(cornerRadius: 3).fill(Tone.group(m.color)).frame(width: 8, height: 20) }
                Text(l?.title ?? [m.short, m.amp].filter { !$0.isEmpty }.joined(separator: " ")).font(.title3.bold()).foregroundStyle(Tone.ink)
                Spacer()
                if let l, let s = site.work.state(l) { Badge(text: s ? "Виміряно" : "Є зауваження", good: s) }
            }
            Text(l?.name ?? m.name).foregroundStyle(Tone.ink)
            if let l {
                Text([(l.device + " " + l.curve).trimmingCharacters(in: .whitespaces), l.cable.isEmpty ? "" : "кабель " + l.cable, l.length > 0 ? "\(Int(l.length.rounded())) м" : ""].filter { !$0.isEmpty }.joined(separator: ", ")).font(.subheadline).foregroundStyle(Tone.soft)
                Text("Точок: \(l.count)." + (l.dark.isEmpty ? "" : " Без струму буде: " + l.dark.joined(separator: ", "))).font(.subheadline).foregroundStyle(Tone.soft).lineLimit(4)
                HStack(spacing: 10) {
                    NavigationLink(value: Route.measure(site.uid, l.key)) { Text("Виміряти") }.buttonStyle(SideButton(on: true))
                    Button("Показати на плані") { show(l.key) }.buttonStyle(SideButton()).disabled(l.count == 0)
                }.padding(.top, 5)
            } else if !m.what.isEmpty { Text(m.what).font(.subheadline).foregroundStyle(Tone.soft) }
        }
        .padding(16).background(Tone.card, in: RoundedRectangle(cornerRadius: 18)).padding(.horizontal, 12).padding(.bottom, 18)
    }
}

struct Badge: View {
    let text: String
    let good: Bool?
    var body: some View {
        Text(text).font(.footnote.weight(.semibold)).lineLimit(1).foregroundStyle(good == true ? Ink.goodText : good == false ? Ink.bad : Tone.soft)
            .padding(.horizontal, 10).frame(minWidth: 74, minHeight: 28).background(good == true ? Ink.goodBack : good == false ? Ink.bad.opacity(0.14) : Tone.paper.opacity(0.8), in: RoundedRectangle(cornerRadius: 9))
    }
}

/// Рейки щита. Вузьких модулів багато – тоді щит гортається вбік.
struct BoardView: View {
    let board: Pack.Board
    @Binding var picked: Int?
    let state: (Pack.Mod) -> Bool?
    var body: some View {
        GeometryReader { g in
            let one = max(21.5, (g.size.width - 24) / Double(board.per))
            ScrollView(.horizontal, showsIndicators: false) {
                VStack(alignment: .leading, spacing: 18) {
                    ForEach(0..<board.rails, id: \.self) { r in
                        ZStack(alignment: .topLeading) {
                            Rectangle().fill(Tone.soft.opacity(0.35)).frame(width: one * Double(board.per), height: 16).offset(y: 41)
                            ForEach(board.mods.filter { $0.rail == r }) { m in cell(m, one).offset(x: one * Double(m.pos)) }
                        }.frame(width: one * Double(board.per), height: 98, alignment: .topLeading)
                    }
                }.padding(12)
            }
        }
        .frame(height: Double(board.rails) * 116 + 6)
        .background(Tone.card, in: RoundedRectangle(cornerRadius: 20))
    }
    private func cell(_ m: Pack.Mod, _ one: Double) -> some View {
        let on = m.id == picked, tint = m.key.isEmpty ? Tone.soft : Tone.group(m.color), s = state(m)
        return Button { withAnimation(.snappy) { picked = m.id } } label: {
            VStack(spacing: 3) {
                tint.frame(height: 9)
                Text(m.amp.isEmpty ? m.short : m.amp).font(.system(size: 10.5, weight: .bold)).lineLimit(1).minimumScaleFactor(0.6)
                if m.w > 1 { Text(m.amp.isEmpty ? "" : m.short).font(.system(size: 10)).lineLimit(1).minimumScaleFactor(0.6) }
                RoundedRectangle(cornerRadius: 2.5).fill(tint).frame(width: 10, height: 18)
                Spacer(minLength: 0)
                if m.no > 0 { Text("\(m.no)").font(.system(size: 11, weight: .bold)).foregroundStyle(tint) }
                if let s { Circle().fill(s ? Ink.good : Ink.bad).frame(width: 6, height: 6) }
            }
            .foregroundStyle(Tone.ink).padding(.bottom, 5).frame(width: one * Double(m.w) - 2, height: 98)
            .background(Tone.card).clipShape(RoundedRectangle(cornerRadius: 4))
            .overlay(RoundedRectangle(cornerRadius: 4).strokeBorder(on ? Tone.amber : Tone.line, lineWidth: on ? 3 : 1))
        }
        .accessibilityLabel([m.short, m.amp, m.no > 0 ? "група \(m.no)" : "", m.name].filter { !$0.isEmpty }.joined(separator: ", ")).accessibilityAddTraits(on ? .isSelected : [])
    }
}

/// Виміри групи великою клавіатурою: зручно в рукавицях і без зайвих полів.
struct MeasureScreen: View {
    @ObservedObject var site: Site
    @State var key: String
    @State private var field = 0
    @State private var fresh = true
    @Environment(\.dismiss) private var dismiss

    private var l: Pack.Line { site.pack.line(key) ?? Pack.Line() }
    private var fields: [Work.Field] { Work.fields(l) }
    private func put(_ v: String) { site.edit { $0.measure(key, fields[field].id, v) } }
    private var value: String { site.work.value(key, fields[min(field, fields.count - 1)].id) }

    var body: some View {
        let f = fields, over = f[min(field, f.count - 1)].low
        VStack(alignment: .leading, spacing: 10) {
            Head(title: l.title, sub: [l.name, (l.device + " " + l.curve).trimmingCharacters(in: .whitespaces), l.cable].filter { !$0.isEmpty }.joined(separator: ", "), back: { leave(); dismiss() })
            ScrollView {
                VStack(spacing: 0) {
                    ForEach(f.indices, id: \.self) { i in
                        let v = site.work.value(key, f[i].id), ok = Work.verdict(v, f[i])
                        Button { field = i; fresh = true } label: {
                            HStack(spacing: 10) {
                                VStack(alignment: .leading, spacing: 1) {
                                    Text(f[i].name).font(.subheadline.weight(.semibold)).foregroundStyle(Tone.ink)
                                    Text(f[i].limit <= 0 ? f[i].unit : (f[i].low ? "не менше " : "не більше ") + Self.nice(f[i].limit) + " " + f[i].unit).font(.footnote).foregroundStyle(Tone.soft)
                                }
                                Spacer(minLength: 4)
                                Text(v.isEmpty ? "–" : v).font(.title3.bold()).monospacedDigit().foregroundStyle(Tone.ink).lineLimit(1)
                                Badge(text: ok.map { $0 ? "Добре" : "Погано" } ?? "Чекає", good: ok)
                            }
                            .padding(.horizontal, 14).frame(minHeight: 60).background(i == field ? Tone.petrol.opacity(0.13) : .clear)
                        }.accessibilityAddTraits(i == field ? .isSelected : [])
                        if i < f.count - 1 { Tone.line.frame(height: 1) }
                    }
                }.background(Tone.card, in: RoundedRectangle(cornerRadius: 16)).clipShape(RoundedRectangle(cornerRadius: 16))
                Text(f.contains { Work.verdict(site.work.value(key, $0.id), $0) == false } ? "Значення поза межею. Знайди причину й виміряй ще раз: у протокол піде останнє." : "Межі пораховано з автомата й кабелю. Значення самі стають у протокол на комп'ютері.")
                    .font(.footnote).foregroundStyle(Tone.soft).frame(maxWidth: .infinity, alignment: .leading).padding(.top, 4)
            }
            if over { Button(value.hasPrefix(">") ? "Прибрати знак «більше ніж»" : "Більше, ніж показує прилад: >") { put(value.hasPrefix(">") ? String(value.dropFirst()) : ">" + value); fresh = false }.font(.subheadline.weight(.semibold)).foregroundStyle(Tone.petrol).frame(maxWidth: .infinity, minHeight: 36) }
            Grid(horizontalSpacing: 6, verticalSpacing: 6) {
                ForEach([["1", "2", "3"], ["4", "5", "6"], ["7", "8", "9"], [",", "0", "⌫"]], id: \.self) { row in
                    GridRow { ForEach(row, id: \.self) { k in pad(k) } }
                }
            }
            Button(next) { go() }.buttonStyle(MainButton())
        }
        .padding(.horizontal, 20).padding(.vertical, 6)
        .onAppear { field = f.firstIndex { Work.verdict(site.work.value(key, $0.id), $0) == nil } ?? 0 }
        .onDisappear { leave() }
    }
    static func nice(_ v: Double) -> String { v == v.rounded() ? String(Int(v)) : Say.m(v).replacingOccurrences(of: "0$", with: "", options: .regularExpression) }

    private func pad(_ k: String) -> some View {
        Button { press(k) } label: {
            Group { if k == "⌫" { Image(systemName: "delete.left") } else { Text(k) } }.font(.title2.weight(.semibold)).foregroundStyle(Tone.ink).frame(maxWidth: .infinity, minHeight: 50).background(Tone.card, in: RoundedRectangle(cornerRadius: 12))
        }.accessibilityLabel(k == "⌫" ? "Стерти" : k == "," ? "Кома" : k)
    }
    private func press(_ k: String) {
        UIImpactFeedbackGenerator(style: .light).impactOccurred()
        var v = fresh && k != "⌫" ? "" : value
        fresh = false
        if k == "⌫" { v = String(v.dropLast()) }
        else if k == "," { if !v.contains(",") { v += v.isEmpty || v == ">" ? "0," : "," } }
        else if v.filter(\.isNumber).count < 6 { v += k }
        put(v)
    }
    /// Наступна група того самого щита, де ще не все виміряно.
    private var after: Pack.Line? {
        let l = site.pack.lines.filter { $0.count > 0 && $0.board == self.l.board }
        guard let i = l.firstIndex(where: { $0.key == key }) else { return nil }
        return (l[(i + 1)...] + l[..<i]).first { site.work.state($0) == nil }
    }
    private var left: Int? { fields.indices.first { $0 > field && Work.verdict(site.work.value(key, fields[$0].id), fields[$0]) == nil } ?? (field + 1 < fields.count ? field + 1 : nil) }
    private var next: String { left != nil ? "Далі" : after.map { "Далі: \($0.title.lowercased())" } ?? "Готово" }
    private func go() {
        fresh = true
        if let left { field = left; return }
        leave()
        guard let after else { dismiss(); return }
        key = after.key
        field = 0
    }
    /// Усе в межах – точки групи перевірено.
    private func leave() {
        guard site.work.state(l) == true else { return }
        site.edit { w in for p in site.pack.points where p.key == key { if !w.has(p.id, 4) { w.set(p.id, 4, true) } } }
    }
}
