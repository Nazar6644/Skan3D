import Foundation
import Network

/// Невеликий вебсервер: віддає скани браузеру в тій самій мережі Wi-Fi.
/// Працює, лише доки відкрито екран передачі. Без коду в адресі нічого не показує.
final class WebServer: ObservableObject {
    @Published var address: String?
    @Published var error: String?

    let code: String
    private var listener: NWListener?
    private let queue = DispatchQueue(label: "ua.skan3d.web")

    init(code: String = String(format: "%06d", Int.random(in: 0...999_999))) { self.code = code }

    func start(port: UInt16 = 8080) {
        guard listener == nil else { return }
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
                        if let ip = Self.localIP() {
                            self.address = "http://\(ip):\(port)/\(self.code)"
                        } else {
                            self.error = "Телефон не підключений до Wi-Fi."
                        }
                    case .failed(let e): self.error = "Не вдалося запустити передачу: \(e.localizedDescription)"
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

    private func accept(_ c: NWConnection) {
        c.start(queue: queue)
        read(c, Data())
    }

    private func read(_ c: NWConnection, _ buffer: Data) {
        c.receive(minimumIncompleteLength: 1, maximumLength: 16_384) { [weak self] data, _, done, error in
            guard let self, error == nil else { c.cancel(); return }
            var all = buffer
            if let data { all.append(data) }
            if all.range(of: Data("\r\n\r\n".utf8)) != nil {
                self.respond(c, String(decoding: all, as: UTF8.self))
            } else if done || all.count > 32_768 {
                c.cancel()
            } else {
                self.read(c, all)
            }
        }
    }

    private func respond(_ c: NWConnection, _ request: String) {
        let line = request.components(separatedBy: "\r\n")[0].components(separatedBy: " ")
        guard line.count >= 2, line[0] == "GET" else { return send(c, "405 Method Not Allowed", "Лише перегляд") }
        let path = line[1].components(separatedBy: "?")[0]
        let parts = path.split(separator: "/").map { String($0).removingPercentEncoding ?? "" }
        guard parts.first == code else {
            return send(c, "404 Not Found", "Перевір адресу: вона має закінчуватися кодом з екрана телефона.")
        }
        if parts.count == 1 { return send(c, "200 OK", page()) }
        // Шукаємо лише серед справжніх сканів, тому вийти за межі теки неможливо.
        guard parts.count >= 3, let scan = ScanStore.all().first(where: { $0.name == parts[2] }) else {
            return send(c, "404 Not Found", "Такого скана вже немає.")
        }
        if parts[1] == "zip" {
            let tmp = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString + ".zip")
            do {
                try ScanStore.zip(scan.folder, to: tmp)
                sendFile(c, tmp, as: scan.name + ".zip", deleteAfter: true)
            } catch {
                send(c, "500 Internal Server Error", "Не вдалося створити архів.")
            }
        } else if parts[1] == "file", parts.count == 4,
                  let file = scan.files.first(where: { $0.lastPathComponent == parts[3] }) {
            sendFile(c, file, as: scan.name + " " + file.lastPathComponent, deleteAfter: false)
        } else {
            send(c, "404 Not Found", "Такого файлу немає.")
        }
    }

    private func send(_ c: NWConnection, _ status: String, _ body: String) {
        let html = Data(Self.wrap(body).utf8)
        let head = "HTTP/1.1 \(status)\r\nContent-Type: text/html; charset=utf-8\r\n"
            + "Content-Length: \(html.count)\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"
        c.send(content: Data(head.utf8) + html, contentContext: .finalMessage, isComplete: true,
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

    private func page() -> String {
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
