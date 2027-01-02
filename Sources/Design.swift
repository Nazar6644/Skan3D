import SwiftUI

/// Вигляд додатка: креслярський папір, петрольне чорнило й жовта стрічка рулетки.
enum Ink {
    private static func dyn(_ light: UInt32, _ dark: UInt32) -> Color {
        Color(UIColor { t in
            let v = t.userInterfaceStyle == .dark ? dark : light
            return UIColor(red: CGFloat(v >> 16 & 255) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1)
        })
    }
    static let paper = dyn(0xE3ECEA, 0x0B2027)
    static let sheet = dyn(0xF6FAF9, 0x143139)
    static let ink = dyn(0x12303A, 0xE4EFED)
    static let soft = dyn(0x4A666E, 0x9DB8B9)
    static let petrol = dyn(0x0A5E68, 0x6CCBC8)
    static let line = dyn(0xB9CBC9, 0x2A4A53)
    static let good = dyn(0x1F8A52, 0x4CC38A)
    static let goodText = dyn(0x145636, 0x8AD3A8)
    static let goodBack = dyn(0xDFF1E6, 0x1D3B2C)
    static let bad = dyn(0xA63A1C, 0xF0A184)
    static let tape = Color(red: 0.965, green: 0.745, blue: 0.13)
    static let onTape = Color(red: 0.07, green: 0.19, blue: 0.23)
}

extension Font {
    /// Вузькі цифри, як на рулетці.
    static func number(_ size: CGFloat) -> Font { .system(size: size, weight: .bold).width(.condensed).monospacedDigit() }
}

/// Головна дія.
struct TapeButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.headline).foregroundStyle(Ink.onTape)
            .padding(.horizontal, 22).frame(minHeight: 50)
            .background(Ink.tape, in: RoundedRectangle(cornerRadius: 12))
            .opacity(enabled ? (configuration.isPressed ? 0.75 : 1) : 0.45)
    }
}

/// Другорядна дія поверх камери.
struct GlassButton: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.headline).foregroundStyle(.primary)
            .padding(.horizontal, 16).frame(minHeight: 50)
            .background(.regularMaterial, in: RoundedRectangle(cornerRadius: 12))
            .opacity(enabled ? (configuration.isPressed ? 0.7 : 1) : 0.5)
    }
}

/// Кругла кнопка запису, як у камері: коло – почати, квадрат – зупинити.
struct ShutterButton: View {
    let recording: Bool
    let label: String
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            ZStack {
                Circle().strokeBorder(.white, lineWidth: 4).frame(width: 78, height: 78)
                RoundedRectangle(cornerRadius: recording ? 8 : 32).fill(Ink.tape)
                    .frame(width: recording ? 34 : 62, height: recording ? 34 : 62)
            }
            .shadow(color: .black.opacity(0.35), radius: 6)
            .animation(.snappy, value: recording)
        }
        .accessibilityLabel(label)
    }
}

/// Міліметрівка під моделями.
struct GraphPaper: View {
    var body: some View {
        Canvas { ctx, size in
            for step in [(8.0, 0.35), (40.0, 0.8)] {
                var p = Path()
                for x in stride(from: 0, through: size.width, by: step.0) { p.move(to: .init(x: x, y: 0)); p.addLine(to: .init(x: x, y: size.height)) }
                for y in stride(from: 0, through: size.height, by: step.0) { p.move(to: .init(x: 0, y: y)); p.addLine(to: .init(x: size.width, y: y)) }
                ctx.stroke(p, with: .color(Ink.line.opacity(step.1)), lineWidth: 0.5)
            }
        }
        .background(Ink.sheet)
        .accessibilityHidden(true)
    }
}

/// Екран не гасне, доки триває хоч одна справа: скан, передача чи з'єднання.
@MainActor enum Awake {
    private static var reasons = Set<String>()
    static func set(_ why: String, _ on: Bool) {
        if on { reasons.insert(why) } else { reasons.remove(why) }
        UIApplication.shared.isIdleTimerDisabled = !reasons.isEmpty
    }
}
