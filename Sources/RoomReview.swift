import SceneKit
import SwiftUI

/// Перегляд перед збереженням: назви можна виправити, зайве видалити.
struct RoomReview: View {
    let scene: SCNScene?
    let plan: CGImage?
    @Binding var pieces: [RoomPiece]
    let saving: Bool
    let changed: () -> Void
    let save: () -> Void
    let close: () -> Void
    @Binding var object: String
    @Binding var name: String
    let note: String
    @State var showPlan = false
    @FocusState private var typing: Bool

    var body: some View {
        NavigationStack {
            VStack(spacing: 0) {
                Picker("Вигляд", selection: $showPlan) { Text("Кімната 3D").tag(false); Text("План").tag(true) }
                    .pickerStyle(.segmented).padding(.horizontal, 20).padding(.vertical, 10)
                Group {
                    if showPlan {
                        if let plan { Image(decorative: plan, scale: 2).resizable().scaledToFit().frame(maxWidth: .infinity).background(.white) }
                        else { Text("Для плану потрібні стіни").foregroundStyle(Ink.soft) }
                    } else {
                        ZStack {
                            GraphPaper()
                            SceneView(scene: scene, options: [.allowsCameraControl, .autoenablesDefaultLighting])
                        }
                    }
                }.frame(height: typing ? 0 : 250).clipped()
                List {
                    Section(note) {
                        TextField("Об'єкт, наприклад Садова 5", text: $object).focused($typing).listRowBackground(Ink.sheet)
                        TextField("Кімната, наприклад Кухня", text: $name).focused($typing).listRowBackground(Ink.sheet)
                    }
                    Section("Знайдено предметів: \(pieces.count)") {
                        ForEach($pieces) { $piece in
                            HStack(spacing: 12) {
                                RoundedRectangle(cornerRadius: 3).frame(width: 14, height: 14)
                                    .foregroundStyle(Color(RoomScene.color(pieces.firstIndex { $0.id == piece.id } ?? 0)))
                                VStack(alignment: .leading, spacing: 2) {
                                    TextField("Назва", text: $piece.name).font(.headline)
                                    Text(String(format: "%.2f × %.2f × %.2f м", piece.size.x, piece.size.y, piece.size.z)
                                         + (piece.hasShape ? "" : ", без точної форми"))
                                        .font(.subheadline.monospacedDigit()).foregroundStyle(Ink.soft)
                                }
                            }.listRowBackground(Ink.sheet)
                        }
                        .onDelete { pieces.remove(atOffsets: $0); changed() }
                    }
                }
                .scrollContentBackground(.hidden).scrollDismissesKeyboard(.interactively)
                Button(action: save) { Text(saving ? "Зберігаю…" : "Зберегти кімнату").frame(maxWidth: .infinity) }
                    .buttonStyle(TapeButton()).disabled(saving).padding(20)
            }
            .background(Ink.paper.ignoresSafeArea())
            .navigationTitle("Кімната").navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .cancellationAction) { Button("Закрити", action: close) } }
        }
    }
}
