import Foundation
import Network

extension Notification.Name { static let scansChanged = Notification.Name("scansChanged") }

/// Чим сервер одного додатка відрізняється від іншого.
struct ServerKind {
    var port: UInt16 = 8080, service = "_skan3d._tcp", title = "Скан 3D"
    var scans: () -> [Scan] = { ScanStore.all().filter { $0.name != WebServer.inbox } }
    /// Власні адреси додатка: прочитати коротку відповідь або прийняти файл. nil і false – такої адреси немає.
    var get: (([String]) -> Data?)?
    var put: (([String], URL) -> Bool)?
}

/// Сервер додатка. Ноутбук говорить із ним через зашифрований канал: по Wi-Fi, точці доступу або кабелю.
/// Звичайний браузер працює без шифрування, тому вмикається окремо й лише на час показу екрана.
final class WebServer: ObservableObject {
    static let shared = WebServer()
    static let inbox = "З комп'ютера"
    /// Задається на старті додатка, до першого звертання до shared.
    static var kind = ServerKind()

    @Published var address: String?
    @Published var error: String?
    @Published var code = ""
    @Published var browserCode: String?
    @Published var paired = false
    @Published var lastSeen: Date?
    @Published var byCable = false

    /// Файл, який зараз іде на ноутбук, і скільки вже передано.
    @Published var sending: String?
    @Published var sentFiles = 0

    private var listener: NWListener?
    private var wanted = false
    private var bonjour = true
    private var port: UInt16 = WebServer.kind.port
    private var sharing = false
    private let queue = DispatchQueue(label: "ua.skan3d.web")
    private let store: KeyStore
    // Стан нижче змінюється лише в queue.
    private var keys: [Data]
    private var pending: Data?
    private var salt = Crypt.random(16)
    private var openCode: String?
    private var failures = 0

    init(store: KeyStore = .keychain) {
        self.store = store
        keys = store.load()
        paired = !keys.isEmpty
    }

    func openSharing(code: String = Crypt.newCode()) {
        sharing = true
        self.code = code
        queue.async {
            self.salt = Crypt.random(16)
            self.pending = Crypt.key(code: code, salt: self.salt)
        }
        start()
    }

    func closeSharing() {
        sharing = false
        queue.async { self.pending = nil }
        setBrowser(false)
        if !paired { stop() }
    }

    func setBrowser(_ on: Bool, code: String = String(format: "%06d", Int.random(in: 0...999_999))) {
        browserCode = on ? code : nil
        queue.async { self.openCode = on ? code : nil; self.failures = 0 }
    }

    func forgetComputers() {
        paired = false
        lastSeen = nil
        queue.async { self.keys = []; self.store.save([]) }
    }

    /// Після повернення в додаток: зв'язок потрібен і тоді, коли ноутбук ще лише з'єднують.
    func resume() { if paired || sharing { start(port: port) } }

    func start(port: UInt16 = WebServer.kind.port) {
        self.port = port
        wanted = true
        guard listener == nil else { address = Self.localIP().map { "http://\($0):\(port)/" }; return }
        do {
            let params = NWParameters.tcp
            params.allowLocalEndpointReuse = true
            if let tcp = params.defaultProtocolStack.transportProtocol as? NWProtocolTCP.Options {
                tcp.enableKeepalive = true
                tcp.keepaliveIdle = 10
                tcp.noDelay = true
            }
            let l = try NWListener(using: params, on: NWEndpoint.Port(rawValue: port)!)
            // Ноутбук знаходить телефон за цим оголошенням, без перебору адрес.
            if bonjour { l.service = NWListener.Service(name: nil, type: Self.kind.service) }
            l.newConnectionHandler = { [weak self] c in self?.accept(c) }
            l.stateUpdateHandler = { [weak self, weak l] state in
                DispatchQueue.main.async {
                    // Стара зупинка не має гасити новий сервер.
                    guard let self, let l, self.listener === l else { return }
                    switch state {
                    case .ready:
                        self.error = nil
                        self.address = Self.localIP().map { "http://\($0):\(port)/" }
                    case .failed(let e), .waiting(let e):
                        self.bonjour = false
                        self.again(e.localizedDescription)
                    default: break
                    }
                }
            }
            listener = l
            l.start(queue: queue)
        } catch {
            again(error.localizedDescription)
        }
    }

    /// Не вийшло – пробуємо знову, доки зв'язок потрібен.
    private func again(_ why: String) {
        listener?.cancel()
        listener = nil
        address = nil
        error = "Зв'язок перезапускається: \(why)"
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { [weak self] in
            guard let self, self.wanted, self.listener == nil else { return }
            self.start(port: self.port)
        }
    }

    func stop() {
        wanted = false
        listener?.cancel()
        listener = nil
        address = nil
        error = nil
    }

    private var active = 0
    private func began(_ name: String) {
        active += 1
        DispatchQueue.main.async { self.sending = name }
    }
    private func ended(_ whole: Bool) {
        active -= 1
        let idle = active == 0
        DispatchQueue.main.async {
            if whole { self.sentFiles += 1 }
            // Між файлами екран лишається ввімкненим.
            if idle { DispatchQueue.main.asyncAfter(deadline: .now() + 6) { self.queue.async { if self.active == 0 { DispatchQueue.main.async { self.sending = nil } } } } }
        }
    }

    // MARK: - Вхід

    private func accept(_ c: NWConnection) {
        c.start(queue: queue)
        let link = Link(c)
        link.exact(4) { [weak self] magic in
            guard let self, let magic else { c.cancel(); return }
            switch String(decoding: magic, as: UTF8.self) {
            case "S3H1": // Знайомство: сіль для коду й чи відкрито екран з'єднання.
                link.send(Data("S3H1".utf8) + self.salt + Data([self.pending == nil ? 0 : 1]), last: true) { _ in c.cancel() }
            case "S3T1": self.handshake(link)
            default: self.read(link, magic, secure: false)
            }
        }
    }

    private func handshake(_ link: Link) {
        link.exact(48) { [weak self] d in
            guard let self, let d = d.map({ Data($0) }) else { link.cancel(); return }
            let id = d.prefix(16), client = Data(d.dropFirst(16)), server = Crypt.random(32)
            let isPending = self.pending.map { Crypt.id($0) == id } ?? false
            guard let key = isPending ? self.pending : self.keys.first(where: { Crypt.id($0) == id }) else {
                link.send(Data("S3T1".utf8) + Data([1]) + server, last: true) { _ in link.cancel() }
                return
            }
            var cable = false
            if case .hostPort(let host, _) = link.c.endpoint { cable = "\(host)".hasPrefix("127.") || "\(host)".hasPrefix("::1") }
            link.send(Data("S3T1".utf8) + Data([0]) + server) { _ in }
            link.secure(key, client: client, server: server)
            // Ключ запам'ятовуємо лише після першого правильно підписаного запису.
            link.receive { first in
                guard let first else { link.cancel(); return }
                if isPending, self.pending == key {
                    self.pending = nil
                    self.salt = Crypt.random(16)
                    self.keys.append(key)
                    // Використаний код більше не діє: показуємо новий.
                    DispatchQueue.main.async { if self.sharing { self.openSharing() } }
                    self.store.save(self.keys)
                }
                DispatchQueue.main.async { self.paired = true; self.lastSeen = Date(); self.byCable = cable }
                self.read(link, first, secure: true)
            }
        }
    }

    // MARK: - HTTP

    private struct Request {
        var method: String, path: [String], headers: [String: String], body: Data
    }

    private func read(_ c: Link, _ all: Data, secure: Bool) {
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
            let path = first[1].components(separatedBy: "?")[0].split(separator: "/").map { String($0).removingPercentEncoding ?? "" }
            let r = Request(method: first[0], path: path, headers: headers, body: Data(all[end.upperBound...]))
            if secure { api(c, r) } else { browser(c, r) }
        } else if all.count > 65_536 {
            c.cancel()
        } else {
            c.receive { [weak self] d in
                guard let self, let d else { c.cancel(); return }
                self.read(c, all + d, secure: secure)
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

    private func browser(_ c: Link, _ r: Request) {
        guard r.method == "GET" else { return send(c, "405 Method Not Allowed", "Лише перегляд") }
        guard let given = r.path.first, check(given) else {
            return send(c, "404 Not Found", "Перевір адресу та чи ввімкнено на телефоні доступ через браузер.")
        }
        if r.path.count == 1 { return send(c, "200 OK", page(given)) }
        if r.path[1] == "zip", r.path.count == 3, let scan = Self.kind.scans().first(where: { $0.name == r.path[2] }) {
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
        Self.kind.scans().first { $0.name == scan }?.files.first { $0.lastPathComponent == file }
    }

    // MARK: - Програма для Windows

    private func api(_ c: Link, _ r: Request) {
        if r.path == ["scans"] { return plain(c, "200 OK", list()) }
        if r.path.count == 3, r.path[0] == "file", let file = find(r.path[1], r.path[2]) {
            return sendFile(c, file, as: r.path[2], deleteAfter: false, from: UInt64(r.headers["x-from"] ?? "") ?? 0)
        }
        if r.path.count == 2, r.path[0] == "upload", r.method == "PUT" { return upload(c, r) }
        if r.path.first == "v" {
            let path = Array(r.path.dropFirst())
            if r.method == "PUT", let put = Self.kind.put { return receive(c, r) { put(path, $0) } }
            if r.method == "GET", let d = Self.kind.get?(path) { return reply(c, "200 OK", "application/json", d) }
        }
        plain(c, "404 Not Found", "")
    }

    /// Рядок на файл: скан, файл, розмір, час. Імена закодовано, тому табуляція безпечна.
    private func list() -> String {
        Self.kind.scans().map { s -> String in
            var out = ""
            for f in s.files {
                // Новий URL, бо старий пам'ятає попередній розмір файлу.
                let v = try? URL(fileURLWithPath: f.path).resourceValues(forKeys: [.fileSizeKey, .contentModificationDateKey])
                let date = v?.contentModificationDate ?? .distantPast
                // Скан ще записується: віддамо його за кілька секунд.
                if abs(date.timeIntervalSinceNow) < 3 { return "" }
                out += "\(Self.encode(s.name))\t\(Self.encode(f.lastPathComponent))\t\(v?.fileSize ?? 0)\t\(Int(date.timeIntervalSince1970))\n"
            }
            return out
        }.joined()
    }

    private func plain(_ c: Link, _ status: String, _ text: String) {
        reply(c, status, "text/plain; charset=utf-8", Data(text.utf8))
    }

    private func upload(_ c: Link, _ r: Request) {
        let name = (r.path[1] as NSString).lastPathComponent
        guard !name.isEmpty, !name.hasPrefix("."), name != "/" else { return plain(c, "400 Bad Request", "") }
        receive(c, r) { tmp in
            do {
                let folder = ScanStore.documents.appendingPathComponent(Self.inbox, isDirectory: true)
                try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
                let target = folder.appendingPathComponent(name)
                if FileManager.default.fileExists(atPath: target.path) { try FileManager.default.removeItem(at: target) }
                try FileManager.default.moveItem(at: tmp, to: target)
                DispatchQueue.main.async { NotificationCenter.default.post(name: .scansChanged, object: nil) }
                return true
            } catch { return false }
        }
    }

    /// Складає тіло запиту в тимчасовий файл і віддає його додатку.
    private func receive(_ c: Link, _ r: Request, _ done: @escaping (URL) -> Bool) {
        guard let size = Int(r.headers["content-length"] ?? ""), size > 0, size <= 1_000_000_000 else { return plain(c, "400 Bad Request", "") }
        let tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        FileManager.default.createFile(atPath: tmp.path, contents: nil)
        guard let handle = try? FileHandle(forWritingTo: tmp) else { return plain(c, "500 Internal Server Error", "") }

        func fail() {
            try? handle.close()
            try? FileManager.default.removeItem(at: tmp)
        }
        func write(_ d: Data, _ left: Int) {
            do { try handle.write(contentsOf: d.prefix(left)) } catch {
                fail()
                return plain(c, "507 Insufficient Storage", "")
            }
            let rest = left - min(left, d.count)
            if rest > 0 {
                c.receive { data in
                    guard let data, !data.isEmpty else { fail(); c.cancel(); return }
                    write(data, rest)
                }
                return
            }
            guard (try? handle.close()) != nil, done(tmp) else {
                fail()
                return plain(c, "500 Internal Server Error", "")
            }
            try? FileManager.default.removeItem(at: tmp)
            plain(c, "200 OK", "")
        }
        write(r.body, size)
    }

    private func send(_ c: Link, _ status: String, _ body: String) {
        reply(c, status, "text/html; charset=utf-8", Data(Self.wrap(body).utf8))
    }

    private func reply(_ c: Link, _ status: String, _ type: String, _ body: Data) {
        let head = "HTTP/1.1 \(status)\r\nContent-Type: \(type)\r\n"
            + "Content-Length: \(body.count)\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
        c.send(Data(head.utf8) + body, last: true) { _ in c.cancel() }
    }

    /// Надсилає частинами, щоб великі скани не займали пам'ять.
    private func sendFile(_ c: Link, _ url: URL, as name: String, deleteAfter: Bool, from: UInt64 = 0) {
        func cleanup() { if deleteAfter { try? FileManager.default.removeItem(at: url) } }
        guard let handle = try? FileHandle(forReadingFrom: url),
              let size = try? handle.seekToEnd(), (try? handle.seek(toOffset: from <= size ? from : 0)) != nil else {
            cleanup()
            return send(c, "500 Internal Server Error", "Файл не читається.")
        }
        // Обірваний файл продовжуємо з того самого місця.
        let start = from <= size ? from : 0
        began(name)
        let head = "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: \(size - start)\r\nX-From: \(start)\r\n"
            + "Content-Disposition: attachment; filename*=UTF-8''\(Self.encode(name))\r\nConnection: close\r\n\r\n"
        func finish(_ whole: Bool = false) {
            try? handle.close()
            cleanup()
            ended(whole)
        }
        func next() {
            guard let chunk = try? handle.read(upToCount: 262_144), !chunk.isEmpty else {
                finish(true)
                c.send(Data(), last: true) { _ in c.cancel() }
                return
            }
            c.send(chunk) { error in
                if error != nil { finish(); c.cancel() } else { next() }
            }
        }
        c.send(Data(head.utf8)) { error in
            if error != nil { finish(); c.cancel() } else { next() }
        }
    }

    /// Чи є зв'язок із комп'ютером просто зараз.
    var live: Bool { lastSeen.map { Date().timeIntervalSince($0) < 12 } ?? false }

    // MARK: - Сторінка

    private func page(_ code: String) -> String {
        let scans = Self.kind.scans()
        guard !scans.isEmpty else { return "<h1>\(Self.kind.title)</h1><p>Поки нічого немає.</p>" }
        var out = "<h1>\(Self.kind.title)</h1>"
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
        <meta name="viewport" content="width=device-width"><title>\(Self.kind.title)</title><style>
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
