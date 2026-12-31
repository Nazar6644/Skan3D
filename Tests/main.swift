import Foundation
// Перевірка сервера на Mac: створює пробний скан і віддає його з кодом 123456.
let folder = try ScanStore.newFolder("Предмет")
try Data((0..<3_000_000).map { UInt8(truncatingIfNeeded: $0 &* 31) }).write(to: folder.appendingPathComponent("model.stl"))
try "Розміри".write(to: folder.appendingPathComponent("rozmiry.txt"), atomically: true, encoding: .utf8)
try? FileManager.default.removeItem(atPath: "/tmp/scan")
try FileManager.default.createSymbolicLink(atPath: "/tmp/scan", withDestinationPath: folder.path)
try FileManager.default.setAttributes([.modificationDate: Date(timeIntervalSinceNow: -60)], ofItemAtPath: folder.appendingPathComponent("model.stl").path)
try FileManager.default.setAttributes([.modificationDate: Date(timeIntervalSinceNow: -60)], ofItemAtPath: folder.appendingPathComponent("rozmiry.txt").path)
var saved: [Data] = []
let server = WebServer(store: KeyStore(load: { [] }, save: { saved = $0 }))
server.openSharing(code: "1234567890123456")
server.setBrowser(true, code: "123456")
RunLoop.main.run()
