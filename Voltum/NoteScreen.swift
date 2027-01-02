import AVFoundation
import SwiftUI

/// Нотатка в місці плану: текст, фото, голос. Без зв'язку лежить у телефоні, далі йде на комп'ютер сама.
struct NoteScreen: View {
    @ObservedObject var site: Site
    @State private var note: Work.Note
    private let old: Work.Note?
    @State private var level: Int
    @State private var camera = false
    @State private var fresh: [String] = []
    @State private var asking = false
    @StateObject private var voice = Voice()
    @FocusState private var typing: Bool
    @Environment(\.dismiss) private var dismiss

    init(site: Site, note: Work.Note?) {
        self.site = site
        let known = note.flatMap { n in site.work.notes.first { $0.id == n.id } }
        old = known
        let first = site.pack.rooms.filter { !$0.yard }.min { ($0.floor, -$0.area) < ($1.floor, -$1.area) } ?? site.pack.rooms.first
        let n = known ?? note ?? Work.Note(id: Work.newId(), room: first?.id ?? "", x: first?.middle.x ?? 0, y: first?.middle.y ?? 0)
        _note = State(initialValue: n)
        _level = State(initialValue: site.pack.room(n.room)?.floor ?? first?.floor ?? 1)
    }

    private var empty: Bool { note.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty && note.photos.isEmpty && note.voice.isEmpty }
    private var dirty: Bool { old.map { $0.text != note.text || $0.photos != note.photos || $0.voice != note.voice || $0.client != note.client || $0.x != note.x || $0.y != note.y } ?? !empty }

    var body: some View {
        let r = site.pack.room(note.room)
        VStack(spacing: 12) {
            Head(title: "Нотатка", sub: r.map { $0.name + ($0.area > 0 ? ", \(Say.one($0.area)) м²" : "") } ?? "", back: { if dirty { asking = true } else { quit() } }).padding(.horizontal, 20)
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if !site.pack.rooms.isEmpty {
                        PlanCanvas(drawing: PlanDrawing(pack: site.pack, floor: level, image: PlanImages.of(site, level), pin: Spot(note.x, note.y)), tap: { at, _ in place(at) }, focus: old == nil && note.room.isEmpty ? nil : Spot(note.x, note.y))
                            .frame(height: typing ? 150 : 260).background(Tone.paper).clipShape(RoundedRectangle(cornerRadius: 16)).overlay(RoundedRectangle(cornerRadius: 16).strokeBorder(Tone.line))
                            .overlay(alignment: .bottomLeading) { floors }
                    }
                    Text("Що тут").font(.headline).foregroundStyle(Tone.ink)
                    TextField("Наприклад: ще одна розетка біля холодильника", text: $note.text, axis: .vertical).lineLimit(4...10).focused($typing)
                        .foregroundStyle(Tone.ink).padding(14).background(Tone.card, in: RoundedRectangle(cornerRadius: 14)).overlay(RoundedRectangle(cornerRadius: 14).strokeBorder(Tone.line))
                    HStack(spacing: 8) {
                        Chip(title: "Фото", on: false) { typing = false; camera = true }.frame(maxWidth: .infinity)
                        Chip(title: voice.recording ? "Зупинити, \(voice.seconds) с" : "Голос", on: voice.recording, color: Ink.bad) { typing = false; record() }.frame(maxWidth: .infinity)
                        Chip(title: "Для клієнта", on: note.client) { note.client.toggle() }.frame(maxWidth: .infinity)
                    }
                    if let e = voice.error { Text(e).font(.footnote).foregroundStyle(Ink.bad) }
                    if !note.voice.isEmpty {
                        HStack {
                            Button { voice.play(site.url(note.voice)) } label: { Label(voice.playing ? "Грає…" : "Прослухати запис", systemImage: voice.playing ? "speaker.wave.2" : "play.fill").font(.subheadline.weight(.semibold)).foregroundStyle(Tone.petrol) }
                            Spacer()
                            Button { note.voice = "" } label: { Image(systemName: "xmark").foregroundStyle(Tone.soft).frame(width: 44, height: 44) }.accessibilityLabel("Прибрати запис")
                        }.padding(.leading, 14).frame(minHeight: 48).background(Tone.card, in: RoundedRectangle(cornerRadius: 14))
                    }
                    if !note.photos.isEmpty {
                        LazyVGrid(columns: [GridItem(.adaptive(minimum: 100), spacing: 8)], spacing: 8) {
                            ForEach(note.photos, id: \.self) { f in
                                Thumb(url: site.url(f)).frame(height: 100).clipShape(RoundedRectangle(cornerRadius: 12))
                                    .overlay(alignment: .topTrailing) { Button { note.photos.removeAll { $0 == f } } label: { Image(systemName: "xmark.circle.fill").font(.title2).symbolRenderingMode(.palette).foregroundStyle(.white, .black.opacity(0.6)).padding(5) }.accessibilityLabel("Прибрати фото") }
                            }
                        }
                    }
                    Text("На комп'ютері нотатка з'явиться в тому самому місці плану. Торкнись плану, щоб пересунути її.").font(.footnote).foregroundStyle(Tone.soft)
                    if let old {
                        Button(site.work.shut(old.id) ? "Відкрити знову" : "Зроблено, закрити нотатку") { site.edit { $0.shut(old.id, !site.work.shut(old.id)) }; quit() }.buttonStyle(SideButton())
                        Button("Видалити нотатку", role: .destructive) { site.edit { $0.drop(old.id) }; quit() }.frame(maxWidth: .infinity, minHeight: 44)
                    }
                }.padding(.horizontal, 20).padding(.bottom, 12)
            }.scrollDismissesKeyboard(.interactively)
            Button("Зберегти", action: save).buttonStyle(MainButton()).disabled(empty || voice.recording).padding(.horizontal, 20).padding(.bottom, 8)
        }
        .padding(.top, 6).background(Tone.paper.ignoresSafeArea()).tint(Tone.petrol)
        .fullScreenCover(isPresented: $camera) { Snapshot { d in if let f = keep(d) { note.photos.append(f) } }.ignoresSafeArea() }
        .confirmationDialog("Зберегти нотатку?", isPresented: $asking, titleVisibility: .visible) {
            if !empty { Button("Зберегти", action: save) }
            Button("Не зберігати", role: .destructive) { for f in fresh { try? FileManager.default.removeItem(at: site.url(f)) }; quit() }
        }
    }

    @ViewBuilder private var floors: some View {
        let f = Set(site.pack.rooms.map(\.floor)).sorted()
        if f.count > 1 {
            HStack(spacing: 6) { ForEach(f, id: \.self) { n in
                Button(n == -1 ? "Двір" : "\(n)") { level = n }.font(.headline).foregroundStyle(n == level ? Tone.onPetrol : Tone.ink).frame(minWidth: 40, minHeight: 40).padding(.horizontal, n == -1 ? 6 : 0).background(n == level ? Tone.petrol : Tone.card, in: RoundedRectangle(cornerRadius: 10))
            } }.padding(8)
        }
    }
    private func place(_ at: Spot) {
        typing = false
        guard let r = site.pack.room(at: at, floor: level) else { return }
        note.room = r.id; note.x = at.x; note.y = at.y
    }
    private func record() {
        if voice.recording { if let f = voice.stop() { note.voice = f }; return }
        let f = "golos-" + Work.newId() + ".m4a"
        fresh.append(f)
        voice.start(site.url(f))
    }
    private func keep(_ d: Data) -> String? {
        let f = "foto-" + Work.newId() + ".jpg"
        do { try d.write(to: site.url(f), options: .atomic) } catch { SiteStore.shared.failure = "Фото не збережено: " + error.localizedDescription; return nil }
        fresh.append(f)
        return f
    }
    private func save() {
        if voice.recording, let f = voice.stop() { note.voice = f }
        note.text = note.text.trimmingCharacters(in: .whitespacesAndNewlines)
        if dirty { site.edit { $0.put(note) } }
        for f in fresh where !note.photos.contains(f) && note.voice != f { try? FileManager.default.removeItem(at: site.url(f)) }
        quit()
    }
    private func quit() { _ = voice.stop(); dismiss() }
}

/// Запис голосу в m4a і прослуховування.
@MainActor final class Voice: NSObject, ObservableObject, AVAudioPlayerDelegate {
    @Published var recording = false
    @Published var playing = false
    @Published var seconds = 0
    @Published var error: String?
    private var rec: AVAudioRecorder?
    private var player: AVAudioPlayer?
    private var timer: Timer?

    func start(_ url: URL) {
        error = nil
        AVAudioApplication.requestRecordPermission { ok in
            DispatchQueue.main.async {
                guard ok else { self.error = "Дозволь мікрофон: Параметри → VOLTUM → Мікрофон"; return }
                do {
                    let s = AVAudioSession.sharedInstance()
                    try s.setCategory(.playAndRecord, mode: .default, options: [.defaultToSpeaker])
                    try s.setActive(true)
                    let r = try AVAudioRecorder(url: url, settings: [AVFormatIDKey: kAudioFormatMPEG4AAC, AVSampleRateKey: 22050, AVNumberOfChannelsKey: 1, AVEncoderAudioQualityKey: AVAudioQuality.medium.rawValue])
                    guard r.record(forDuration: 300) else { self.error = "Не вдалося почати запис"; return }
                    self.rec = r
                    self.recording = true
                    self.seconds = 0
                    Awake.set("voice", true)
                    self.timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.seconds += 1 } }
                } catch { self.error = error.localizedDescription }
            }
        }
    }
    /// Назва записаного файлу.
    func stop() -> String? {
        player?.stop()
        playing = false
        guard let r = rec else { return nil }
        r.stop()
        rec = nil
        timer?.invalidate()
        recording = false
        Awake.set("voice", false)
        try? AVAudioSession.sharedInstance().setActive(false, options: .notifyOthersOnDeactivation)
        return r.url.lastPathComponent
    }
    func play(_ url: URL) {
        if playing { player?.stop(); playing = false; return }
        do {
            try AVAudioSession.sharedInstance().setCategory(.playback)
            let p = try AVAudioPlayer(contentsOf: url)
            p.delegate = self
            player = p
            playing = p.play()
        } catch { self.error = "Запис не відкривається" }
    }
    nonisolated func audioPlayerDidFinishPlaying(_ p: AVAudioPlayer, successfully ok: Bool) { DispatchQueue.main.async { self.playing = false } }
}

/// Системна камера для одного фото; без камери – вибір із фотоплівки.
struct Snapshot: UIViewControllerRepresentable {
    let take: (Data) -> Void
    @Environment(\.dismiss) private var dismiss
    func makeUIViewController(context: Context) -> UIImagePickerController {
        let c = UIImagePickerController()
        c.sourceType = UIImagePickerController.isSourceTypeAvailable(.camera) ? .camera : .photoLibrary
        c.delegate = context.coordinator
        return c
    }
    func updateUIViewController(_ c: UIImagePickerController, context: Context) {}
    func makeCoordinator() -> Hand { Hand(self) }
    final class Hand: NSObject, UIImagePickerControllerDelegate, UINavigationControllerDelegate {
        let me: Snapshot
        init(_ me: Snapshot) { self.me = me }
        func imagePickerController(_ p: UIImagePickerController, didFinishPickingMediaWithInfo info: [UIImagePickerController.InfoKey: Any]) {
            if let i = info[.originalImage] as? UIImage, let d = i.fitted(2400).jpegData(compressionQuality: 0.82) { me.take(d) }
            me.dismiss()
        }
        func imagePickerControllerDidCancel(_ p: UIImagePickerController) { me.dismiss() }
    }
}

extension UIImage {
    /// Не більше заданої сторони й завжди правильно повернуте.
    func fitted(_ side: CGFloat) -> UIImage {
        let k = min(1, side / max(size.width, size.height) / 1), z = CGSize(width: (size.width * k).rounded(), height: (size.height * k).rounded())
        let f = UIGraphicsImageRendererFormat()
        f.scale = 1
        f.opaque = true
        return UIGraphicsImageRenderer(size: z, format: f).image { _ in draw(in: CGRect(origin: .zero, size: z)) }
    }
}

/// Мініатюра з диска, не більша, ніж треба екрану.
struct Thumb: View {
    let url: URL
    @State private var image: UIImage?
    var body: some View {
        GeometryReader { g in
            ZStack {
                Tone.line
                if let image { Image(uiImage: image).resizable().scaledToFill().frame(width: g.size.width, height: g.size.height) } else { Image(systemName: "photo").foregroundStyle(Tone.soft) }
            }.clipped()
        }
        .task(id: url) {
            let u = url
            image = await Task.detached(priority: .utility) { () -> UIImage? in
                let o: [CFString: Any] = [kCGImageSourceCreateThumbnailFromImageAlways: true, kCGImageSourceCreateThumbnailWithTransform: true, kCGImageSourceThumbnailMaxPixelSize: 480]
                return CGImageSourceCreateWithURL(u as CFURL, nil).flatMap { CGImageSourceCreateThumbnailAtIndex($0, 0, o as CFDictionary) }.map { UIImage(cgImage: $0) }
            }.value
        }
    }
}
