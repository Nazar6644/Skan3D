import Foundation
import RoomPlan
import simd

/// Кімната RoomPlan у файл для програми Windows.
extension RoomFile {
    init(_ room: CapturedRoom, _ pieces: [RoomPiece] = [], object: String = "", name: String = "") {
        self.init()
        func s(_ l: [CapturedRoom.Surface]) -> [RoomFile.Surface] { l.map { .init(t: RoomFile.flat($0.transform), w: $0.dimensions.x, h: $0.dimensions.y) } }
        var f = RoomFile()
        f.object = object.trimmingCharacters(in: .whitespaces)
        f.name = name.trimmingCharacters(in: .whitespaces)
        f.created = ISO8601DateFormatter().string(from: Date())
        f.walls = s(room.walls); f.doors = s(room.doors); f.windows = s(room.windows); f.openings = s(room.openings)
        f.floorY = room.floors.first?.transform.columns.3.y
            ?? room.walls.map { $0.transform.columns.3.y - $0.dimensions.y / 2 }.min() ?? 0
        f.things = pieces.map { p in
            .init(name: p.name, center: [p.center.x, p.center.y, p.center.z], axis: [p.axis.x, p.axis.y, p.axis.z], size: [p.size.x, p.size.y, p.size.z])
        }
        self = f
    }
}
