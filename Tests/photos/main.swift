import CoreImage
import Foundation
import ImageIO
import simd
// Кімната 5 × 3,6 м: фото «знімаються» колом, як у житті.
var ok = true
func need(_ b: Bool, _ s: String) { print(b ? "ok" : "FAIL", s); if !b { ok = false } }
func wall(_ p: SIMD3<Float>, _ yaw: Float, _ w: Float) -> PhotoMap.Wall {
    var m = simd_float4x4(simd_quatf(angle: yaw, axis: [0, 1, 0])); m.columns.3 = [p.x, p.y, p.z, 1]
    return .init(transform: m, width: w, height: 2.7)
}
let walls = [wall([0, 1.35, -1.8], 0, 5), wall([2.5, 1.35, 0], -.pi / 2, 3.6), wall([0, 1.35, 1.8], .pi, 5), wall([-2.5, 1.35, 0], .pi / 2, 3.6)]
/// Телефон вертикально: вісь x камери дивиться вниз.
func look(_ eye: SIMD3<Float>, _ to: SIMD3<Float>) -> simd_float4x4 {
    let f = simd_normalize(to - eye), r = simd_normalize(simd_cross(f, [0, 1, 0])), up = simd_cross(r, f)
    return simd_float4x4([-up.x, -up.y, -up.z, 0], [r.x, r.y, r.z, 0], [-f.x, -f.y, -f.z, 0], [eye.x, eye.y, eye.z, 1])
}
let dir = FileManager.default.temporaryDirectory.appendingPathComponent("photos-" + UUID().uuidString)
try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
let jpg = dir.appendingPathComponent("a.jpg")
let ci = CIImage(color: .gray).cropped(to: CGRect(x: 0, y: 0, width: 192, height: 144)).settingProperties([kCGImagePropertyOrientation as String: 6])
try CIContext().jpegRepresentation(of: ci, colorSpace: CGColorSpaceCreateDeviceRGB())!.write(to: jpg)
let props = CGImageSourceCopyPropertiesAtIndex(CGImageSourceCreateWithURL(jpg as CFURL, nil)!, 0, nil) as! [CFString: Any]
need(props[kCGImagePropertyOrientation] as? Int == 6 && props[kCGImagePropertyPixelWidth] as? Int == 192, "фото повернеться правильно під час перегляду")

func shot(_ a: Float) -> RoomPhoto {
    let e = SIMD3<Float>(1.3 * cos(a), 1.45, 0.8 * sin(a))
    return RoomPhoto(url: jpg, pose: look(e, [-2.5 * cos(a), 1.3, -1.8 * sin(a)]), k: [1450, 1450, 960, 720], size: [1920, 1440], blur: 1)
}
let c = shot(0)
if let u = c.pixel([-2.5, 1.3, 0]) { need(simd_distance(u, [960, 720]) < 1, "точка перед камерою в центрі кадру") } else { need(false, "проєкція") }
if let u = c.pixel([-2.5, 1.8, 0]) { need(u.x < 940, "вищі точки ліворуч у кадрі, бо телефон вертикально") } else { need(false, "проєкція вгору") }
let few = PhotoMap(walls: walls, photos: [c], camera: c.pose), all = (0..<40).map { shot(Float($0) / 40 * 2 * .pi) }, full = PhotoMap(walls: walls, photos: all, camera: c.pose)
need(few.share > 0.05 && few.share < 0.5, "одне фото бачить частину стін: \(few.share)")
need(full.share > 0.95, "коло бачить усі стіни: \(full.share)")
need(full.advice == "Усі стіни на фото", full.advice)
need(PhotoMap.advise([1, 0], .zero, [0, -1], 0.5, 4) == "Стіна без фото праворуч", "підказка праворуч")
need(PhotoMap.advise([-1, 0], .zero, [0, -1], 0.5, 4) == "Стіна без фото ліворуч", "підказка ліворуч")
var many = (0..<200).map { shot(Float($0) / 200 * 2 * .pi) }; many[7].note = "Щит"
let best = PhotoMap.choose(many, walls: walls)
need(best.count == 80 && best.contains { $0.note == "Щит" }, "відібрано \(best.count) фото, ручне лишилося")
need(PhotoMap(walls: walls, photos: best, camera: c.pose).share > 0.95, "після відбору стіни закрито")
// Різкість: повільний рух дає фото, швидкий поворот – ні.
func run(_ speed: Float) -> Int {
    var p = PhotoPicker(), n = 0
    for i in 0..<100 { let t = Float(i) * 0.1; if p.want(look([0, 1.4, 0], [sin(t * speed), 1.4, -cos(t * speed)]), time: Double(t), exposure: 1 / 60, focal: 1450) { n += 1 } }
    return n
}
need(run(0.1) >= 3, "повільно: \(run(0.1)) фото"); need(run(2) == 0, "швидко: змазане не беремо")
var f = RoomFile(); f.name = "Кухня"; f.walls = walls.map { .init(t: RoomFile.flat($0.transform), w: $0.width, h: $0.height) }
var d = all[0]; d.depth = [1, 2, 3, 4, 5, 6]; d.depthWidth = 3; d.depthHeight = 2; d.note = "Щит"; d.at = [1, 2, 3]
try f.write(to: dir, photos: [all[1], d])
let back = try JSONDecoder().decode(RoomFile.self, from: Data(contentsOf: dir.appendingPathComponent("kimnata.json")))
need(back.photos.count == 2 && back.photos[1].dw == 3 && back.photos[1].at == [1, 2, 3] && back.walls[0].t[14] == -1.8, "файл кімнати читається")
need((try Data(contentsOf: dir.appendingPathComponent("glybyna.bin"))).count == 12, "глибина на місці")
print(ok ? "PHOTOS TEST OK" : "PHOTOS TEST FAILED"); exit(ok ? 0 : 1)
