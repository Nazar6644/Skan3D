import CommonCrypto
import CryptoKit
import Foundation
import Network
import Security

/// Шифрування каналу з ноутбуком. Лише стандартні алгоритми:
/// ключ із коду – PBKDF2-SHA256, дані – AES-256-CBC, цілісність – HMAC-SHA256 (спершу шифр, потім підпис).
enum Crypt {
    static let rounds = 200_000

    static func random(_ n: Int) -> Data {
        var g = SystemRandomNumberGenerator()
        return Data((0..<n).map { _ in UInt8.random(in: 0...255, using: &g) })
    }

    static func newCode() -> String {
        var g = SystemRandomNumberGenerator()
        return (0..<16).map { _ in String(Int.random(in: 0...9, using: &g)) }.joined()
    }

    static func key(code: String, salt: Data) -> Data {
        var out = Data(count: 32)
        let pass = Array(code.utf8).map { Int8(bitPattern: $0) }
        let status = out.withUnsafeMutableBytes { o in
            salt.withUnsafeBytes { s in
                CCKeyDerivationPBKDF(CCPBKDFAlgorithm(kCCPBKDF2), pass, pass.count,
                                     s.bindMemory(to: UInt8.self).baseAddress, salt.count,
                                     CCPseudoRandomAlgorithm(kCCPRFHmacAlgSHA256), UInt32(rounds),
                                     o.bindMemory(to: UInt8.self).baseAddress, 32)
            }
        }
        precondition(status == kCCSuccess)
        return out
    }

    static func mac(_ key: Data, _ data: Data) -> Data {
        Data(HMAC<SHA256>.authenticationCode(for: data, using: SymmetricKey(data: key)))
    }

    static func id(_ key: Data) -> Data { mac(key, Data("id".utf8)).prefix(16) }

    static func aes(_ op: Int, _ key: Data, _ iv: Data, _ input: Data) -> Data? {
        var out = Data(count: input.count + 16), n = 0
        let size = out.count
        let status = out.withUnsafeMutableBytes { o in
            input.withUnsafeBytes { i in iv.withUnsafeBytes { v in key.withUnsafeBytes { k in
                CCCrypt(CCOperation(op), CCAlgorithm(kCCAlgorithmAES), CCOptions(kCCOptionPKCS7Padding),
                        k.baseAddress, 32, v.baseAddress, i.baseAddress, input.count, o.baseAddress, size, &n)
            } } }
        }
        return status == kCCSuccess ? out.prefix(n) : nil
    }
}

/// З'єднання, у якому дані йдуть або відкрито (браузер), або зашифрованими записами (програма).
/// Запис: довжина UInt32 BE, IV 16, шифр, HMAC 32. HMAC охоплює номер запису, тому їх не переставити й не повторити.
final class Link {
    let c: NWConnection
    private var keys: (sendEnc: Data, sendMac: Data, getEnc: Data, getMac: Data)?
    private var sent: UInt64 = 0, got: UInt64 = 0

    init(_ c: NWConnection) { self.c = c }

    func secure(_ key: Data, client: Data, server: Data) {
        func k(_ label: String) -> Data { Crypt.mac(key, Data(label.utf8) + client + server) }
        keys = (k("s2c enc"), k("s2c mac"), k("c2s enc"), k("c2s mac"))
    }

    private static func be<T: FixedWidthInteger>(_ v: T) -> Data { withUnsafeBytes(of: v.bigEndian) { Data($0) } }

    func send(_ data: Data, last: Bool = false, done: @escaping (Error?) -> Void) {
        var out = data
        if let keys, !data.isEmpty {
            let iv = Crypt.random(16)
            guard let sealed = Crypt.aes(kCCEncrypt, keys.sendEnc, iv, data) else { return done(CocoaError(.coderInvalidValue)) }
            let size = Self.be(UInt32(16 + sealed.count + 32))
            out = size + iv + sealed + Crypt.mac(keys.sendMac, Self.be(sent) + size + iv + sealed)
            sent += 1
        }
        c.send(content: out.isEmpty ? nil : out, contentContext: last ? .finalMessage : .defaultMessage, isComplete: true,
               completion: .contentProcessed(done))
    }

    func exact(_ n: Int, _ done: @escaping (Data?) -> Void) {
        c.receive(minimumIncompleteLength: n, maximumLength: n) { d, _, _, _ in done(d?.count == n ? d : nil) }
    }

    /// nil означає кінець або пошкоджені дані.
    func receive(_ done: @escaping (Data?) -> Void) {
        guard let keys else {
            c.receive(minimumIncompleteLength: 1, maximumLength: 65_536) { d, _, _, e in done(e == nil ? d : nil) }
            return
        }
        exact(4) { [self] head in
            guard let head else { return done(nil) }
            let n = Int(head.reduce(UInt32(0)) { $0 << 8 | UInt32($1) })
            guard n >= 64, n <= 1_100_000 else { return done(nil) }
            exact(n) { [self] body in
                guard let body else { return done(nil) }
                let b = Data(body), sealed = Data(b[0..<(n - 32)]), tag = Data(b[(n - 32)...])
                guard HMAC<SHA256>.isValidAuthenticationCode(tag, authenticating: Self.be(got) + head + sealed,
                                                             using: SymmetricKey(data: keys.getMac)),
                      let plain = Crypt.aes(kCCDecrypt, keys.getEnc, Data(sealed.prefix(16)), Data(sealed.dropFirst(16)))
                else { return done(nil) }
                got += 1
                done(plain)
            }
        }
    }

    func cancel() { c.cancel() }
}

/// Ключі з'єднаних ноутбуків. На телефоні лежать у захищеному сховищі Keychain.
struct KeyStore {
    var load: () -> [Data]
    var save: ([Data]) -> Void

    static let keychain: KeyStore = {
        let query: [String: Any] = [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "skan3d.computers"]
        return KeyStore(load: {
            var q = query, out: CFTypeRef?
            q[kSecReturnData as String] = true
            guard SecItemCopyMatching(q as CFDictionary, &out) == errSecSuccess, let d = out as? Data else { return [] }
            return stride(from: 0, to: d.count / 32 * 32, by: 32).map { Data(d[$0..<($0 + 32)]) }
        }, save: { keys in
            SecItemDelete(query as CFDictionary)
            guard !keys.isEmpty else { return }
            var q = query
            q[kSecValueData as String] = keys.reduce(Data(), +)
            q[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
            SecItemAdd(q as CFDictionary, nil)
        })
    }()
}
