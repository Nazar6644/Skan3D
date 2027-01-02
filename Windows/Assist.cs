using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Помічник: пропонує розетки, світло, вимикачі й слабкострумові точки за типом кімнати. Усе можна пересунути або скасувати одним кроком.
    static class Assist
    {
        public static readonly (string id, string name, string[] words)[] Types = { ("live", "Вітальня", new[] { "вітальн", "зал" }), ("bed", "Спальня", new[] { "спальн", "дитяч" }), ("kitchen", "Кухня", new[] { "кухн" }), ("bath", "Ванна, санвузол", new[] { "ванн", "санв", "душ", "туал", "пральн" }), ("hall", "Коридор, передпокій", new[] { "корид", "перед", "хол", "тамбур" }), ("office", "Кабінет", new[] { "кабін", "офіс" }), ("store", "Комора, гараж", new[] { "комор", "гараж", "підвал", "склад" }) };
        public static string Guess(Room r) { string n = (r.Name ?? "").ToLower(); return Types.Where(t => t.words.Any(n.Contains)).Select(t => t.id).FirstOrDefault() ?? (r.IsWet ? "bath" : r.Area > 0 && r.Area < 6 ? "hall" : "live"); }
        static readonly Dictionary<string, string> Gear = new Dictionary<string, string> { ["Холодильник"] = "fridge", ["Плита"] = "hob", ["Духовка"] = "oven", ["Посудомийка"] = "dish", ["Пральна"] = "wash", ["Пральна машина"] = "wash", ["Телевізор"] = "tvs" };

        public static List<Mark> Make(Room r, string type, bool low)
        {
            var o = new List<Mark>(); var walls = r.Walls.Where(w => w.Real && w.Length > 0.4).ToList(); if (walls.Count < 3 || r.Loop < 3) return o; bool wet = type == "bath"; double area = Math.Max(3, r.Area); var have = r.Marks; int Count(Func<Mark, bool> f) => have.Count(f) + o.Count(f);
            bool Sock(Mark m) => Kind.Of(m.Kind).Name == "Розетка"; bool Lamp(Mark m) => m.Kind == "Світильник" || m.Kind == "Вивід світла";
            // Вільні місця на стінах: не на дверях, не на вікнах, не впритул до кута чи іншої точки.
            List<(Wall w, double t, P2 p)> Free(double h, double side)
            {
                var f = new List<(Wall, double, P2)>(); foreach (var w in walls) { var u = (w.B - w.A).Unit; for (double t = side; t <= w.Length - side + 0.001; t += 0.1) { if (w.Holes.Any(q => t > q.X * w.K - 0.15 && t < (q.X + q.W) * w.K + 0.15 && h > q.Bottom * r.Hk - 0.1 && h < (q.Bottom + q.H) * r.Hk + 0.1)) continue; if (have.Concat(o).Any(m => m.Wall == w.Id && Math.Abs(m.X * w.K - t) < 0.2 && Math.Abs(m.Y * r.Hk - h) < 0.3)) continue; var p = w.A + u * t; if (wet && Net.Zone(r, p, h) <= 2) continue; f.Add((w, t, p)); } } return f;
            }
            Mark Put(Wall w, double t, double h, string kind, string load = "gen") { var m = new Mark { Kind = kind, Wall = w.Id, X = Math.Round(t / w.K, 3), Y = Math.Round(h / r.Hk, 3), Load = load }; if (wet) m.Ip = 44; o.Add(m); return m; }
            double To(Wall w, P2 p) { var u = (w.B - w.A).Unit; double t = Math.Max(0, Math.Min(w.Length, (p - w.A).Dot(u))); return (w.A + u * t - p).Length; }

            // Світло: рівною сіткою, одна точка на 12 м², у ванній – IP44.
            if (Count(Lamp) == 0) { var b = r.Box(); int n = Math.Max(1, (int)Math.Ceiling(area / 14)); bool wide = b.size.X >= b.size.Y; for (int i = 0; i < n; i++) { double k = (i + 0.5) / n; var p = b.lo + new P2(b.size.X * (wide ? k : 0.5), b.size.Y * (wide ? 0.5 : k)); if (!r.Inside(p)) { var c = new P2(r.Walls.Where(w => w.Real).Average(w => (w.A.X + w.B.X) / 2), r.Walls.Where(w => w.Real).Average(w => (w.A.Y + w.B.Y) / 2)); p = r.Inside(c) ? c : p; if (!r.Inside(p)) continue; } var m = new Mark { Kind = "Світильник", Ip = wet ? 44 : 20 }; r.Put(m, p); o.Add(m); } }
            // Вимикач – біля дверей на висоті 0,9 м, з того боку, де більше вільної стіни. Для мокрої кімнати – зовні, тому тут його не ставимо.
            if (!wet && Count(m => m.Kind == "Вимикач") == 0) foreach (var w in walls) { var d = w.Holes.FirstOrDefault(h => h.Kind == "doors"); if (d == null) continue; double a = d.X * w.K, b = (d.X + d.W) * w.K, left = a - 0.15, right = b + 0.15; double t = w.Length - b >= a ? right : left; if (t < 0.05 || t > w.Length - 0.05) t = t == right ? left : right; if (t < 0.05 || t > w.Length - 0.05) { var near = walls.Where(q => q != w).OrderBy(q => To(q, w.A + (w.B - w.A).Unit * (a < w.Length - b ? 0 : w.Length))).First(); var corner = a < w.Length - b ? w.A : w.B; double at = (near.A - corner).Length < (near.B - corner).Length ? 0.15 : near.Length - 0.15; Put(near, at, 0.9, "Вимикач"); } else Put(w, t, 0.9, "Вимикач"); break; }
            // Техніка, яку бачив скан або яку намальовано: своя розетка за нею.
            foreach (var t in r.Things) if (Gear.TryGetValue(t.Name ?? "", out var load) && Count(m => Sock(m) && m.Load == load) == 0) { double h = load == "fridge" || load == "tvs" ? (load == "tvs" ? 1.1 : 0.3) : 0.5; var f = Free(h, 0.1); if (f.Count == 0) continue; var best = f.OrderBy(q => r.Placed(t).Near(q.p)).First(); if (r.Placed(t).Near(best.p) < 0.6) Put(best.w, best.t, h, "Розетка", load); }
            if (type == "kitchen") foreach (var load in new[] { "hob", "fridge", "hood" }) if (Count(m => Sock(m) && m.Load == load) == 0) { var f = Free(load == "hood" ? 2.0 : 0.5, 0.3); var from = o.Concat(have).Where(m => m.Load == "hob").Select(r.Spot).Cast<P2?>().FirstOrDefault(); if (f.Count > 0) { var q = load == "hood" && from != null ? f.OrderBy(z => (z.p - from.Value).Length).First() : Far(f); Put(q.w, q.t, load == "hood" ? 2.0 : 0.5, "Розетка", load); } }
            // Звичайні розетки рівномірно по стінах. ДБН В.2.5-23: одна на кожні 4 м² у кімнаті, щонайменше п'ять на кухні.
            int need = type == "kitchen" ? 5 : type == "bath" ? 1 : type == "hall" || type == "store" ? Math.Max(1, (int)Math.Ceiling(area / 10)) : Math.Max(type == "office" ? 4 : 3, (int)Math.Ceiling(area / 6)); double high = type == "kitchen" || wet ? 1.1 : 0.3; int now = Count(m => Sock(m) && (type == "kitchen" || m.Load == "gen")); if (type == "kitchen") now = Count(m => Sock(m) && m.Load != "hob" && m.Load != "hood");
            for (; now < need; now++) { var f = Free(high, 0.25); if (f.Count == 0) break; var q = Far(f); var m = Put(q.w, q.t, high, "Розетка"); if (!wet && type != "store") m.Places = 2; }
            (Wall w, double t, P2 p) Far(List<(Wall w, double t, P2 p)> f) { var s = have.Concat(o).Where(Sock).Select(r.Spot).ToList(); if (s.Count == 0) { var door = r.Door(); return f.OrderByDescending(q => (q.p - door).Length).First(); } return f.OrderByDescending(q => s.Min(z => (z - q.p).Length)).First(); }
            if (low && !wet && type != "store")
            {
                void Low(string kind, double h) { if (Count(m => m.Kind == kind) > 0) return; var f = Free(h, 0.25); if (f.Count == 0) return; var tv = have.Concat(o).Where(m => m.Load == "tvs" || Sock(m)).OrderBy(m => m.Load == "tvs" ? 0 : 1).Select(r.Spot).Cast<P2?>().FirstOrDefault(); var q = tv == null ? f[0] : f.OrderBy(z => (z.p - tv.Value).Length).First(); Put(q.w, q.t, h, kind); }
                if (type == "live" || type == "bed") { Low("ТВ", 0.3); Low("Інтернет", 0.3); } if (type == "office") Low("Інтернет", 0.3); if (type == "hall") Low("Точка Wi-Fi", 2.4 < r.Height - 0.1 ? 2.4 : r.Height - 0.2);
            }
            if (low && (wet || type == "kitchen") && Count(m => m.Kind == "Датчик протікання") == 0) { var f = Free(0.1, 0.2); if (f.Count > 0) { var bath = Net.BathsOf(r).FirstOrDefault(); var q = f[f.Count / 2]; Put(q.w, q.t, 0.1, "Датчик протікання"); } }
            return o;
        }
    }
}
