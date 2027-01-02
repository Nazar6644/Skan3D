import UIKit

/// iOS дає близько пів хвилини після згортання: встигаємо дослати файл, а тоді зупиняємо зв'язок.
@MainActor enum Linger {
    private static var task = UIBackgroundTaskIdentifier.invalid
    static func begin() {
        guard task == .invalid else { return }
        task = UIApplication.shared.beginBackgroundTask { MainActor.assumeIsolated { WebServer.shared.stop(); end() } }
        if task == .invalid { WebServer.shared.stop() }
    }
    static func end() {
        guard task != .invalid else { return }
        UIApplication.shared.endBackgroundTask(task)
        task = .invalid
    }
}
