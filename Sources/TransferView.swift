import SwiftUI

struct TransferView: View {
    @StateObject private var server = WebServer()
    @Environment(\.dismiss) private var dismiss

    var body: some View {
        NavigationStack {
            VStack(alignment: .leading, spacing: 20) {
                if let error = server.error {
                    Label(error, systemImage: "wifi.exclamationmark").font(.headline)
                    Text("Підключи телефон і комп'ютер до однієї мережі Wi-Fi та відкрий цей екран знову.")
                        .foregroundStyle(.secondary)
                } else if let address = server.address {
                    Text("Набери цю адресу в браузері комп'ютера:").font(.headline)
                    Text(address)
                        .font(.title2.monospaced().bold()).textSelection(.enabled)
                        .minimumScaleFactor(0.5).lineLimit(2)
                        .frame(maxWidth: .infinity).padding()
                        .background(Color(.secondarySystemBackground), in: RoundedRectangle(cornerRadius: 14))
                    Text("Комп'ютер має бути в тій самій мережі Wi-Fi. Не закривай цей екран, доки файли завантажуються.")
                        .foregroundStyle(.secondary)
                } else {
                    ProgressView("Запускаю…")
                }
                Spacer()
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(20)
            .navigationTitle("На комп'ютер")
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("Готово") { dismiss() } } }
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            server.start()
        }
        .onDisappear {
            UIApplication.shared.isIdleTimerDisabled = false
            server.stop()
        }
    }
}
