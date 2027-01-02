import Foundation

struct Scan: Identifiable {
    let folder: URL
    let date: Date
    /// Назва для комп'ютера, коли вона не збігається з текою.
    var alias: String?
    /// Які файли передавати; nil – усі.
    var only: ((String) -> Bool)?
    var id: String { folder.path }
    var name: String { alias ?? folder.lastPathComponent }
    var files: [URL] {
        let all = (try? FileManager.default.contentsOfDirectory(
            at: folder, includingPropertiesForKeys: nil, options: .skipsHiddenFiles)) ?? []
        return all.filter { !$0.hasDirectoryPath && (only?($0.lastPathComponent) ?? true) }
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
    }
}

enum ScanStore {
    /// Документи видно у програмі «Файли» та на комп'ютері через кабель.
    static let documents = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
    /// Де лежать скани: у «Скан 3D» – просто в документах, у VOLTUM – в окремій теці.
    static var root = documents

    static func newFolder(_ prefix: String) throws -> URL {
        let f = DateFormatter()
        f.locale = Locale(identifier: "en_US_POSIX")
        f.dateFormat = "yyyy-MM-dd HH-mm-ss"
        // Кілька кімнат зберігаються в ту саму секунду: кожній своя тека.
        var date = Date(), url = root.appendingPathComponent("\(prefix) \(f.string(from: date))", isDirectory: true)
        while FileManager.default.fileExists(atPath: url.path) { date += 1; url = root.appendingPathComponent("\(prefix) \(f.string(from: date))", isDirectory: true) }
        try FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        return url
    }

    static func tempFolder(_ name: String) throws -> URL {
        let url = FileManager.default.temporaryDirectory
            .appendingPathComponent("\(name)-\(UUID().uuidString)", isDirectory: true)
        try FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        return url
    }

    static func all() -> [Scan] {
        let urls = (try? FileManager.default.contentsOfDirectory(
            at: root, includingPropertiesForKeys: [.creationDateKey], options: .skipsHiddenFiles)) ?? []
        return urls.filter(\.hasDirectoryPath)
            .map { url in
                let date = (try? url.resourceValues(forKeys: [.creationDateKey]))?.creationDate
                return Scan(folder: url, date: date ?? .distantPast)
            }
            .filter { !$0.files.isEmpty }
            .sorted { $0.date > $1.date }
    }

    /// Нова назва скану; дата лишається, тому комп'ютер упізнає його й перейменує свою копію.
    static func rename(_ scan: Scan, _ name: String) throws {
        let clean = name.components(separatedBy: CharacterSet(charactersIn: "/\\:*?\"<>|").union(.newlines)).joined(separator: " ").trimmingCharacters(in: .whitespaces)
        guard !clean.isEmpty, !clean.hasPrefix(".") else { return }
        let old = scan.folder.lastPathComponent, stamp = old.count > 20 ? String(old.suffix(20)) : ""
        let to = scan.folder.deletingLastPathComponent().appendingPathComponent(String(clean.prefix(60)) + stamp, isDirectory: true)
        guard to.path != scan.folder.path else { return }
        try FileManager.default.moveItem(at: scan.folder, to: to)
    }

    /// Пакує теку в ZIP системним засобом, без сторонніх бібліотек.
    static func zip(_ folder: URL, to destination: URL) throws {
        var coordError: NSError?
        var copyError: Error?
        NSFileCoordinator().coordinate(readingItemAt: folder, options: .forUploading, error: &coordError) { tmp in
            do { try FileManager.default.copyItem(at: tmp, to: destination) } catch { copyError = error }
        }
        if let e = coordError { throw e }
        if let e = copyError { throw e }
    }
}
