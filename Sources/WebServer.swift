import Foundation
import Network

extension Notification.Name { static let scansChanged = Notification.Name("scansChanged") }

/// Невеликий вебсервер у мережі Wi-Fi.
/// Браузер бачить скани, лише доки відкрито екран передачі, за одноразовим кодом.
/// Програма для Windows раз з'єднується за цим кодом і далі працює з власним ключем.
final class WebServer: ObservableObject {
    static let shared = WebServer()
    static let inbox = "З комп'ютера"

    @Published var address: String?
    @Published var error: String?
    @Published var code = ""
    @Published var paired = false
    @Published var lastSeen: Date?

    private var listener: NWListener?
    private let queue = DispatchQueue(label: "ua.skan3d.web")
    // Стан нижче змінюється лише в queue.
    private var openCode: String?
    private var failures = 0
    private var tokens: Set<String>
    private let defaults: UserDefaults

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        tokens = Set(defaults.stringArray(forKey: "pcTokens") ?? [])
        paired = !tokens.isEmpty
    }

    static func newCode() -> String { String(format: "%06d", Int.random(in: 0...999_999)) }

    func openSharing(code: String = WebServer.newCode()) {
        self.code = code
        queue.async { self.openCode = code; self.failures = 0 }
        start()
    }

    func closeSharing() {
        queue.async { self.openCode = nil }
        if !paired { stop() }
    }

    func forgetComputers() {
        paired = false
        lastSeen = nil
        defaults.removeObject(forKey: "pcTokens")
        queue.async { self.tokens = [] }
    }

    func start(port: UInt16 = 8080) {
        guard listener == nil else { return }
        error = nil
        do {
            let params = NWParameters.tcp
            params.allowLocalEndpointReuse = true
            let l = try NWListener(using: params, on: NWEndpoint.Port(rawValue: port)!)
            l.newConnectionHandler = { [weak self] c in self?.accept(c) }
            l.stateUpdateHandler = { [weak self] state in
                DispatchQueue.main.async {
                    guard let self else { return }
                    switch state {
                    case .ready:
                        if let ip = Self.localIP() { self.address = "http://\(ip):\(port)/" } else {
                            self.error = "Телефон не підключений до Wi-Fi."
                        }
                    case .failed(let e):
                        self.error = "Не вдалося запустити передачу: \(e.localizedDescription)"
                        self.stop()
                    default: break
                    }
                }
            }
            l.start(queue: queue)
            listener = l
        } catch {
            self.error = error.localizedDescription
        }
    }

    func stop() {
        listener?.cancel()
        listener = nil
        address = nil
    }

    // MARK: - HTTP

    private struct Request {
        var method: String, path: [String], query: String, headers: [String: String], body: Data
    }

    private func accept(_ c: NWConnection) {
        c.start(queue: queue)
        read(c, Data())
    }

    private func read(_ c: NWConnection, _ buffer: Data) {
        c.receive(minimumIncompleteLength: 1, maximumLength: 65_536) { [weak self] data, _, done, error in
            guard let self, error == nil else { c.cancel(); return }
            var all = buffer
            if let data { all.append(data) }
            if let end = all.range(of: Data("\r\n\r\n".utf8)) {
                let lines = String(decoding: all[..<end.lowerBound], as: UTF8.self).components(separatedBy: "\r\n")
                let first = lines[0].components(separatedBy: " ")
                guard first.count >= 2 else { c.cancel(); return }
                var headers: [String: String] = [:]
                for l in lines.dropFirst() {
                    if let i = l.firstIndex(of: ":") {
                        headers[l[..<i].lowercased()] = l[l.index(after: i)...].trimmingCharacters(in: .whitespaces)
                    }
                }
                let url = first[1].split(separator: "?", maxSplits: 1, omittingEmptySubsequences: false).map(String.init)
                self.respond(c, Request(
                    method: first[0], path: url[0].split(separator: "/").map { String($0).removingPercentEncoding ?? "" },
                    query: url.count > 1 ? url[1] : "", headers: headers, body: Data(all[end.upperBound...])))
            } else if done || all.count > 65_536 {
                c.cancel()
            } else {
                self.read(c, all)
            }
        }
    }

    /// Після десяти помилок код перестає діяти, тому підібрати його не вийде.
    private func check(_ given: String) -> Bool {
        guard let openCode, failures < 10 else { return false }
        if given == openCode { return true }
        failures += 1
        return false
    }

    private func respond(_ c: NWConnection, _ r: Request) {
        if r.path.first == "api" { return api(c, r) }
        guard r.method == "GET" else { return send(c, "405 Method Not Allowed", "Лише перегляд") }
        guard let given = r.path.first, check(given) else {
            return send(c, "404 Not Found", "Перевір адресу: вона має закінчуватися кодом з екрана телефона.")
        }
        if r.path.count == 1 { return send(c, "200 OK", page(given)) }
        if r.path[1] == "zip", r.path.count == 3, let scan = ScanStore.all().first(where: { $0.name == r.path[2] }) {
            let tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString + ".zip")
            do {
                try ScanStore.zip(scan.folder, to: tmp)
                sendFile(c, tmp, as: scan.name + ".zip", deleteAfter: true)
            } catch {
                send(c, "500 Internal Server Error", "Не вдалося створити архів.")
            }
        } else if r.path[1] == "file", r.path.count == 4, let file = find(r.path[2], r.path[3]) {
            sendFile(c, file, as: r.path[2] + " " + r.path[3], deleteAfter: false)
        } else {
            send(c, "404 Not Found", "Такого файлу немає.")
        }
    }

    /// Шукаємо лише серед справжніх сканів, тому вийти за межі теки неможливо.
    private func find(_ scan: String, _ file: String) -> URL? {
        ScanStore.all().first { $0.name == scan }?.files.first { $0.lastPathComponent == file }
    }

    // MARK: - Програма для Windows

    private func api(_ c: NWConnection, _ r: Request) {
        let action = r.path.count > 1 ? r.path[1] : ""
        if action == "hello" { return json(c, "200 OK", ["app": "skan3d"]) }
        if action == "pair" {
            guard check(r.query.replacingOccurrences(of: "code=", with: "")) else {
                return json(c, "403 Forbidden", ["error": "code"])
            }
            let token = UUID().uuidString + UUID().uuidString
            tokens.insert(token)
            defaults.set(Array(tokens), forKey: "pcTokens")
            DispatchQueue.main.async { self.paired = true; self.lastSeen = Date() }
            return json(c, "200 OK", ["token": token])
        }
        guard let token = r.headers["x-token"], tokens.contains(token) else {
            return json(c, "401 Unauthorized", ["error": "token"])
        }
        DispatchQueue.main.async { self.lastSeen = Date() }
        if action == "scans" { return json(c, "200 OK", list()) }
        if action == "file", r.path.count == 4, let file = find(r.path[2], r.path[3]) {
            return sendFile(c, file, as: r.path[3], deleteAfter: false)
        }
        if action == "upload", r.method == "PUT", r.path.count == 3 { return upload(c, r) }
        json(c, "404 Not Found", ["error": "path"])
    }

    private func list() -> [[String: Any]] {
        ScanStore.all().filter { $0.name != Self.inbox }.compactMap { s in
            var files: [[String: Any]] = [], fresh = false
            for f in s.files {
                // Новий URL, бо старий пам'ятає попередній розмір файлу.
                let v = try? URL(fileURLWithPath: f.path).resourceValues(forKeys: [.fileSizeKey, .contentModificationDateKey])
                let date = v?.contentModificationDate ?? .distantPast
                if abs(date.timeIntervalSinceNow) < 3 { fresh = true }
                files.append(["name": f.lastPathComponent, "size": v?.fileSize ?? 0, "time": Int(date.timeIntervalSince1970)])
            }
            // Скан ще записується: віддамо його за кілька секунд.
            return fresh ? nil : ["name": s.name, "files": files]
        }
    }

    private func json(_ c: NWConnection, _ status: String, _ value: Any) {
        let body = (try? JSONSerialization.data(withJSONObject: value)) ?? Data("{}".utf8)
        reply(c, status, "application/json", body)
    }

    private func upload(_ c: NWConnection, _ r: Request) {
        let name = (r.path[2] as NSString).lastPathComponent
        guard !name.isEmpty, !name.hasPrefix("."), name != "/", let size = Int(r.headers["content-length"] ?? ""),
              size > 0, size <= 1_000_000_000 else { return json(c, "400 Bad Request", ["error": "file"]) }
        let tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        FileManager.default.createFile(atPath: tmp.path, contents: nil)
        guard let handle = try? FileHandle(forWritingTo: tmp) else { return json(c, "500 Internal Server Error", ["error": "disk"]) }

        func fail() {
            try? handle.close()
            try? FileManager.default.removeItem(at: tmp)
        }
        func write(_ d: Data, _ left: Int) {
            do { try handle.write(contentsOf: d.prefix(left)) } catch {
                fail()
                return json(c, "507 Insufficient Storage", ["error": "disk"])
            }
            let rest = left - min(left, d.count)
            if rest > 0 {
                c.receive(minimumIncompleteLength: 1, maximumLength: 262_144) { data, _, _, error in
                    guard let data, !data.isEmpty, error == nil else { fail(); c.cancel(); return }
                    write(data, rest)
                }
                return
            }
            do {
                try handle.close()
                let folder = ScanStore.root.appendingPathComponent(Self.inbox, isDirectory: true)
                try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
                let target = folder.appendingPathComponent(name)
                if FileManager.default.fileExists(atPath: target.path) { try FileManager.default.removeItem(at: target) }
                try FileManager.default.moveItem(at: tmp, to: target)
                DispatchQueue.main.async { NotificationCenter.default.post(name: .scansChanged, object: nil) }
                json(c, "200 OK", ["ok": true])
            } catch {
                fail()
                json(c, "500 Internal Server Error", ["error": "disk"])
            }
        }
        write(r.body, size)
    }

    private func send(_ c: NWConnection, _ status: String, _ body: String) {
        reply(c, status, "text/html; charset=utf-8", Data(Self.wrap(body).utf8))
    }

    private func reply(_ c: NWConnection, _ status: String, _ type: String, _ body: Data) {
        let head = "HTTP/1.1 \(status)\r\nContent-Type: \(type)\r\n"
            + "Content-Length: \(body.count)\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
        c.send(content: Data(head.utf8) + body, contentContext: .finalMessage, isComplete: true,
               completion: .contentProcessed { _ in c.cancel() })
    }

    /// Надсилає частинами, щоб великі скани не займали пам'ять.
    private func sendFile(_ c: NWConnection, _ url: URL, as name: String, deleteAfter: Bool) {
        func cleanup() { if deleteAfter { try? FileManager.default.removeItem(at: url) } }
        guard let handle = try? FileHandle(forReadingFrom: url),
              let size = try? handle.seekToEnd(), (try? handle.seek(toOffset: 0)) != nil else {
            cleanup()
            return send(c, "500 Internal Server Error", "Файл не читається.")
        }
        let head = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: \(size)\r\n"
            + "Content-Disposition: attachment; filename*=UTF-8''\(Self.encode(name))\r\nConnection: close\r\n\r\n"
        func finish() {
            try? handle.close()
            cleanup()
        }
        func next() {
            guard let chunk = try? handle.read(upToCount: 262_144), !chunk.isEmpty else {
                finish()
                c.send(content: nil, contentContext: .finalMessage, isComplete: true,
                       completion: .contentProcessed { _ in c.cancel() })
                return
            }
            c.send(content: chunk, completion: .contentProcessed { error in
                if error != nil { finish(); c.cancel() } else { next() }
            })
        }
        c.send(content: Data(head.utf8), completion: .contentProcessed { error in
            if error != nil { finish(); c.cancel() } else { next() }
        })
    }

    // MARK: - Сторінка

    private func page(_ code: String) -> String {
        let scans = ScanStore.all()
        guard !scans.isEmpty else { return "<h1>Скан 3D</h1><p>Сканів поки немає.</p>" }
        var out = "<h1>Скан 3D</h1>"
        for s in scans {
            let scan = Self.encode(s.name)
            out += "<section><h2>\(Self.escape(s.name))</h2><ul>"
            for f in s.files {
                let bytes = (try? f.resourceValues(forKeys: [.fileSizeKey]))?.fileSize ?? 0
                let size = ByteCountFormatter.string(fromByteCount: Int64(bytes), countStyle: .file)
                out += "<li><a href=\"/\(code)/file/\(scan)/\(Self.encode(f.lastPathComponent))\">"
                    + "\(Self.escape(f.lastPathComponent))</a> <small>\(size)</small></li>"
            }
            out += "</ul><a class=\"zip\" href=\"/\(code)/zip/\(scan)\">Завантажити все одним архівом</a></section>"
        }
        return out
    }

    private static func wrap(_ body: String) -> String {
        """
        <!DOCTYPE html><html lang="uk"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width"><title>Скан 3D</title><style>
        :root{color-scheme:light dark}
        body{font:17px/1.5 system-ui,sans-serif;max-width:680px;margin:40px auto;padding:0 20px}
        section{border-top:1px solid #8886;padding:16px 0}h2{font-size:19px;margin:0 0 8px}
        ul{padding-left:20px;margin:0 0 12px}small{opacity:.7}a{color:#0d8f8a}.zip{font-weight:600}
        </style></head><body>\(body)</body></html>
        """
    }

    private static func encode(_ s: String) -> String {
        s.addingPercentEncoding(withAllowedCharacters: CharacterSet(charactersIn:
            "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._~")) ?? ""
    }

    private static func escape(_ s: String) -> String {
        s.replacingOccurrences(of: "&", with: "&amp;").replacingOccurrences(of: "<", with: "&lt;")
            .replacingOccurrences(of: ">", with: "&gt;").replacingOccurrences(of: "\"", with: "&quot;")
    }

    /// Адреса у Wi-Fi (en0) або в мережі, яку роздає сам телефон (bridge).
    static func localIP() -> String? {
        var list: UnsafeMutablePointer<ifaddrs>?
        guard getifaddrs(&list) == 0 else { return nil }
        defer { freeifaddrs(list) }
        var found: [String: String] = [:]
        var p = list
        while let i = p {
            p = i.pointee.ifa_next
            guard let addr = i.pointee.ifa_addr, addr.pointee.sa_family == UInt8(AF_INET) else { continue }
            var host = [CChar](repeating: 0, count: Int(NI_MAXHOST))
            if getnameinfo(addr, socklen_t(addr.pointee.sa_len), &host, socklen_t(host.count),
                           nil, 0, NI_NUMERICHOST) == 0 {
                found[String(cString: i.pointee.ifa_name)] = String(cString: host)
            }
        }
        return found["en0"] ?? found.first { $0.key.hasPrefix("bridge") }?.value
    }
}
