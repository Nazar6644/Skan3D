import SwiftUI
import simd

/// Мініплан під час сканування: суцільна лінія – стіна на фото, жовтий пунктир – ще ні.
struct MiniMap: View {
    let map: PhotoMap
    var body: some View {
        VStack(spacing: 6) {
            Canvas { ctx, size in
                let pts = map.strips.flatMap { [$0.a, $0.b] } + [map.eye]
                let lo = pts.reduce(SIMD2<Float>(repeating: .infinity), simd_min), hi = pts.reduce(SIMD2<Float>(repeating: -.infinity), simd_max)
                let span = max((hi - lo).max(), 2), k = (min(size.width, size.height) - 16) / CGFloat(span), mid = (lo + hi) / 2
                func P(_ p: SIMD2<Float>) -> CGPoint {
                    CGPoint(x: size.width / 2 + CGFloat(p.x - mid.x) * k, y: size.height / 2 + CGFloat(p.y - mid.y) * k)
                }
                for s in map.strips {
                    var p = Path()
                    p.move(to: P(s.a)); p.addLine(to: P(s.b))
                    ctx.stroke(p, with: .color(s.seen ? .white : Ink.tape), style: StrokeStyle(lineWidth: s.seen ? 5 : 4, dash: s.seen ? [] : [4, 3]))
                }
                let e = P(map.eye), f = CGPoint(x: CGFloat(map.look.x), y: CGFloat(map.look.y))
                var a = Path()
                a.move(to: CGPoint(x: e.x + f.x * 11, y: e.y + f.y * 11))
                a.addLine(to: CGPoint(x: e.x - f.x * 6 - f.y * 7, y: e.y - f.y * 6 + f.x * 7))
                a.addLine(to: CGPoint(x: e.x - f.x * 6 + f.y * 7, y: e.y - f.y * 6 - f.x * 7))
                a.closeSubpath()
                ctx.fill(a, with: .color(Ink.tape))
            }
            .frame(width: 112, height: 112)
            Text("\(Int((map.share * 100).rounded()))%, \(map.count) фото").font(.subheadline.monospacedDigit()).foregroundStyle(.white)
        }
        .padding(8)
        .background(.black.opacity(0.62), in: RoundedRectangle(cornerRadius: 12))
        .accessibilityElement(children: .ignore)
        .accessibilityLabel("Стін на фото: \(Int(map.share * 100)) відсотків, знімків \(map.count)")
    }
}

/// Нижня панель сканування кімнати: усе під великим пальцем.
struct RoomScanBar: View {
    let map: PhotoMap
    let flash: String?
    let snap: (String) -> Void
    let finish: () -> Void
    static let notes = ["Щит", "Лічильник", "Стояк", "Розетка чи вимикач", "Труби", "Пошкодження", "Інше"]
    @State private var asking = false
    var body: some View {
        VStack(spacing: 12) {
            HintLabel(text: flash ?? map.advice)
            HStack(spacing: 12) {
                Menu {
                    ForEach(Self.notes, id: \.self) { n in Button(n) { snap(n) } }
                } label: {
                    Label("Фото місця", systemImage: "camera").font(.headline).foregroundStyle(.primary)
                        .padding(.horizontal, 16).frame(minHeight: 54).background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12))
                }
                Button { if map.share < 0.8 { asking = true } else { finish() } } label: { Text("Завершити").frame(maxWidth: .infinity, minHeight: 34) }
                    .buttonStyle(TapeButton())
            }
        }
        .confirmationDialog("На фото лише \(Int(map.share * 100))% стін", isPresented: $asking, titleVisibility: .visible) {
            Button("Усе одно завершити", action: finish)
            Button("Знімати далі", role: .cancel) {}
        } message: { Text("Жовті ділянки на мініплані ще без фото. Дозняти зараз швидше, ніж їхати вдруге.") }
    }
}
