import Foundation

struct Scan: Identifiable {
    let folder: URL
    let date: Date
    var id: String { folder.path }
    var name: String { folder.lastPathComponent }
    var files: [URL] {
        let all = (try? FileManager.default.contentsOfDirectory(
            at: folder, includingPropertiesForKeys: nil, options: .skipsHiddenFiles)) ?? []
        return all.filter { !$0.hasDirectoryPath }
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
    }
}

enum ScanStore {
    /// Документи видно у програмі «Файли» та на комп'ютері через кабель.
    static var root: URL {
        FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
    }

    static func newFolder(_ prefix: String) throws -> URL {
        let f = DateFormatter()
        f.locale = Locale(identifier: "en_US_POSIX")
        f.dateFormat = "yyyy-MM-dd HH-mm-ss"
        let url = root.appendingPathComponent("\(prefix) \(f.string(from: Date()))", isDirectory: true)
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
