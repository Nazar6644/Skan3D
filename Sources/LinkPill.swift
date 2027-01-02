import SwiftUI

/// Стан зв'язку з комп'ютером у кутку екрана. Дотик відкриває подробиці й код.
struct LinkPill: View {
    @ObservedObject private var server = WebServer.shared
    let open: () -> Void
    var body: some View {
        TimelineView(.periodic(from: .now, by: 2)) { _ in
            let live = server.live
            Button(action: open) {
                HStack(spacing: 7) {
                    Circle().fill(live ? Ink.good : Ink.soft.opacity(0.6)).frame(width: 8, height: 8)
                    Text(server.sending != nil ? "Передаю…" : live ? "На зв'язку" : server.paired ? "Комп'ютер" : "З'єднати").font(.subheadline.weight(.semibold))
                }
                .foregroundStyle(live ? Ink.goodText : Ink.ink)
                .padding(.horizontal, 12).frame(minHeight: 36)
                .background(live ? Ink.goodBack : Ink.sheet, in: Capsule())
            }
            .accessibilityLabel(live ? "Комп'ютер на зв'язку" : "Зв'язок із комп'ютером")
        }
    }
}
