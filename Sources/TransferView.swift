import SwiftUI

struct TransferView: View {
    @ObservedObject private var server = WebServer.shared

    private var grouped: String {
        stride(from: 0, to: server.code.count, by: 4).map { i in
            String(server.code.dropFirst(i).prefix(4))
        }.joined(separator: " ")
    }

    var body: some View {
        NavigationStack {
            Form {
                if let error = server.error { Label(error, systemImage: "exclamationmark.triangle").font(.headline) }
                Section {
                    TimelineView(.periodic(from: .now, by: 2)) { context in
                        let live = server.lastSeen.map { context.date.timeIntervalSince($0) < 12 } ?? false
                        Label(live ? (server.byCable ? "На зв'язку через кабель" : "На зв'язку через Wi-Fi")
                                   : server.paired ? "Ноутбук зараз не підключений" : "Ще не з'єднано",
                              systemImage: live ? "lock.fill" : "laptopcomputer")
                            .foregroundStyle(live ? Ink.petrol : Ink.soft)
                    }
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Код для нового ноутбука").font(.subheadline).foregroundStyle(.secondary)
                        Text(grouped).font(.number(30)).foregroundStyle(Ink.ink).minimumScaleFactor(0.6).lineLimit(1)
                    }
                } header: { Text("Програма для Windows") } footer: {
                    Text("Введи код у програмі Skan3D один раз. Обмін шифрується, і скани передаються самі, доки додаток відкритий.")
                }
                Section {
                    LabeledContent("Адреса телефона", value: server.address.map { $0.replacingOccurrences(of: "http://", with: "").replacingOccurrences(of: ":8080/", with: "") } ?? "Немає Wi-Fi")
                        .textSelection(.enabled)
                    Label("Кабелем найнадійніше: під'єднай і розблокуй телефон", systemImage: "cable.connector")
                    Label("Або та сама мережа Wi-Fi", systemImage: "wifi")
                    Label("Або «Режим модема» на iPhone, а ноутбук під'єднай до нього", systemImage: "personalhotspot")
                } header: { Text("Способи з'єднання") } footer: {
                    Text("Не згортай додаток, доки йде передача. Якщо програма не знаходить телефон, введи в ній цю адресу.")
                }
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
            .navigationTitle("Ноутбук")
        }
        .onAppear {
            Awake.set("link", true)
            server.openSharing()
        }
        .onDisappear {
            Awake.set("link", false)
            server.closeSharing()
        }
    }
}
