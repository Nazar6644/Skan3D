import SwiftUI

/// Вигляд VOLTUM на телефоні: ті самі кольори, що в програмі на комп'ютері.
enum Tone {
    private static func dyn(_ light: UInt32, _ dark: UInt32) -> Color {
        Color(UIColor { t in
            let v = t.userInterfaceStyle == .dark ? dark : light
            return UIColor(red: CGFloat(v >> 16 & 255) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1)
        })
    }
    static let paper = dyn(0xDFE7E1, 0x101D1E)
    static let card = dyn(0xFEFEFE, 0x1B2B2C)
    static let ink = dyn(0x1D2B2A, 0xE6EFEC)
    static let soft = dyn(0x4B5D5A, 0xA3B6B1)
    static let line = dyn(0xCFD9D3, 0x33474A)
    static let petrol = dyn(0x0B6470, 0x73C7CB)
    static let onPetrol = dyn(0xFFFFFF, 0x0C2024)
    static let rail = Color(red: 0.071, green: 0.278, blue: 0.31)
    static let amber = Color(red: 0.953, green: 0.604, blue: 0.122)
    static let onAmber = Color(red: 0.106, green: 0.078, blue: 0.024)
    static let wall = dyn(0x3C4A48, 0x8FA29E)
    static let floor = dyn(0xF3EDE2, 0x24383A)
    static let glass = dyn(0x9CCBDD, 0x3F7489)
    static let thing = dyn(0xC9D1CC, 0x3B5052)

    /// Колір групи приходить із комп'ютера; у темній темі світлішаємо, щоб його було видно.
    static func group(_ hex: String) -> Color {
        let v = UInt32(hex.dropFirst(), radix: 16) ?? 0x0B6470
        let r = CGFloat(v >> 16 & 255) / 255, g = CGFloat(v >> 8 & 255) / 255, b = CGFloat(v & 255) / 255
        return Color(UIColor { t in
            guard t.userInterfaceStyle == .dark else { return UIColor(red: r, green: g, blue: b, alpha: 1) }
            func up(_ x: CGFloat) -> CGFloat { x + (1 - x) * 0.45 }
            return UIColor(red: up(r), green: up(g), blue: up(b), alpha: 1)
        })
    }
    /// Без зміни в темній темі: для ліній поверх камери.
    static func raw(_ hex: String) -> UIColor {
        let v = UInt32(hex.dropFirst(), radix: 16) ?? 0xF39A1F
        return UIColor(red: CGFloat(v >> 16 & 255) / 255, green: CGFloat(v >> 8 & 255) / 255, blue: CGFloat(v & 255) / 255, alpha: 1)
    }
}

struct MainButton: ButtonStyle {
    var done = false
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.headline).foregroundStyle(done ? Ink.goodText : Tone.onAmber).multilineTextAlignment(.center)
            .padding(.horizontal, 18).frame(maxWidth: .infinity, minHeight: 54)
            .background(done ? Ink.goodBack : Tone.amber, in: RoundedRectangle(cornerRadius: 15))
            .opacity(enabled ? (configuration.isPressed ? 0.75 : 1) : 0.45)
    }
}
struct SideButton: ButtonStyle {
    var on = false
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.headline).foregroundStyle(on ? Tone.onPetrol : Tone.petrol).multilineTextAlignment(.center)
            .padding(.horizontal, 14).frame(maxWidth: .infinity, minHeight: 50)
            .background(on ? Tone.petrol : Tone.paper.opacity(0.7), in: RoundedRectangle(cornerRadius: 13))
            .opacity(enabled ? (configuration.isPressed ? 0.7 : 1) : 0.45)
    }
}

/// Перемикач-плашка: фільтри плану, групи на фото.
struct Chip: View {
    let title: String
    let on: Bool
    var color: Color = Tone.petrol
    var wide = false
    let tap: () -> Void
    var body: some View {
        Button(action: tap) {
            Text(title).font(.subheadline.weight(.semibold)).lineLimit(1).minimumScaleFactor(0.8)
                .foregroundStyle(on ? Tone.onPetrol : Tone.ink)
                .padding(.horizontal, 13).frame(maxWidth: wide ? .infinity : nil, minHeight: 42)
                .background(on ? color : Tone.card, in: RoundedRectangle(cornerRadius: 12))
        }
        .accessibilityAddTraits(on ? .isSelected : [])
    }
}

struct Bar: View {
    let share: Double
    var color: Color = Tone.petrol
    var body: some View {
        GeometryReader { g in
            ZStack(alignment: .leading) {
                Capsule().fill(Tone.line)
                Capsule().fill(share >= 1 ? Ink.good : color).frame(width: share <= 0 ? 0 : max(6, g.size.width * min(1, share)))
            }
        }
        .frame(height: 6).accessibilityHidden(true)
    }
}

extension View {
    func card(_ pad: CGFloat = 16) -> some View {
        padding(pad).frame(maxWidth: .infinity, alignment: .leading).background(Tone.card, in: RoundedRectangle(cornerRadius: 18))
    }
}

/// Заголовок екрана об'єкта: назад, назва, стан зв'язку.
struct Head: View {
    let title: String
    var sub = ""
    var back: (() -> Void)?
    var link: (() -> Void)?
    var body: some View {
        HStack(spacing: 6) {
            if let back {
                Button(action: back) { Image(systemName: "chevron.left").font(.title3.weight(.semibold)).foregroundStyle(Tone.petrol).frame(width: 40, height: 44) }
                    .accessibilityLabel("Назад").padding(.leading, -10)
            }
            VStack(alignment: .leading, spacing: 0) {
                Text(title).font(back == nil ? .largeTitle.bold() : .title3.bold()).foregroundStyle(Tone.ink).lineLimit(1).minimumScaleFactor(0.7).accessibilityAddTraits(.isHeader)
                if !sub.isEmpty { Text(sub).font(.footnote).foregroundStyle(Tone.soft).lineLimit(1) }
            }
            Spacer(minLength: 8)
            if let link { LinkPill(open: link) }
        }
        .frame(minHeight: 50)
    }
}

/// Порожній екран каже, що зробити.
struct Nothing: View {
    let icon: String, title: String, text: String
    var body: some View {
        VStack(spacing: 12) {
            Image(systemName: icon).font(.system(size: 44, weight: .light)).foregroundStyle(Tone.petrol)
            Text(title).font(.title3.bold()).foregroundStyle(Tone.ink).multilineTextAlignment(.center)
            Text(text).foregroundStyle(Tone.soft).multilineTextAlignment(.center)
        }
        .padding(28).frame(maxWidth: .infinity)
    }
}

extension UINavigationController: @retroactive UIGestureRecognizerDelegate {
    /// Власні заголовки ховають системну смугу, а рух «назад» від краю має працювати й без неї.
    override open func viewDidLoad() {
        super.viewDidLoad()
        interactivePopGestureRecognizer?.delegate = self
    }
    public func gestureRecognizerShouldBegin(_ g: UIGestureRecognizer) -> Bool { viewControllers.count > 1 }
}
