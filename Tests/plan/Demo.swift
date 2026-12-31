import Foundation
import simd
/// Уявна кімната для перевірки плану.
func demoPlan() -> Plan2D {
    func l(_ x: Float, _ y: Float, _ u: Float, _ v: Float) -> Plan2D.Line { .init(a: [x, y], b: [u, v]) }
    func box(_ n: String, _ x: Float, _ y: Float, _ w: Float, _ h: Float) -> Plan2D.Item { .init(name: n, corners: [[x, y], [x + w, y], [x + w, y + h], [x, y + h]]) }
    return Plan2D(walls: [l(0, 0, 4.86, 0), l(4.86, 0, 4.86, 3.42), l(4.86, 3.42, 1.6, 3.42), l(1.6, 3.42, 1.6, 2.7), l(1.6, 2.7, 0, 2.7), l(0, 2.7, 0, 0)],
                  doors: [l(0.4, 2.7, 1.25, 2.7)], windows: [l(1.2, 0, 2.9, 0), l(4.86, 1.0, 4.86, 2.4)], openings: [],
                  items: [box("Диван", 2.2, 2.45, 2.1, 0.9), box("Крісло", 0.25, 0.3, 0.8, 0.8), box("Стіл", 2.5, 1.0, 1.2, 0.7), box("Рослина", 4.3, 0.15, 0.4, 0.4)],
                  area: 15.5, height: 2.68).leveled()
}
