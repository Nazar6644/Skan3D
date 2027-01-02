import SwiftUI

/// Етапи робіт: що зроблено в кожній кімнаті.
struct JobsScreen: View {
    @ObservedObject var site: Site
    let back: () -> Void, link: () -> Void
    @State private var picked: Int?
    @State private var open: String?

    var body: some View {
        let pack = site.pack, all = pack.points, stage = picked ?? site.stage
        VStack(alignment: .leading, spacing: 12) {
            Head(title: "Роботи", sub: pack.title, back: back, link: link)
            if all.isEmpty {
                Spacer()
                Nothing(icon: "checklist", title: "Робіт ще немає", text: "Вони з'являться, коли на плані в комп'ютері будуть розетки, вимикачі й світло.")
                Spacer()
            } else {
                HStack(spacing: 6) { ForEach(Work.stages.indices, id: \.self) { i in tile(i, all, on: i == stage) } }
                HStack(alignment: .firstTextBaseline) {
                    Text(Work.jobs[stage]).font(.title3.bold()).foregroundStyle(Tone.ink)
                    Spacer()
                    Text("\(site.work.count(all, stage)) з \(all.count)").monospacedDigit().foregroundStyle(Tone.soft)
                }
                ScrollView {
                    LazyVStack(spacing: 0) {
                        ForEach(pack.rooms.filter { r in all.contains { $0.room == r.id } }) { r in
                            room(r, all.filter { $0.room == r.id }, stage)
                        }
                    }.background(Tone.card, in: RoundedRectangle(cornerRadius: 18)).padding(.bottom, 26)
                }
            }
        }
        .padding(.horizontal, 20).padding(.top, 6)
    }

    private func tile(_ i: Int, _ all: [Pack.Point], on: Bool) -> some View {
        let n = site.work.count(all, i), share = all.isEmpty ? 0 : n == all.count ? 100 : min(99, n * 100 / all.count)
        return Button { withAnimation(.snappy) { picked = i } } label: {
            VStack(spacing: 2) {
                Text("\(share)%").font(.headline).monospacedDigit()
                Text(Work.stages[i]).font(.caption2.weight(.medium)).lineLimit(1).minimumScaleFactor(0.7)
            }
            .foregroundStyle(on ? Tone.onPetrol : Tone.ink).padding(.horizontal, 3).frame(maxWidth: .infinity, minHeight: 58)
            .background(on ? Tone.petrol : Tone.card, in: RoundedRectangle(cornerRadius: 13))
        }
        .accessibilityLabel("\(Work.jobs[i]): \(share) відсотків").accessibilityAddTraits(on ? .isSelected : [])
    }

    @ViewBuilder private func room(_ r: Pack.Room, _ l: [Pack.Point], _ stage: Int) -> some View {
        let n = site.work.count(l, stage), on = open == r.id
        Button { withAnimation(.snappy) { open = on ? nil : r.id } } label: {
            VStack(spacing: 8) {
                HStack { Text(r.name).font(.headline).foregroundStyle(Tone.ink); Spacer(); Text("\(n) з \(l.count)").font(.subheadline).monospacedDigit().foregroundStyle(Tone.soft)
                    Image(systemName: "chevron.down").font(.caption.bold()).foregroundStyle(Tone.soft).rotationEffect(.degrees(on ? 180 : 0)) }
                Bar(share: Double(n) / Double(max(1, l.count)))
            }.padding(.horizontal, 16).padding(.vertical, 13).contentShape(Rectangle())
        }.accessibilityHint(on ? "Згорнути" : "Показати точки")
        if on {
            ForEach(l) { p in
                let q = site.pack.placed(p, site.work), done = site.work.has(p.id, stage)
                Button { site.edit { $0.set(p.id, stage, !done) } } label: {
                    HStack(spacing: 12) {
                        Tick(on: done)
                        Text(p.name).font(.subheadline).foregroundStyle(Tone.ink).multilineTextAlignment(.leading)
                        Spacer(minLength: 8)
                        VStack(alignment: .trailing, spacing: 0) {
                            Text(site.pack.line(p.key)?.title ?? (p.kind == "low" ? "Слабкострум." : ""))
                            Text(p.wall < 0 ? "стеля" : Say.metres(q.h)).monospacedDigit()
                        }.font(.footnote).foregroundStyle(Tone.soft)
                    }.padding(.horizontal, 16).frame(minHeight: 46).contentShape(Rectangle())
                }.accessibilityAddTraits(done ? .isSelected : [])
            }
            Button(n == l.count ? "Зняти позначки з кімнати" : "Позначити всю кімнату") { site.edit { w in for p in l { w.set(p.id, stage, n < l.count) } } }
                .buttonStyle(SideButton()).padding(.horizontal, 16).padding(.vertical, 10)
        }
        Tone.line.frame(height: 1)
    }
}
