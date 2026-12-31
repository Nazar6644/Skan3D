import SwiftUI

struct TransferView: View {
    @ObservedObject private var server = WebServer.shared
    @Environment(\.dismiss) private var dismiss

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
                            .foregroundStyle(live ? Color.green : Color.secondary)
                    }
                    VStack(alignment: .leading, spacing: 4) {
                        Text("Код для нового ноутбука").font(.subheadline).foregroundStyle(.secondary)
                        Text(grouped).font(.title2.monospacedDigit().bold()).minimumScaleFactor(0.6).lineLimit(1)
                    }
                } header: { Text("Програма для Windows") } footer: {
                    Text("Введи код у програмі Skan3D один раз. Обмін шифрується, і скани передаються самі, доки додаток відкритий.")
                }
                Section("Як під'єднати без роутера") {
                    Label("Кабелем: просто під'єднай телефон до ноутбука", systemImage: "cable.connector")
                    Label("Або ввімкни на iPhone «Режим модема» і під'єднай до нього ноутбук", systemImage: "personalhotspot")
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
            .navigationTitle("Зв'язок з ноутбуком").navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Готово") { dismiss() } } }
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            server.openSharing()
        }
        .onDisappear {
            UIApplication.shared.isIdleTimerDisabled = false
            server.closeSharing()
        }
    }
}
