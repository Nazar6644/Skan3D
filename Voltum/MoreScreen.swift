import QuickLook
import SwiftUI

/// Матеріали, документи, нотатки, фото, клієнт і зв'язок.
struct MoreScreen: View {
    @ObservedObject var site: Site
    let back: () -> Void, link: () -> Void
    @State private var all = false

    var body: some View {
        let p = site.pack, w = site.work, left = p.bill.filter { !w.has(bought: $0.name) } + p.bill.filter { w.has(bought: $0.name) }
        VStack(spacing: 12) {
            Head(title: "Ще", sub: p.title, back: back, link: link)
            ScrollView {
                VStack(spacing: 14) {
                    if !p.bill.isEmpty {
                        VStack(alignment: .leading, spacing: 2) {
                            HStack { Text("Матеріали").font(.title3.bold()).foregroundStyle(Tone.ink); Spacer(); Text("Куплено \(p.bill.filter { w.has(bought: $0.name) }.count) з \(p.bill.count)").font(.subheadline).monospacedDigit().foregroundStyle(Tone.soft) }.padding(.bottom, 6)
                            ForEach(all ? p.bill : Array(left.prefix(6))) { i in
                                let on = w.has(bought: i.name)
                                Button { withAnimation(.snappy) { site.edit { $0.buy(i.name, !on) } } } label: {
                                    HStack(spacing: 12) { Tick(on: on); Text(i.name).font(.subheadline).foregroundStyle(Tone.ink).multilineTextAlignment(.leading); Spacer(minLength: 8); Text(i.count + " " + i.unit).font(.subheadline.bold()).monospacedDigit().foregroundStyle(Tone.ink) }.frame(minHeight: 44).contentShape(Rectangle())
                                }.accessibilityAddTraits(on ? .isSelected : [])
                            }
                            if p.bill.count > 6 { Button(all ? "Згорнути" : "Показати всі \(p.bill.count)") { withAnimation(.snappy) { all.toggle() } }.font(.subheadline.weight(.semibold)).foregroundStyle(Tone.petrol).frame(maxWidth: .infinity, minHeight: 44) }
                        }.card()
                    }
                    VStack(spacing: 0) {
                        row(.docs(site.uid), "doc.text", "Документи", p.docs.isEmpty ? "З'являться після зв'язку з комп'ютером" : "Відомості, схеми й акти з комп'ютера")
                        row(.notes(site.uid), "note.text", "Нотатки", w.notes.isEmpty ? "Зауваження й побажання на плані" : "Відкритих: \(w.notes.filter { !w.shut($0.id) }.count) з \(w.notes.count)")
                        row(.photos(site.uid), "camera", "Фото об'єкта", w.photos.isEmpty ? "Штроби, щит, стояки" : "Усього \(w.photos.count), в акт: \(w.photos.filter(\.hidden).count)")
                        row(.client(site.uid), "person", "Клієнт", p.client.name.isEmpty ? "Телефон, адреса, договір" : p.client.name)
                        Button(action: link) { RowLabel(icon: "laptopcomputer", title: "Зв'язок із комп'ютером", text: site.clashes.isEmpty ? (WebServer.shared.live ? "Усе передається саме" : "Передасться, коли комп'ютер буде поруч") : "Одне місце змінили двічі: \(site.clashes.count)") }
                    }.background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
                }.padding(.bottom, 44)
            }
        }
        .padding(.horizontal, 20).padding(.top, 6)
    }
    private func row(_ r: Route, _ icon: String, _ title: String, _ text: String) -> some View {
        VStack(spacing: 0) { NavigationLink(value: r) { RowLabel(icon: icon, title: title, text: text) }; Tone.line.frame(height: 1).padding(.leading, 58) }
    }
}

struct RowLabel: View {
    let icon: String, title: String, text: String
    var chevron = "chevron.right"
    var body: some View {
        HStack(spacing: 14) {
            Image(systemName: icon).font(.title3).foregroundStyle(Tone.petrol).frame(width: 28)
            VStack(alignment: .leading, spacing: 1) {
                Text(title).font(.headline).foregroundStyle(Tone.ink).multilineTextAlignment(.leading)
                if !text.isEmpty { Text(text).font(.subheadline).foregroundStyle(Tone.soft).multilineTextAlignment(.leading) }
            }
            Spacer(minLength: 4)
            if !chevron.isEmpty { Image(systemName: chevron).font(.footnote.bold()).foregroundStyle(Tone.soft) }
        }.padding(.horizontal, 16).padding(.vertical, 11).frame(minHeight: 60).contentShape(Rectangle())
    }
}

struct NotesScreen: View {
    @ObservedObject var site: Site
    @State private var open: Work.Note?
    @State private var adding = false
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        let w = site.work, live = w.notes.filter { !w.shut($0.id) }.reversed() as [Work.Note], shut = w.notes.filter { w.shut($0.id) }.reversed() as [Work.Note]
        VStack(spacing: 12) {
            Head(title: "Нотатки", sub: site.pack.title, back: { dismiss() })
            ScrollView {
                VStack(alignment: .leading, spacing: 10) {
                    if w.notes.isEmpty { Nothing(icon: "note.text", title: "Нотаток ще немає", text: "Затисни місце на плані або натисни кнопку внизу.") }
                    ForEach(live) { n in row(n, false) }
                    if !shut.isEmpty { Text("Закриті").font(.headline).foregroundStyle(Tone.ink).padding(.top, 10); ForEach(shut) { n in row(n, true) } }
                }.padding(.bottom, 12)
            }
            Button("Нова нотатка") { adding = true }.buttonStyle(MainButton())
        }
        .padding(.horizontal, 20).padding(.vertical, 6)
        .fullScreenCover(item: $open) { NoteScreen(site: site, note: $0) }
        .fullScreenCover(isPresented: $adding) { NoteScreen(site: site, note: nil) }
    }
    private func row(_ n: Work.Note, _ done: Bool) -> some View {
        Button { open = n } label: {
            HStack(alignment: .top, spacing: 12) {
                Capsule().fill(n.client ? Tone.amber : Tone.petrol).frame(width: 5)
                VStack(alignment: .leading, spacing: 4) {
                    Text(n.text.isEmpty ? (n.voice.isEmpty ? "Фото" : "Голосовий запис") : n.text).foregroundStyle(Tone.ink).multilineTextAlignment(.leading).lineLimit(4)
                    Text([site.pack.room(n.room)?.name ?? "", Say.when(n.t), n.client ? "для клієнта" : "", n.photos.isEmpty ? "" : "фото: \(n.photos.count)", n.voice.isEmpty ? "" : "голос"].filter { !$0.isEmpty }.joined(separator: ", ")).font(.footnote).foregroundStyle(Tone.soft).multilineTextAlignment(.leading)
                }
                Spacer(minLength: 0)
                if let f = n.photos.first { Thumb(url: site.url(f)).frame(width: 56, height: 56).clipShape(RoundedRectangle(cornerRadius: 10)) }
            }.padding(14).background(Tone.card, in: RoundedRectangle(cornerRadius: 16)).opacity(done ? 0.65 : 1)
        }
    }
}

extension Say {
    static func when(_ t: Int64) -> String {
        let d = Date(timeIntervalSince1970: Double(t) / 1000), f = DateFormatter()
        f.locale = Locale(identifier: "uk_UA")
        let time = { f.dateFormat = "HH:mm"; return f.string(from: d) }()
        if Calendar.current.isDateInToday(d) { return "сьогодні о " + time }
        if Calendar.current.isDateInYesterday(d) { return "вчора о " + time }
        f.dateFormat = "d MMMM"
        return f.string(from: d) + " о " + time
    }
}

struct PhotosScreen: View {
    @ObservedObject var site: Site
    @State private var open: Work.Photo?
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        let l = site.work.photos.reversed() as [Work.Photo]
        VStack(spacing: 12) {
            Head(title: "Фото об'єкта", sub: site.pack.title, back: { dismiss() })
            ScrollView {
                if l.isEmpty { Nothing(icon: "camera", title: "Фото ще немає", text: "Натисни камеру внизу екрана й вибери «Зняти приховані роботи».") }
                LazyVGrid(columns: [GridItem(.flexible(), spacing: 12), GridItem(.flexible())], spacing: 14) {
                    ForEach(l) { p in
                        Button { open = p } label: {
                            VStack(alignment: .leading, spacing: 4) {
                                Thumb(url: site.url(p.file)).frame(height: 168).clipShape(RoundedRectangle(cornerRadius: 14)).overlay(alignment: .topLeading) { if p.hidden { Text("В акт").font(.caption.bold()).foregroundStyle(Tone.onAmber).padding(.horizontal, 8).padding(.vertical, 4).background(Tone.amber, in: Capsule()).padding(8) } }
                                Text(site.place(p)).font(.subheadline.weight(.semibold)).foregroundStyle(Tone.ink).lineLimit(1)
                                Text(Say.when(p.t)).font(.footnote).foregroundStyle(Tone.soft)
                            }
                        }
                    }
                }.padding(.bottom, 20)
            }
        }
        .padding(.horizontal, 20).padding(.top, 6)
        .sheet(item: $open) { PhotoCard(site: site, photo: $0) }
    }
}

extension Site {
    func place(_ p: Work.Photo) -> String {
        guard let r = pack.room(p.room) else { return "Без місця" }
        return r.name + (pack.wall(p.room, p.wall).map { ", стіна \($0.no)" } ?? "")
    }
}

struct PhotoCard: View {
    @ObservedObject var site: Site
    @State var photo: Work.Photo
    @State private var asking = false
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                Group { if let i = UIImage(contentsOfFile: site.url(photo.file).path) { Image(uiImage: i).resizable().scaledToFit() } else { Nothing(icon: "photo", title: "Фото лише на комп'ютері", text: "") } }.clipShape(RoundedRectangle(cornerRadius: 16))
                Text(site.place(photo)).font(.title3.bold()).foregroundStyle(Tone.ink)
                Text([Work.jobs[min(max(0, photo.stage), 4)], Say.when(photo.t), photo.groups.compactMap { site.pack.line($0)?.title }.joined(separator: ", ")].filter { !$0.isEmpty }.joined(separator: ". ")).font(.subheadline).foregroundStyle(Tone.soft)
                TextField("Підпис до фото", text: $photo.text, axis: .vertical).padding(12).background(Tone.card, in: RoundedRectangle(cornerRadius: 12))
                Toggle("Додати до акта прихованих робіт", isOn: $photo.hidden).tint(Tone.petrol)
                Button("Готово") { save(); dismiss() }.buttonStyle(MainButton())
                Button("Видалити фото", role: .destructive) { asking = true }.frame(maxWidth: .infinity, minHeight: 44)
            }.padding(20)
        }
        .background(Tone.paper.ignoresSafeArea())
        .confirmationDialog("Видалити фото?", isPresented: $asking, titleVisibility: .visible) { Button("Видалити", role: .destructive) { site.edit { $0.drop(photo.id) }; try? FileManager.default.removeItem(at: site.url(photo.file)); dismiss() } }
    }
    private func save() {
        guard let o = site.work.photos.first(where: { $0.id == photo.id }), o.text != photo.text || o.hidden != photo.hidden else { return }
        site.edit { $0.put(photo) }
    }
}

/// Документи складає комп'ютер на прохання телефона: так вони завжди свіжі.
struct DocsScreen: View {
    @ObservedObject var site: Site
    @State private var look: URL?
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        let groups = site.pack.docs.reduce(into: [(String, [Pack.Doc])]()) { a, d in if let i = a.firstIndex(where: { $0.0 == d.group }) { a[i].1.append(d) } else { a.append((d.group, [d])) } }
        VStack(spacing: 12) {
            Head(title: "Документи", sub: site.pack.title, back: { dismiss() })
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if groups.isEmpty { Nothing(icon: "doc.text", title: "Документів ще немає", text: "Їх складає програма на комп'ютері. З'єднай телефон із нею.") }
                    if !site.ask.isEmpty { Label(WebServer.shared.live ? "Комп'ютер складає документи. Це кілька секунд" : "Документи складуться, щойно комп'ютер буде на зв'язку", systemImage: "hourglass").font(.subheadline).foregroundStyle(Tone.ink).card(14) }
                    ForEach(groups, id: \.0) { g in
                        Text(g.0).font(.headline).foregroundStyle(Tone.ink)
                        VStack(spacing: 0) {
                            ForEach(g.1) { d in
                                let f = "doc-\(d.id).pdf", have = site.has(f), wait = site.ask.contains(d.id)
                                Button { if have { look = site.url(f) } else if wait { site.ask.remove(d.id); site.state() } else { site.ask.insert(d.id); site.state() } } label: { RowLabel(icon: have ? "doc.text.fill" : wait ? "hourglass" : "arrow.down.circle", title: d.name, text: have ? "Відкрити" : wait ? "Чекає на комп'ютер" : d.what, chevron: have ? "chevron.right" : "") }
                                    .contextMenu { if have { Button("Оновити з комп'ютера", systemImage: "arrow.clockwise") { try? FileManager.default.removeItem(at: site.url(f)); site.ask.insert(d.id); site.state() }; ShareLink(item: site.url(f)) } }
                                if d.id != g.1.last?.id { Tone.line.frame(height: 1).padding(.leading, 58) }
                            }
                        }.background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
                    }
                }.padding(.bottom, 20)
            }
        }
        .padding(.horizontal, 20).padding(.top, 6)
        .quickLookPreview($look)
    }
}

struct ClientScreen: View {
    @ObservedObject var site: Site
    @Environment(\.dismiss) private var dismiss
    @Environment(\.openURL) private var openURL
    var body: some View {
        let c = site.pack.client, digits = c.phone.filter { $0.isNumber || $0 == "+" }
        VStack(spacing: 12) {
            Head(title: "Клієнт", sub: site.pack.title, back: { dismiss() })
            ScrollView {
                VStack(spacing: 14) {
                    if [c.name, c.phone, c.address, c.contract].allSatisfy(\.isEmpty) { Nothing(icon: "person", title: "Клієнта не записано", text: "Ім'я, телефон і адресу додай на комп'ютері в картці проєкту.") }
                    else {
                        VStack(spacing: 0) {
                            if !c.name.isEmpty { RowLabel(icon: "person", title: c.name, text: "Замовник", chevron: "") }
                            if !c.phone.isEmpty { Button { if let u = URL(string: "tel:" + digits) { openURL(u) } } label: { RowLabel(icon: "phone", title: c.phone, text: "Подзвонити") } }
                            if !c.address.isEmpty { Button { if let q = c.address.addingPercentEncoding(withAllowedCharacters: .alphanumerics), let u = URL(string: "https://maps.apple.com/?q=" + q) { openURL(u) } } label: { RowLabel(icon: "mappin.and.ellipse", title: c.address, text: "Відкрити на карті") } }
                            if !c.contract.isEmpty { RowLabel(icon: "signature", title: "Договір " + c.contract, text: [c.start.isEmpty ? "" : "від " + c.start, c.end.isEmpty ? "" : "до " + c.end].filter { !$0.isEmpty }.joined(separator: " "), chevron: "") }
                        }.background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
                    }
                }
            }
        }.padding(.horizontal, 20).padding(.top, 6)
    }
}

/// Зв'язок: стан, код і місця, які змінили з двох боків.
struct LinkScreen: View {
    @ObservedObject private var server = WebServer.shared
    @ObservedObject private var store = SiteStore.shared
    @Environment(\.dismiss) private var dismiss
    var body: some View {
        VStack(spacing: 12) {
            HStack { Text("Зв'язок").font(.title.bold()).foregroundStyle(Tone.ink); Spacer(); Button("Готово") { dismiss() }.font(.headline).foregroundStyle(Tone.petrol).frame(minHeight: 44) }
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    TimelineView(.periodic(from: .now, by: 2)) { _ in
                        let live = server.live
                        VStack(spacing: 10) {
                            HStack(spacing: 14) { Image(systemName: "iphone"); Rectangle().fill(.clear).frame(height: 2).overlay { Line().stroke(live ? Tone.amber : .white.opacity(0.35), style: StrokeStyle(lineWidth: 2.5, dash: [8, 6])) }.frame(maxWidth: 130); Image(systemName: "laptopcomputer") }.font(.title2)
                            Text(live ? (server.byCable ? "На зв'язку через кабель" : "На зв'язку через Wi-Fi") : server.paired ? "Комп'ютер зараз не поруч" : "Ще не з'єднано").font(.title3.bold())
                            Text(server.sending.map { "Передаю: " + $0 } ?? (live ? "Усе зашифровано, без сторонніх сервісів" : "Усе працює й без зв'язку. Зміни передадуться самі")).font(.subheadline).foregroundStyle(.white.opacity(0.85)).multilineTextAlignment(.center).lineLimit(2)
                        }.foregroundStyle(.white).padding(20).frame(maxWidth: .infinity).background(Tone.rail, in: RoundedRectangle(cornerRadius: 18))
                    }
                    if let e = server.error { Label(e, systemImage: "exclamationmark.triangle").foregroundStyle(Ink.bad).card(14) }
                    ForEach(store.sites) { s in Clashes(site: s) }
                    VStack(alignment: .leading, spacing: 6) {
                        Text(server.paired ? "З'єднати ще один комп'ютер" : "Як з'єднати").font(.headline).foregroundStyle(Tone.ink)
                        Text(stride(from: 0, to: server.code.count, by: 4).map { String(server.code.dropFirst($0).prefix(4)) }.joined(separator: " ")).font(.number(34)).foregroundStyle(Tone.ink).lineLimit(1).minimumScaleFactor(0.6).textSelection(.enabled)
                        Text("У програмі VOLTUM на комп'ютері натисни вгорі праворуч «З'єднати телефон» і введи цей код у картці «VOLTUM». Один раз: далі все передається саме.").font(.subheadline).foregroundStyle(Tone.soft)
                    }.card()
                    VStack(alignment: .leading, spacing: 10) {
                        Text("Якщо не знаходить").font(.headline).foregroundStyle(Tone.ink)
                        Label("Кабелем найнадійніше: під'єднай і розблокуй телефон", systemImage: "cable.connector")
                        Label("Або одна мережа Wi-Fi", systemImage: "wifi")
                        Label("Або «Режим модема» на iPhone", systemImage: "personalhotspot")
                        if let a = server.address { Text("Адреса телефона: " + a.replacingOccurrences(of: "http://", with: "").components(separatedBy: ":")[0]).textSelection(.enabled) }
                    }.font(.subheadline).foregroundStyle(Tone.soft).card()
                    if server.paired { Button("Від'єднати всі комп'ютери", role: .destructive) { server.forgetComputers() }.frame(maxWidth: .infinity, minHeight: 44) }
                }.padding(.bottom, 20)
            }
        }
        .padding(.horizontal, 20).padding(.top, 16).background(Tone.paper.ignoresSafeArea())
        .sharing()
    }
    private struct Line: Shape { func path(in r: CGRect) -> Path { var p = Path(); p.move(to: CGPoint(x: 0, y: r.midY)); p.addLine(to: CGPoint(x: r.maxX, y: r.midY)); return p } }
}

/// Одне місце змінили і тут, і на комп'ютері: вибирає людина.
struct Clashes: View {
    @ObservedObject var site: Site
    var body: some View {
        ForEach(site.clashes, id: \.point.id) { c in
            VStack(alignment: .leading, spacing: 8) {
                Text("Одне місце змінили двічі").font(.headline).foregroundStyle(Tone.ink)
                Text("\(c.point.name), \(site.pack.room(c.point.room)?.name ?? ""): яке місце правильне?").font(.subheadline).foregroundStyle(Tone.soft)
                side("На телефоні", c.move.h, c.move.x) { site.edit { $0.settle(c.point, mine: true) } }
                side("На комп'ютері", c.point.h, c.point.x) { site.edit { $0.settle(c.point, mine: false) } }
            }.card()
        }
    }
    private func side(_ name: String, _ h: Double, _ x: Double, _ tap: @escaping () -> Void) -> some View {
        Button(action: tap) {
            HStack { Text(name).font(.subheadline.weight(.semibold)).foregroundStyle(Tone.ink); Spacer(); VStack(alignment: .trailing) { Text(Say.metres(h)).font(.headline).foregroundStyle(Tone.ink); Text("від лівого кута \(Say.metres(x))").font(.footnote).foregroundStyle(Tone.soft) } }
                .padding(.horizontal, 14).frame(minHeight: 56).overlay(RoundedRectangle(cornerRadius: 12).strokeBorder(Tone.line, lineWidth: 1.4)).contentShape(Rectangle())
        }
    }
}
