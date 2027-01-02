import SwiftUI

/// Зв'язок із комп'ютером: стан, код і поради. Спільний для обох додатків.
struct TransferView: View {
    @ObservedObject private var server = WebServer.shared
    @Environment(\.dismiss) private var dismiss

    private var grouped: String {
        stride(from: 0, to: server.code.count, by: 4).map { i in String(server.code.dropFirst(i).prefix(4)) }.joined(separator: " ")
    }

    var body: some View {
        NavigationStack {
            Form {
                if let error = server.error { Label(error, systemImage: "exclamationmark.triangle").font(.headline) }
                Section { LinkStatus() }
                Section {
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Код для нового комп'ютера").font(.subheadline).foregroundStyle(.secondary)
                        Text(grouped).font(.number(30)).foregroundStyle(Ink.ink).minimumScaleFactor(0.6).lineLimit(1).textSelection(.enabled)
                    }
                } footer: {
                    Text("На комп'ютері у програмі VOLTUM натисни вгорі праворуч «З'єднати телефон» і введи цей код у картці «\(WebServer.kind.title)». Один раз: далі все передається саме, доки додаток відкритий.")
                }
                LinkWays()
                Section {
                    Toggle("Доступ через браузер", isOn: Binding(get: { server.browserCode != nil }, set: { server.setBrowser($0) }))
                    if let code = server.browserCode {
                        Text(server.address.map { $0 + code } ?? "Немає Wi-Fi").font(.body.monospaced()).textSelection(.enabled)
                    }
                } footer: {
                    Text("Для комп'ютера без програми. Не шифрується, тому вмикай лише вдома. Вимкнеться, коли закриєш цей екран.")
                }
                if server.paired {
                    Section { Button("Від'єднати всі комп'ютери", role: .destructive) { server.forgetComputers() } }
                }
            }
            .scrollContentBackground(.hidden).background(Ink.paper.ignoresSafeArea())
            .navigationTitle("Комп'ютер").navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Готово") { dismiss() } } }
        }
        .tint(Ink.petrol)
        .sharing()
    }
}

struct LinkStatus: View {
    @ObservedObject private var server = WebServer.shared
    var body: some View {
        TimelineView(.periodic(from: .now, by: 2)) { _ in
            let live = server.live
            Label(server.sending.map { "Передаю: " + $0 } ?? (live ? (server.byCable ? "На зв'язку через кабель" : "На зв'язку через Wi-Fi") : server.paired ? "Комп'ютер зараз не поруч" : "Ще не з'єднано"),
                  systemImage: live ? "lock.fill" : "laptopcomputer")
                .foregroundStyle(live ? Ink.goodText : Ink.soft).lineLimit(2)
        }
    }
}

struct LinkWays: View {
    @ObservedObject private var server = WebServer.shared
    var body: some View {
        Section {
            LabeledContent("Адреса телефона", value: server.address.map { $0.replacingOccurrences(of: "http://", with: "").components(separatedBy: ":")[0] } ?? "Немає Wi-Fi").textSelection(.enabled)
            Label("Кабелем найнадійніше: під'єднай і розблокуй телефон", systemImage: "cable.connector")
            Label("Або та сама мережа Wi-Fi", systemImage: "wifi")
            Label("Або «Режим модема» на iPhone, а комп'ютер під'єднай до нього", systemImage: "personalhotspot")
        } header: { Text("Способи з'єднання") } footer: {
            Text("Якщо програма не знаходить телефон, введи в ній цю адресу.")
        }
    }
}

extension View {
    /// Код діє, лише доки відкрито цей екран.
    func sharing() -> some View {
        onAppear { Awake.set("link", true); WebServer.shared.openSharing() }
            .onDisappear { Awake.set("link", false); WebServer.shared.closeSharing() }
    }
}
