import CoreGraphics
import Foundation
import ImageIO
import Vision
import simd

/// Кадр зі сканування: за ним ШІ впізнає предмети.
struct Keyframe {
    var jpeg: Data
    var pose: simd_float4x4
    var intrinsics: simd_float3x3
    var width: Float
    var height: Float
}

/// Впізнає предмети вбудованою в iOS моделлю. Фото нікуди не надсилаються.
enum RoomVision {
    /// Мітка Vision → назва й вага. Загальні мітки важать менше за точні.
    static let names: [String: (String, Float)] = [
        "armchair": ("Крісло", 1.3), "swivel_chair": ("Офісне крісло", 1.3), "folding_chair": ("Складаний стілець", 1.2),
        "high_chair": ("Дитячий стільчик", 1.1), "chair": ("Стілець", 0.8), "chair_other": ("Стілець", 0.6),
        "stool": ("Табурет", 1.1), "sofa": ("Диван", 1), "chaise": ("Кушетка", 1), "bench": ("Лавка", 1),
        "bed": ("Ліжко", 1), "crib": ("Дитяче ліжечко", 1.2), "hammock": ("Гамак", 1), "pillow": ("Подушка", 0.6),
        "table": ("Стіл", 0.7), "desk": ("Письмовий стіл", 1), "cabinet": ("Шафа", 0.9), "closet": ("Шафа", 0.9),
        "bookshelf": ("Книжкова полиця", 1.1), "refrigerator": ("Холодильник", 1), "stove": ("Плита", 1),
        "kitchen_oven": ("Духовка", 1), "oven": ("Духовка", 0.9), "microwave": ("Мікрохвильовка", 1),
        "dishwasher": ("Посудомийка", 1), "laundry_machine": ("Пральна машина", 1), "television": ("Телевізор", 1),
        "computer_monitor": ("Монітор", 1), "computer_tower": ("Системний блок", 1.1), "laptop": ("Ноутбук", 0.9),
        "printer": ("Принтер", 1), "speakers_music": ("Колонка", 1), "electric_fan": ("Вентилятор", 1.1),
        "lamp": ("Лампа", 1), "chandelier": ("Люстра", 1), "decorative_plant": ("Кімнатна рослина", 1.1),
        "plant": ("Рослина", 0.7), "christmas_tree": ("Ялинка", 1.1), "vase": ("Ваза", 1), "curtain": ("Штора", 1),
        "piano": ("Піаніно", 1.1), "guitar": ("Гітара", 1.1), "bicycle": ("Велосипед", 1.1), "treadmill": ("Бігова доріжка", 1.1),
        "trash_can": ("Смітник", 1.1), "luggage": ("Валіза", 1), "suitcase": ("Валіза", 1), "bag": ("Сумка", 0.8),
        "backpack": ("Рюкзак", 1), "cardboard_box": ("Коробка", 1.1), "toolbox": ("Ящик для інструментів", 1.1),
        "basket_container": ("Кошик", 1), "stroller": ("Дитячий візок", 1.1), "wheelchair": ("Інвалідний візок", 1.1),
        "fishtank": ("Акваріум", 1.1), "aquarium": ("Акваріум", 1), "fireplace": ("Камін", 1), "washbasin": ("Умивальник", 1),
        "kitchen_sink": ("Мийка", 1), "toilet_seat": ("Унітаз", 1), "bath": ("Ванна", 0.9), "vacuum": ("Пилосос", 1.1),
        "easel": ("Мольберт", 1), "mask": ("Маска", 0.3), "stuffed_animals": ("М'яка іграшка", 1), "furniture": ("Меблі", 0.15),
    ]
    /// Уточнення, дозволені для того, що RoomPlan уже назвав.
    private static let refine: [String: Set<String>] = [
        "Стілець": ["Крісло", "Офісне крісло", "Табурет", "Складаний стілець", "Дитячий стільчик"],
        "Стіл": ["Письмовий стіл"], "Шафа": ["Книжкова полиця"], "Диван": ["Крісло", "Кушетка"],
    ]

    /// Прямокутник предмета в кадрі та частка, яку видно.
    static func rect(_ corners: [SIMD3<Float>], _ k: Keyframe) -> (CGRect, Float)? {
        let inv = k.pose.inverse
        var lo = SIMD2<Float>(repeating: .infinity), hi = -lo
        for c in corners {
            let p = inv * SIMD4<Float>(c.x, c.y, c.z, 1)
            guard p.z < -0.2 else { return nil }
            let u = SIMD2<Float>(k.intrinsics[0][0] * p.x / -p.z + k.intrinsics[2][0],
                                 -k.intrinsics[1][1] * p.y / -p.z + k.intrinsics[2][1])
            lo = simd_min(lo, u); hi = simd_max(hi, u)
        }
        let pad = (hi - lo) * 0.08
        lo -= pad; hi += pad
        let full = (hi.x - lo.x) * (hi.y - lo.y)
        let a = simd_max(lo, .zero), b = simd_min(hi, SIMD2<Float>(k.width, k.height))
        guard b.x - a.x > 40, b.y - a.y > 40, full > 0 else { return nil }
        return (CGRect(x: CGFloat(a.x), y: CGFloat(a.y), width: CGFloat(b.x - a.x), height: CGFloat(b.y - a.y)),
                (b.x - a.x) * (b.y - a.y) / full)
    }

    static func recognize(_ pieces: [RoomPiece], _ frames: [Keyframe], progress: (Double) -> Void) -> [RoomPiece] {
        var out = pieces
        for i in out.indices {
            progress(Double(i) / Double(max(1, out.count)))
            if out[i].known && refine[out[i].name] == nil { continue }
            let views = frames.compactMap { f -> (Keyframe, CGRect, Float)? in
                guard let (r, seen) = rect(out[i].corners, f), seen > 0.6 else { return nil }
                let share = Float(r.width * r.height) / (f.width * f.height)
                return (f, r, seen * min(1, share / 0.15))
            }.sorted { $0.2 > $1.2 }.prefix(4)
            var score: [String: Float] = [:]
            for (f, r, _) in views {
                autoreleasepool {
                    guard let src = CGImageSourceCreateWithData(f.jpeg as CFData, nil),
                          let full = CGImageSourceCreateImageAtIndex(src, 0, nil), let crop = full.cropping(to: r) else { return }
                    let request = VNClassifyImageRequest()
                    // Телефон тримають вертикально, а кадр камери лежить на боці.
                    try? VNImageRequestHandler(cgImage: crop, orientation: .right).perform([request])
                    var best: [String: Float] = [:]
                    for o in request.results ?? [] {
                        if let (name, w) = names[o.identifier] { best[name] = max(best[name] ?? 0, o.confidence * w) }
                    }
                    for (n, s) in best { score[n, default: 0] += s / Float(views.count) }
                }
            }
            if out[i].known {
                let allowed = refine[out[i].name] ?? []
                if let b = score.filter({ allowed.contains($0.key) }).max(by: { $0.value < $1.value }),
                   b.value > 0.3, b.value > score[out[i].name] ?? 0 { out[i].name = b.key }
            } else if let b = score.max(by: { $0.value < $1.value }), b.value > (b.key == "Меблі" ? 0.05 : 0.15) {
                out[i].name = b.key
            }
        }
        progress(1)
        return out
    }
}
