import SwiftUI

struct TransferView: View {
    @ObservedObject private var server = WebServer.shared
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            Form {
                if let error = server.error {
                    Section {
                        Label(error, systemImage: "wifi.exclamationmark").font(.headline)
                        Text("Підключи телефон і ноутбук до однієї мережі Wi-Fi та відкрий цей екран знову.")
                            .foregroundStyle(.secondary)
                    }
                }
                Section {
                    LabeledContent("Код") {
                        Text(server.code).font(.title.monospacedDigit().bold()).foregroundStyle(.primary).textSelection(.enabled)
                    }
                    TimelineView(.periodic(from: .now, by: 2)) { context in
                        let live = server.lastSeen.map { context.date.timeIntervalSince($0) < 12 } ?? false
                        Label(live ? "Ноутбук на зв'язку" : server.paired ? "Ноутбук зараз не підключений" : "Ще не з'єднано",
                              systemImage: live ? "checkmark.circle.fill" : "laptopcomputer")
                            .foregroundStyle(live ? Color.green : Color.secondary)
                    }
                } header: { Text("Програма для Windows") } footer: {
                    Text("Запусти на ноутбуці Skan3D і введи цей код. Потрібно один раз: далі скани передаються самі, доки додаток відкритий.")
                }
                if let address = server.address {
                    Section {
                        Text(address + server.code).font(.body.monospaced()).textSelection(.enabled)
                    } header: { Text("Через браузер") } footer: {
                        Text("Набери адресу в браузері ноутбука. Вона діє, лише доки відкрито цей екран.")
                    }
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
