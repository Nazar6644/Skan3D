import Foundation

/// Круглі отвори на предметі: шукає за яскравістю всередині його контуру. Сама обробка, без Vision, щоб її можна було тестувати.
enum HoleFinder {
    struct Hole { var x: Float, y: Float, d: Float }   // центр і діаметр у пікселях зображення

    /// luma – яскравість w × h; mask – предмет у довільній меншій роздільності того самого кадру.
    static func find(_ luma: [UInt8], _ w: Int, _ h: Int, mask: [Bool], _ mw: Int, _ mh: Int, limit: Int = 6) -> [Hole] {
        // 1. Контур без дірок: маска може сама обходити наскрізний отвір.
        var out = [Bool](repeating: false, count: mw * mh), stack: [Int] = []
        func spill(_ i: Int) { if !mask[i], !out[i] { out[i] = true; stack.append(i) } }
        for x in 0..<mw { spill(x); spill((mh - 1) * mw + x) }
        for y in 0..<mh { spill(y * mw); spill(y * mw + mw - 1) }
        while let i = stack.popLast() {
            let x = i % mw, y = i / mw
            if x > 0 { spill(i - 1) }; if x < mw - 1 { spill(i + 1) }; if y > 0 { spill(i - mw) }; if y < mh - 1 { spill(i + mw) }
        }
        var x0 = mw, y0 = mh, x1 = -1, y1 = -1
        for y in 0..<mh { for x in 0..<mw where !out[y * mw + x] { x0 = min(x0, x); x1 = max(x1, x); y0 = min(y0, y); y1 = max(y1, y) } }
        guard x1 > x0 + 4, y1 > y0 + 4 else { return [] }

        // 2. Вирізка: великі предмети зменшуємо, щоб рахувати швидко.
        let kx = Float(w) / Float(mw), ky = Float(h) / Float(mh)
        let ax = Int(Float(x0) * kx), ay = Int(Float(y0) * ky), bx = min(w, Int(Float(x1 + 1) * kx)), by = min(h, Int(Float(y1 + 1) * ky))
        let step = max(1, Int((Float(max(bx - ax, by - ay)) / 900).rounded(.up))), cw = (bx - ax) / step, ch = (by - ay) / step
        guard cw > 16, ch > 16 else { return [] }
        var v = [Float](repeating: 0, count: cw * ch), on = [Bool](repeating: false, count: cw * ch), total = 0
        for y in 0..<ch { for x in 0..<cw {
            var s = 0
            for j in 0..<step { for i in 0..<step { s += Int(luma[(ay + y * step + j) * w + ax + x * step + i]) } }
            v[y * cw + x] = Float(s) / Float(step * step)
            let mx = min(mw - 1, Int((Float(ax + x * step) + 0.5 * Float(step)) / kx)), my = min(mh - 1, Int((Float(ay + y * step) + 0.5 * Float(step)) / ky))
            if !out[my * mw + mx] { on[y * cw + x] = true; total += 1 }
        } }
        guard total > 300 else { return [] }

        // 3. Місцева яскравість поверхні: середнє у великому вікні лише по предмету, двічі – щоб отвір сам себе не затемнював.
        let r = max(8, min(cw, ch) / 4)
        func smooth(_ use: [Bool]) -> [Float] {
            // Усередині великого отвору поверхні поруч немає – беремо середню по предмету.
            var whole: Float = 0, count = 0
            for i in use.indices where use[i] { whole += v[i]; count += 1 }
            whole /= Float(max(1, count))
            var s = [Float](repeating: 0, count: (cw + 1) * (ch + 1)), n = [Int](repeating: 0, count: (cw + 1) * (ch + 1))
            for y in 0..<ch { var a: Float = 0, c = 0; for x in 0..<cw {
                if use[y * cw + x] { a += v[y * cw + x]; c += 1 }
                s[(y + 1) * (cw + 1) + x + 1] = s[y * (cw + 1) + x + 1] + a
                n[(y + 1) * (cw + 1) + x + 1] = n[y * (cw + 1) + x + 1] + c
            } }
            var o = [Float](repeating: 0, count: cw * ch)
            for y in 0..<ch { let ya = max(0, y - r) * (cw + 1), yb = min(ch, y + r + 1) * (cw + 1); for x in 0..<cw {
                let xa = max(0, x - r), xb = min(cw, x + r + 1), c = n[yb + xb] - n[ya + xb] - n[yb + xa] + n[ya + xa]
                o[y * cw + x] = c > 0 ? (s[yb + xb] - s[ya + xb] - s[yb + xa] + s[ya + xa]) / Float(c) : whole
            } }
            return o
        }
        var base = smooth(on)
        base = smooth(on.indices.map { on[$0] && abs(v[$0] - base[$0]) < 22 })

        // 4. Плями, що відрізняються від поверхні: темніші й світліші окремо.
        var found: [Hole] = [], seen = [Bool](repeating: false, count: cw * ch)
        for sign in [Float(-1), 1] {
            func hit(_ i: Int) -> Bool { on[i] && (v[i] - base[i]) * sign > 20 }
            for start in 0..<(cw * ch) where !seen[start] && hit(start) {
                var blob = [start], k = 0, edge = false
                seen[start] = true
                while k < blob.count {
                    let i = blob[k], x = i % cw, y = i / cw
                    k += 1
                    guard x > 0, y > 0, x < cw - 1, y < ch - 1 else { edge = true; continue }
                    for j in [i - 1, i + 1, i - cw, i + cw] { if !on[j] { edge = true } else if !seen[j], hit(j) { seen[j] = true; blob.append(j) } }
                }
                guard !edge, blob.count > 40, blob.count < total / 3 else { continue }
                if let c = circle(blob, v, base, cw, ch, on) { found.append(Hole(x: Float(ax) + (c.x + 0.5) * Float(step), y: Float(ay) + (c.y + 0.5) * Float(step), d: c.d * Float(step))) }
            }
        }
        return Array(found.sorted { $0.d > $1.d }.prefix(limit))
    }

    /// Пляма кругла? Діаметр із часток пікселів на краю: точніше за лічбу цілих.
    private static func circle(_ blob: [Int], _ v: [Float], _ base: [Float], _ w: Int, _ h: Int, _ on: [Bool]) -> Hole? {
        let n = Float(blob.count), cx = blob.reduce(Float(0)) { $0 + Float($1 % w) } / n, cy = blob.reduce(Float(0)) { $0 + Float($1 / w) } / n
        let deep = blob.map { v[$0] - base[$0] }.sorted { abs($0) > abs($1) }, full = deep[deep.count / 2]
        guard abs(full) > 24 else { return nil }
        let rough = (n / .pi).squareRoot(), reach = Int((rough * 1.6).rounded(.up)) + 2
        var s: Float = 0, sx: Float = 0, sy: Float = 0, xx: Float = 0, yy: Float = 0, xy: Float = 0
        for y in max(0, Int(cy) - reach)...min(h - 1, Int(cy) + reach) { for x in max(0, Int(cx) - reach)...min(w - 1, Int(cx) + reach) {
            let i = y * w + x, dx = Float(x) - cx, dy = Float(y) - cy
            guard on[i], (dx * dx + dy * dy).squareRoot() < rough * 1.5 + 2 else { continue }
            var a = (v[i] - base[i]) / full
            a = a < 0.12 ? 0 : min(1.25, a)
            s += a; sx += a * dx; sy += a * dy; xx += a * dx * dx; yy += a * dy * dy; xy += a * dx * dy
        } }
        guard s > 20 else { return nil }
        let mx = sx / s, my = sy / s, a = xx / s - mx * mx, b = yy / s - my * my, c = xy / s - mx * my
        let mid = (a + b) / 2, off = (((a - b) / 2) * ((a - b) / 2) + c * c).squareRoot(), big = 4 * max(0, mid + off).squareRoot(), small = 4 * max(0, mid - off).squareRoot()
        // Коло під невеликим кутом – еліпс; площа має збігатися з площею еліпса, інакше це напис або виріз.
        guard small > 0.72 * big, abs(s / (.pi / 4 * big * small) - 1) < 0.14 else { return nil }
        return Hole(x: cx + mx, y: cy + my, d: 2 * (s / .pi).squareRoot() * (big / small).squareRoot())
    }
}
