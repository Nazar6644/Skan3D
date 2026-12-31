import AVFoundation
import SwiftUI

/// Підсвітка для сканування в темряві.
enum Torch {
    static func set(_ on: Bool, _ device: AVCaptureDevice? = AVCaptureDevice.default(.builtInWideAngleCamera, for: .video, position: .back)) {
        guard let device, device.hasTorch, (try? device.lockForConfiguration()) != nil else { return }
        if on { try? device.setTorchModeOn(level: 0.5) } else { device.torchMode = .off }
        device.unlockForConfiguration()
    }
}

struct TorchButton: View {
    let on: Bool
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            Image(systemName: on ? "flashlight.on.fill" : "flashlight.off.fill").font(.headline)
                .frame(width: 44, height: 44)
                .background(.ultraThinMaterial, in: Circle())
        }
        .accessibilityLabel(on ? "Вимкнути ліхтарик" : "Увімкнути ліхтарик")
    }
}

/// Спільна кругла кнопка закриття для екранів сканування.
struct CloseButton: View {
    let action: () -> Void
    var body: some View {
        Button(action: action) {
            Image(systemName: "xmark").font(.headline)
                .frame(width: 44, height: 44)
                .background(.ultraThinMaterial, in: Circle())
        }
        .accessibilityLabel("Закрити")
    }
}

struct HintLabel: View {
    let text: String
    var body: some View {
        Text(text).font(.headline).multilineTextAlignment(.center)
            .padding(.horizontal, 16).padding(.vertical, 10)
            .background(.ultraThinMaterial, in: RoundedRectangle(cornerRadius: 14))
    }
}

/// Екран «готово / помилка» після сканування.
struct ResultView: View {
    let title: String
    let message: String
    let ok: Bool
    let close: () -> Void
    var body: some View {
        VStack(spacing: 18) {
            Image(systemName: ok ? "checkmark.circle.fill" : "exclamationmark.triangle.fill")
                .font(.system(size: 60)).foregroundStyle(ok ? Ink.petrol : Color.orange)
            Text(title).font(.title2.bold())
            Text(message).multilineTextAlignment(.center).foregroundStyle(.secondary)
            Button("Закрити", action: close).buttonStyle(TapeButton())
        }
        .padding(30)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Ink.paper)
    }
}
