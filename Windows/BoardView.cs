using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Щит спереду: модулі перетягуються по рейках, проводи – клацанням клеми на клему. Одиниця – ширина модуля, 17,5 мм.
    class BoardView : Sheet
    {
        public Net Net; public Mod SelMod; public Wire SelWire; public string SelLine; public bool Scheme, Whole, Bars, ShowL = true, ShowN = true, ShowPe = true;
        public event Action Changed; public event Action<string> Say; public event Action<int> OpenPanel; public event Action<Point> WantMenu;
        /// Кілька вибраних модулів.
        public readonly HashSet<int> Many = new HashSet<int>(); Wire comb; bool combLeft, tabbed;
        /// Правка щита: сторінка сама переводить його в ручний режим і зберігає.
        public Action<Action<BoardSpec>> Edit; string from; PointF mouse; Mod drag; string fresh; PointF grab; string over;
        BoardSpec B => Net?.Board.Spec; bool Any => Net != null && (Net.Cur.Lines.Count > 0 || B.Mods.Count > 0);
        const float MH = 3.3f, Lane = 0.18f, Cap = 0.8f, Top = 0.62f; float Duct = 1.5f, DuctR = 1.5f; static readonly string[] Shins = { "comb1", "comb2", "blk", "bn4", "bp4" }, Shins3 = { "comb1", "comb2", "comb3", "blk", "bn4", "bp4" }; static readonly string[] Palette = { "main", "volt", "spd", "rcd", "cb", "rcbo", "meter", "cont", "sock" }; static readonly string[] Palette3 = { "main4", "volt4", "spd4", "rcd", "cb", "rcbo", "meter", "cont", "sock" };

        protected override float PadL => Boost > 1 || Scheme || Whole || Width < 620 * U ? 0 : 158 * U * Ink.Scale;
        protected override RectangleF World { get { if (Whole && Net != null) { Forest(); return new RectangleF(-0.3f, -0.3f, wideW + 0.6f, wideH + 0.6f); } if (!Any) return new RectangleF(0, 0, 16, 8); if (Scheme) { Tree(); return new RectangleF(-0.2f, -0.2f, treeW + 0.4f, treeH + 0.4f); } Lay(); return new RectangleF(-0.35f, -0.35f, W + 0.7f, total + 0.5f); } }

        // MARK: розкладка

        class Run { public Wire W; public int Ga, Gb; public bool Ua, Ub; public float Xa, Xb, Duct, La, Lb; public PointF[] P; public bool Left => W.Pole == "L"; }
        object laid; float W, total, body; float[] gapY, gapH; readonly List<Run> runs = new List<Run>(); readonly List<(string id, PointF p, string pole)> nodes = new List<(string, PointF, string)>(); List<(string bus, float x, int holes)> nbus; int peHoles; float ny, py; List<(string key, Line l, float x)> glands;
        float RailY(int r) => gapY[r] + gapH[r];
        float ModX(Mod m) => Duct + m.Pos;

        void Lay()
        {
            if (laid == (object)Net && !dirty) return; laid = Net; dirty = false; var b = B; Duct = DuctR = 1.5f;
            // Другий прохід – коли вже відомо, скільки проводів іде бічними каналами.
            for (int pass = 0; pass < 2; pass++) { runs.Clear(); nodes.Clear(); var (l, q) = Plan(b); if (pass == 0) { Duct = Math.Max(1.5f, 0.75f + l * Lane); DuctR = Math.Max(1.5f, 0.75f + q * Lane); } }
        }
        (int left, int right) Plan(BoardSpec b)
        {
            W = b.Per + Duct + DuctR; int rails = b.Rails, buses = Net.Board.Buses;
            int Need(string bus, int min) { var h = b.Wires.SelectMany(w => new[] { w.A, w.B }).Where(n => n.StartsWith("b:" + bus + ":")).Select(n => int.Parse(n.Substring(n.LastIndexOf(':') + 1))).DefaultIfEmpty(-1).Max() + 2; return Math.Max(min, h); }
            // Нульові шини в ряд: спершу загальна, далі своя після кожного ПЗВ.
            var holes = Enumerable.Range(0, buses).Select(i => Need("N" + i, 6)).ToArray(); float step = Math.Min(0.62f, (b.Per - Cap * buses - 0.3f * (buses - 1)) / holes.Sum()), x = Duct + Cap; nbus = new List<(string, float, int)>(); for (int i = 0; i < buses; i++) { nbus.Add(("N" + i, x, holes[i])); x += holes[i] * step + 0.3f + Cap; }
            stepN = step; peHoles = Need("PE", 12); stepP = Math.Min(0.62f, (b.Per - Cap) / peHoles);
            var cables = new List<(string, Line)> { ("in", null) }; foreach (var l in Net.Cur.Lines) foreach (var c in BoardNet.Cables(l)) cables.Add((c, l)); float cw = (W - Duct - DuctR) / cables.Count; glands = cables.Select((c, i) => (c.Item1, c.Item2, Duct + cw * (i + 0.5f))).ToList();
            // Кожен кінець: у якому проміжку, згори чи знизу проміжку він виходить, де по горизонталі.
            (int gap, bool up, float x) End(string n, string other)
            {
                if (n.StartsWith("m")) { var m = b.Mods.FirstOrDefault(q => q.Id == BoardNet.ModOf(n)); var t = m?.K.Terms.FirstOrDefault(q => q.Id == BoardNet.TermOf(n)); return t == null ? (-1, false, 0) : (t.Top ? m.Rail : m.Rail + 1, !t.Top, ModX(m) + (float)t.X * m.K.W); }
                if (n.StartsWith("b:")) { bool low = other == null || !other.StartsWith("m"); int h = int.Parse(n.Substring(n.LastIndexOf(':') + 1)); if (n.StartsWith("b:PE")) return (low ? rails + 2 : rails + 1, low, Duct + Cap + (h + 0.5f) * stepP); var bus = nbus.FirstOrDefault(q => n.StartsWith("b:" + q.bus + ":")); return bus.bus == null ? (-1, false, 0) : (low ? rails + 1 : rails, low, bus.x + (h + 0.5f) * stepN); }
                int k = n.LastIndexOf(':'); var g = glands.FirstOrDefault(q => q.key == n.Substring(0, k)); if (g.key == null) return (-1, false, 0); var e = Cores(g.key); int i = Array.IndexOf(e, n.Substring(k + 1)); return (rails + 2, false, g.x + (i - (e.Length - 1) / 2f) * 0.3f);
            }
            foreach (var w in b.Wires.Where(w => !w.Comb)) { var p = End(w.A, w.B); var q = End(w.B, w.A); if (p.gap < 0 || q.gap < 0) continue; runs.Add(new Run { W = w, Ga = p.gap, Ua = p.up, Xa = p.x, Gb = q.gap, Ub = q.up, Xb = q.x }); }
            // Два проводи з однієї клеми йдуть поруч, а не один по одному.
            float Goal(Run q, bool a) => q.Ga == q.Gb ? (a ? q.Xb : q.Xa) : q.Left ? -99 : 99;
            foreach (var g in runs.SelectMany(q => new[] { (n: q.W.A, r: q, a: true), (n: q.W.B, r: q, a: false) }).GroupBy(q => q.n).Where(g => g.Count() > 1)) { var o = g.OrderBy(q => Goal(q.r, q.a)).ToList(); for (int i = 0; i < o.Count; i++) { float d = (i - (o.Count - 1) / 2f) * 0.17f; if (o[i].a) o[i].r.Xa += d; else o[i].r.Xb += d; } }
            var auto = runs.Where(q => q.W.Via == null).ToList(); var bridge = auto.Where(q => q.Ga == q.Gb && q.Ua != q.Ub).ToList();
            foreach (var q in bridge) { float up = q.Ua ? q.Xa : q.Xb; foreach (var z in bridge) if (z != q && Math.Abs((z.Ua ? z.Xb : z.Xa) - up) < 0.07f) { if (z.Ua) z.Xb += 0.12f; else z.Xa += 0.12f; } }
            // Смуги в проміжку: зверху проводи верхніх клем, посередині перехідні, знизу проводи нижніх. Тому вертикалі не накладаються.
            gapY = new float[rails + 3]; gapH = new float[rails + 3]; var lanes = new Dictionary<(Run, bool), int>(); var count = new int[rails + 3, 3];
            for (int gap = 0; gap < rails + 3; gap++)
            {
                var items = new List<(Run r, bool a, bool both, int band, float lo, float hi, float key)>();
                foreach (var q in auto)
                {
                    if (q.Ga == gap && q.Gb == gap) { items.Add((q, true, true, q.Ua && q.Ub ? 0 : q.Ua || q.Ub ? 1 : 2, Math.Min(q.Xa, q.Xb), Math.Max(q.Xa, q.Xb), Math.Abs(q.Xa - q.Xb))); continue; }
                    foreach (bool a in new[] { true, false }) if ((a ? q.Ga : q.Gb) == gap) { float at = a ? q.Xa : q.Xb; items.Add((q, a, false, (a ? q.Ua : q.Ub) ? 0 : 2, q.Left ? 0 : at, q.Left ? at : W, q.Left ? 1000 + at : 2000 + W - at)); }
                }
                for (int band = 0; band < 3; band++)
                {
                    var done = new List<(float lo, float hi, int k)>(); int top = 0;
                    foreach (var q in items.Where(q => q.band == band).OrderBy(q => q.key)) { int k = done.Where(z => q.lo - 0.1f < z.hi && z.lo < q.hi + 0.1f).Select(z => z.k + 1).DefaultIfEmpty(0).Max(); done.Add((q.lo, q.hi, k)); top = Math.Max(top, k + 1); lanes[(q.r, q.a)] = k; if (q.both) lanes[(q.r, false)] = k; }
                    count[gap, band] = top;
                }
                gapH[gap] = 0.42f + (gap < rails ? Top : 0.25f) + (count[gap, 0] + count[gap, 1] + count[gap, 2]) * Lane;
            }
            float y = 0.1f; for (int i = 0; i < rails; i++) { gapY[i] = y; y += gapH[i] + MH; } gapY[rails] = y; ny = y + gapH[rails]; y = ny + 0.5f; gapY[rails + 1] = y; py = y + gapH[rails + 1]; y = py + 0.5f; gapY[rails + 2] = y; body = y + gapH[rails + 2]; total = body + 1.25f;
            float EndY(string n, int gap) { if (n.StartsWith("m")) { var m = b.Mods.First(q => q.Id == BoardNet.ModOf(n)); return m.Rail == gap ? RailY(gap) + 0.3f : RailY(m.Rail) + MH - 0.3f; } if (n.StartsWith("b:")) return (n.StartsWith("b:PE") ? py : ny) + 0.25f; return body + 0.3f; }
            float LaneY(Run q, bool a) { int gap = a ? q.Ga : q.Gb, k = lanes[(q, a)]; bool u = a ? q.Ua : q.Ub, both = q.Ga == q.Gb && q.Ua != q.Ub; return both ? gapY[gap] + 0.3f + (count[gap, 0] + k) * Lane : u ? gapY[gap] + 0.3f + k * Lane : gapY[gap] + gapH[gap] - (gap < rails ? Top : 0.3f) - k * Lane; }
            foreach (var q in auto) { q.La = LaneY(q, true); q.Lb = LaneY(q, false); }
            // Бічні канали: короткі відрізки ближче до модулів, довші їх огинають.
            var ducts = new List<(bool left, int lane, float a, float b)>(); foreach (var q in auto.Where(q => q.Ga != q.Gb).OrderBy(q => Math.Abs(q.La - q.Lb))) { float lo = Math.Min(q.La, q.Lb) - 0.1f, hi = Math.Max(q.La, q.Lb) + 0.1f; int k = ducts.Where(d => d.left == q.Left && lo < d.b && d.a < hi).Select(d => d.lane + 1).DefaultIfEmpty(0).Max(); ducts.Add((q.Left, k, lo, hi)); float off = 0.4f + k * Lane; q.Duct = q.Left ? Duct - off : W - DuctR + off; }
            foreach (var q in runs)
            {
                var a = new PointF(q.Xa, EndY(q.W.A, q.Ga)); var z = new PointF(q.Xb, EndY(q.W.B, q.Gb));
                if (q.W.Via != null) q.P = Ortho(a, q.W.Via.Count / 2 is int c ? Enumerable.Range(0, c).Select(i => Out(q.W.Via[2 * i], q.W.Via[2 * i + 1])) : null, z, true);
                else q.P = Slim(q.Ga == q.Gb ? new[] { a, new PointF(a.X, q.La), new PointF(z.X, q.La), z } : new[] { a, new PointF(a.X, q.La), new PointF(q.Duct, q.La), new PointF(q.Duct, q.Lb), new PointF(z.X, q.Lb), z });
            }
            foreach (var q in runs.Where(q => q.W.Via != null)) Nudge(q);
            foreach (var m in b.Mods) foreach (var t in m.K.Terms) nodes.Add(($"m{m.Id}:{t.Id}", new PointF(ModX(m) + (float)t.X * m.K.W, t.Top ? RailY(m.Rail) + 0.3f : RailY(m.Rail) + MH - 0.3f), t.Pole));
            foreach (var n in nbus) for (int i = 0; i < n.holes; i++) nodes.Add(($"b:{n.bus}:{i}", new PointF(n.x + (i + 0.5f) * stepN, ny + 0.25f), "N")); for (int i = 0; i < peHoles; i++) nodes.Add(($"b:PE:{i}", new PointF(Duct + Cap + (i + 0.5f) * stepP, py + 0.25f), "PE"));
            foreach (var g in glands) { var e = Cores(g.key); for (int i = 0; i < e.Length; i++) nodes.Add((g.key + ":" + e[i], new PointF(g.x + (i - (e.Length - 1) / 2f) * 0.3f, body + 0.3f), e[i].StartsWith("L") ? "L" : e[i])); }
            return (ducts.Where(d => d.left).Select(d => d.lane + 1).DefaultIfEmpty(0).Max(), ducts.Where(d => !d.left).Select(d => d.lane + 1).DefaultIfEmpty(0).Max());
        }

        // MARK: ручне прокладання

        /// Висота в щиті як «номер зони + частка»: рейки й шини можуть роз'їхатись, а провід лишиться у своїй зоні.
        List<float> Edges() { var e = new List<float>(); for (int i = 0; i < B.Rails; i++) { e.Add(gapY[i]); e.Add(RailY(i)); } e.Add(gapY[B.Rails]); e.Add(ny); e.Add(gapY[B.Rails + 1]); e.Add(py); e.Add(gapY[B.Rails + 2]); e.Add(body); e.Add(total); return e; }
        double[] In(PointF p) { var e = Edges(); int i = 0; while (i < e.Count - 2 && p.Y >= e[i + 1]) i++; double t = Math.Max(0, Math.Min(0.999, (p.Y - e[i]) / (e[i + 1] - e[i]))); return new[] { Math.Round(p.X - Duct, 3), Math.Round(i + t, 4) }; }
        PointF Out(double x, double y) { var e = Edges(); int i = Math.Max(0, Math.Min(e.Count - 2, (int)y)); return new PointF(Math.Max(0.12f, Math.Min(W - 0.12f, (float)x + Duct)), e[i] + (float)(y - i) * (e[i + 1] - e[i])); }
        static bool Flat(float a, float b) => Math.Abs(a - b) < 0.02f;
        /// Прибирає зайві точки на прямій.
        static PointF[] Slim(IEnumerable<PointF> p)
        {
            var o = new List<PointF>(); foreach (var q in p) { if (o.Count > 0 && Flat(o[o.Count - 1].X, q.X) && Flat(o[o.Count - 1].Y, q.Y)) continue; if (o.Count > 1) { var a = o[o.Count - 2]; var b = o[o.Count - 1]; if (Flat(a.X, b.X) && Flat(b.X, q.X) || Flat(a.Y, b.Y) && Flat(b.Y, q.Y)) o.RemoveAt(o.Count - 1); } o.Add(q); } return o.ToArray();
        }
        /// Ламана під прямими кутами через точки; з клеми виходить і в клему заходить прямовисно.
        static PointF[] Ortho(PointF a, IEnumerable<PointF> via, PointF z, bool down)
        {
            var o = new List<PointF> { a }; bool vert = false; void To(PointF q, bool last) { var c = o[o.Count - 1]; if (!Flat(c.X, q.X) && !Flat(c.Y, q.Y)) { bool first = last ? false : !vert; if (o.Count == 1 && !last) first = true; if (o.Count == 1 && last) { float m = (c.Y + q.Y) / 2; o.Add(new PointF(c.X, m)); o.Add(new PointF(q.X, m)); } else o.Add(first ? new PointF(c.X, q.Y) : new PointF(q.X, c.Y)); } c = o[o.Count - 1]; vert = Flat(c.X, q.X); o.Add(q); }
            foreach (var q in via ?? new PointF[0]) To(q, false); To(z, down); return Slim(o);
        }
        /// Прокладений вручну не лягає точно на інший провід: зсуваємо відрізок поруч.
        void Nudge(Run r)
        {
            for (int i = 1; i < r.P.Length - 2; i++)
            {
                bool v = Flat(r.P[i].X, r.P[i + 1].X); float at = v ? r.P[i].X : r.P[i].Y, lo = v ? Math.Min(r.P[i].Y, r.P[i + 1].Y) : Math.Min(r.P[i].X, r.P[i + 1].X), hi = v ? Math.Max(r.P[i].Y, r.P[i + 1].Y) : Math.Max(r.P[i].X, r.P[i + 1].X);
                bool Free(float c) { foreach (var q in runs) if (q != r) for (int j = 1; j < q.P.Length; j++) { var a = q.P[j - 1]; var b = q.P[j]; if (Flat(a.X, b.X) != v) continue; float d = v ? a.X : a.Y, l = v ? Math.Min(a.Y, b.Y) : Math.Min(a.X, b.X), h = v ? Math.Max(a.Y, b.Y) : Math.Max(a.X, b.X); if (Math.Abs(d - c) < 0.11f && lo < h - 0.03f && l < hi - 0.03f) return false; } return true; }
                foreach (float d in new[] { 0, 0.12f, -0.12f, 0.24f, -0.24f, 0.36f, -0.36f }) if (Free(at + d)) { if (v) { r.P[i].X = r.P[i + 1].X = at + d; } else { r.P[i].Y = r.P[i + 1].Y = at + d; } break; }
            }
        }
        Run bend; int part; bool upright; readonly List<PointF> draft = new List<PointF>();
        (Run r, int i) SegAt(PointF p)
        {
            float best = 5 * U / S; (Run, int) o = (null, 0); foreach (var r in runs.Where(r => Seen(r.W)).OrderBy(r => r.W == SelWire ? 0 : 1)) for (int i = 1; i < r.P.Length; i++) { PointF a = r.P[i - 1], b = r.P[i]; float dx = Math.Max(Math.Max(Math.Min(a.X, b.X) - p.X, 0), p.X - Math.Max(a.X, b.X)), dy = Math.Max(Math.Max(Math.Min(a.Y, b.Y) - p.Y, 0), p.Y - Math.Max(a.Y, b.Y)), d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < best) { best = d; o = (r, i - 1); } }
            return o;
        }
        /// Береться за відрізок. Крайній прив'язаний до клеми, тож біля неї лишається короткий прямовисний хвіст.
        void Bend(Run r, int i)
        {
            bend = r; part = i; int n = r.P.Length; bool back = i == n - 2 && i > 0; if (i > 0 && !back) return; var p = back ? r.P.Reverse().ToList() : r.P.ToList(); var a = p[0]; var b = p[1]; float y = a.Y + Math.Sign(b.Y - a.Y) * Math.Min(0.45f, Math.Abs(b.Y - a.Y) / 2);
            var o = new List<PointF> { a, new PointF(a.X, y), new PointF(a.X, y) }; if (p.Count == 2) { float y2 = b.Y - Math.Sign(b.Y - a.Y) * Math.Min(0.45f, Math.Abs(b.Y - a.Y) / 2); o.Add(new PointF(a.X, y2)); o.Add(new PointF(a.X, y2)); } else o.Add(b); o.AddRange(p.Skip(1)); part = 2; if (back) { o.Reverse(); part = o.Count - 4; } r.P = o.ToArray();
        }

        float stepN, stepP; bool dirty; public void Stale() { dirty = true; laid = null; Invalidate(); }
        string[] Cores(string key) => key == "in" && Net.Cur.Phased == 3 ? new[] { "L1", "L2", "L3", "N", "PE" } : new[] { "L", "N", "PE" };

        // MARK: миша

        string NodeAt(PointF p) { float k = Math.Max(0.17f, 8 * U / S); return nodes.Select(n => (n.id, d: Math.Max(Math.Abs(n.p.X - p.X), Math.Abs(n.p.Y - p.Y)))).Where(n => n.d < k).OrderBy(n => n.d).FirstOrDefault().id; }
        Mod ModAt(PointF p) => B.Mods.FirstOrDefault(m => p.X >= ModX(m) && p.X < ModX(m) + m.K.W && p.Y >= RailY(m.Rail) && p.Y < RailY(m.Rail) + MH);
        bool Seen(Wire w) => w.Pole == "L" ? ShowL : w.Pole == "N" ? ShowN : ShowPe;
        Wire WireAt(PointF p) => SegAt(p).r?.W;
        RectangleF Tab(int i) { float u = U * Ink.Scale; return new RectangleF(11 * u + i * 68 * u, 36 * u, 67 * u, 26 * u); }
        RectangleF Chip(int i) { float u = U * Ink.Scale, n = Palette.Length, h = Math.Min(48 * u, (Height - 84 * u) / n); return new RectangleF(10 * u, 70 * u + i * h, 138 * u, h - 3 * u); }
        string[] Kinds => Bars ? Net?.Cur.Phased == 3 ? Shins3 : Shins : Net?.Cur.Phased == 3 ? Palette3 : Palette;
        static string Label(string k) => k == "comb1" ? "Гребінка, фаза" : k == "comb2" ? "Гребінка, фаза й нуль" : k == "comb3" ? "Гребінка, 3 фази" : ModKind.Of(k).Short;
        protected override bool Framed => Any && !Scheme && !Whole && from == null;
        protected override void Frame(RectangleF box, bool add) { if (!add) Many.Clear(); else if (SelMod != null) Many.Add(SelMod.Id); foreach (var m in B.Mods) if (box.IntersectsWith(new RectangleF(ModX(m), RailY(m.Rail), m.K.W, MH))) Many.Add(m.Id); Settle(); }
        public void Settle() { Many.RemoveWhere(i => !B.Mods.Any(m => m.Id == i)); SelMod = Many.Count == 1 ? B.Mods.First(m => m.Id == Many.First()) : null; if (Many.Count < 2) Many.Clear(); SelWire = null; SelLine = null; Invalidate(); Changed?.Invoke(); }
        protected override void Menu(PointF m, Point at) { if (!Any || Whole) return; if (!Scheme) { Lay(); var mod = ModAt(m); if (mod == null || !Many.Contains(mod.Id)) { Many.Clear(); var w = NodeAt(m) == null ? CombAt(m) ?? (mod == null ? WireAt(m) : null) : null; Choose(mod, w, null); } } WantMenu?.Invoke(at); }
        /// Забирає останній поворот, поки проводять провід; false – провід не ведуть.
        public bool StepBack() { if (from == null) return false; if (draft.Count > 0) draft.RemoveAt(draft.Count - 1); else from = null; Invalidate(); return true; }
        /// Стрілки: модуль їде до найближчого вільного місця.
        public void Nudge(int dx, int dy)
        {
            var ids = Many.Count > 1 ? Many.ToList() : SelMod != null ? new List<int> { SelMod.Id } : new List<int>(); if (ids.Count == 0 || Scheme || Whole) return; if (dy != 0) { if (Shift(ids, 0, dy) == null) { Say?.Invoke("На сусідній рейці немає місця"); return; } Put(ids, 0, dy); return; }
            for (int k = dx; Math.Abs(k) < B.Per; k += Math.Sign(dx)) if (Shift(ids, k, 0) != null) { Put(ids, k, 0); return; } Say?.Invoke("Далі місця немає");
        }
        List<(int id, int rail, int pos)> Shift(List<int> ids, int dx, int dy)
        {
            var o = B.Mods.Where(m => ids.Contains(m.Id)).Select(m => (id: m.Id, rail: m.Rail + dy, pos: m.Pos + dx, w: m.K.W)).ToList(); var rest = B.Mods.Where(m => !ids.Contains(m.Id)).ToList();
            return o.All(q => q.rail >= 0 && q.rail < B.Rails && q.pos >= 0 && q.pos + q.w <= B.Per && !rest.Any(m => m.Rail == q.rail && q.pos < m.Pos + m.K.W && m.Pos < q.pos + q.w)) ? o.Select(q => (q.id, q.rail, q.pos)).ToList() : null;
        }
        void Put(List<int> ids, int dx, int dy) { int one = SelMod?.Id ?? 0; Edit(s => { foreach (var m in s.Mods.Where(m => ids.Contains(m.Id))) { m.Pos += dx; m.Rail += dy; } }); SelMod = B.Mods.FirstOrDefault(m => m.Id == one); Changed?.Invoke(); Invalidate(); }
        /// Ставить гребінку на ряд, де її кинули.
        void DropComb(string kind, PointF p)
        {
            Invalidate(); var m = Target(kind, p); if (m == null) { Say?.Invoke(kind == "comb2" ? "Кинь цю гребінку на ПЗВ або дифавтомати, що стоять впритул" : "Кинь гребінку на автомати, що стоять впритул"); return; }
            var t = Net.Parse(Net.Text(new NetSettings { Board = B })).Board; int id = m.Id; bool Do(BoardSpec q) { var x = q.Mods.First(z => z.Id == id); return kind == "comb3" ? q.Comb3(q.Solid(x)) : q.Comb(x); }
            if (!Do(t)) { Say?.Invoke(kind == "comb3" ? t.Solid(t.Mods.First(z => z.Id == id)).Count < 4 ? "Трифазній гребінці треба щонайменше 4 автомати впритул" : "Автомати живляться з різних місць: спершу від'єднай зайві проводи" : "Поруч немає модуля з тим самим живленням"); return; }
            Edit(q => Do(q)); var w = B.Wires.LastOrDefault(x => x.Comb); Choose(null, w, null); Say?.Invoke(kind == "comb3" ? "Гребінку поставлено. Підведи по проводу до перших трьох автоматів" : "Гребінку поставлено. Потягни за край, щоб змінити довжину");
        }
        Mod Target(string kind, PointF p) { var m = B.Mods.FirstOrDefault(x => p.X >= ModX(x) && p.X < ModX(x) + x.K.W && p.Y >= RailY(x.Rail) - 0.7f && p.Y < RailY(x.Rail) + MH); return m != null && (kind == "comb2" ? m.Kind == "rcd" || m.Kind == "rcbo" : m.Kind == "cb") ? m : null; }
        protected override bool Grab(PointF m)
        {
            if (Whole || !Any || Scheme) return false; Lay(); grab = m; drag = null; fresh = null; comb = null; tabbed = false; var px = Px(m.X, m.Y);
            if (PadL > 0) for (int i = 0; i < 2; i++) if (Tab(i).Contains(px)) { Bars = i == 1; tabbed = true; Invalidate(); return true; }
            if (PadL > 0) for (int i = 0; i < Kinds.Length; i++) if (Chip(i).Contains(px)) { fresh = Kinds[i]; mouse = m; return true; }
            bend = null; if (from != null) return true; comb = CombAt(m); if (comb != null) { var q = Bar(comb).Value; combLeft = m.X < q.X + q.Width / 2; return true; } if (NodeAt(m) != null) return true; if (Plus) return false; drag = ModAt(m); if (drag != null) return true; var (hit, at) = SegAt(m); if (hit != null) { bend = hit; part = -1 - at; return true; } return false;
        }
        protected override void Drag(PointF m)
        {
            mouse = m; if (bend != null) { if (part < 0) { upright = Flat(bend.P[-1 - part].X, bend.P[-part].X); Bend(bend, -1 - part); SelWire = bend.W; SelMod = null; SelLine = null; } var p = bend.P; if (upright) p[part].X = p[part + 1].X = Math.Max(0.12f, Math.Min(W - 0.12f, m.X)); else p[part].Y = p[part + 1].Y = Math.Max(gapY[0] + 0.05f, Math.Min(body - 0.1f, m.Y)); } Invalidate();
        }
        /// Край гребінки стає на модуль під мишею.
        void Stretch(Wire w, float x)
        {
            var u = B.Under(w); var all = w.Bar > 0 ? B.Solid(u[0]) : B.Row(u[0]); int id = w.Id; var at = all.OrderBy(m => Math.Abs(ModX(m) + m.K.W / 2f - x)).First(); int a = combLeft ? at.Id : u[0].Id, b = combLeft ? u.Last().Id : at.Id; Invalidate(); if (a == u[0].Id && b == u.Last().Id) return;
            var t = Net.Parse(Net.Text(new NetSettings { Board = B })).Board; if (!t.Resize(t.Wires.First(q => q.Id == id), a, b)) { Say?.Invoke(w.Bar > 0 ? "Трифазна гребінка: щонайменше 4 автомати" : "Гребінка з'єднує щонайменше два модулі"); return; } Edit(q => q.Resize(q.Wires.First(z => z.Id == id), a, b)); Choose(null, B.Wires.LastOrDefault(z => z.Comb), null);
        }
        /// Зберігає шлях як точки повороту між клемами.
        void Keep(int id, IEnumerable<PointF> turns) { var v = turns.SelectMany(q => In(q)).ToList(); Edit(s => s.Wires.First(w => w.Id == id).Via = v.Count > 0 ? v : null); SelWire = B.Wires.FirstOrDefault(w => w.Id == id); Changed?.Invoke(); }
        protected override void Drop(PointF m)
        {
            if (tabbed) { tabbed = false; return; } if (comb != null) { var w0 = comb; comb = null; Stretch(w0, m.X); return; }
            if (bend != null) { var z = bend; bend = null; if (part >= 0) { var p = Slim(z.P); Keep(z.W.Id, p.Skip(1).Take(p.Length - 2)); Say?.Invoke("Провід прокладено вручну. «Авто» поверне автоматичний шлях"); } return; }
            var d = drag; var k = fresh; drag = null; fresh = null; if (d == null && k == null) { Invalidate(); return; } if (k != null && k.StartsWith("comb")) { DropComb(k, m); return; }
            if (d != null && Many.Contains(d.Id) && Many.Count > 1) { int dr = 0; for (int r = 0; r < B.Rails; r++) if (m.Y > RailY(r) - 0.6f && m.Y < RailY(r) + MH + 0.6f) dr = r - d.Rail; int dx = (int)Math.Round(m.X - grab.X); var ids = Many.ToList(); Invalidate(); if (dx == 0 && dr == 0) return; if (Shift(ids, dx, dr) == null) Say?.Invoke("Туди вибрані модулі не вміщаються"); else Put(ids, dx, dr); return; }
            int w = d != null ? d.K.W : ModKind.Of(k).W, rail = -1; for (int r = 0; r < B.Rails; r++) if (m.Y > RailY(r) - 0.6f && m.Y < RailY(r) + MH + 0.6f) rail = r;
            float left = d != null ? ModX(d) + m.X - grab.X : m.X - w / 2f; if (rail < 0 || m.X < 0 || m.X > W) { Say?.Invoke("Постав модуль на рейку"); Invalidate(); return; }
            var at = B.Free(w, rail, Math.Max(0, Math.Min(B.Per - w, (int)Math.Round(left - Duct))), d?.Id ?? 0); if (at == null && k != null && ModKind.Of(k).Bar && B.Free(2, rail, Math.Max(0, (int)Math.Round(left - Duct))) is (int, int) two) { Add(k.Substring(0, 2) + "2", two); return; } if (at == null) { Say?.Invoke("На цій рейці немає місця"); Invalidate(); return; }
            if (d != null) { if (at.Value == (d.Rail, d.Pos)) { Invalidate(); return; } int id = d.Id; Edit(s => { var x = s.Mods.First(q => q.Id == id); x.Rail = at.Value.rail; x.Pos = at.Value.pos; }); } else Add(k, at.Value);
        }
        public void Add(string kind, (int rail, int pos)? at = null)
        {
            var k = ModKind.Of(kind); at = at ?? B.Free(k.W); if (at == null && k.Bar && k.W > 2) { Add(kind.Substring(0, 2) + "2"); return; } if (at == null) { Say?.Invoke("Немає місця: додай рейку в корпусі"); return; } int id = B.NextId; Edit(s => s.Mods.Add(new Mod { Id = id, Kind = kind, A = k.A, Rail = at.Value.rail, Pos = at.Value.pos }));
            SelMod = B.Mods.FirstOrDefault(m => m.Id == id); SelWire = null; SelLine = null; Changed?.Invoke();
        }
        protected override void Pick(PointF m)
        {
            if (Whole) { var t = forest.FirstOrDefault(q => q.r.Contains(m)); if (t.n != null) OpenPanel?.Invoke(t.n.Id); return; } var chip = fresh; drag = null; fresh = null; bend = null; comb = null; if (tabbed) { tabbed = false; return; } if (!Any) return;
            if (chip != null) { if (chip.StartsWith("comb")) Say?.Invoke("Потягни гребінку на ряд автоматів"); else Add(chip); return; }
            if (Plus && !Scheme && from == null && NodeAt(m) == null && ModAt(m) is Mod pm) { if (Many.Count == 0 && SelMod != null) Many.Add(SelMod.Id); if (!Many.Remove(pm.Id)) Many.Add(pm.Id); Settle(); return; } Many.Clear(); if (Scheme) { var s = tree.FirstOrDefault(t => Math.Abs(m.X - t.x) < 0.9f && Math.Abs(m.Y - t.y) < 0.9f); Choose(s.m, null, null); return; }
            var n = from == null && CombAt(m) != null ? null : NodeAt(m); if (n != null) { if (from == null) { from = n; draft.Clear(); mouse = m; Choose(null, null, null); Say?.Invoke($"Від: {Title(n)}. Клацни другу клему або веди провід: кожне клацання – поворот. Esc скасовує"); } else Join(from, n); return; }
            if (from != null) { if (ModAt(m) != null || m.X < 0 || m.X > W || m.Y < 0 || m.Y > body) { Say?.Invoke("Веди провід повз модулі, у межах щита"); return; } var a = draft.Count > 0 ? draft[draft.Count - 1] : nodes.First(q => q.id == from).p; if (Math.Abs(a.X - m.X) < 0.12f) m.X = a.X; if (draft.Count > 0 && Math.Abs(a.Y - m.Y) < 0.12f) m.Y = a.Y; draft.Add(m); Invalidate(); return; }
            var cb = CombAt(m); if (cb != null) { Choose(null, cb, null); return; }
            var mod = ModAt(m); if (mod != null) { Choose(mod, null, null); return; } var w = WireAt(m); if (w != null) { Choose(null, w, null); return; }
            var g = glands.FirstOrDefault(q => q.l != null && Math.Abs(q.x - m.X) < 0.55f && m.Y > body); Choose(null, null, g.l?.Key);
        }
        void Choose(Mod m, Wire w, string l) { if (m == null || !Many.Contains(m.Id)) Many.Clear(); SelMod = m; SelWire = w; SelLine = l; Changed?.Invoke(); Invalidate(); }
        public bool Cancel() { draft.Clear(); if (from == null && Many.Count == 0 && SelMod == null && SelWire == null && SelLine == null) return false; from = null; Choose(null, null, null); return true; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (Whole) { if (Net != null && e.Button == MouseButtons.None) Cursor = forest.Any(q => q.n != null && q.r.Contains(At(e.Location))) ? Cursors.Hand : Cursors.Default; return; } if (!Any || Scheme || Room == null) return; var m = At(e.Location); Lay(); var n = NodeAt(m); if (from != null) { mouse = m; Invalidate(); }
            var hm = n == null ? ModAt(m) : null; var (hr, hi) = n == null && hm == null && from == null ? SegAt(m) : (null, 0); if (hr != null && e.Button == MouseButtons.None) Cursor = Flat(hr.P[hi].X, hr.P[hi + 1].X) ? Cursors.SizeWE : Cursors.SizeNS; string key = n ?? (hm != null ? "@" + hm.Id : hr != null ? "~" + hr.W.Id : null);
            if (key != over) { over = key; if (n != null) Cursor = Cursors.Hand; else if (e.Button == MouseButtons.None && hr == null) Cursor = Cursors.Default; var hl = Net.Cur.Lines.FirstOrDefault(x => x.Key == hm?.Line); if (n != null) Ink.Tip(this, Title(n)); else if (hr != null) Ink.Tip(this, Title(hr.W.A) + " → " + Title(hr.W.B)); else if (hm == null) Ink.Tip(this, null); else Ink.Tip(this, hl != null ? $"{hl.No}. {hl.Name}: {hl.Curve}, {hl.Cable}" : hm.K.Name); Invalidate(); }
        }
        public string Title(string n)
        {
            if (n.StartsWith("m")) { var m = B.Mods.First(q => q.Id == BoardNet.ModOf(n)); return $"{Net.Board.NameOf(m)}, клема {m.K.Terms.First(t => t.Id == BoardNet.TermOf(n)).Label}"; }
            if (n.StartsWith("b:")) { int i = n.LastIndexOf(':'); string b = n.Substring(2, i - 2); return $"{(b == "PE" ? "шина PE" : b == "N0" ? "загальна шина N" : "шина " + b + " після ПЗВ " + b.Substring(1))}, отвір {int.Parse(n.Substring(i + 1)) + 1}"; }
            string e = n.Substring(n.LastIndexOf(':') + 1), core = e.StartsWith("L") ? "фаза" : e == "N" ? "нуль" : "земля"; if (n.StartsWith("in:")) return "ввід, " + core; var l = Net.Cur.Lines.FirstOrDefault(q => n.StartsWith("c:" + q.Key + ":") || n.StartsWith("d:" + q.Key + ":")); return $"кабель «{l?.Name}»{(n[0] == 'd' ? " до світла" : "")}, {core}";
        }
        void Join(string a, string b)
        {
            from = null; string pa = BoardNet.PoleOf(B, a), pb = BoardNet.PoleOf(B, b); Invalidate(); if (a == b) return;
            if (pa != pb) { string N(string p) => p == "L" ? "фазу" : p == "N" ? "нуль" : "землю"; Say?.Invoke($"Так не можна: це з'єднає {N(pa)} і {N(pb)}"); return; }
            if (BoardNet.ModOf(a) != 0 && BoardNet.ModOf(a) == BoardNet.ModOf(b)) { Say?.Invoke("Це клеми одного модуля"); return; } if (B.Wires.Any(w => w.Has(a) && w.Has(b))) { Say?.Invoke("Ці клеми вже з'єднано"); return; }
            foreach (var n in new[] { a, b }) if (B.Load(n) >= B.Limit(n)) { Say?.Invoke(B.Limit(n) > 1 ? $"{Title(n)}: тут уже два проводи, більше не можна" : $"{Title(n)}: уже зайнято"); return; }
            var line = Net.Cur.Lines.FirstOrDefault(l => new[] { a, b }.Any(n => n.StartsWith("c:" + l.Key + ":") || n.StartsWith("d:" + l.Key + ":"))); bool cable = line != null || a.StartsWith("in:") || b.StartsWith("in:");
            double s = line != null ? (a[0] == 'd' || b[0] == 'd' ? line.Thin : line.Section) : BoardNet.Section(Net.Cur.Main); int id = B.NextId; var via = draft.SelectMany(q => In(q)).ToList(); draft.Clear(); Edit(x => x.Wires.Add(new Wire { Id = id, A = a, B = b, Pole = pa, S = s, Flex = !cable, Via = via.Count > 0 ? via : null })); SelWire = B.Wires.FirstOrDefault(w => w.Id == id); SelMod = null; Changed?.Invoke(); Say?.Invoke("З'єднано");
        }
        protected override RectangleF? Chosen
        {
            get
            {
                if (Whole || !Any || Scheme) return null; if (Many.Count > 1) { RectangleF? all = null; foreach (var z in B.Mods.Where(z => Many.Contains(z.Id))) { var p = Px(ModX(z), RailY(z.Rail)); var q = new RectangleF(p.X, p.Y, z.K.W * S, MH * S); all = all == null ? q : RectangleF.Union(all.Value, q); } return all; } if (SelMod != null && B.Mods.Contains(SelMod)) { var p = Px(ModX(SelMod), RailY(SelMod.Rail)); return new RectangleF(p.X, p.Y, SelMod.K.W * S, MH * S); }
                if (SelWire?.Comb == true && Bar(SelWire) is RectangleF br) { var o = Px(br.X, br.Y); return new RectangleF(o.X, o.Y, br.Width * S, br.Height * S); } var r = SelWire == null || bend != null ? null : runs.FirstOrDefault(q => q.W == SelWire); if (r == null) return null; var a = r.P[r.P.Length / 2 - 1]; var b = r.P[r.P.Length / 2]; var m = Px((a.X + b.X) / 2, (a.Y + b.Y) / 2); return new RectangleF(m.X - 10 * U, m.Y - 10 * U, 20 * U, 20 * U);
            }
        }

        // MARK: гребінка

        /// Клеми, в які заходять зубці.
        List<string> Teeth(Wire w) { if (w.Bar == 0) return B.CombOf(w).Where(x => x.Pole == w.Pole).SelectMany(x => new[] { x.A, x.B }).Distinct().ToList(); var u = B.Under(w); return B.Solid(u[0]).Where(m => m.Pos >= u[0].Pos && m.Pos <= u.Last().Pos).Select(m => $"m{m.Id}:1").ToList(); }
        /// Смуга гребінки над верхніми клемами ряду.
        RectangleF? Bar(Wire w)
        {
            var at = Teeth(w).Select(n => nodes.FirstOrDefault(q => q.id == n)).Where(q => q.id != null).ToList(); if (at.Count < 2) return null;
            float a = at.Min(q => q.p.X), b = at.Max(q => q.p.X), y = at[0].p.Y - 0.3f - (w.Pole == "N" ? 0.42f : 0.2f); return new RectangleF(a - 0.25f, y, b - a + 0.5f, 0.17f);
        }
        Wire CombAt(PointF p) { foreach (var g in B.Combs()) foreach (var w in g.GroupBy(w => w.Pole).Select(x => x.First())) if (Seen(w) && Bar(w) is RectangleF r && RectangleF.Inflate(r, 0.02f, Math.Max(0.04f, 2 * U / S)).Contains(p)) return w; return null; }
        void Combs(Graphics g)
        {
            foreach (var set in B.Combs()) foreach (var half in set.GroupBy(w => w.Pole).OrderBy(x => x.Key == "N" ? 0 : 1))
            {
                var w = half.First(); if (!Seen(w) || !(Bar(w) is RectangleF r)) continue; bool on = SelWire != null && set.Contains(SelWire), pale = Focused0 && !on && !set.Any(Hot); var c = Core(w.Pole); var o = Px(r.X, r.Y); var box = new RectangleF(o.X, o.Y, r.Width * S, r.Height * S);
                using (var cu = new SolidBrush(Color.FromArgb(pale ? 70 : 255, w.Pole == "N" ? Color.FromArgb(106, 164, 212) : Color.FromArgb(205, 133, 84)))) foreach (var n in Teeth(w)) { var p = nodes.First(q => q.id == n).p; var t = Px(p.X, r.Y); g.FillRectangle(cu, t.X - 0.06f * S, t.Y, 0.12f * S, (p.Y - r.Y) * S); }
                if (on) using (var p = Ink.Round(RectangleF.Inflate(box, 3 * U, 3 * U), 0.08f * S)) using (var b = new SolidBrush(Ink.Tape)) g.FillPath(b, p);
                using (var p = Ink.Round(box, 0.05f * S)) using (var b = new SolidBrush(Color.FromArgb(pale ? 70 : 255, c))) using (var pen = new Pen(Color.FromArgb(pale ? 40 : 150, Ink.Dark ? Color.Black : Color.White), U)) { g.FillPath(b, p); if (w.Bar > 0) for (int i = 0; i < 2; i++) using (var q = new SolidBrush(Color.FromArgb(pale ? 70 : 255, i == 0 ? Color.FromArgb(40, 44, 46) : Color.FromArgb(150, 156, 158)))) g.FillRectangle(q, box.X + 0.05f * S, box.Y + box.Height * (i + 1) / 3, box.Width - 0.1f * S, box.Height / 3); g.DrawPath(pen, p); }
                if (comb != null && Moved && set.Contains(comb)) using (var pen = new Pen(Ink.Tape, 2 * U) { DashStyle = DashStyle.Dash }) { var z = Px(combLeft ? mouse.X : r.X, r.Y); var y = Px(combLeft ? r.Right : mouse.X, r.Bottom); if (y.X > z.X) g.DrawRectangle(pen, z.X, z.Y - 3 * U, y.X - z.X, y.Y - z.Y + 6 * U); }
            }
        }

        // MARK: малювання

        static Color Core(string pole) => pole == "L" ? (Ink.Dark ? Color.FromArgb(206, 128, 78) : Color.FromArgb(140, 76, 36)) : pole == "N" ? Color.FromArgb(47, 121, 184) : Color.FromArgb(77, 154, 60);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Whole && Net != null) { DrawForest(g); Over(g); return; } if (Room == null || !Any) { Empty(g, "Постав на плані розетки, світло й щит –\nтут з'явиться зібраний щит."); return; }
            Draw(g); if (PadL > 0) Chips(g); Over(g);
        }
        void Chips(Graphics g)
        {
            float u = U * Ink.Scale; var box = new RectangleF(5 * u, 4 * u, 148 * u, Height - 12 * u); Ink.Card(g, box, 11 * u, Ink.Field, U);
            using (var b = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var h = new Font("Segoe UI Semibold", 10f * Ink.Scale)) using (var f = new Font("Segoe UI", 8.5f * Ink.Scale)) using (var v = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                g.DrawString("Тягни на рейку", h, b, 14 * u, 11 * u); using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) for (int i = 0; i < 2; i++) { bool on = Bars == (i == 1); var r = Tab(i); using (var p = Ink.Round(r, 7 * u)) using (var s = new SolidBrush(on ? Ink.Petrol : Ink.Panel)) g.FillPath(s, p); using (var s = new SolidBrush(on ? Ink.OnPetrol : Ink.Text)) g.DrawString(i == 0 ? "Модулі" : "Шини", f, s, r, c); }
                for (int i = 0; i < Kinds.Length; i++)
                {
                    var r = Chip(i); if (fresh == Kinds[i]) using (var p = Ink.Round(r, 6 * u)) using (var s = new SolidBrush(Ink.Panel)) g.FillPath(s, p); g.DrawString(Label(Kinds[i]), f, b, new RectangleF(r.X + 50 * u, r.Y, r.Width - 50 * u, r.Height), v);
                    if (Kinds[i].StartsWith("comb")) { Comb0(g, Kinds[i], new RectangleF(r.X + 6 * u, r.Y + r.Height / 2 - 9 * u, 38 * u, 18 * u)); continue; }
                    var k = ModKind.Of(Kinds[i]); float mh = r.Height - 6 * u, mw = Math.Min(40 * u, mh * k.W / MH); Face(g, new Mod { Kind = k.Id, A = k.A }, new RectangleF(r.X + 4 * u + (40 * u - mw) / 2, r.Y + 3 * u, mw, mh), false, false);
                }
            }
        }

        /// Гребінка сама по собі: шина й мідні зубці.
        static void Comb0(Graphics g, string kind, RectangleF r)
        {
            int n = 6; using (var cu = new SolidBrush(Color.FromArgb(205, 133, 84))) using (var bl = new SolidBrush(Color.FromArgb(106, 164, 212))) for (int i = 0; i < n; i++) g.FillRectangle(kind == "comb2" && i % 2 == 1 ? bl : cu, r.X + r.Width * (i + 0.3f) / n, r.Y + r.Height * 0.4f, r.Width * 0.4f / n, r.Height * 0.6f);
            var c = kind == "comb1" ? new[] { Core("L") } : kind == "comb2" ? new[] { Core("L"), Core("N") } : new[] { Core("L"), Color.FromArgb(40, 44, 46), Color.FromArgb(150, 156, 158) }; for (int i = 0; i < c.Length; i++) using (var b = new SolidBrush(c[i])) g.FillRectangle(b, r.X, r.Y + r.Height * 0.45f * i / c.Length, r.Width, r.Height * 0.45f / c.Length + 0.5f);
        }

        public void Draw(Graphics g)
        {
            if (Whole) { DrawForest(g); return; } if (!Any) return; if (Scheme) { DrawTree(g); return; } Lay(); var b = B; float s = S; RectangleF R(float x, float y, float w, float h) { var p = Px(x, y); return new RectangleF(p.X, p.Y, w * s, h * s); }
            var box = R(0, 0, W, body); if (b.Mount == "in") using (var pen = new Pen(Ink.Edge, U) { DashStyle = DashStyle.Dash }) using (var p = Ink.Round(R(-0.22f, -0.22f, W + 0.44f, body + 0.44f), 0.4f * s)) g.DrawPath(pen, p); else Ink.Card(g, box, 0.3f * s, Ink.Panel, 0.09f * s);
            bool metal = b.Mat == "metal"; using (var p = Ink.Round(box, (metal ? 0.1f : 0.3f) * s)) using (var br = new LinearGradientBrush(RectangleF.Inflate(box, 2, 2), Ink.Dark ? Color.FromArgb(50, 65, 68) : metal ? Color.FromArgb(226, 230, 229) : Color.FromArgb(248, 249, 247), Ink.Dark ? Color.FromArgb(36, 48, 51) : metal ? Color.FromArgb(198, 205, 203) : Color.FromArgb(222, 229, 225), 90f)) using (var e = new Pen(Ink.Edge, Math.Max(1, 0.05f * s))) { g.FillPath(br, p); g.DrawPath(e, p); }
            using (var rail = new SolidBrush(Color.FromArgb(170, 180, 177))) using (var groove = new Pen(Color.FromArgb(125, 137, 133), Math.Max(1, 0.03f * s))) for (int i = 0; i < b.Rails; i++) { float y = RailY(i); g.FillRectangle(rail, R(Duct - 0.2f, y + 1.3f, b.Per + 0.4f, 0.7f)); foreach (float q in new[] { 1.45f, 1.85f }) { var a = Px(Duct - 0.2f, y + q); var c = Px(Duct + b.Per + 0.2f, y + q); g.DrawLine(groove, a, c); } }
            // Куди стане модуль, який тягнуть.
            bool flock = drag != null && Moved && Many.Count > 1 && Many.Contains(drag.Id); var moved = drag != null && Moved && !flock ? drag : null; if (moved != null || flock || fresh != null && !fresh.StartsWith("comb") && Moved) using (var pen = new Pen(Ink.Petrol, U) { DashStyle = DashStyle.Dash }) for (int i = 0; i < b.Rails; i++) for (int x = 0; x < b.Per; x++) { var q = R(Duct + x + 0.04f, RailY(i), 0.92f, MH); g.DrawRectangle(pen, q.X, q.Y, q.Width, q.Height); }
            foreach (var m in b.Mods) if (m != moved) Face(g, m, R(ModX(m) + 0.02f, RailY(m.Rail), m.K.W - 0.04f, MH), m == SelMod || Many.Contains(m.Id) || SelLine != null && m.Line == SelLine, true);
            float fs = Math.Max(7.5f * U, 0.34f * s); using (var f = new Font("Segoe UI Semibold", fs, GraphicsUnit.Pixel)) using (var white = new SolidBrush(Color.White)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                void Bus(string name, float x, float y, float w, Color col) { using (var p = Ink.Round(R(x - Cap, y, w + Cap, 0.5f), 0.1f * s)) using (var br = new SolidBrush(col)) g.FillPath(br, p); var t = Px(x, y + 0.25f); g.DrawString(name, f, white, t.X - 0.4f * s, t.Y, c); }
                foreach (var n in nbus) Bus(n.bus == "N0" ? "N" : n.bus, n.x, ny, n.holes * stepN, Core("N")); Bus("PE", Duct + Cap, py, peHoles * stepP, Core("PE"));
                // Кабелі ліній заходять знизу; кольоровий номер – та сама група, що й на плані.
                foreach (var q in glands)
                {
                    int n = Cores(q.key).Length; bool pale = Focused0 && !(SelLine != null && q.l?.Key == SelLine); var a = R(q.x - n * 0.17f, body + 0.45f, n * 0.34f, 0.8f); using (var p = Ink.Round(a, 0.1f * s)) using (var br = new SolidBrush(Color.FromArgb(pale ? 90 : 255, q.l == null ? Color.FromArgb(70, 84, 81) : Ink.Of(q.l)))) g.FillPath(br, p);
                    string t = q.l == null ? "Ввід" : q.l.No + (q.key[0] == 'd' ? " св." : ""); using (var w = new SolidBrush(Ink.Dark && q.l != null ? Ink.OnPetrol : Color.White)) g.DrawString(t, f, w, a.X + a.Width / 2, a.Y + a.Height / 2, c);
                }
            }
            Combs(g); foreach (var r in runs.Where(r => Seen(r.W)).OrderBy(r => Hot(r.W)).ThenBy(r => r.W.Pole == "L" ? 1 : 0)) Cord(g, r.P.Select(q => Px(q.X, q.Y)).ToArray(), r.W.Pole, r.W == SelWire, Focused0 && !Hot(r.W), (float)Math.Sqrt(r.W.S / 4));
            Nodes(g); if (from != null && Boost <= 1) { var a = nodes.First(n => n.id == from); using (var pen = new Pen(Core(a.pole), 3 * U) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round }) { var t = Ortho(a.p, draft, mouse, false); if (t.Length > 1) g.DrawLines(pen, t.Select(q => Px(q.X, q.Y)).ToArray()); } using (var dot = new SolidBrush(Ink.Tape)) foreach (var q in draft) { var z = Px(q.X, q.Y); g.FillEllipse(dot, z.X - 4 * U, z.Y - 4 * U, 8 * U, 8 * U); } }
            if (moved != null) Face(g, moved, R(ModX(moved) + mouse.X - grab.X, RailY(moved.Rail) + mouse.Y - grab.Y, moved.K.W - 0.04f, MH), true, true); else if (flock) foreach (var q in b.Mods.Where(q => Many.Contains(q.Id))) Face(g, q, R(ModX(q) + mouse.X - grab.X, RailY(q.Rail) + mouse.Y - grab.Y, q.K.W - 0.04f, MH), true, true); else if (fresh != null && fresh.StartsWith("comb") && Moved) { var z = Px(mouse.X, mouse.Y); Comb0(g, fresh, new RectangleF(z.X - 2 * s, z.Y - 0.3f * s, 4 * s, 0.6f * s)); var t = Target(fresh, mouse); if (t != null) foreach (var q in fresh == "comb3" ? b.Solid(t) : b.Row(t)) using (var pen = new Pen(Ink.Tape, 2.5f * U)) { var y = R(ModX(q) + 0.05f, RailY(q.Rail), q.K.W - 0.1f, MH); g.DrawRectangle(pen, y.X, y.Y, y.Width, y.Height); } } else if (fresh != null && Moved) { var k = ModKind.Of(fresh); Face(g, new Mod { Kind = fresh, A = k.A }, R(mouse.X - k.W / 2f, mouse.Y - MH / 2, k.W - 0.04f, MH), true, true); }
        }
        /// Коли щось вибрано, решта проводів блідне.
        bool Focused0 => SelWire != null || SelMod != null && Many.Count == 0 || SelLine != null;
        bool Hot(Wire w) => w == SelWire || SelMod != null && (BoardNet.ModOf(w.A) == SelMod.Id || BoardNet.ModOf(w.B) == SelMod.Id) || SelLine != null && new[] { w.A, w.B }.Any(n => n.StartsWith("c:" + SelLine + ":") || n.StartsWith("d:" + SelLine + ":"));
        void Cord(Graphics g, PointF[] p, string pole, bool on, bool pale, float thick)
        {
            float w = Math.Max(1.6f * U, 0.075f * S * Math.Min(1.35f, thick)); var col = Color.FromArgb(pale ? 55 : 255, Core(pole));
            if (on) using (var pen = new Pen(Ink.Tape, w + 5 * U) { LineJoin = LineJoin.Round }) g.DrawLines(pen, p); if (!pale) using (var pen = new Pen(Color.FromArgb(230, Ink.Dark ? Color.FromArgb(38, 51, 54) : Color.FromArgb(238, 242, 239)), w + 3.2f * U) { LineJoin = LineJoin.Round }) g.DrawLines(pen, p);
            using (var pen = new Pen(col, w) { LineJoin = LineJoin.Round }) g.DrawLines(pen, p); if (pole == "PE") using (var pen = new Pen(Color.FromArgb(pale ? 55 : 255, 240, 205, 60), w * 0.5f) { LineJoin = LineJoin.Round, DashPattern = new[] { 5f, 5f } }) g.DrawLines(pen, p);
        }
        void Nodes(Graphics g)
        {
            var used = new HashSet<string>(B.Wires.SelectMany(w => new[] { w.A, w.B })); string want = from == null ? null : BoardNet.PoleOf(B, from);
            using (var metal = new SolidBrush(Color.FromArgb(196, 203, 200))) using (var slot = new Pen(Color.FromArgb(89, 99, 95), Math.Max(1, 0.04f * S)))
                foreach (var n in nodes)
                {
                    if (n.id.StartsWith("c:") || n.id.StartsWith("d:") || n.id.StartsWith("in:")) { if (used.Contains(n.id) && n.id != over && n.id != from) continue; }
                    bool mod = n.id.StartsWith("m"), full = used.Contains(n.id); var p = Px(n.p.X, n.p.Y); float k = (mod ? 0.17f : 0.12f) * S; if (n.id == over || n.id == from) using (var b = new SolidBrush(Ink.Tape)) g.FillEllipse(b, p.X - k * 1.7f, p.Y - k * 1.7f, 3.4f * k, 3.4f * k);
                    else if (want == n.pole && from != n.id && B.Load(n.id) < B.Limit(n.id)) using (var pen = new Pen(Ink.Tape, 2 * U)) g.DrawEllipse(pen, p.X - k * 1.5f, p.Y - k * 1.5f, 3 * k, 3 * k);
                    using (var b = new SolidBrush(full || !mod ? Core(n.pole) : Color.FromArgb(196, 203, 200))) g.FillEllipse(b, p.X - k, p.Y - k, 2 * k, 2 * k); float q = k * (full ? 0.62f : mod ? 1 : 0.6f); g.FillEllipse(metal, p.X - q, p.Y - q, 2 * q, 2 * q); if (mod) g.DrawLine(slot, p.X - q * 0.5f, p.Y - q * 0.5f, p.X + q * 0.5f, p.Y + q * 0.5f);
                    // Порожня клема помітна: червоний обідок.
                    if (mod && !full && Boost <= 1 && B.Mods.FirstOrDefault(m => m.Id == BoardNet.ModOf(n.id))?.K.Spread != true) using (var pen = new Pen(Color.FromArgb(200, 70, 40), Math.Max(1.2f, 0.045f * S))) g.DrawEllipse(pen, p.X - k, p.Y - k, 2 * k, 2 * k);
                }
        }

        void Face(Graphics g, Mod m, RectangleF r, bool on, bool full)
        {
            float s = r.Height / MH; var l = Net.Cur.Lines.FirstOrDefault(x => x.Key == m.Line); var k = m.K; var col = l != null ? Ink.Of(l) : k.Rcd ? Ink.Petrol : Color.FromArgb(70, 84, 81); RectangleF P(float x, float y, float w, float h) => new RectangleF(r.X + x, r.Y + y * s, w, h * s);
            using (var sh = new SolidBrush(Color.FromArgb(45, 0, 0, 0))) using (var p = Ink.Round(new RectangleF(r.X + 0.05f * s, r.Y + 0.08f * s, r.Width, r.Height), 0.08f * s)) g.FillPath(sh, p);
            using (var p = Ink.Round(r, 0.08f * s)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb(253, 253, 251), Color.FromArgb(219, 225, 222), 90f)) using (var e = new Pen(on ? Ink.Tape : Color.FromArgb(127, 138, 135), on ? Math.Max(2.5f * U, 0.1f * s) : Math.Max(0.8f, 0.03f * s))) { g.FillPath(b, p); g.DrawPath(e, p); }
            if (k.W == 1) using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f)); else using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f));
            if (k.Spread)
            {
                // Шина: смуга кольору свого проводу між двома рядами отворів.
                var tone = Core(k.Terms[0].Pole); using (var d = new SolidBrush(tone)) using (var p = Ink.Round(P(0.12f * s, 1.25f, r.Width - 0.24f * s, 0.8f), 0.08f * s)) g.FillPath(d, p); if (!full) return;
                using (var f = new Font("Segoe UI Semibold", 0.32f * s, GraphicsUnit.Pixel)) using (var tf = new Font("Segoe UI Semibold", 0.24f * s, GraphicsUnit.Pixel)) using (var w = new SolidBrush(Color.White)) using (var t = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) { g.DrawString(k.Bar ? k.Terms[0].Pole : "L", f, w, P(0, 1.25f, r.Width, 0.8f), c); foreach (var q in k.Terms) g.DrawString(q.Label, tf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (q.Top ? 0.5f : MH - 0.84f) * s, 2.4f * s, 0.34f * s), c); } return;
            }
            bool lever = k.Breaks || k.Rcd; float lw = (k.W > 1 ? 0.8f : 0.46f) * s, lx = (r.Width - lw) / 2;
            if (lever) { using (var d = new SolidBrush(Color.FromArgb(65, 76, 73))) using (var p = Ink.Round(P(lx, 1.45f, lw, 0.6f), 0.06f * s)) g.FillPath(d, p); using (var d = new SolidBrush(col)) using (var p = Ink.Round(P(lx + lw * 0.09f, 1.5f, lw * 0.82f, 0.25f), 0.04f * s)) g.FillPath(d, p); }
            else if (m.Kind.StartsWith("volt") || m.Kind == "meter")
            {
                using (var d = new SolidBrush(Color.FromArgb(27, 43, 38))) using (var p = Ink.Round(P(r.Width * 0.14f, 1.42f, r.Width * (m.Kind == "meter" ? 0.72f : 0.56f), 0.66f), 0.06f * s)) g.FillPath(d, p);
                if (m.Kind != "meter") using (var d = new SolidBrush(Color.FromArgb(150, 162, 158))) foreach (float y in new[] { 1.46f, 1.8f }) using (var p = Ink.Round(P(r.Width * 0.77f, y, 0.3f * s, 0.24f), 0.05f * s)) g.FillPath(d, p);
                using (var d = new SolidBrush(m.Kind == "meter" ? Color.FromArgb(214, 62, 48) : Color.FromArgb(80, 200, 130))) { var q = P(r.Width * (m.Kind == "meter" ? 0.91f : 0.2f), m.Kind == "meter" ? 1.68f : 1.14f, 0.13f * s, 0.13f); g.FillEllipse(d, q); }
            }
            else if (m.Kind == "sock")
            {
                // Розетка з боковим заземленням: заглиблення, два отвори, скоби згори й знизу.
                float cx = r.Width / 2, cy = 1.68f, R = 0.78f; RectangleF C(float q) => P(cx - q * s, cy - q, 2 * q * s, 2 * q);
                using (var d = new SolidBrush(Color.FromArgb(236, 239, 237))) using (var e = new Pen(Color.FromArgb(120, 131, 128), Math.Max(1, 0.04f * s))) { g.FillEllipse(d, C(R)); g.DrawEllipse(e, C(R)); }
                using (var d = new LinearGradientBrush(C(R), Color.FromArgb(188, 197, 193), Color.FromArgb(222, 228, 225), 90f)) g.FillEllipse(d, C(R - 0.11f)); using (var d = new SolidBrush(Color.FromArgb(208, 215, 212))) g.FillEllipse(d, C(R - 0.2f));
                using (var d = new SolidBrush(Color.FromArgb(32, 40, 39))) foreach (float dx in new[] { -0.25f, 0.25f }) g.FillEllipse(d, P(cx + (dx - 0.095f) * s, cy - 0.095f, 0.19f * s, 0.19f));
                using (var d = new SolidBrush(Color.FromArgb(178, 142, 74))) using (var e = new Pen(Color.FromArgb(110, 86, 42), Math.Max(0.7f, 0.02f * s))) foreach (float y in new[] { cy - R + 0.03f, cy + R - 0.25f }) { var q = P(cx - 0.11f * s, y, 0.22f * s, 0.22f); g.FillRectangle(d, q); g.DrawRectangle(e, q.X, q.Y, q.Width, q.Height); }
            }
            else if (m.Kind.StartsWith("spd"))
            {
                // Змінні картриджі з віконцем стану.
                int n = k.W; for (int i = 0; i < n; i++) { var q = P(r.Width * (i + 0.5f) / n - 0.34f * s, 1.44f, 0.68f * s, 0.64f); using (var p = Ink.Round(q, 0.07f * s)) using (var d = new SolidBrush(Color.FromArgb(196, 74, 52))) g.FillPath(d, p); using (var d = new SolidBrush(Color.FromArgb(70, 190, 118))) g.FillRectangle(d, q.X + q.Width * 0.3f, q.Y + q.Height * 0.55f, q.Width * 0.4f, q.Height * 0.22f); }
            }
            else
            {
                using (var d = new SolidBrush(Color.FromArgb(65, 76, 73))) using (var p = Ink.Round(P(r.Width / 2 - 0.42f * s, 1.45f, 0.84f * s, 0.6f), 0.06f * s)) g.FillPath(d, p);
                using (var d = new SolidBrush(Color.FromArgb(240, 176, 52))) using (var p = Ink.Round(P(r.Width / 2 - 0.14f * s, 1.52f, 0.28f * s, 0.46f), 0.04f * s)) g.FillPath(d, p);
            }
            // У ПЗВ і дифавтомата є кнопка «Тест».
            if (k.Rcd) using (var d = new SolidBrush(Color.FromArgb(240, 196, 60))) using (var e = new Pen(Color.FromArgb(120, 104, 50), Math.Max(0.7f, 0.02f * s))) using (var p = Ink.Round(P(r.Width - 0.36f * s, 1.62f, 0.24f * s, 0.28f), 0.05f * s)) { g.FillPath(d, p); g.DrawPath(e, p); }
            if (!full) return; using (var big = new Font("Segoe UI Semibold", 0.34f * s, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 0.24f * s, GraphicsUnit.Pixel)) using (var tf = new Font("Segoe UI Semibold", 0.25f * s, GraphicsUnit.Pixel)) using (var t = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                string a = m.Kind.StartsWith("spd") ? "УЗІП" : k.Breaks ? (l?.Lit == true ? "B" : "C") + m.A : m.A + " А"; if (k.Rcd) a += k.W > 1 ? ", 30 мА" : ""; if (m.Kind == "sock") { g.DrawString($"Розетка {m.A} А", tf, t, P(0, 0.42f, r.Width, 0.4f), c); foreach (var q in k.Terms) g.DrawString(q.Label, tf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (MH - 0.84f) * s, 2.4f * s, 0.34f * s), c); return; }
                g.DrawString(a, k.Rcd ? tf : big, t, P(-3, 1.0f, r.Width + 6, 0.42f), c);
                if (m.Kind.StartsWith("volt")) using (var d = new SolidBrush(Color.FromArgb(127, 224, 165))) g.DrawString("230 В", tf, d, P(r.Width * 0.14f, 1.42f, r.Width * 0.56f, 0.66f), c); if (m.Kind == "meter") using (var d = new SolidBrush(Color.FromArgb(170, 226, 190))) g.DrawString("000000 кВт·год", tf, d, P(r.Width * 0.14f, 1.42f, r.Width * 0.72f, 0.66f), c);
                string name = l != null ? k.W == 1 ? "№ " + l.No : l.No + ". " + l.Name : m.Kind == "cb" || m.Kind == "rcbo" ? "Резерв" : m.Kind == "rcd" ? "ПЗВ " + (B.Mods.Where(x => x.Kind == "rcd").OrderBy(x => x.Id).ToList().IndexOf(m) + 1) : k.Short; g.DrawString(name + (Net.Cur.Phased == 3 && l != null ? $" L{l.Ph + 1}" : ""), f, t, P(1, 2.08f, r.Width - 2, 0.55f), c);
                // Позначення клем – одразу біля гвинта.
                foreach (var q in k.Terms) g.DrawString(q.Label, tf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (q.Top ? 0.5f : MH - 0.84f) * s, 2.4f * s, 0.34f * s), c);
            }
        }

        // MARK: однолінійна схема

        readonly List<(Mod m, string parent, float x, float y)> tree = new List<(Mod, string, float, float)>(); float treeW, treeH; object treed;
        void Tree()
        {
            if (treed == (object)Net && !dirty) return; treed = Net; dirty = false; tree.Clear(); var b = B; var ids = new HashSet<int>(); float next = 1; int deep = 0;
            // Хто від кого живиться: від вводу через фазні проводи.
            var near = new Dictionary<string, List<string>>(); void E(string p, string q) { if (!near.TryGetValue(p, out var l)) near[p] = l = new List<string>(); l.Add(q); } foreach (var w in b.Wires.Where(w => w.Pole == "L")) { E(w.A, w.B); E(w.B, w.A); }
            List<Mod> Kids(IEnumerable<string> outs)
            {
                var o = new List<Mod>(); var seen = new HashSet<string>(outs); var q = new Queue<string>(seen); while (q.Count > 0) { var n = q.Dequeue(); if (!near.TryGetValue(n, out var l)) continue; foreach (var x in l) if (seen.Add(x)) { var m = b.Mods.FirstOrDefault(z => z.Id == BoardNet.ModOf(x)); if (m != null && ids.Add(m.Id)) o.Add(m); q.Enqueue(x); } } return o;
            }
            float Walk(Mod m, string parent, int d)
            {
                deep = Math.Max(deep, d); var kids = Kids(m.K.Links.Select(z => $"m{m.Id}:{z.b}").Where(n => BoardNet.PoleOf(b, n) == "L")); int at = tree.Count; tree.Add((m, parent, 0, 0)); float x; if (kids.Count == 0) { x = next; next += 2; } else { var xs = kids.Select(k => Walk(k, "m" + m.Id, d + 1)).ToList(); x = (xs.First() + xs.Last()) / 2; } tree[at] = (m, parent, x, 1.3f + d * 2.9f); return x;
            }
            foreach (var m in Kids(b.Wires.SelectMany(w => new[] { w.A, w.B }).Where(n => n.StartsWith("in:L")).Distinct())) Walk(m, "in", 0); foreach (var m in b.Mods.Where(m => !ids.Contains(m.Id)).ToList()) if (ids.Add(m.Id)) Walk(m, null, 0);
            treeW = Math.Max(8, next); treeH = 1.3f + deep * 2.9f + 2.6f;
        }
        void DrawTree(Graphics g)
        {
            Tree(); float s = S; PointF P(float x, float y) => Px(x, y); using (var pen = new Pen(Ink.Text, Math.Max(1.4f * U, 0.045f * s))) using (var f = new Font("Segoe UI Semibold", 0.27f * s, GraphicsUnit.Pixel)) using (var t = new Font("Segoe UI", 0.23f * s, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Ink.Text)) using (var c = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                foreach (var n in tree)
                {
                    var l = Net.Cur.Lines.FirstOrDefault(x => x.Key == n.m.Line); var col = l != null ? Ink.Of(l) : Ink.Text; if (n.m == SelMod) using (var q = new SolidBrush(Color.FromArgb(90, Ink.Tape))) using (var p = Ink.Round(new RectangleF(P(n.x - 0.9f, n.y - 0.7f).X, P(0, n.y - 0.7f).Y, 1.8f * s, 2.4f * s), 0.15f * s)) g.FillPath(q, p);
                    if (n.parent == "in") { g.DrawLine(pen, P(n.x, n.y - 1.2f), P(n.x, n.y - 0.5f)); g.DrawString("Ввід", f, b, P(n.x + 0.1f, n.y - 1.25f)); } else if (n.parent != null) { var p = tree.First(q => "m" + q.m.Id == n.parent); g.DrawLines(pen, new[] { P(p.x, p.y + 0.6f), P(p.x, n.y - 1.0f), P(n.x, n.y - 1.0f), P(n.x, n.y - 0.5f) }); }
                    using (var k = new Pen(col, Math.Max(1.8f * U, 0.06f * s))) using (var field = new SolidBrush(Ink.Field))
                    {
                        if (n.m.K.Breaks || n.m.K.Rcd || n.m.Kind == "cont") { g.DrawLine(k, P(n.x, n.y - 0.5f), P(n.x, n.y - 0.2f)); g.DrawLines(k, new[] { P(n.x, n.y + 0.6f), P(n.x, n.y + 0.3f), P(n.x - 0.28f, n.y - 0.15f) }); if (n.m.K.Breaks) { g.DrawLine(k, P(n.x - 0.1f, n.y - 0.28f), P(n.x + 0.1f, n.y - 0.12f)); g.DrawLine(k, P(n.x + 0.1f, n.y - 0.28f), P(n.x - 0.1f, n.y - 0.12f)); } if (n.m.K.Rcd) { var e = P(n.x - 0.24f, n.y + 0.36f); g.DrawEllipse(k, e.X, e.Y, 0.48f * s, 0.18f * s); } }
                        else { var q = P(n.x - 0.26f, n.y - 0.5f); g.FillRectangle(field, q.X, q.Y, 0.52f * s, 1.1f * s); g.DrawRectangle(k, q.X, q.Y, 0.52f * s, 1.1f * s); }
                        if (l != null) { g.DrawLine(k, P(n.x, n.y + 0.6f), P(n.x, n.y + 0.95f)); var q = P(n.x - 0.98f, n.y + 1.0f); g.DrawString($"{l.No}. {l.Name}", f, b, new RectangleF(q.X, q.Y, 1.96f * s, 0.42f * s), c); g.DrawString($"{l.Cable}\n{Net.Am(l.I)}", t, b, new RectangleF(q.X, q.Y + 0.4f * s, 1.96f * s, 1.0f * s), c); }
                    }
                    string a = n.m.Kind.StartsWith("spd") ? "УЗІП" : n.m.K.Breaks ? (l?.Lit == true ? "B" : "C") + n.m.A : n.m.A + " А"; g.DrawString(a + (n.m.K.Rcd ? "\n30 мА" : n.m.Kind.StartsWith("volt") ? "\nреле U" : ""), f, b, P(n.x + 0.32f, n.y - 0.3f));
                }
        }

        // MARK: усі щити

        readonly List<(PanelNode n, RectangleF r)> forest = new List<(PanelNode, RectangleF)>(); float wideW, wideH; object grown;
        /// Розкладка дерева: головний угорі, під ним ті, що від нього живляться.
        void Forest()
        {
            if (grown == (object)Net) return; grown = Net; forest.Clear(); const float w = 6f, h = 2.5f, gx = 0.7f, gy = 2.1f; float next = 0; int deep = 0;
            float Walk(PanelNode n) { deep = Math.Max(deep, n.Depth); var at = forest.Count; forest.Add((n, RectangleF.Empty)); float x; if (n.Kids.Count == 0) { x = next; next += w + gx; } else { var xs = n.Kids.Select(Walk).ToList(); x = (xs.First() + xs.Last()) / 2; } forest[at] = (n, new RectangleF(x, n.Depth * (h + gy), w, h)); return x; }
            Walk(Net.Root); if (Net.Rack != null && Net.Rack.M.Kind != "Щит") { forest.Add((null, new RectangleF(next, 0, w, h))); next += w + gx; } wideW = Math.Max(w, next - gx); wideH = deep * (h + gy) + h;
        }
        void DrawForest(Graphics g)
        {
            Forest(); float s = S; using (var big = new Font("Segoe UI Semibold", 0.42f * s, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 0.31f * s, GraphicsUnit.Pixel)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var pen = new Pen(Core("L"), Math.Max(1.6f * U, 0.07f * s)) { LineJoin = LineJoin.Round }) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                foreach (var (n, q) in forest)
                {
                    var o = Px(q.X, q.Y); var r = new RectangleF(o.X, o.Y, q.Width * s, q.Height * s); float x = r.X + 0.28f * s, w = r.Width - 0.5f * s;
                    if (n?.Parent != null) { var p = forest.First(z => z.n == n.Parent).r; var a = Px(p.X + p.Width / 2, p.Bottom); var b = Px(q.X + q.Width / 2, q.Y); float my = a.Y + 0.35f * s; g.DrawLines(pen, new[] { a, new PointF(a.X, my), new PointF(b.X, my), b }); g.DrawString($"{n.Feeder.Curve}, {n.Feeder.Cable}", f, t, b.X + 0.15f * s, my + 0.2f * s); g.DrawString($"{Ink.One(n.Feeder.Length)} м, втрата {Ink.One(n.Up)}%", f, soft, b.X + 0.15f * s, my + 0.62f * s); }
                    Ink.Card(g, r, 0.22f * s, Ink.Field, U); if (n != null && n == Net.Cur && Boost <= 1) using (var p = Ink.Round(r, 0.22f * s)) using (var k = new Pen(Ink.Petrol, 2 * U)) g.DrawPath(k, p); string where = n == null ? Net.Rack.R.Title : n.Dot == null ? "не поставлено на план" : n.Dot.R.Title;
                    g.DrawString(n?.Name ?? "Слабкострумова шафа", big, t, new RectangleF(x, r.Y + 0.2f * s, w, 0.6f * s), cut); g.DrawString(where, f, soft, new RectangleF(x, r.Y + 0.8f * s, w, 0.45f * s), cut); g.DrawString(n == null ? $"слабкострумових ліній: {Net.Low.Count}" : $"ввід C{n.Main}, {Net.Kw(n.Demand)}", f, t, new RectangleF(x, r.Y + 1.25f * s, w, 0.45f * s), cut); if (n != null) g.DrawString($"ліній: {n.Lines.Count(l => !l.Feeder)}, модулів: {n.Modules}" + (n.Board.Problems.Count > 0 ? $", зауважень: {n.Board.Problems.Count}" : ""), f, t, new RectangleF(x, r.Y + 1.68f * s, w, 0.45f * s), cut);
                }
        }
    }
}
