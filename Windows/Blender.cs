using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Skan3D
{
    /// Проєкт тривимірною сценою: кімнати, стіни з отворами, двері, вікна, меблі, точки електрики й траси – усе названими предметами.
    static class Model3
    {
        static float[] Rgb(int c, float a = 1) { float L(int v) { double x = v / 255.0; return (float)Math.Round(x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4), 4); } return new[] { L(c >> 16 & 255), L(c >> 8 & 255), L(c & 255), a }; } static float[] Rgb(Color c) => Rgb(c.ToArgb() & 0xffffff);
        static void Quad(List<float> v, (double, double, double) a, (double, double, double) b, (double, double, double) c, (double, double, double) d) { foreach (var p in new[] { a, b, c, a, c, d }) { v.Add((float)p.Item1); v.Add((float)p.Item2); v.Add((float)p.Item3); } }
        /// Призма над чотирикутником плану; кути за годинниковою стрілкою, якщо дивитися згори.
        static void Prism(List<float> v, P2[] q, double lo, double hi)
        {
            int n = q.Length; double s = 0; for (int i = 0; i < n; i++) s += q[i].Cross(q[(i + 1) % n]); if (s < 0) q = q.Reverse().ToArray(); (double, double, double) P(int i, double y) => (q[i].X, y, q[i].Y); for (int i = 0; i < n; i++) { int j = (i + 1) % n; Quad(v, P(i, hi), P(j, hi), P(j, lo), P(i, lo)); }
            foreach (var t in Fan(q)) { foreach (int k in new[] { t.Item1, t.Item3, t.Item2 }) { v.Add((float)q[k].X); v.Add((float)hi); v.Add((float)q[k].Y); } foreach (int k in new[] { t.Item1, t.Item2, t.Item3 }) { v.Add((float)q[k].X); v.Add((float)lo); v.Add((float)q[k].Y); } }
        }
        /// Трикутники багатокутника, відрізанням вух; обхід додатний.
        internal static List<(int, int, int)> Fan(P2[] p)
        {
            var ix = Enumerable.Range(0, p.Length).ToList(); var o = new List<(int, int, int)>(); int guard = 0; while (ix.Count > 3 && guard++ < 5000) { bool cut = false; for (int i = 0; i < ix.Count; i++) { int a = ix[(i - 1 + ix.Count) % ix.Count], b = ix[i], c = ix[(i + 1) % ix.Count]; if ((p[b] - p[a]).Cross(p[c] - p[b]) <= 1e-12) continue; bool In(P2 q) => (p[b] - p[a]).Cross(q - p[a]) >= 0 && (p[c] - p[b]).Cross(q - p[b]) >= 0 && (p[a] - p[c]).Cross(q - p[c]) >= 0; bool Same(int k, int q) => (p[k] - p[q]).Length < 1e-9; if (ix.Any(k => k != a && k != b && k != c && !Same(k, a) && !Same(k, b) && !Same(k, c) && In(p[k]))) continue; o.Add((a, b, c)); ix.RemoveAt(i); cut = true; break; } if (!cut) { ix.RemoveAt(0); } } if (ix.Count == 3) o.Add((ix[0], ix[1], ix[2])); return o;
        }
        /// Складає стіни з цеглин так, щоб назовні лишалась одна поверхня: грані всередині сусідніх стін і подвійні грані відкидаємо.
        static void Weld(List<(P2[] q, double lo, double hi, Solid s)> all)
        {
            for (int i = 0; i < all.Count; i++) { double s = 0; var q = all[i].q; for (int k = 0; k < q.Length; k++) s += q[k].Cross(q[(k + 1) % q.Length]); if (s < 0) all[i] = (q.Reverse().ToArray(), all[i].lo, all[i].hi, all[i].s); } const double E = 0.0006, Z = 0.013; var made = new Dictionary<Solid, List<float>>();
            (double, double)? Cut(P2[] q, P2 a, P2 b) { double t0 = 0, t1 = 1; for (int k = 0; k < q.Length; k++) { var d = (q[(k + 1) % q.Length] - q[k]).Unit; double x = d.Cross(a - q[k]) + E / 3, y = d.Cross(b - q[k]) + E / 3; if (x < 0 && y < 0) return null; if (x < 0) t0 = Math.Max(t0, x / (x - y)); else if (y < 0) t1 = Math.Min(t1, x / (x - y)); } return t1 - t0 > 1e-6 ? (t0, t1) : ((double, double)?)null; }
            for (int i = 0; i < all.Count; i++)
            {
                var (q, lo, hi, s) = all[i]; if (!made.TryGetValue(s, out var v)) made[s] = v = new List<float>(); int n = q.Length; foreach (var t in Fan(q)) { foreach (int k in new[] { t.Item1, t.Item3, t.Item2 }) { v.Add((float)q[k].X); v.Add((float)hi); v.Add((float)q[k].Y); } foreach (int k in new[] { t.Item1, t.Item2, t.Item3 }) { v.Add((float)q[k].X); v.Add((float)lo); v.Add((float)q[k].Y); } }
                for (int e = 0; e < n; e++)
                {
                    P2 a = q[e], b = q[(e + 1) % n]; if ((b - a).Length < 1e-4) continue; var u = (b - a).Unit; var m = new P2(u.Y, -u.X) * E; var gone = new List<(double a, double b, double lo, double hi)>(); for (int j = 0; j < all.Count; j++)
                    {
                        if (j == i) continue; var z = all[j]; if (z.hi <= lo + Z || z.lo >= hi - Z || z.q.Max(p => p.X) < Math.Min(a.X, b.X) - 0.01 || z.q.Min(p => p.X) > Math.Max(a.X, b.X) + 0.01 || z.q.Max(p => p.Y) < Math.Min(a.Y, b.Y) - 0.01 || z.q.Min(p => p.Y) > Math.Max(a.Y, b.Y) + 0.01) continue; double l = z.lo < lo + Z ? lo : z.lo, h = z.hi > hi - Z ? hi : z.hi; if (Cut(z.q, a + m, b + m) is var (x0, x1)) gone.Add((x0, x1, l, h)); if (j < i && Cut(z.q, a - m, b - m) is var (y0, y1)) gone.Add((y0, y1, l, h));
                    }
                    var ts = gone.SelectMany(c => new[] { c.a, c.b }).Concat(new[] { 0.0, 1 }).OrderBy(t => t).ToList(); double len = (b - a).Length; for (int k = ts.Count - 1; k > 0; k--) if ((ts[k] - ts[k - 1]) * len < 0.002) ts.RemoveAt(k == ts.Count - 1 && k > 1 ? k - 1 : k > 1 ? k : ts.Count > 2 ? 1 : 0);
                    for (int k = 0; k + 1 < ts.Count; k++) { double t = (ts[k] + ts[k + 1]) / 2, from = lo; var here = gone.Where(c => t > c.a && t < c.b).OrderBy(c => c.lo).ToList(); P2 A = a + (b - a) * ts[k], B = a + (b - a) * ts[k + 1]; void Face(double l, double h) { if (h - l > 0.002) Quad(v, (A.X, h, A.Y), (B.X, h, B.Y), (B.X, l, B.Y), (A.X, l, A.Y)); } foreach (var c in here) { Face(from, c.lo); from = Math.Max(from, c.hi); } Face(from, hi); }
                }
            }
            foreach (var p in made) p.Key.V = p.Value.ToArray();
        }
        /// Прямокутна ділянка в межах кімнати: у Г-подібній зайве відрізається.
        static List<P2> Clipped(Room r, P2 lo, P2 hi)
        {
            var box = new List<P2> { lo, new P2(hi.X, lo.Y), hi, new P2(lo.X, hi.Y) }; if (r.Loop < 3) return box; var s = r.Walls.Take(r.Loop).Select(w => w.A).ToList(); foreach (var (at, n) in new[] { (lo, new P2(1, 0)), (lo, new P2(0, 1)), (hi, new P2(-1, 0)), (hi, new P2(0, -1)) }) { var o = new List<P2>(); for (int i = 0; i < s.Count; i++) { P2 a = s[i], b = s[(i + 1) % s.Count]; double x = (a - at).Dot(n), y = (b - at).Dot(n); if (x >= -1e-9) o.Add(a); if (x > 1e-9 && y < -1e-9 || x < -1e-9 && y > 1e-9) o.Add(a + (b - a) * (x / (x - y))); } s = o; if (s.Count < 3) return s; }
            var t = new List<P2>(); foreach (var p in s) if (t.Count == 0 || (p - t[t.Count - 1]).Length > 1e-4) t.Add(p); while (t.Count > 1 && (t[0] - t[t.Count - 1]).Length < 1e-4) t.RemoveAt(t.Count - 1); return t;
        }
        public static Piece Zone(string note) { try { return Piece.List(new Dictionary<string, object> { ["z"] = new[] { new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(note) } }, "z").FirstOrDefault(); } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is InvalidCastException || e is FormatException) { return null; } }
        static P2[] Box(P2 c, P2 u, double w, double d) { var n = new P2(-u.Y, u.X); return new[] { c - u * (w / 2) - n * (d / 2), c + u * (w / 2) - n * (d / 2), c + u * (w / 2) + n * (d / 2), c - u * (w / 2) + n * (d / 2) }; }

        /// Висота підлоги кожного поверху в 3D, за номером поверху кімнати.
        public static Dictionary<int, double> Levels(IEnumerable<Room> rooms) { var l = rooms.ToList(); var o = new Dictionary<int, double>(); double up = 0; foreach (var f in l.Select(r => r.Storey).Distinct().OrderBy(f => f)) { if (f < 0) continue; o[f] = up; up += l.Where(r => r.Storey == f).Max(r => r.Height) + 0.3; } up = 0; foreach (var f in l.Select(r => r.Storey).Distinct().Where(f => f < 0).OrderByDescending(f => f)) { up -= l.Where(r => r.Storey == f).Max(r => r.Height) + 0.3; o[f] = up; } return o; }
        /// cut – зрізати стіни на цій висоті, щоб було видно всередину; 0 – повні.
        public static List<Solid> Make(List<Room> rooms, NetSettings set, Net net, double cut = 0)
        {
            var o = new List<Solid>(); var js = new JavaScriptSerializer(); int turn0 = 0; var bricks = new List<(P2[] q, double lo, double hi, Solid s)>(); double Thick0(Room q) { var d = q.Drawn ? set.Plan?.Rooms.FirstOrDefault(z => z.Dir == Path.GetFileName(q.Folder)) : null; return d != null ? set.Plan.Shell(d) : set.Plan?.Thick ?? 0.12; } var drawn = rooms.Where(r => r.Drawn).ToList(); var high = Levels(rooms);
            // Накреслені кімнати стоять на своїх місцях; скани один про одного не знають, тому лягають поруч у ряд.
            var at = new Dictionary<Room, P2>(); double next = drawn.Count > 0 ? drawn.SelectMany(r => r.Walls).Max(w => Math.Max(w.A.X, w.B.X)) + 2 : 0; foreach (var r in rooms) { if (r.Drawn) { at[r] = new P2(); continue; } var b = r.Box(); at[r] = new P2(next - b.lo.X, -b.lo.Y); next += b.size.X + 1; } P2 W(Room r, P2 p) => r.Drawn ? r.Back(p) : p + at[r];
            var faces = rooms.SelectMany(r => r.Walls.Where(w => w.Real).Select(w => (r, w, a: W(r, w.A), b: W(r, w.B)))).ToList(); var shut = new List<(int f, P2 p)>(); var order = rooms.Select((r, i) => (r, i)).ToDictionary(q => q.r, q => q.i); var names = new Dictionary<string, int>(); string Group(Room r) { string n = r.Title + (rooms.Select(q => q.Floor).Distinct().Count() > 1 ? ", " + Room.FloorName(r.Floor) : ""); if (rooms.Count(q => q.Title == r.Title && q.Floor == r.Floor) > 1) n += " " + (rooms.Where(q => q.Title == r.Title && q.Floor == r.Floor).ToList().IndexOf(r) + 1); return n; }
            int had = 0; string dir0 = ""; void Close0() { for (; had < o.Count; had++) o[had].Dir = dir0; } foreach (var r in rooms)
            {
                Close0(); dir0 = Path.GetFileName(r.Folder); string g = Group(r); double thick = Thick0(r), y = high[r.Storey]; void Add(string name, List<float> v, float[] c, string note = "") { if (v.Count > 0) o.Add(new Solid { Name = name, Group = g, V = v.ToArray(), Color = c, Note = note }); } var loop = r.Walls.Select(w => W(r, w.A)).ToArray(); if (loop.Length > 2 && r.Loop > 2) { var fl = new List<float>(); Prism(fl, loop, y - 0.06, y); Add("Підлога", fl, Rgb(r.Tiled ? 0xd5e3e6 : 0xe6cfa9), "floor:" + r.Height.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ":" + r.Title); } if (r.Yard) continue;
                double turn = 0; for (int i = 0; i < loop.Length; i++) turn += loop[i].Cross(loop[(i + 1) % loop.Length]); var real = r.Walls.Where(w => w.Real).ToList(); foreach (var w in real)
                {
                    P2 a = W(r, w.A), b = W(r, w.B), u = (b - a).Unit, n = new P2(u.Y, -u.X) * (turn >= 0 ? 1 : -1); /* Частка міліметра різниці у висоті: верхні грані на стиках не збігаються. */ double tiny = 0.0003 * (turn0++ % 37); double len = w.Length, top = Math.Min(r.Height, w.Height * r.Hk) - tiny; if (cut > 0) top = Math.Min(top, cut - tiny); if (len < 0.02) continue; var ws = new Solid { Name = "Стіна " + r.No(w), Group = g, V = new float[0], Color = Rgb(0xefeae0), Note = "" };
                    // Спільну стіну двох кімнат будує та, що раніше; товщина – відстань між їхніми гранями.
                    var cuts = new List<(double x0, double x1, double t, bool skip, Room with)>(); foreach (var f in faces.Where(f => f.r != r && f.r.Storey == r.Storey && f.r.Drawn && r.Drawn)) { var d = (f.b - f.a).Unit; if (Math.Abs(d.Cross(u)) > 0.02) continue; double gap = (f.a - a).Dot(n); if (gap < -0.02 || gap > 0.65 || d.Dot(u) > 0) continue; double x0 = Math.Max(0, Math.Min((f.a - a).Dot(u), (f.b - a).Dot(u))), x1 = Math.Min(len, Math.Max((f.a - a).Dot(u), (f.b - a).Dot(u))); if (x1 - x0 > 0.02) cuts.Add((x0, x1, gap, order[f.r] < order[r], f.r)); }
                    var marks = new SortedSet<double> { 0, Math.Round(len, 4) }; foreach (var c in cuts) { marks.Add(Math.Round(c.x0, 4)); marks.Add(Math.Round(c.x1, 4)); } foreach (var h in w.Holes) { marks.Add(Math.Round(Math.Max(0, Math.Min(len, h.X * w.K)), 4)); marks.Add(Math.Round(Math.Max(0, Math.Min(len, (h.X + h.W) * w.K)), 4)); } var xs = marks.ToList();
                    // Зовнішні кути закриваємо: крайній шматок подовжується на товщину стіни або до стіни сусідньої кімнати, і лише один раз на кут.
                    double End(P2 p, P2 dir)
                    {
                        var side = p + n * (thick / 2); double reach = faces.Where(f => f.r != r && f.r.Storey == r.Storey && f.r.Drawn && r.Drawn && Math.Abs((f.b - f.a).Unit.Cross(dir)) < 0.02 && Math.Abs((f.a - p).Dot(n)) < 0.02).Select(f => Math.Min((f.a - p).Dot(dir), (f.b - p).Dot(dir))).Where(d => d > 0.005 && d < 0.65).DefaultIfEmpty(0).Min(); double e = reach > 0 ? reach : thick; var at = side + dir * (e / 2);
                        if (shut.Any(q => q.f == r.Storey && (q.p - at).Length < 0.05)) return 0; if (reach <= 0 && (faces.Any(f => f.r != r && f.r.Storey == r.Storey && f.r.Drawn && r.Drawn && Hits(f.a, f.b, at, thick * 0.6)) || !Bulge(loop, p, turn) || rooms.Any(q => q != r && q.Drawn && r.Drawn && q.Storey == r.Storey && Inside(q.Walls.Select(z => W(q, z.A)).ToArray(), at)))) return 0; shut.Add((r.Storey, at)); return e;
                    }
                    for (int i = 0; i + 1 < xs.Count; i++)
                    {
                        double x0 = xs[i], x1 = xs[i + 1], m = (x0 + x1) / 2; if (x1 - x0 < 0.001) continue; var c = cuts.Where(q => m > q.x0 && m < q.x1).OrderBy(q => q.t).FirstOrDefault(); if (c.with != null && c.skip) continue; double t = c.with != null ? Math.Max(0.01, c.t) : thick, lift = c.with != null ? (c.t - t) / 2 : 0; double e0 = i == 0 ? End(a, u * -1) : 0, e1 = i + 2 == xs.Count ? End(b, u) : 0; var q0 = new[] { a + u * (x0 - e0) + n * lift, a + u * (x1 + e1) + n * lift, a + u * (x1 + e1) + n * (lift + t), a + u * (x0 - e0) + n * (lift + t) };
                        var gaps = w.Holes.Where(h => m > h.X * w.K && m < (h.X + h.W) * w.K).Select(h => (lo: h.Bottom * r.Hk, hi: (h.Bottom + h.H) * r.Hk)).OrderBy(h => h.lo).ToList(); if (high.ContainsKey(r.Storey - 1)) bricks.Add((q0, y - 0.3, y, ws)); double from = 0; foreach (var h in gaps) { if (h.lo - from > 0.005) bricks.Add((q0, y + from, y + Math.Min(top, h.lo), ws)); from = Math.Max(from, h.hi); } if (top - from > 0.005) bricks.Add((q0, y + from, y + top, ws));
                    }
                    if (bricks.Any(q => q.s == ws)) o.Add(ws); int k = 0; foreach (var h in w.Holes)
                    {
                        k++; double x = (h.X + h.W / 2) * w.K, hw = h.W * w.K, lo = h.Bottom * r.Hk, ht = h.H * r.Hk; if (cut > 0) { if (lo > cut - 0.08) continue; ht = Math.Min(ht, cut - lo); } var near = cuts.Where(q => x > q.x0 && x < q.x1).OrderBy(q => q.t).FirstOrDefault(); if (near.with != null && near.skip || h.Kind == "openings") continue; double t = near.with != null ? near.t : thick; var mid = a + u * x + n * (t / 2);
                        if (h.Kind == "doors") { var leaf = new List<float>(); Prism(leaf, Box(mid, u, hw - 0.02, 0.04), y + lo + 0.005, y + lo + ht - 0.01); Add($"Двері {r.No(w)}-{k}", leaf, Rgb(0xa9794a), "door"); }
                        else { var fr = new List<float>(); double z = 0.06; foreach (var (cx, cw, l0, l1) in new[] { (0.0, hw, lo, lo + z), (0, hw, lo + ht - z, lo + ht), (-(hw - z) / 2, z, lo + z, lo + ht - z), ((hw - z) / 2, z, lo + z, lo + ht - z) }) Prism(fr, Box(mid + u * cx, u, cw, 0.07), y + l0, y + l1); Add($"Вікно {r.No(w)}-{k}, рама", fr, Rgb(0xf7f7f4), "window"); var gl = new List<float>(); Prism(gl, Box(mid, u, hw - 2 * z, 0.02), y + lo + z, y + lo + ht - z); Add($"Вікно {r.No(w)}-{k}, скло", gl, Rgb(0x9fd0dc, 0.35f), "skip"); }
                    }
                }
                foreach (var (p, sky) in cut > 0 ? r.Down.Where(p => p.Kind != "hatch").Select(p => (p, false)) : r.Up.Select(p => (p, true)).Concat(r.Down.Where(p => p.Kind != "hatch").Select(p => (p, false)))) { var lo0 = r.Box().lo + new P2(p.X, p.Y); var q = Clipped(r, lo0, lo0 + new P2(p.W, p.D)).Select(z => W(r, z)).ToArray(); if (q.Length < 3) continue; var v = new List<float>(); double top0 = y + r.Height - 0.002, deep = Math.Max(0.02, p.H / 100); if (sky) Prism(v, q, top0 - deep, top0); else if (p.Kind == "tile") Prism(v, q, y + 0.001, y + 0.002); else Prism(v, q, y + 0.003, y + 0.006); var c = p.Copy(); c.Stat = 0; Add(Piece.Title(p.Kind) + " " + p.Id, v, sky ? Rgb(0xdfe7e6) : p.Kind == "tile" ? Rgb(0xd5e3e6) : p.Kind == "off" ? Rgb(0xc9c9c4) : p.Way == "water" || p.Way == "" ? Rgb(0x6aa9cf, 0.4f) : Rgb(0xe08a5e, 0.4f), "zone:" + js.Serialize(c.Json())); }
                foreach (var t in r.Things) { var q = r.Placed(t).Corners.Select(p => W(r, p)).ToArray(); var v = new List<float>(); Prism(v, q, y + t.Low, y + t.Low + Math.Max(0.05, t.Height > 0 ? t.Height : 0.8)); Add(t.Name == "" ? "Предмет" : t.Name, v, Rgb(t.Name == "Шафа" || t.Name == "Верхня шафа" || t.Name == "Стіл" || t.Name == "Барна стійка" || t.Name == "Сходи" ? 0xc69a63 : t.Name == "Диван" || t.Name == "Крісло" || t.Name == "Стілець" || t.Name == "Тумба" ? 0x8fa8a3 : t.Name == "Телевізор" ? 0x3b4a48 : t.Name == "Ліжко" ? 0xb9c4bf : 0xeeeeea), "gear:" + (t.Name == "" ? "Шафа" : t.Name)); }
                foreach (var m in r.Marks)
                {
                    var p = W(r, r.Spot(m)); double h = Math.Min(r.HeightOf(m), r.Height); P2 u = new P2(1, 0), n = new P2(0, 1); if (m.Wall >= 0) { var w = r.Walls[m.Wall]; u = (W(r, w.B) - W(r, w.A)).Unit; n = new P2(-u.Y, u.X) * (turn >= 0 ? 1 : -1); } var z = r.SizeOf(m); bool sock = Kind.Of(m.Kind).Name == "Розетка" || m.Kind == "Вимикач"; double bw = sock ? 0.071 * m.Places + 0.012 : m.Wall < 0 ? 0.3 : Math.Max(0.08, z.w), bh = sock ? 0.083 : m.Wall < 0 ? 0.06 : Math.Max(0.08, z.h), deep = sock ? 0.02 : m.Wall < 0 ? 0.3 : 0.06; var v = new List<float>(); Prism(v, Box(m.Wall < 0 ? p : p + n * (deep / 2), u, bw, deep), y + h - (m.Wall < 0 ? bh : bh / 2), y + h + (m.Wall < 0 ? 0 : bh / 2));
                    var line = net?.LineOf(m); string what = Kind.Of(m.Kind).Name == "Розетка" ? "Розетка" + (m.Load != "gen" ? ", " + Appliance.Of(m.Load).Name.ToLower() : "") : m.Kind; Add(what + (line != null ? $" (лінія {line.No})" : ""), v, line != null ? Rgb(Ink.Of(line)) : Rgb(0xf0b429), js.Serialize(new Dictionary<string, object> { ["id"] = m.Id, ["kind"] = m.Kind, ["load"] = m.Load, ["watts"] = m.Watts, ["lamp"] = m.Lamp, ["count"] = m.Count, ["places"] = m.Places, ["ip"] = m.Ip, ["sw"] = m.Switch, ["mount"] = m.Mount, ["sort"] = m.Sort, ["note"] = m.Note, ["backup"] = m.Backup, ["smart"] = m.Smart, ["ceil"] = m.Wall < 0, ["fit"] = m.Fit, ["ctl"] = m.Ctl, ["temp"] = m.Temp, ["lm"] = m.Lumen, ["len"] = m.Len, ["turn"] = m.Turn }));
                }
                if (net == null) continue; void Cable(string name, IEnumerable<P2[]> paths, IEnumerable<Dot> ends, double level, Color c)
                {
                    var v = new List<float>(); double up0 = level; foreach (var p in paths) { /* Відгалуження одної лінії йдуть тим самим шляхом: крок у міліметр не дає граням збігтися. */ level += 0.001; for (int i = 1; i < p.Length; i++) { P2 a = W(r, p[i - 1]), b = W(r, p[i]); if ((b - a).Length > 0.005) Prism(v, Box((a + b) * 0.5, (b - a).Unit, (b - a).Length + 0.012, 0.012), y + level - 0.006, y + level + 0.006); } } level = up0; foreach (var d in ends) { var p = W(r, d.At); double h = Math.Min(d.H, r.Height); if (Math.Abs(h - level) > 0.02) Prism(v, Box(p, new P2(1, 0), 0.012, 0.012), y + Math.Min(h, level), y + Math.Max(h, level)); if (d.Jog > 0.01) { var s = W(r, r.Spot(d.M)); if ((s - p).Length > 0.005) Prism(v, Box((s + p) * 0.5, (s - p).Unit, (s - p).Length + 0.012, 0.012), y + h - 0.006, y + h + 0.006); } } Add(name, v, Rgb(c), "skip");
                }
                foreach (var l in net.Lines) { var q = l.Path.Where(s => s.r == r).ToList(); if (q.Count > 0) Cable($"Кабель {l.No}. {l.Name}, {l.Full}", q.Select(s => s.path), l.Dots.Where(d => d.R == r).Concat(q.Where(s => s.to?.M.Kind == Net.BoxKind).Select(s => s.to)).Distinct(), net.Level(r), Ink.Of(l)); } foreach (var l in net.Low.Where(l => l.D.R == r && l.Path.Length > 1)) Cable($"Кабель {l.Cord.Name}, {l.D.M.Kind}", new[] { l.Path }, new[] { l.D }, net.Level(r) - 0.03, Ink.Low);
            }
            Close0(); Weld(bricks); return o;
        }
        static bool Hits(P2 a, P2 b, P2 p, double r) { var u = (b - a).Unit; double t = Math.Max(0, Math.Min((b - a).Length, (p - a).Dot(u))); return (a + u * t - p).Length < r; }
        static bool Inside(P2[] l, P2 q) { bool o = false; for (int i = 0, j = l.Length - 1; i < l.Length; j = i++) if (l[i].Y > q.Y != l[j].Y > q.Y && q.X < (l[j].X - l[i].X) * (q.Y - l[i].Y) / (l[j].Y - l[i].Y) + l[i].X) o = !o; return o; }
        /// Кут кімнати випинається назовні: там зовнішні стіни не змикаються самі.
        static bool Bulge(P2[] loop, P2 p, double turn) { int i = Enumerable.Range(0, loop.Length).OrderBy(k => (loop[k] - p).Length).First(); var a = loop[(i - 1 + loop.Length) % loop.Length]; var b = loop[(i + 1) % loop.Length]; return (loop[i] - a).Cross(b - loop[i]) * Math.Sign(turn) > 1e-4; }

        /// Відновлює точку електрики з того, що зберегла сцена.
        public static Mark Read(string note)
        {
            try { var j = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(note); string T(string k, string d) => j.TryGetValue(k, out var v) && v is string s ? s : d; int I(string k, int d) => j.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : d; bool B(string k) => j.TryGetValue(k, out var v) && v is bool b && b; var m = new Mark { Kind = T("kind", ""), Load = T("load", "gen"), Lamp = T("lamp", "pan"), Count = Math.Max(1, I("count", 1)), Places = Math.Max(1, I("places", 1)), Ip = I("ip", 20), Switch = T("sw", "1"), Mount = T("mount", "con"), Sort = T("sort", ""), Note = T("note", ""), Backup = B("backup"), Smart = B("smart"), Wall = B("ceil") ? -1 : 0, Fit = T("fit", ""), Ctl = T("ctl", ""), Temp = I("temp", 0), Turn = B("turn"), Lumen = j.TryGetValue("lm", out var lm) && lm != null ? Convert.ToDouble(lm) : 0, Len = j.TryGetValue("len", out var ln) && ln != null ? Convert.ToDouble(ln) : 0 }; if (j.TryGetValue("watts", out var w) && w != null) m.Watts = Convert.ToDouble(w); return m.Kind == "" ? null : m; } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is FormatException || e is InvalidCastException || e is OverflowException) { return null; }
        }
    }

    partial class RoomPage
    {
        // MARK: обмін із Blender

        string AskScene() { using (var d = new OpenFileDialog { Title = "Будинок із Blender", Filter = "Blender, glTF, OBJ|*.blend;*.glb;*.gltf;*.obj|Усі файли|*.*" }) return d.ShowDialog(FindForm()) == DialogResult.OK ? d.FileName : null; }
        /// Без Blender файл .blend не прочитати: просимо показати програму або зберегти .glb.
        bool NeedBlender()
        {
            if (Scene3.Exe() != null) return true; var a = MessageBox.Show(FindForm(), "Blender на цьому комп'ютері не знайдено.\n\nТак – показати, де лежить blender.exe.\nНі – зберегти будинок у Blender як .glb (Файл → Експорт → glTF 2.0) і вибрати той файл.", "Blender", MessageBoxButtons.YesNo); if (a != DialogResult.Yes) return false;
            using (var d = new OpenFileDialog { Title = "Де blender.exe", Filter = "blender.exe|blender.exe" }) { if (d.ShowDialog(FindForm()) != DialogResult.OK) return false; Scene3.Mine = d.FileName; try { File.WriteAllText(Path.Combine(Folder, "blender.txt"), d.FileName); } catch (IOException) { } return true; }
        }
        void Remembered() { var f = Folder == null ? null : Path.Combine(Folder, "blender.txt"); if (Scene3.Mine == null && f != null && File.Exists(f)) try { Scene3.Mine = File.ReadAllText(f).Trim(); } catch (IOException) { } }
        /// Важка робота йде поруч, а вікно лишається живим і показує, що діється.
        bool Wait0(string text, Action work)
        {
            Exception bad = null; using (var f = Dialog("Blender")) { f.ControlBox = false; var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(20) }; p.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(LogicalToDeviceUnits(360), 0), ForeColor = Ink.Text, Margin = new Padding(3, 3, 3, 12) }); p.Controls.Add(new ProgressBar { Style = ProgressBarStyle.Marquee, Width = LogicalToDeviceUnits(360), Height = LogicalToDeviceUnits(8) }); f.Controls.Add(p); f.Shown += (s, e) => Task.Run(work).ContinueWith(t => { bad = t.Exception?.GetBaseException(); f.DialogResult = DialogResult.OK; }, TaskScheduler.FromCurrentSynchronizationContext()); f.ShowDialog(FindForm()); }
            if (bad == null) return true; MessageBox.Show(FindForm(), bad.Message, "Blender", MessageBoxButtons.OK, MessageBoxIcon.Information); return false;
        }
        /// Забирає з файлу Blender лише меблі й ставить їх у кімнати вже готового проєкту. Електрика, розміри й назви лишаються.
        void GearFromBlender()
        {
            if (set.Plan == null || set.Plan.Rooms.Count == 0) { Say?.Invoke("Меблі можна забрати лише в проєкт, накреслений у програмі або прийнятий із Blender"); return; }
            Remembered(); var file = AskScene(); if (file == null || Path.GetExtension(file).ToLowerInvariant() == ".blend" && !NeedBlender()) return; House h = null; if (!Wait0("Читаю сцену й шукаю в ній меблі…", () => { h = House.Find(Scene3.Open(file)); if (h.Model != null) h.Model.From = file; })) return; var (put, names) = Furnish(h);
            Say?.Invoke(put == 0 ? "Кімнати у файлі не схожі на кімнати проєкту, меблі не змінено" : $"Меблів забрано: {put}. {names}{(tiled > 0 ? ". Плитка в кімнатах: " + tiled : "")}");
        }
        /// Плитка з файлу: уся кімната, ділянки підлоги або стіни. Повертає, чи щось змінилося.
        static bool Tile0(Room r, House h, P2 shift)
        {
            bool any = false; var b = r.Box(); var l = new List<Piece>(); foreach (var (lo, hi) in h.Tiles) { P2 u = Forth(r, lo + shift) - b.lo, v = Forth(r, hi + shift) - b.lo, c = b.lo + (u + v) * 0.5; double x0 = Math.Max(0, Math.Min(u.X, v.X)), y0 = Math.Max(0, Math.Min(u.Y, v.Y)), x1 = Math.Min(b.size.X, Math.Max(u.X, v.X)), y1 = Math.Min(b.size.Y, Math.Max(u.Y, v.Y)); if (x1 - x0 < 0.1 || y1 - y0 < 0.1) continue; int n = 0, mine = 0; for (int i = 1; i < 8; i++) for (int j = 1; j < 8; j++) { n++; if (r.Loop < 3 || r.Inside(b.lo + new P2(x0 + (x1 - x0) * i / 8, y0 + (y1 - y0) * j / 8))) mine++; } if (mine * 2 < n) continue; l.Add(new Piece { Kind = "tile", X = Math.Round(x0, 2), Y = Math.Round(y0, 2), W = Math.Round(x1 - x0, 2), D = Math.Round(y1 - y0, 2) }); }
            if (l.Count > 0) { any = true; r.Down.RemoveAll(p => p.Kind == "tile"); int all = 0, on = 0; for (int i = 1; i < 30; i++) for (int j = 1; j < 30; j++) { var p = new P2(b.size.X * i / 30, b.size.Y * j / 30); if (r.Loop > 2 && !r.Inside(b.lo + p)) continue; all++; if (l.Any(q => p.X >= q.X && p.X <= q.X + q.W && p.Y >= q.Y && p.Y <= q.Y + q.D)) on++; } if (on > 0.85 * all) r.Cover = "tile"; else { int id = r.Down.Select(q => q.Id).DefaultIfEmpty(0).Max(); foreach (var q in l) { q.Id = ++id; r.Down.Add(q); } } }
            foreach (var w in r.Walls.Where(w => w.Real && !w.Tile && w.Length > 0.2)) { var u = (w.B - w.A).Unit; double got = 0; foreach (var (a, c) in h.TileWalls) { P2 p = Forth(r, a + shift) - w.A, q = Forth(r, c + shift) - w.A; if (Math.Abs(u.Cross(p)) > 0.08 || Math.Abs(u.Cross(q)) > 0.08) continue; double x0 = Math.Max(0, Math.Min(p.Dot(u), q.Dot(u))), x1 = Math.Min(w.Length, Math.Max(p.Dot(u), q.Dot(u))); got += Math.Max(0, x1 - x0); } if (got > 0.5 * w.Length) { w.Tile = true; any = true; } } return any;
        }
        /// Знаходить зсув між кімнатами файлу й проєкту та переносить меблі. Повертає, скільки їх і які.
        int tiled; public (int put, string names) Furnish(House h)
        {
            var (shift, same) = Align(h.Plan.Rooms, set.Plan.Rooms.Where(r => !r.Yard).ToList()); if (same == 0 || same * 3 < h.Plan.Rooms.Count) return (0, ""); var all = h.Plan.Rooms.SelectMany(r => r.Things.Select(t => (r.Floor, t))).ToList(); int put = 0; tiled = 0; var names = new List<string>();
            Settings(() => { var plan = set.Plan.Copy(); foreach (var r in plan.Rooms) { var mine = all.Where(q => q.Floor == r.Floor && r.Inside(new P2(q.t.X, q.t.Y) + shift)).Select(q => q.t).ToList(); if (mine.Count == 0) continue; r.Things.Clear(); foreach (var t in mine) { r.Things.Add(new DraftThing { Name = t.Name, X = Math.Round(t.X + shift.X, 3), Y = Math.Round(t.Y + shift.Y, 3), W = t.W, D = t.D, H = t.H, Low = t.Low, Ux = t.Ux, Uy = t.Uy }); names.Add(t.Name); put++; } } if (h.Model != null) foreach (var r in plan.Rooms) { r.Pose = null; r.Source = !r.Yard && h.Plan.Rooms.Any(a => a.Floor == r.Floor && (a.Inside(r.Mid - shift) || r.Inside(a.Mid + shift))) ? r.Id : 0; } set.Plan = plan; }); if (Cur != null && Cur.Name != "") { Keep0(h, Cur.Name, set.Plan, shift); Real1(); }
            SyncDraft(); foreach (var r in new[] { room }.Concat(mates).ToList()) if (Tile0(Room.Load(r.Folder), h, shift)) { r.Edit(() => Tile0(r, h, shift)); tiled++; } Fresh(); return (put, string.Join(", ", names.GroupBy(n => n).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key.ToLower() + (g.Count() > 1 ? " × " + g.Count() : ""))));
        }
        void FromBlender()
        {
            Remembered(); var file = AskScene(); if (file == null || Path.GetExtension(file).ToLowerInvariant() == ".blend" && !NeedBlender()) return; List<Solid> scene = null; House h = null; if (!Wait0("Читаю сцену й шукаю в ній стіни, кімнати, двері та вікна…", () => { scene = Scene3.Open(file); h = House.Find(scene); if (h.Model != null) h.Model.From = file; })) return;
            while (true) { double w = 0, outer = h.Outer; if (!Preview(h, Path.GetFileName(file), ref w, ref outer)) return; if (w <= 0 && Math.Abs(outer - h.Outer) < 0.001) break; double k = w > 0 ? h.Unit * (h.Shell ? (w + 2 * outer) / (h.Wide + 2 * h.Outer) : w / h.Wide) : h.Unit; if (!Wait0("Перераховую розміри…", () => { h = House.Find(Scene3.Open(file), k, outer); if (h.Model != null) h.Model.From = file; })) return; } var key = NewProject(null, false, Path.GetFileNameWithoutExtension(file), h.Floors > 1 || h.Wide > 14 ? "house" : "flat"); if (key != null) { if (adopt != null) Build(key, h, adopt); else Build(key, h); }
        }
        /// Кладе знайдений будинок у щойно створений проєкт.
        public void Build(string key, House h)
        {
            var into = projects.FirstOrDefault(x => x.Key == key); GoProject(key); h.Plan.Last = Math.Max(h.Plan.Last, 1); foreach (var r in h.Plan.Rooms) { DraftView.Fresh(r); for (int i = 2; Directory.Exists(Path.Combine(Folder, r.Dir)); i++) { DraftView.Fresh(r); r.Dir += "-" + i; } } Settings(() => { set.Plan = h.Plan; if (h.Floors > 1) set.Type = "house"; }); if (into != null && into.Name != "") { Keep0(h, into.Name, set.Plan, new P2()); Keep(); } SyncDraft(); int put = 0;
            foreach (var g in h.Marks.GroupBy(m => m.r.Dir)) { var dir = Path.Combine(Folder, g.Key); if (!Directory.Exists(dir)) continue; var r = Room.Load(dir); foreach (var (_, at, high, note, _) in g) { var m = Model3.Read(note); if (m == null) continue; var p = Forth(r, at); if (m.Wall < 0) { var b = r.Box(); m.X = Math.Round((p.X - b.lo.X) / b.size.X, 3); m.Y = Math.Round((p.Y - b.lo.Y) / b.size.Y, 3); } else { var w = r.Closest(p); if (w == null) continue; m.Wall = w.Id; m.X = Math.Round(Math.Max(0, Math.Min(w.Length, (p - w.A).Dot((w.B - w.A).Unit))) / w.K, 3); m.Y = Math.Round(Math.Max(0, high) / r.Hk, 3); } m.Id = ++put; r.Marks.Add(m); } r.Save(); }
            int zoned = 0; foreach (var g in h.Zoned.GroupBy(z => z.r.Dir)) { var dir = Path.Combine(Folder, g.Key); if (!Directory.Exists(dir)) continue; var r = Room.Load(dir); var b = r.Box(); foreach (var z in g) { var p = z.note != "" ? Model3.Zone(z.note) : new Piece { Kind = "heat", Way = "water" }; if (p == null) continue; P2 u = Forth(r, z.lo) - b.lo, v = Forth(r, z.hi) - b.lo; double x0 = Math.Max(0, Math.Min(u.X, v.X)), y0 = Math.Max(0, Math.Min(u.Y, v.Y)), x1 = Math.Min(b.size.X, Math.Max(u.X, v.X)), y1 = Math.Min(b.size.Y, Math.Max(u.Y, v.Y)); if (x1 - x0 < 0.03 || y1 - y0 < 0.03) continue; p.X = Math.Round(x0, 2); p.Y = Math.Round(y0, 2); p.W = Math.Round(x1 - x0, 2); p.D = Math.Round(y1 - y0, 2); var l = Piece.Downs.Any(q => q.id == p.Kind) && p.Kind != "hatch" ? r.Down : r.Up; p.Id = l.Select(q => q.Id).DefaultIfEmpty(0).Max() + 1; l.Add(p); zoned++; } r.Save(); }
            foreach (var q in h.Plan.Rooms) { var dir = Path.Combine(Folder, q.Dir); if (!Directory.Exists(dir)) continue; var r = Room.Load(dir); if (Tile0(r, h, new P2())) r.Save(); }
            // Відкрита кімната ще без точок: перечитуємо її, інакше перша ж правка стерла б їх із файлу.
            Reload0(Path.Combine(Folder, h.Plan.Rooms.OrderBy(r => r.Floor < 1 ? 99 : r.Floor).First().Dir)); GoProject(key); if (h.Model != null) WantPlan?.Invoke(); else WantDraw?.Invoke(); Say?.Invoke($"Будинок прийнято: кімнат {h.Plan.Rooms.Count}, дверей {h.Doors}, вікон {h.Windows}{(put > 0 ? $", точок електрики {put}" : "")}. Розміри правляться на вкладці «Креслення»");
        }
        /// Зворотне до Room.Back: спільні координати проєкту в координати кімнати.
        static P2 Forth(Room r, P2 p) { var x = r.Back(new P2(1, 0)); var y = r.Back(new P2(0, 1)); return new P2(p.Dot(x), p.Dot(y)); }

        /// Показує знайдене до того, як щось створити. width – нова ширина, якщо масштаб треба змінити.
        /// Проєкт, з якого під час імпорту забираємо електрику; null – не забираємо.
        Project adopt;
        public bool Preview(House h, string file, ref double width, ref double outer)
        {
            using (var f = Dialog("Імпорт: " + file))
            {
                var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) }; int w = LogicalToDeviceUnits(460); var view = new PictureBox { Size = new Size(w, LogicalToDeviceUnits(h.Long > h.Wide * 1.15 ? 430 : 320)), Margin = new Padding(3, 3, 3, 8) }; int floor = 1; view.Image = HousePic(h, floor, view.Size); if (h.Floors > 1) { var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 4) }; for (int i = 1; i <= h.Floors; i++) { int k = i; row.Controls.Add(Btn(Room.FloorName(i), () => { view.Image?.Dispose(); view.Image = HousePic(h, k, view.Size); })); } p.Controls.Add(row); } p.Controls.Add(view);
                p.Controls.Add(new Label { Text = $"Уся сцена: {h.Model?.S.Count ?? 0} предметів зі своїми формами й кольорами. Кімнат {h.Plan.Rooms.Count}, поверхів {h.Floors}, дверей і проходів {h.Doors}, вікон {h.Windows}, меблів {h.Plan.Rooms.Sum(r => r.Things.Count)}.", AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Text, Margin = new Padding(3, 0, 3, 4) }); var from = Twin0(h); CheckBox take = null; adopt = null; if (from != null) { take = new CheckBox { Text = $"Забрати електрику з проєкту «{(from.Title.Length > 26 ? from.Title.Substring(0, 25) + "…" : from.Title)}»", Checked = true, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(4, 4, 3, 0) }; p.Controls.Add(take); p.Controls.Add(new Label { Text = Wealth(from), AutoSize = true, MaximumSize = new Size(w - LogicalToDeviceUnits(20), 0), ForeColor = Ink.Soft, Margin = new Padding(LogicalToDeviceUnits(21), 0, 3, 4) }); } else if (Missing(h) is string no0) p.Controls.Add(new Label { Text = no0 + " Їх поставиш на плані.", AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Soft, Margin = new Padding(3, 0, 3, 4) });
                foreach (var n in h.Notes.Where(n => from == null || !n.StartsWith("Світло, вимикачі"))) p.Controls.Add(new Label { Text = n, AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Soft, Margin = new Padding(3, 0, 3, 4) });
                p.Controls.Add(new Label { Text = $"Ширина між крайніми стінами, м (довжина {Ink.M(h.Long)}). Якщо масштаб не той, впиши справжню:", AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Soft, Margin = new Padding(3, 4, 3, 1) }); var size = new Entry(Ink.M(h.Wide), Font) { Width = LogicalToDeviceUnits(120) }; p.Controls.Add(size); Entry thick = null; if (h.Shell) { p.Controls.Add(new Label { Text = "Товщина зовнішніх стін, см. На неї приміщення менші за фасад:", AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Soft, Margin = new Padding(3, 4, 3, 1) }); thick = new Entry((h.Outer * 100).ToString("0.#"), Font) { Width = LogicalToDeviceUnits(120) }; p.Controls.Add(thick); } var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Створити проєкт", () => f.DialogResult = DialogResult.OK, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no;
                bool yes = f.ShowDialog(FindForm()) == DialogResult.OK; double? v = Ink.Number(size.Box.Text); width = yes && v > 0.5 && v < 300 && Math.Abs(v.Value - h.Wide) > 0.006 ? v.Value : 0; double? o = thick == null ? null : Ink.Number(thick.Box.Text); if (yes && o >= 5 && o <= 120) outer = o.Value / 100; if (yes && take?.Checked == true) adopt = from; view.Image?.Dispose(); return yes;
            }
        }
        public static Bitmap HousePic(House h, int floor, Size z)
        {
            var b = new Bitmap(z.Width, z.Height); using (var g = Graphics.FromImage(b)) using (var font = new Font("Segoe UI", 8.5f * Ink.Scale)) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(Ink.Paper); float s = (float)Math.Min((z.Width - 30) / Math.Max(1, h.Wide), (z.Height - 30) / Math.Max(1, h.Long)), ox = (float)(z.Width - h.Wide * s) / 2, oy = (float)(z.Height - h.Long * s) / 2; PointF P(P2 q) => new PointF(ox + (float)q.X * s, oy + (float)q.Y * s);
                if (h.Model != null) { var (pic, at) = h.Model.Top(floor, 1.25, s * 2); if (pic != null) using (pic) { float k = (float)Math.Min((z.Width - 16) / Math.Max(1, at.Width), (z.Height - 16) / Math.Max(1, at.Height)); var to = new RectangleF((z.Width - at.Width * k) / 2, (z.Height - at.Height * k) / 2, at.Width * k, at.Height * k); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(pic, to); using (var tx = new SolidBrush(Ink.Text)) using (var bg = new SolidBrush(Color.FromArgb(215, Ink.Field))) foreach (var r in h.Plan.Rooms.Where(r => r.Floor == floor)) { string t = r.Title; var m = g.MeasureString(t, font); var c = new PointF(to.X + ((float)r.Mid.X - at.X) * k, to.Y + ((float)r.Mid.Y - at.Y) * k); using (var q = Ink.Round(new RectangleF(c.X - m.Width / 2 - 3, c.Y - m.Height / 2 - 1, m.Width + 6, m.Height + 2), 4)) g.FillPath(bg, q); g.DrawString(t, font, tx, c, mid); } return b; } }
                foreach (var r in h.Plan.Rooms.Where(r => r.Floor == floor)) { var pts = Enumerable.Range(0, r.N).Select(i => P(r.P(i))).ToArray(); using (var fl = new SolidBrush(Ink.Floor)) g.FillPolygon(fl, pts); foreach (var t in r.Things) { var u = new P2(t.Ux, t.Uy); var n = new P2(-t.Uy, t.Ux); var c = new P2(t.X, t.Y); using (var tb = new SolidBrush(Ink.Thing)) g.FillPolygon(tb, new[] { P(c - u * (t.W / 2) - n * (t.D / 2)), P(c + u * (t.W / 2) - n * (t.D / 2)), P(c + u * (t.W / 2) + n * (t.D / 2)), P(c - u * (t.W / 2) + n * (t.D / 2)) }); } using (var pen = new Pen(Ink.Wall, 3.5f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, pts); foreach (var o in r.Holes) using (var pen = new Pen(o.Kind == "windows" ? Ink.Glass : o.Kind == "doors" ? Ink.ObjWood : Ink.Floor, 5)) g.DrawLine(pen, P(r.P(o.Edge) + r.U(o.Edge) * o.X), P(r.P(o.Edge) + r.U(o.Edge) * (o.X + o.W))); using (var tx = new SolidBrush(Ink.Text)) g.DrawString(r.Title + "\n" + Ink.One(r.Area) + " м²", font, tx, P(r.Mid), mid); }
            }
            return b;
        }

        /// Кімнати відкритого проєкту сценою.
        List<Solid> Scene0()
        {
            var rooms = new[] { room }.Concat(mates).OrderBy(r => r.Floor).ThenBy(r => r.Folder).ToList(); var o = Mixed(rooms, 0, true); if (HasModel) o.AddRange(Anchors(rooms, Model3.Levels(rooms))); return o;
        }
        /// Невидимі мітки з назвами кімнат: за ними назви повертаються з Blender.
        static IEnumerable<Solid> Anchors(List<Room> rooms, Dictionary<int, double> at) { foreach (var r in rooms.Where(r => r.Drawn && r.Loop > 2 && !r.Yard)) { var b = r.Box(); var c = b.lo + b.size * 0.5; if (!r.Inside(c)) for (int i = 1; i < 400; i++) { var q = b.lo + new P2(b.size.X * (i % 20 + 0.5) / 20, b.size.Y * (i / 20 + 0.5) / 20); if (r.Inside(q)) { c = q; break; } } var p = r.Back(c); float x = (float)p.X, y = (float)at[r.Storey] + 0.5f, z = (float)p.Y; yield return new Solid { Name = "Кімната: " + r.Title, Group = "Кімнати", Note = "room:" + r.Title, Dir = Path.GetFileName(r.Folder), V = new[] { x, y, z, x + 0.01f, y, z, x, y, z + 0.01f } }; } }
        /// Лише додане в програмі – прилади, кабелі, тепла підлога й назви кімнат – у координатах файлу, з якого прийшла сцена.
        List<Solid> Added()
        {
            var rooms = new[] { room }.Concat(mates).OrderBy(r => r.Floor).ThenBy(r => r.Folder).ToList(); var at = Model3.Levels(rooms); var o = Model3.Make(rooms, set, net).Where(x => x.Note.StartsWith("{") || x.Name.StartsWith("Кабель ") || x.Note.StartsWith("zone:")).Concat(Anchors(rooms, at)).ToList(); var by = rooms.ToDictionary(r => Path.GetFileName(r.Folder));
            foreach (var s in o) { var r = by[s.Dir]; double up = (model.Y.TryGetValue(r.Floor, out var y0) ? y0 : 0) - at[r.Storey]; s.Map((x, y, z) => ((x - model.X) / model.K, (y + up) / model.K, (z - model.Z) / model.K)); } return o;
        }
        /// Сцену з файлу ніхто не перекроював: електрику можна покласти просто в неї, і все інше лишиться як було.
        bool Joins => HasModel && live.Pure && model.From.EndsWith(".blend", StringComparison.OrdinalIgnoreCase) && File.Exists(model.From);
        string SceneTitle => Cur?.Title ?? room.Title;
        void ToGlb() => Export("Проєкт.glb", "glTF для Blender|*.glb", f => File.WriteAllBytes(f, Scene3.Glb(Scene0(), SceneTitle)));
        void ToBlend(bool open)
        {
            Remembered(); if (!NeedBlender()) return; string to; if (open) to = Path.Combine(Path.GetTempPath(), Client.Safe(SceneTitle) + ".blend"); else using (var d = new SaveFileDialog { FileName = Client.Safe(SceneTitle) + ".blend", Filter = "Blender|*.blend", InitialDirectory = Joins ? Path.GetDirectoryName(model.From) : room.Folder }) { if (d.ShowDialog(FindForm()) != DialogResult.OK) return; to = d.FileName; }
            bool join = Joins; string from = join ? model.From : ""; var glb = Scene3.Glb(join ? Added() : Scene0(), SceneTitle); if (!Wait0(join ? "Додаю електрику до твоєї сцени…" : "Складаю сцену Blender…", () => { var tmp = Path.Combine(Path.GetTempPath(), "voltum-" + Guid.NewGuid().ToString("N") + ".glb"); try { File.WriteAllBytes(tmp, glb); if (join) Scene3.Run(Scene3.Joiner, from, tmp, to); else Scene3.Run(Scene3.Writer, tmp, to); } finally { File.Delete(tmp); } })) return; if (open) System.Diagnostics.Process.Start(Scene3.Exe(), "\"" + to + "\""); Say?.Invoke(open ? "Сцену відкрито в Blender. Щоб повернути зміни, збережи її й вибери «Імпорт із Blender»" : "Збережено: " + Path.GetFileName(to) + (join ? ". Твоя сцена без змін, електрика – в колекції VOLTUM" : ""));
        }
    }
}
