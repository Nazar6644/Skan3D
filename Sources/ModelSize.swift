import SceneKit
import SwiftUI
import simd

/// Справжній розмір моделі: ширина, глибина, висота в міліметрах, з уточненням за лінійкою.
enum ModelSize {
    /// Розмір у міліметрах без уточнення. Рахується раз і лежить прихованим файлом поруч.
    static func read(_ scan: Scan) -> SIMD3<Float>? {
        guard let stl = scan.files.first(where: { $0.pathExtension == "stl" }) else { return nil }
        let cache = scan.folder.appendingPathComponent(".rozmir")
        if let t = try? String(contentsOf: cache, encoding: .utf8) {
            let n = t.split(separator: " ").compactMap { Float($0) }
            if n.count == 3 { return SIMD3(n[0], n[1], n[2]) }
        }
        guard let s = measure(stl) else { return nil }
        try? "\(s.x) \(s.y) \(s.z)".write(to: cache, atomically: true, encoding: .utf8)
        return s
    }
    /// Бінарний STL: 80 байтів заголовка, кількість, далі по 50 байтів на трикутник. Вісь Z угору.
    static func measure(_ url: URL) -> SIMD3<Float>? {
        guard let d = try? Data(contentsOf: url, options: .mappedIfSafe), d.count > 84 else { return nil }
        return d.withUnsafeBytes { raw -> SIMD3<Float>? in
            let n = Int(raw.loadUnaligned(fromByteOffset: 80, as: UInt32.self).littleEndian)
            guard n > 0, d.count >= 84 + n * 50 else { return nil }
            var lo = SIMD3<Float>(repeating: .infinity), hi = -lo
            for t in 0..<n { for v in 0..<3 {
                let o = 84 + t * 50 + 12 + v * 12
                let p = SIMD3<Float>(raw.loadUnaligned(fromByteOffset: o, as: Float.self), raw.loadUnaligned(fromByteOffset: o + 4, as: Float.self), raw.loadUnaligned(fromByteOffset: o + 8, as: Float.self))
                lo = simd_min(lo, p); hi = simd_max(hi, p)
            } }
            return hi - lo
        }
    }
    /// Копія STL іншого розміру: множимо лише вершини, решта файлу та сама.
    static func scaled(_ url: URL, by k: Float, to out: URL) throws {
        var d = try Data(contentsOf: url)
        guard d.count > 84 else { throw ScanError.emptyMesh }
        d.withUnsafeMutableBytes { raw in
            let n = min(Int(raw.loadUnaligned(fromByteOffset: 80, as: UInt32.self).littleEndian), (raw.count - 84) / 50)
            for t in 0..<n { for c in 0..<9 {
                let o = 84 + t * 50 + 12 + c * 4
                raw.storeBytes(of: raw.loadUnaligned(fromByteOffset: o, as: Float.self) * k, toByteOffset: o, as: Float.self)
            } }
        }
        try d.write(to: out, options: .atomic)
    }
    static func text(_ s: SIMD3<Float>) -> String {
        let big = s.max() >= 1000
        func f(_ v: Float) -> String { big ? String(format: "%.0f", v / 10) : String(format: "%.0f", v) }
        return "\(f(s.x)) × \(f(s.y)) × \(f(s.z)) " + (big ? "см" : "мм")
    }
}

/// Розміри, масштаб для друку й уточнення за лінійкою.
struct PrintCard: View {
    let scan: Scan
    let raw: SIMD3<Float>
    @State private var percent = 100
    @State private var fix: Float = 1
    @State private var asking = false
    @State private var typed = ""
    @State private var side = 0
    @State private var failure: String?
    @State private var ready: URL?

    private static let names = ["Ширина", "Глибина", "Висота"]
    private var key: String { "mirka." + String(scan.folder.lastPathComponent.suffix(19)) }
    private func mm(_ i: Int) -> Float { raw[i] * fix * Float(percent) / 100 }
    private func show(_ v: Float) -> String { v >= 1000 ? String(format: "%.1f см", v / 10).replacingOccurrences(of: ".", with: ",") : String(format: v < 20 ? "%.1f мм" : "%.0f мм", v).replacingOccurrences(of: ".", with: ",") }

    var body: some View {
        VStack(spacing: 12) {
            HStack(spacing: 8) {
                ForEach(0..<3, id: \.self) { i in
                    VStack(alignment: .leading, spacing: 2) {
                        Text(Self.names[i]).font(.subheadline).foregroundStyle(Ink.soft)
                        Text(show(mm(i))).font(.title3.bold().monospacedDigit()).foregroundStyle(Ink.ink).minimumScaleFactor(0.6).lineLimit(1)
                    }
                    .frame(maxWidth: .infinity, alignment: .leading).padding(12).background(Ink.sheet, in: RoundedRectangle(cornerRadius: 12))
                }
            }
            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Розмір для друку").font(.headline).foregroundStyle(Ink.ink)
                    Text(percent == 100 ? "Справжній" : percent > 100 ? "Більший за справжній" : "Менший за справжній").font(.subheadline).foregroundStyle(Ink.soft)
                }
                Spacer()
                step("minus", "Зменшити") { percent = max(5, percent - (percent > 100 ? 10 : 5)) }
                Text("\(percent)%").font(.headline.monospacedDigit()).foregroundStyle(Ink.ink).frame(width: 62)
                step("plus", "Збільшити") { percent = min(1000, percent + (percent >= 100 ? 10 : 5)) }
            }.padding(12).background(Ink.sheet, in: RoundedRectangle(cornerRadius: 12))
            Button { typed = ""; asking = true } label: {
                HStack {
                    Text("Уточнити за лінійкою").foregroundStyle(Ink.ink)
                    Spacer()
                    Text(fix == 1 ? "Ввести" : String(format: "%+.1f%%", (fix - 1) * 100).replacingOccurrences(of: ".", with: ",")).fontWeight(.semibold).foregroundStyle(Ink.petrol)
                }.padding(14).background(Ink.sheet, in: RoundedRectangle(cornerRadius: 12))
            }
            Button { make() } label: { Text("Для друку, STL").frame(maxWidth: .infinity) }.buttonStyle(TapeButton())
        }
        .padding(.horizontal, 20)
        .onAppear { let v = UserDefaults.standard.float(forKey: key); fix = v > 0 ? v : 1 }
        .sheet(isPresented: $asking) { ruler.presentationDetents([.medium]) }
        .sheet(isPresented: Binding(get: { ready != nil }, set: { if !$0 { ready = nil } })) { if let ready { ShareSheet(items: [ready]) } }
        .alert("Файл не складено", isPresented: Binding(get: { failure != nil }, set: { if !$0 { failure = nil } })) { Button("Зрозуміло") {} } message: { Text(failure ?? "") }
    }

    private func step(_ icon: String, _ label: String, _ act: @escaping () -> Void) -> some View {
        Button(action: act) { Image(systemName: icon).font(.headline).foregroundStyle(Ink.petrol).frame(width: 44, height: 44).background(Ink.paper, in: RoundedRectangle(cornerRadius: 10)) }
            .buttonRepeatBehavior(.enabled).accessibilityLabel(label)
    }

    private var ruler: some View {
        NavigationStack {
            Form {
                Section {
                    Picker("Яку сторону виміряно", selection: $side) { ForEach(0..<3, id: \.self) { Text("\(Self.names[$0]), \(show(raw[$0]))").tag($0) } }
                    TextField("Насправді, мм", text: $typed).keyboardType(.decimalPad)
                } footer: { Text("Виміряй річ лінійкою чи штангенциркулем. Решта сторін зміниться в тій самій пропорції.") }
                if fix != 1 { Button("Скинути уточнення") { put(1) } }
            }
            .navigationTitle("Уточнити розмір").navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) { Button("Скасувати") { asking = false } }
                ToolbarItem(placement: .confirmationAction) {
                    let v = Float(typed.replacingOccurrences(of: ",", with: ".")).flatMap { $0 > 0 && raw[side] > 0 ? $0 / raw[side] : nil }
                    Button("Готово") { if let v { put(v) } }.disabled(v.map { $0 < 0.2 || $0 > 5 } ?? true)
                }
            }
        }
    }
    private func put(_ v: Float) { fix = v; UserDefaults.standard.set(v, forKey: key); asking = false }

    private func make() {
        guard let stl = scan.files.first(where: { $0.pathExtension == "stl" }) else { return }
        let k = fix * Float(percent) / 100
        if k == 1 { ready = stl; return }
        let out = FileManager.default.temporaryDirectory.appendingPathComponent("\(scan.kind)\(percent == 100 ? "" : " \(percent)%").stl")
        do { try ModelSize.scaled(stl, by: k, to: out); ready = out } catch { failure = error.localizedDescription }
    }
}

struct ShareSheet: UIViewControllerRepresentable {
    let items: [Any]
    func makeUIViewController(context: Context) -> UIActivityViewController { UIActivityViewController(activityItems: items, applicationActivities: nil) }
    func updateUIViewController(_ c: UIActivityViewController, context: Context) {}
}
