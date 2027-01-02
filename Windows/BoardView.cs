using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Щит спереду: модулі перетягуються по рейках, проводи – клацанням клеми на клему. Одиниця – ширина модуля, 17,5 мм.
    partial class BoardView : Sheet
    {
        public Net Net; public Mod SelMod; public Wire SelWire; public string SelLine; public bool Scheme, Whole, ShowL = true, ShowN = true, ShowPe = true;
        public event Action Changed; public event Action<string> Say; public event Action<int> OpenPanel; public event Action<Point> WantMenu;
        /// Кілька вибраних модулів.
        public readonly HashSet<int> Many = new HashSet<int>(); Wire comb; bool combLeft, tabbed;
        /// Правка щита: сторінка сама переводить його в ручний режим і зберігає.
        public Action<Action<BoardSpec>> Edit; string from; (Wire w, bool a)? pull; string sprout; PointF mouse;
        /// Переніс кінець проводу на клему: сторінка питає про обмін і зберігає.
        public Action<int, bool, string> Rewire; Mod drag; string fresh; PointF grab; string over;
        BoardSpec B => Net?.Board.Spec; bool Any => Net != null && (Net.Cur.Lines.Count > 0 || B.Mods.Count > 0);
        const float MH = 3.3f, Lane = 0.18f, Cap = 0.8f, Top = 0.62f; float Duct = 1.5f, DuctR = 1.5f; 

        /// Ширина списку модулів; Shut – згорнуто до вузької смужки.
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string t);
        public static float PalW = 226; public static bool Shut; bool palette => !(Boost > 1 || Scheme || Whole || Live != null || Width < 520 * U);
        protected override float PadL => !palette ? 0 : (Shut ? 30 : Math.Min(PalW, Width * 0.45f / (U * Ink.Scale))) * U * Ink.Scale;
        protected override RectangleF World { get { if (Whole && Net != null) { Forest(); return new RectangleF(-0.3f, -0.3f, wideW + 0.6f, wideH + 0.6f); } if (!Any) return new RectangleF(0, 0, 16, 8); if (Scheme) { Tree(); return new RectangleF(-0.2f, -0.2f, treeW + 0.4f, treeH + 0.4f); } Lay(); return new RectangleF(cardL - 0.35f, -0.35f, cardR - cardL + 0.7f, total + deep + 0.5f); } }

        // MARK: розкладка

        class Run { public Wire W; public int Ga, Gb; public bool Ua, Ub; public float Xa, Xb, Duct, La, Lb; public PointF[] P; public bool Left => W.Pole == "L" || W.Pole == "V+" || W.Pole == "D"; }
        object laid; (int, int, float) fit; float W, total, body; float[] gapY, gapH; readonly List<Run> runs = new List<Run>(); readonly List<(string id, PointF p, string pole)> nodes = new List<(string, PointF, string)>(); List<(string bus, float x, int holes)> nbus; int peHoles; float ny, py; List<(string key, Line l, float x, bool top)> glands; float head; string plug; readonly Dictionary<string, float> coreX = new Dictionary<string, float>(); float chip = 1.5f, stepUp = 0.3f, stepLow = 0.3f; float Core0(bool top) => top ? stepUp : stepLow;
        /// Кабелі переставлено: ключі зліва направо, ті, що згори, – з true.
        public Action<List<(string key, bool top)>> Move;
        float RowY(int k) => gapY[k] + gapH[k]; float RailY(int r) => RowY(rows.IndexOf(r)); List<int> rows = new List<int>(); int busDrag;
        /// Шину перетягнуто: яка (-1 нуль, -2 земля), скільки рейок над нею, чи вона перша серед шин у цьому місці.
        public Action<int, int, bool> Slide;
        float ModX(Mod m) => Duct + m.Pos;

        void Lay()
        {
            if (laid == (object)Net && !dirty) { if (fit != (Width, Height, PadL)) { fit = (Width, Height, PadL); Deal(); } return; } laid = Net; dirty = false; fit = (Width, Height, PadL); var b = B; Duct = DuctR = 1.5f;
            // Другий прохід – коли вже відомо, скільки проводів іде бічними каналами.
            lost.Clear(); for (int pass = 0; pass < 2; pass++) { runs.Clear(); nodes.Clear(); var (l, q) = Plan(b); if (pass == 0) { Duct = Math.Max(1.5f, 0.75f + l * Lane); DuctR = Math.Max(1.5f, 0.75f + q * Lane); } }
            // Прокладений вручну провід, якому вже немає дороги повз модулі, веде програма. Ручний шлях лишається збереженим.
            for (int i = 0; i < 3 && runs.Any(q => q.W.Via != null && !lost.Contains(q.W.Id) && Walks(q.P) > 0); i++) { foreach (var q in runs.Where(q => q.W.Via != null && Walks(q.P) > 0).ToList()) lost.Add(q.W.Id); runs.Clear(); nodes.Clear(); Plan(b); } Deal();
        }
        readonly HashSet<int> lost = new HashSet<int>(); readonly List<RectangleF> solid = new List<RectangleF>();
        bool Own(Wire w) => w.Via != null && !lost.Contains(w.Id);
        /// Чи заходить відрізок на модуль або шину. Крайній відрізок має право пройти лише від своєї клеми до найближчого краю.
        bool Into(PointF a, PointF b, bool enda, bool endb)
        {
            float x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            foreach (var r in solid) { float l = Math.Max(x0, r.Left), h = Math.Min(x1, r.Right), t = Math.Max(y0, r.Top), d = Math.Min(y1, r.Bottom); if (l > h || t > d) continue; if (x1 - x0 < 0.02f && d - t < 0.47f && (enda && r.Contains(a) || endb && r.Contains(b))) continue; return true; }
            return false;
        }
        int Walks(PointF[] p) { int n = 0; for (int i = 1; i < p.Length; i++) if (Into(p[i - 1], p[i], i == 1, i == p.Length - 1)) n++; return n; }
        /// Для перевірок: скільки проводів лежить на модулях чи шинах.
        public int Trespass() { Lay(); return runs.Count(q => Walks(q.P) > 0); }
        (int left, int right) Plan(BoardSpec b)
        {
            W = b.Per + Duct + DuctR; int rails = b.Rails, buses = Net.Board.Buses; rows = b.Rows(); int last = rows.Count, nRow = rows.IndexOf(-1), pRow = rows.IndexOf(-2); int Row(int rail) => rows.IndexOf(rail); bool Rail(int gap) => gap < last && rows[gap] >= 0;
            int Need(string bus, int min) => b.HolesOf(bus);
            // Нульові шини в ряд: спершу загальна, далі своя після кожного ПЗВ.
            var holes = Enumerable.Range(0, buses).Select(i => Need("N" + i, 6)).ToArray(); float step = Math.Min(0.62f, (b.Per - Cap * buses - 0.3f * (buses - 1)) / holes.Sum()), x = Duct + Cap; nbus = new List<(string, float, int)>(); for (int i = 0; i < buses; i++) { nbus.Add(("N" + i, x, holes[i])); x += holes[i] * step + 0.3f + Cap; }
            stepN = step; peHoles = Need("PE", 12); stepP = Math.Min(0.62f, (b.Per - Cap) / peHoles);
            var cables = new List<(string, Line)> { ("in", null) }; foreach (var l in Net.Cur.Lines) foreach (var c in BoardNet.Cables(l)) cables.Add((c, l)); foreach (var p in Net.Cur.Ports) cables.Insert(p.Low == null ? 1 : cables.Count, (p.Key, null)); foreach (var e in b.EarthKeys) cables.Add(("e:" + e, null)); glands = new List<(string, Line, float, bool)>();
            foreach (bool top in new[] { true, false }) { var own = cables.Select((c, i) => (c: c, x: b.Exits != null && b.Exits.TryGetValue(c.Item1, out var e) ? e.X : (i + 0.5) / cables.Count)).Where(c => b.OnTop(c.c.Item1) == top).OrderBy(c => c.x).ToList(); float Wide(string k) => k.StartsWith("e:") || k.StartsWith("x:") ? 1.7f : k.StartsWith("s:") ? 0.8f : Cores(k).Length > 3 ? 1.5f : 1.1f; float unit = (W - Duct - DuctR) / Math.Max(0.1f, own.Sum(c => Wide(c.c.Item1))), at = Duct; if (own.Count > 0) { if (top) stepUp = Math.Min(0.3f, unit * 0.3f); else stepLow = Math.Min(0.3f, unit * 0.3f); } foreach (var c in own) { float w = unit * Wide(c.c.Item1); glands.Add((c.c.Item1, c.c.Item2, at + w / 2, top)); chip = Math.Min(1.5f, unit * 1.7f * 0.94f); at += w; }
            }
            // Кожна жила кабелю стає так, щоб не збігтися по вертикалі з клемою, отвором чи іншою жилою.
            var busy = new List<float>(); foreach (var g in b.Wires.Where(w => !w.Comb).SelectMany(w => new[] { w.A, w.B }).GroupBy(n => n)) { float x0; if (g.Key.StartsWith("m")) { var m = b.Mods.FirstOrDefault(q => q.Id == BoardNet.ModOf(g.Key)); var t = m?.K.Terms.FirstOrDefault(q => q.Id == BoardNet.TermOf(g.Key)); if (t == null) continue; x0 = ModX(m) + (float)t.X * m.K.W; } else if (g.Key.StartsWith("b:")) { int h = int.Parse(g.Key.Substring(g.Key.LastIndexOf(':') + 1)); var q = nbus.FirstOrDefault(z => g.Key.StartsWith("b:" + z.bus + ":")); x0 = g.Key.StartsWith("b:PE") ? Duct + Cap + (h + 0.5f) * stepP : q.x + (h + 0.5f) * stepN; } else continue; int c = g.Count(); for (int i = 0; i < c; i++) busy.Add(x0 + (i - (c - 1) / 2f) * 0.17f); }
            coreX.Clear(); foreach (var q in glands) { var e = Cores(q.key); for (int k = 0; k < e.Length; k++) { float x0 = q.x + (k - (e.Length - 1) / 2f) * Core0(q.top); var own = coreX.Where(z => b.OnTop(BoardSpec.Site(z.Key)) == q.top).Select(z => z.Value).ToList(); float best = x0, cost = 1e9f; for (int d = 0; d <= 14; d++) foreach (int z in new[] { d, -d }) { float x1 = x0 + z * 0.03f, v = Math.Abs(z) * 0.1f + 10 * busy.Count(y => Math.Abs(y - x1) < 0.09f) + 40 * own.Count(y => Math.Abs(y - x1) < 0.08f) + (own.Count > 0 && k > 0 && x1 < own[own.Count - 1] ? 5 : 0); if (v < cost) { cost = v; best = x1; } } coreX[q.key + ":" + e[k]] = best; } }
            head = glands.Any(q => q.top) ? 1.25f : 0; bool High(string n) => !n.StartsWith("m") && !n.StartsWith("b:") && b.OnTop(BoardSpec.Site(n));
            // Кожен кінець: у якому проміжку, згори чи знизу проміжку він виходить, де по горизонталі.
            (int gap, bool up, float x) End(string n, string other)
            {
                if (n.StartsWith("m")) { var m = b.Mods.FirstOrDefault(q => q.Id == BoardNet.ModOf(n)); var t = m?.K.Terms.FirstOrDefault(q => q.Id == BoardNet.TermOf(n)); return t == null ? (-1, false, 0) : (t.Top ? Row(m.Rail) : Row(m.Rail) + 1, !t.Top, ModX(m) + (float)t.X * m.K.W); }
                if (n.StartsWith("b:")) { int mine = n.StartsWith("b:PE") ? pRow : nRow; var om = other != null && other.StartsWith("m") ? b.Mods.FirstOrDefault(q => q.Id == BoardNet.ModOf(other)) : null; bool low = om != null ? Row(om.Rail) > mine : other == null || !High(other); int h = int.Parse(n.Substring(n.LastIndexOf(':') + 1)); if (n.StartsWith("b:PE")) return (low ? pRow + 1 : pRow, low, Duct + Cap + (h + 0.5f) * stepP); var bus = nbus.FirstOrDefault(q => n.StartsWith("b:" + q.bus + ":")); return bus.bus == null ? (-1, false, 0) : (low ? nRow + 1 : nRow, low, bus.x + (h + 0.5f) * stepN); }
                int k = n.LastIndexOf(':'); var g = glands.FirstOrDefault(q => q.key == n.Substring(0, k)); if (g.key == null) return (-1, false, 0); var e = Cores(g.key); int i = Array.IndexOf(e, n.Substring(k + 1)); return (g.top ? 0 : last, g.top, coreX[n]);
            }
            foreach (var w in b.Wires.Where(w => !w.Comb)) { var p = End(w.A, w.B); var q = End(w.B, w.A); if (p.gap < 0 || q.gap < 0) continue; runs.Add(new Run { W = w, Ga = p.gap, Ua = p.up, Xa = p.x, Gb = q.gap, Ub = q.up, Xb = q.x }); }
            // Два проводи з однієї клеми йдуть поруч, а не один по одному.
            float Goal(Run q, bool a) => q.Ga == q.Gb ? (a ? q.Xb : q.Xa) : q.Left ? -99 : 99;
            foreach (var g in runs.SelectMany(q => new[] { (n: q.W.A, r: q, a: true), (n: q.W.B, r: q, a: false) }).GroupBy(q => q.n).Where(g => g.Count() > 1)) { var o = g.OrderBy(q => Goal(q.r, q.a)).ToList(); for (int i = 0; i < o.Count; i++) { float d = (i - (o.Count - 1) / 2f) * 0.17f; if (o[i].a) o[i].r.Xa += d; else o[i].r.Xb += d; } }
            var auto = runs.Where(q => !Own(q.W)).ToList(); var bridge = auto.Where(q => q.Ga == q.Gb && q.Ua != q.Ub).ToList();
            foreach (var q in bridge) { float up = q.Ua ? q.Xa : q.Xb; foreach (var z in bridge) if (z != q && Math.Abs((z.Ua ? z.Xb : z.Xa) - up) < 0.07f) { if (z.Ua) z.Xb += 0.12f; else z.Xa += 0.12f; } }
            // Смуги в проміжку: зверху проводи верхніх клем, посередині перехідні, знизу проводи нижніх. Тому вертикалі не накладаються.
            gapY = new float[last + 1]; gapH = new float[last + 1]; var lanes = new Dictionary<(Run, bool), int>(); var count = new int[last + 1, 3];
            for (int gap = 0; gap <= last; gap++)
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
                // Ручним проводам теж потрібне місце, інакше вони тиснуться до автоматів.
                int mine = runs.Where(q => Own(q.W)).Sum(q => Enumerable.Range(0, q.W.Via.Count / 2).Select(i => (int)q.W.Via[2 * i + 1]).Where(z => z == 2 * gap).Distinct().Count());
                gapH[gap] = 0.42f + (Rail(gap) ? Top : 0.25f) + (count[gap, 0] + count[gap, 1] + count[gap, 2] + mine) * Lane;
            }
            float y = head + 0.1f; for (int i = 0; i < last; i++) { gapY[i] = y; y += gapH[i] + (rows[i] >= 0 ? MH : 0.5f); } gapY[last] = y; ny = RowY(nRow); py = RowY(pRow); body = y + gapH[last]; total = body + 1.25f;
            float EndY(string n, int gap) { if (n.StartsWith("m")) { var m = b.Mods.First(q => q.Id == BoardNet.ModOf(n)); return Row(m.Rail) == gap ? RailY(m.Rail) + 0.3f : RailY(m.Rail) + MH - 0.3f; } if (n.StartsWith("b:")) return (n.StartsWith("b:PE") ? py : ny) + 0.25f; return High(n) ? head - 0.3f : body + 0.3f; }
            float LaneY(Run q, bool a) { int gap = a ? q.Ga : q.Gb, k = lanes[(q, a)]; bool u = a ? q.Ua : q.Ub, both = q.Ga == q.Gb && q.Ua != q.Ub; return both ? gapY[gap] + 0.3f + (count[gap, 0] + k) * Lane : u ? gapY[gap] + 0.3f + k * Lane : gapY[gap] + gapH[gap] - (Rail(gap) ? Top : 0.3f) - k * Lane; }
            foreach (var q in auto) { q.La = LaneY(q, true); q.Lb = LaneY(q, false); }
            // Бічні канали: короткі відрізки ближче до модулів, довші їх огинають.
            var ducts = new List<(bool left, int lane, float a, float b)>(); foreach (var q in auto.Where(q => q.Ga != q.Gb).OrderBy(q => Math.Abs(q.La - q.Lb))) { float lo = Math.Min(q.La, q.Lb) - 0.1f, hi = Math.Max(q.La, q.Lb) + 0.1f; int k = ducts.Where(d => d.left == q.Left && lo < d.b && d.a < hi).Select(d => d.lane + 1).DefaultIfEmpty(0).Max(); ducts.Add((q.Left, k, lo, hi)); float off = 0.4f + k * Lane; q.Duct = q.Left ? Duct - off : W - DuctR + off; }
            foreach (var q in runs)
            {
                var a = new PointF(q.Xa, EndY(q.W.A, q.Ga)); var z = new PointF(q.Xb, EndY(q.W.B, q.Gb));
                if (Own(q.W)) q.P = Ortho(a, q.W.Via.Count / 2 is int c ? Enumerable.Range(0, c).Select(i => Out(q.W.Via[2 * i], q.W.Via[2 * i + 1])) : null, z, true);
                else q.P = Slim(q.Ga == q.Gb ? new[] { a, new PointF(a.X, q.La), new PointF(z.X, q.La), z } : new[] { a, new PointF(a.X, q.La), new PointF(q.Duct, q.La), new PointF(q.Duct, q.Lb), new PointF(z.X, q.Lb), z });
            }
            solid.Clear(); foreach (var m in b.Mods) solid.Add(new RectangleF(ModX(m) - 0.05f, RailY(m.Rail) - 0.07f, m.K.W + 0.1f, MH + 0.14f)); foreach (var n in nbus) solid.Add(new RectangleF(n.x - Cap - 0.05f, ny - 0.07f, Cap + n.holes * stepN + 0.1f, 0.64f)); solid.Add(new RectangleF(Duct - 0.05f, py - 0.07f, Cap + peHoles * stepP + 0.1f, 0.64f));
            foreach (var q in runs.Where(q => Own(q.W))) Nudge(q);
            foreach (var m in b.Mods) foreach (var t in m.K.Terms) nodes.Add(($"m{m.Id}:{t.Id}", new PointF(ModX(m) + (float)t.X * m.K.W, t.Top ? RailY(m.Rail) + 0.3f : RailY(m.Rail) + MH - 0.3f), t.Pole));
            foreach (var n in nbus) for (int i = 0; i < n.holes; i++) nodes.Add(($"b:{n.bus}:{i}", new PointF(n.x + (i + 0.5f) * stepN, ny + 0.25f), "N")); for (int i = 0; i < peHoles; i++) nodes.Add(($"b:PE:{i}", new PointF(Duct + Cap + (i + 0.5f) * stepP, py + 0.25f), "PE"));
            foreach (var g in glands) { var e = Cores(g.key); for (int i = 0; i < e.Length; i++) nodes.Add((g.key + ":" + e[i], new PointF(coreX[g.key + ":" + e[i]], g.top ? head - 0.3f : body + 0.3f), e[i].StartsWith("L") ? "L" : e[i])); }
            return (ducts.Where(d => d.left).Select(d => d.lane + 1).DefaultIfEmpty(0).Max(), ducts.Where(d => !d.left).Select(d => d.lane + 1).DefaultIfEmpty(0).Max());
        }

        // MARK: ручне прокладання

        /// Висота в щиті як «номер зони + частка»: рейки й шини можуть роз'їхатись, а провід лишиться у своїй зоні.
        List<float> Edges() { var e = new List<float>(); for (int i = 0; i < rows.Count; i++) { e.Add(gapY[i]); e.Add(RowY(i)); } e.Add(gapY[rows.Count]); e.Add(body); e.Add(total); return e; }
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
        /// Ручний провід не лягає ні на інший провід, ні на модуль чи шину: відрізок зсувається на найближче вільне місце.
        void Nudge(Run r)
        {
            int Near(PointF[] p) { int n = 0; for (int i = 1; i < p.Length; i++) { bool v = Flat(p[i - 1].X, p[i].X); float c = v ? p[i].X : p[i].Y, lo = v ? Math.Min(p[i - 1].Y, p[i].Y) : Math.Min(p[i - 1].X, p[i].X), hi = v ? Math.Max(p[i - 1].Y, p[i].Y) : Math.Max(p[i - 1].X, p[i].X); foreach (var q in runs) if (q != r) for (int j = 1; j < q.P.Length; j++) { var a = q.P[j - 1]; var b = q.P[j]; if (Flat(a.X, b.X) != v) continue; float d = v ? a.X : a.Y; if (Math.Abs(d - c) >= 0.11f) continue; float l = v ? Math.Min(a.Y, b.Y) : Math.Min(a.X, b.X), h = v ? Math.Max(a.Y, b.Y) : Math.Max(a.X, b.X); if (lo < h - 0.03f && l < hi - 0.03f) n++; } } return n; }
            for (int pass = 0; pass < 3; pass++)
            {
                bool any = false;
                for (int i = 1; i < r.P.Length - 2; i++)
                {
                    bool v = Flat(r.P[i].X, r.P[i + 1].X); float at = v ? r.P[i].X : r.P[i].Y, best = Walks(r.P) * 100 + Near(r.P) * 10, pick = at; if (best == 0) return;
                    for (int k = 1; k <= 70 && k * 0.09f < best; k++) foreach (int z in new[] { k, -k })
                        {
                            float c = at + z * 0.09f; if (k * 0.09f >= best || c < (v ? 0.12f : gapY[0] + 0.05f) || c > (v ? W - 0.12f : body - 0.1f)) continue; Set(r.P, i, v, c); float cost = Walks(r.P) * 100 + Near(r.P) * 10 + k * 0.09f; if (cost < best) { best = cost; pick = c; }
                        }
                    Set(r.P, i, v, pick); any |= pick != at;
                }
                if (!any) return;
            }
        }
        static void Set(PointF[] p, int i, bool v, float c) { if (v) p[i].X = p[i + 1].X = c; else p[i].Y = p[i + 1].Y = c; }
        /// Найближче до миші місце, де відрізок не лежить на модулі чи шині.
        float Clear(PointF[] p, int i, bool v, float c)
        {
            var q = (PointF[])p.Clone(); Set(q, i, v, c); if (!Into(q[i], q[i + 1], false, false)) return c;
            for (int k = 1; k < 80; k++) foreach (int z in new[] { k, -k }) { float d = c + z * 0.06f; if (d < 0.12f || d > (v ? W : body) - 0.12f) continue; Set(q, i, v, d); if (!Into(q[i], q[i + 1], false, false)) return d; } return c;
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
        string[] Cores(string key) => Net.Cur.Ports.FirstOrDefault(p => p.Key == key)?.Cores ?? (key.StartsWith("e:") ? new[] { "PE" } : key == "in" && Net.Cur.Phased == 3 ? new[] { "L1", "L2", "L3", "N", "PE" } : new[] { "L", "N", "PE" });

        // MARK: миша

        int BusAt(PointF p) => nbus == null || solid.Count == 0 ? 0 : p.X > Duct - 0.1f && p.X < W - DuctR + 0.1f ? p.Y > ny - 0.03f && p.Y < ny + 0.53f && nbus.Any(n => p.X > n.x - Cap && p.X < n.x + n.holes * stepN) ? -1 : p.Y > py - 0.03f && p.Y < py + 0.53f && p.X < Duct + Cap + peHoles * stepP ? -2 : 0 : 0;
        /// Куди стане шина: рейок над нею, чи вона перша серед двох шин, і висота для підказки.
        (int at, bool first, float y) BusTo(float y)
        {
            int k = 0; while (k < rows.Count && y > RowY(k) + (rows[k] >= 0 ? MH : 0.5f) / 2) k++; var up = rows.Take(k).ToList(); return (up.Count(q => q >= 0), !up.Contains(busDrag == -1 ? -2 : -1), k < rows.Count ? RowY(k) - 0.35f : gapY[k] + 0.3f);
        }
        (string key, Line l, float x, bool top) GlandAt(PointF p) => glands.FirstOrDefault(q => { var a = Tag(q); return RectangleF.Inflate(a, 0.05f, 0.05f).Contains(p); });
        RectangleF Tag((string key, Line l, float x, bool top) q) { float w = q.key.StartsWith("e:") ? chip : (Cores(q.key).Length * Core0(q.top) + 0.12f); return new RectangleF(q.x - w / 2, q.top ? head - 1.25f : body + 0.45f, w, 0.8f); }
        string NodeAt(PointF p) { float k = Math.Max(0.17f, Math.Min(0.38f, 8 * U / S)); return nodes.Select(n => (n.id, d: Math.Max(Math.Abs(n.p.X - p.X), Math.Abs(n.p.Y - p.Y)))).Where(n => n.d < k).OrderBy(n => n.d).FirstOrDefault().id; }
        Mod ModAt(PointF p) => B.Mods.FirstOrDefault(m => p.X >= ModX(m) && p.X < ModX(m) + m.K.W && p.Y >= RailY(m.Rail) && p.Y < RailY(m.Rail) + MH);
        bool Seen(Wire w) => w.Pole == "L" ? ShowL : w.Pole == "N" ? ShowN : w.Pole == "PE" ? ShowPe : true;
        Wire WireAt(PointF p) => SegAt(p).r?.W;
        // MARK: список модулів

        /// Відкриті розділи каталогу; пошук показує все, що знайшлося.
        public static readonly HashSet<string> Shelf = new HashSet<string> { "safe" }; public event Action Sized; float palScroll, palTall; bool sizing; Entry find; string hotChip;
        readonly Dictionary<string, float> talls = new Dictionary<string, float>();
        /// Висота напису, коли він переноситься на кілька рядків.
        float Tall(string t, float pt, bool bold, float w) { string key = $"{t}|{pt}|{w:0}|{Ink.Scale}|{DeviceDpi}"; if (talls.TryGetValue(key, out var h)) return h; using (var f = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", pt * Ink.Scale)) using (var b = new Bitmap(1, 1)) { b.SetResolution(DeviceDpi, DeviceDpi); using (var g = Graphics.FromImage(b)) h = g.MeasureString(t, f, (int)Math.Max(20, w)).Height; } return talls[key] = h; }
        List<(string shelf, string kind, RectangleF r)> Rows()
        {
            float u = U * Ink.Scale, w = PadL - 20 * u, y = 82 * u - palScroll; var o = new List<(string, string, RectangleF)>(); string q = find?.Box.Text.Trim() ?? ""; bool three = Net?.Cur.Phased == 3, low = Net?.Cur.Low == true;
            foreach (var s in Catalog.Shelves.OrderBy(s => low ? s.Id == "low" ? 0 : s.Id == "pow" ? 1 : 2 : s.Id == "low" ? 9 : 2))
            {
                var kinds = s.Kinds.Where(k => q != "" ? (Label(k) + " " + (k.StartsWith("comb") ? "" : ModKind.Of(k).Name + " " + ModKind.Of(k).What)).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 : three || !Catalog.ThreePhase(k)).ToList(); if (kinds.Count == 0) continue;
                float sh = Math.Max(30 * u, Tall(s.Name, 9.5f, true, w - 30 * u) + 10 * u); o.Add((s.Id, null, new RectangleF(10 * u, y, w, sh))); y += sh + 3 * u; if (q == "" && !Shelf.Contains(s.Id)) continue; foreach (var k in kinds) { float kh = Math.Max(42 * u, Tall(Label(k), 8.5f, false, w - 54 * u) + 8 * u); o.Add((null, k, new RectangleF(10 * u, y, w, kh))); y += kh + 2 * u; } y += 4 * u;
            }
            palTall = y + palScroll; return o;
        }
        RectangleF Knob { get { float u = U * Ink.Scale; return Shut ? new RectangleF(5 * u, 4 * u, 24 * u, 40 * u) : new RectangleF(PadL - 34 * u, 8 * u, 24 * u, 24 * u); } }
        static string Label(string k) => k == "comb1" ? "Гребінка, фаза" : k == "comb2" ? "Гребінка, фаза й нуль" : k == "comb3" ? "Гребінка, 3 фази" : ModKind.Of(k).Name;
        protected override void OnMouseWheel(MouseEventArgs e) { if (palette && !Shut && e.X < PadL) { Rows(); palScroll = Math.Max(0, Math.Min(Math.Max(0, palTall - Height + 20 * U), palScroll - e.Delta * 0.7f)); Invalidate(); } else base.OnMouseWheel(e); }
        /// Поле пошуку живе поверх полотна, коли список розгорнуто.
        void Finder()
        {
            bool show = palette && !Shut && Any && Boost <= 1; if (find == null) { if (!show) return; find = new Entry("", new Font("Segoe UI", 9f * Ink.Scale)); find.Box.AccessibleName = "Пошук модуля"; find.Box.HandleCreated += (s, e) => { try { SendMessage(((Control)s).Handle, 0x1501, (IntPtr)1, "Пошук модуля"); } catch (EntryPointNotFoundException) { } catch (DllNotFoundException) { } }; find.Box.TextChanged += (s, e) => { palScroll = 0; Invalidate(); }; Controls.Add(find); }
            float u = U * Ink.Scale; var b = new Rectangle((int)(12 * u), (int)(40 * u), (int)(PadL - 24 * u), find.Height); if (find.Bounds != b) find.Bounds = b; if (find.Visible != show) find.Visible = show;
        }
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
            if (Whole || !Any || Scheme || Live != null) return false; Lay(); if (from == null && CardAt(m).c != null) return false; grab = m; drag = null; fresh = null; comb = null; tabbed = false; plug = null; busDrag = 0; var px = Px(m.X, m.Y);
            sizing = false; if (palette)
            {
                if (Knob.Contains(px)) { tabbed = true; Shut = !Shut; Sized?.Invoke(); Invalidate(); return true; } if (!Shut && Math.Abs(px.X - PadL) < 6 * U) { sizing = true; return true; }
                if (px.X < PadL) { var hit0 = Rows().FirstOrDefault(q => q.r.Contains(px) && px.Y > 76 * U * Ink.Scale); tabbed = true; if (hit0.shelf != null) { if (!Shelf.Remove(hit0.shelf)) Shelf.Add(hit0.shelf); Invalidate(); } else if (hit0.kind != null) { tabbed = false; fresh = hit0.kind; mouse = m; } return true; }
            }
            bend = null; if (from != null) return true; comb = CombAt(m); if (comb != null) { var q = Bar(comb).Value; combLeft = m.X < q.X + q.Width / 2; return true; } pull = null; sprout = null; var node = NodeAt(m); if (node != null)
            {
                // Тягнемо за клему: під'єднаний провід переїжджає, з порожньої клеми виростає новий.
                var w0 = SelWire != null && !SelWire.Comb && SelWire.Has(node) ? SelWire : B.Wires.LastOrDefault(w => !w.Comb && w.Has(node) && Seen(w)); if (w0 != null) pull = (w0, w0.A == node); else sprout = node; mouse = m; return true;
            } if (Plus) return false; drag = ModAt(m); if (drag != null) return true; busDrag = BusAt(m); if (busDrag != 0) { mouse = m; return true; } plug = GlandAt(m).key; if (plug != null) { mouse = m; return true; } var (hit, at) = SegAt(m); if (hit != null) { bend = hit; part = -1 - at; return true; } return false;
        }
        protected override void Drag(PointF m)
        {
            mouse = m; if (sizing) { PalW = Math.Max(150, Math.Min(360, PointToClient(MousePosition).X / (U * Ink.Scale))); Invalidate(); return; } if (bend != null) { if (part < 0) { upright = Flat(bend.P[-1 - part].X, bend.P[-part].X); Bend(bend, -1 - part); SelWire = bend.W; SelMod = null; SelLine = null; } var p = bend.P; Set(p, part, upright, Clear(p, part, upright, upright ? Math.Max(0.12f, Math.Min(W - 0.12f, m.X)) : Math.Max(gapY[0] + 0.05f, Math.Min(body - 0.1f, m.Y)))); } Invalidate();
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
            if (sizing) { sizing = false; Sized?.Invoke(); return; } if (tabbed) { tabbed = false; return; } if (comb != null) { var w0 = comb; comb = null; Stretch(w0, m.X); return; }
            if (busDrag != 0) { var to = BusTo(m.Y); int which = busDrag; busDrag = 0; Invalidate(); var t = Net.Parse(Net.Text(new NetSettings { Board = B })).Board; var was = t.Rows(); t.PutBus(which, to.at, to.first); if (!t.Rows().SequenceEqual(was)) { Slide?.Invoke(which, to.at, to.first); Say?.Invoke(which == -1 ? "Нульові шини переставлено" : "Шину заземлення переставлено"); } return; }
            if (plug != null)
            {
                var key = plug; plug = null; Invalidate(); var all = glands.Where(q => q.key != key).ToList(); bool top = m.Y < (head + body) / 2; var o = all.Select(q => (q.key, q.top, q.x)).ToList(); o.Add((key, top, m.X)); var now = o.OrderBy(q => q.x).Select(q => (q.key, q.top)).ToList();
                if (now.Where(q => q.top).Select(q => q.key).SequenceEqual(glands.Where(q => q.top).Select(q => q.key)) && now.Where(q => !q.top).Select(q => q.key).SequenceEqual(glands.Where(q => !q.top).Select(q => q.key))) return; Move?.Invoke(now); Say?.Invoke(top ? "Кабель заходить зверху" : "Кабель заходить знизу"); return;
            }
            if (pull != null) { var (w1, a1) = pull.Value; pull = null; var to = NodeAt(m); Invalidate(); if (to == null) Say?.Invoke("Тягни кінець проводу на іншу клему"); else if (to != (a1 ? w1.A : w1.B)) Rewire?.Invoke(w1.Id, a1, to); return; }
            if (sprout != null) { var s0 = sprout; sprout = null; var to = NodeAt(m); Invalidate(); if (to != null && to != s0) { draft.Clear(); Join(s0, to); } else Say?.Invoke("Тягни провід на іншу клему"); return; }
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
            if (Whole) { var t = forest.FirstOrDefault(q => q.r.Contains(m)); if (t.n != null) OpenPanel?.Invoke(t.n.Id); return; } pull = null; sprout = null; plug = null; int bus0 = busDrag; busDrag = 0; var chip = fresh; drag = null; fresh = null; bend = null; comb = null; sizing = false; if (tabbed) { tabbed = false; return; } if (!Any) return; if (!Scheme && from == null && Tap(m)) return; if (Live != null) { var lm = ModAt(m); if (lm != null) { Live.Toggle(Net.Cur, lm); SelMod = lm; SelLine = lm.Line != "" ? lm.Line : null; } else { SelMod = null; SelLine = GlandAt(m).l?.Key; } Changed?.Invoke(); Invalidate(); return; }
            if (chip != null) { if (chip.StartsWith("comb")) Say?.Invoke("Потягни гребінку на ряд автоматів"); else Add(chip); return; }
            if (Plus && !Scheme && from == null && NodeAt(m) == null && ModAt(m) is Mod pm) { if (Many.Count == 0 && SelMod != null) Many.Add(SelMod.Id); if (!Many.Remove(pm.Id)) Many.Add(pm.Id); Settle(); return; } Many.Clear(); if (Scheme) { var s = tree.FirstOrDefault(t => Math.Abs(m.X - t.x) < 0.9f && Math.Abs(m.Y - t.y) < 0.9f); Choose(s.m, null, null); return; }
            var n = from == null && CombAt(m) != null ? null : NodeAt(m); if (n != null) { if (from == null) { from = n; draft.Clear(); mouse = m; Choose(null, null, null); Say?.Invoke($"Від: {Title(n)}. Клацни другу клему або веди провід: кожне клацання – поворот. Esc скасовує"); } else Join(from, n); return; }
            if (from != null) { if (solid.Any(z => z.Contains(m)) || m.X < 0 || m.X > W || m.Y < head || m.Y > body) { Say?.Invoke("Веди провід повз модулі й шини, у межах щита"); return; } var a = draft.Count > 0 ? draft[draft.Count - 1] : nodes.First(q => q.id == from).p; if (Math.Abs(a.X - m.X) < 0.12f) m.X = a.X; if (draft.Count > 0 && Math.Abs(a.Y - m.Y) < 0.12f) m.Y = a.Y; draft.Add(m); Invalidate(); return; }
            var cb = CombAt(m); if (cb != null) { Choose(null, cb, null); return; }
            var mod = ModAt(m); if (mod != null) { Choose(mod, null, null); return; } var w = WireAt(m); if (w != null) { Choose(null, w, null); return; }
            var g = GlandAt(m); Choose(null, null, g.l?.Key); if (bus0 != 0) Say?.Invoke("Потягни шину вгору чи вниз, щоб переставити її"); if (g.key == "in") Say?.Invoke("Ввідний кабель. Потягни його вгору чи вниз, щоб змінити місце вводу");
        }
        void Choose(Mod m, Wire w, string l) { if (m == null || !Many.Contains(m.Id)) Many.Clear(); SelMod = m; SelWire = w; SelLine = l; Changed?.Invoke(); Invalidate(); }
        public bool Cancel() { draft.Clear(); if (from == null && Many.Count == 0 && SelMod == null && SelWire == null && SelLine == null) return false; from = null; Choose(null, null, null); return true; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (palette && e.Button == MouseButtons.None && Any)
            {
                var c0 = e.X < PadL && !Shut ? Rows().FirstOrDefault(q => q.kind != null && q.r.Contains(e.Location)).kind : null; if (c0 != hotChip) { hotChip = c0; if (c0 != null) { var k0 = c0.StartsWith("comb") ? null : ModKind.Of(c0); Ink.Tip(this, k0 == null ? "Тягни на ряд автоматів" : $"{k0.Name}, {k0.W} мод." + (k0.What != "" ? "\n" + k0.What : "")); } else Ink.Tip(this, null); Invalidate(); }
                if (!Shut && Math.Abs(e.X - PadL) < 6 * U) { Cursor = Cursors.SizeWE; return; } if (e.X < PadL) { Cursor = c0 != null || Knob.Contains(e.Location) || Rows().Any(q => q.shelf != null && q.r.Contains(e.Location)) ? Cursors.Hand : Cursors.Default; over = "pal"; return; }
            }
            if (Whole) { if (Net != null && e.Button == MouseButtons.None) Cursor = forest.Any(q => q.n != null && q.r.Contains(At(e.Location))) ? Cursors.Hand : Cursors.Default; return; } if (!Any || Scheme || Room == null) return; var m = At(e.Location); Lay(); var n = NodeAt(m); if (from != null) { mouse = m; Invalidate(); } Hover(m, e.Button == MouseButtons.None); if (hotItem != null) { over = "card"; return; } if (Live != null) { var lm = ModAt(m); Cursor = lm != null ? Cursors.Hand : Cursors.Default; string lk = lm == null ? null : "!" + lm.Id; if (lk != over) { over = lk; Ink.Tip(this, lm == null ? null : Net.Board.NameOf(lm) + (lm.K.Breaks || lm.K.Rcd ? $": {Net.Am(Live.In(Net.Cur, lm))} з {lm.A} А" : "") + ". Клацни, щоб перемкнути"); } return; }
            var hm = n == null ? ModAt(m) : null; var (hr, hi) = n == null && hm == null && from == null ? SegAt(m) : (null, 0); if (hr != null && e.Button == MouseButtons.None) Cursor = Flat(hr.P[hi].X, hr.P[hi + 1].X) ? Cursors.SizeWE : Cursors.SizeNS; var gl = n == null && hm == null && hr == null ? GlandAt(m) : default; int bu = n == null && hm == null && hr == null && gl.key == null ? BusAt(m) : 0; string key = bu != 0 ? "+" + bu : gl.key != null ? "=" + gl.key : n ?? (hm != null ? "@" + hm.Id : hr != null ? "~" + hr.W.Id : null);
            if (key != over) { over = key; if (n != null) Cursor = Cursors.Hand; else if (e.Button == MouseButtons.None && hr == null) Cursor = Cursors.Default; var hl = Net.Cur.Lines.FirstOrDefault(x => x.Key == hm?.Line); if (n != null) Ink.Tip(this, Title(n)); else if (bu != 0) { Ink.Tip(this, (bu == -1 ? "Нульові шини" : "Шина заземлення") + ". Потягни вгору чи вниз, щоб переставити"); Cursor = Cursors.SizeNS; } else if (gl.key != null) { Ink.Tip(this, (gl.key.StartsWith("e:") ? BoardSpec.Earthing.First(w => "e:" + w.id == gl.key).name : gl.l == null ? "Ввідний кабель" : gl.l.No + ". " + gl.l.Name) + ". Потягни, щоб переставити"); Cursor = Cursors.SizeAll; } else if (hr != null) Ink.Tip(this, Title(hr.W.A) + " → " + Title(hr.W.B)); else if (hm == null) Ink.Tip(this, null); else Ink.Tip(this, hl != null ? $"{hl.No}. {hl.Name}: {hl.Curve}, {hl.Cable}" : hm.K.Name); Invalidate(); }
        }
        /// Кабелі щита зліва направо.
        public List<(string key, bool top)> Cables0() { if (!Any || Scheme || Whole) return new List<(string, bool)>(); Lay(); return glands.Select(q => (q.key, q.top)).ToList(); }
        /// Усі клеми щита для жили цього виду.
        public List<string> Ends(string pole) { Lay(); return nodes.Where(n => n.pole == pole).Select(n => n.id).ToList(); }
        public string Title(string n)
        {
            if (n.StartsWith("m")) { var m = B.Mods.First(q => q.Id == BoardNet.ModOf(n)); return $"{Net.Board.NameOf(m)}, клема {BoardNet.TermName(m, BoardNet.TermOf(n))}"; }
            if (n.StartsWith("b:")) return "шина " + Net.Board.Code(n);
            if (Net.Cur.Ports.FirstOrDefault(p => n.StartsWith(p.Key + ":")) is Port pt) return pt.Name + (pt.Cores.Length == 1 ? "" : n.EndsWith(":N") ? ", нуль" : n.EndsWith(":PE") ? ", земля" : ", фаза"); string e = n.Substring(n.LastIndexOf(':') + 1), core = e.StartsWith("L") ? "фаза" : e == "N" ? "нуль" : "земля"; if (n.StartsWith("e:")) return Net.Board.Code(n).ToLower(); if (n.StartsWith("in:")) return "ввід, " + core; var l = Net.Cur.Lines.FirstOrDefault(q => n.StartsWith("c:" + q.Key + ":") || n.StartsWith("d:" + q.Key + ":")); return $"кабель «{l?.Name}»{(n[0] == 'd' ? " до світла" : "")}, {core}{(l != null ? ", " + l.Full : "")}";
        }
        void Join(string a, string b)
        {
            from = null; string pa = BoardNet.PoleOf(B, a), pb = BoardNet.PoleOf(B, b); Invalidate(); if (a == b) return;
            if (pa != pb) { string N(string p) => p == "L" ? "фазу" : p == "N" ? "нуль" : p == "PE" ? "землю" : p == "V+" ? "плюс" : p == "V-" ? "мінус" : p == "D" ? "кабель мережі" : p == "C" ? "телевізійний кабель" : p == "F" ? "оптику" : "сигнальну жилу"; Say?.Invoke($"Так не можна: це з'єднає {N(pa)} і {N(pb)}"); return; }
            if (BoardNet.ModOf(a) != 0 && BoardNet.ModOf(a) == BoardNet.ModOf(b)) { Say?.Invoke("Це клеми одного модуля"); return; } if (B.Wires.Any(w => w.Has(a) && w.Has(b))) { Say?.Invoke("Ці клеми вже з'єднано"); return; }
            foreach (var n in new[] { a, b }) if (B.Load(n) >= B.Limit(n)) { Say?.Invoke(B.Limit(n) > 1 ? $"{Title(n)}: тут уже два проводи, більше не можна" : $"{Title(n)}: уже зайнято"); return; }
            var line = Net.Cur.Lines.FirstOrDefault(l => new[] { a, b }.Any(n => n.StartsWith("c:" + l.Key + ":") || n.StartsWith("d:" + l.Key + ":"))); bool cable = line != null || new[] { a, b }.Any(n => n.StartsWith("in:") || n.StartsWith("x:") || n.StartsWith("s:"));
            double s = pa == "D" || pa == "C" || pa == "F" ? 0.5 : pa == "S" ? 0.22 : pa.StartsWith("V") ? 0.75 : line != null ? (a[0] == 'd' || b[0] == 'd' ? line.Thin : line.Section) : BoardNet.Section(Net.Cur.Main); int id = B.NextId; var via = draft.SelectMany(q => In(q)).ToList(); draft.Clear(); Edit(x => x.Wires.Add(new Wire { Id = id, A = a, B = b, Pole = pa, S = s, Flex = !cable, Via = via.Count > 0 ? via : null })); SelWire = B.Wires.FirstOrDefault(w => w.Id == id); SelMod = null; Changed?.Invoke(); Say?.Invoke("З'єднано");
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

        static Color Core(string pole) => pole == "L" ? (Ink.Dark ? Color.FromArgb(206, 128, 78) : Color.FromArgb(140, 76, 36)) : pole == "N" ? Color.FromArgb(47, 121, 184) : pole == "V+" ? Color.FromArgb(200, 54, 48) : pole == "V-" ? (Ink.Dark ? Color.FromArgb(150, 160, 166) : Color.FromArgb(44, 50, 54)) : pole == "D" ? Color.FromArgb(22, 142, 140) : pole == "C" ? Color.FromArgb(120, 112, 104) : pole == "S" ? Color.FromArgb(214, 128, 32) : pole == "F" ? Color.FromArgb(222, 184, 40) : Color.FromArgb(77, 154, 60);
        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Boost <= 1 && (Live == null || Whole || Room == null || !Any)) Dots0(g); if (Whole && Net != null) { DrawForest(g); Over(g); return; } if (Room == null || !Any) { Empty(g, "Постав на плані розетки, світло й щит –\nтут з'явиться зібраний щит."); return; }
            if (Live == null) { Draw(g); Finder(); if (palette) Chips(g); Over(g); return; }
            // Живий щит: усе нерухоме лежить готовою картинкою, на кожен удар малюється лише рух струму.
            if (g.Fast) { Dots0(g); Draw(g); if (stale) Finder(); stale = false; Flowing(g); Nodes(g); Over(g); return; }
            if (layer == null || stale || layer.Size != Size || turn != Live.Turns) { turn = Live.Turns; if (layer == null || layer.Size != Size) { layer?.Dispose(); layer = new Bitmap(Math.Max(1, Width), Math.Max(1, Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb); } using (var q = Graphics.FromImage(layer)) { q.SmoothingMode = g.SmoothingMode; q.TextRenderingHint = g.TextRenderingHint; Dots0(q); Draw(q); } stale = false; Finder(); }
            g.DrawImage(layer, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel); Flowing(g); Nodes(g); Over(g);
        }
        Bitmap layer; bool stale = true, beating; int turn;
        protected override void OnInvalidated(InvalidateEventArgs e) { base.OnInvalidated(e); if (!beating) stale = true; }
        /// Рух струму проводами.
        void Flowing(Graphics g)
        {
            float s = S; using (var pen = new Pen(Color.FromArgb(235, 255, 255, 255), Math.Max(1.2f * U, 0.05f * s)) { DashPattern = new[] { 1.2f, 7f }, DashCap = DashCap.Round }) foreach (var r in runs.Where(r => Seen(r.W) && (r.W.Pole == "L" || r.W.Pole == "N") && Busy(r.W) && Alive(r.W))) { bool back = BoardNet.ModOf(r.W.A) == 0 && !r.W.A.StartsWith("in:") && !r.W.A.StartsWith("b:") && !r.W.A.StartsWith("x:"); pen.DashOffset = (back == (r.W.Pole == "L") ? 1 : -1) * beat * 0.9f % 8.2f; using (var way = Soft(r.P.Select(q => Px(q.X, q.Y)).ToArray(), 0.17f * s)) g.DrawPath(pen, way); }
        }
        void Chips(Graphics g)
        {
            float u = U * Ink.Scale; var box = new RectangleF(5 * u, 4 * u, PadL - 10 * u, Height - 12 * u); Ink.Card(g, box, 11 * u, Ink.Field, U); var knob = Knob;
            using (var pen = new Pen(Ink.Soft, 2 * U) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { float cx = knob.X + knob.Width / 2, cy = knob.Y + (Shut ? 20 * u : knob.Height / 2), d = 4 * u * (Shut ? -1 : 1); g.DrawLines(pen, new[] { new PointF(cx + d / 2, cy - 5 * u), new PointF(cx - d / 2, cy), new PointF(cx + d / 2, cy + 5 * u) }); }
            if (Shut) { using (var b = new SolidBrush(Ink.Soft)) using (var f = new Font("Segoe UI", 9f * Ink.Scale)) { var st = g.Save(); g.TranslateTransform(PadL / 2, 60 * u); g.RotateTransform(90); g.DrawString("Модулі", f, b, 0, -f.Height / 2f); g.Restore(st); } return; }
            using (var b = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var h = new Font("Segoe UI Semibold", 10f * Ink.Scale)) using (var hs = new Font("Segoe UI Semibold", 9.5f * Ink.Scale)) using (var f = new Font("Segoe UI", 8.5f * Ink.Scale)) using (var v = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                g.DrawString("Тягни на рейку", h, b, 14 * u, 11 * u); var all = Rows(); if (all.Count == 0) g.DrawString("Нічого не знайдено", f, soft, 14 * u, 88 * u); var st = g.Save(); g.SetClip(new RectangleF(box.X, 76 * u, box.Width, box.Bottom - 82 * u));
                foreach (var (shelf, kind, r) in all)
                {
                    if (r.Bottom < 70 * u || r.Y > Height) continue; if (kind == fresh && kind != null || kind != null && kind == hotChip) using (var p = Ink.Round(r, 6 * u)) using (var s = new SolidBrush(Ink.Panel)) g.FillPath(s, p);
                    if (shelf != null) { bool open = Shelf.Contains(shelf) || find?.Box.Text.Trim() != ""; using (var p = Ink.Round(r, 7 * u)) using (var s = new SolidBrush(open ? Ink.Petrol : Ink.Panel)) g.FillPath(s, p); using (var s = new SolidBrush(open ? Ink.OnPetrol : Ink.Text)) using (var pen = new Pen(s, 1.8f * U)) { g.DrawString(Catalog.Shelves.First(q => q.Id == shelf).Name, hs, s, new RectangleF(r.X + 8 * u, r.Y, r.Width - 28 * u, r.Height), v); float cx = r.Right - 14 * u, cy = r.Y + r.Height / 2, d = open ? -2.5f * u : 2.5f * u; g.DrawLines(pen, new[] { new PointF(cx - 5 * u, cy - d), new PointF(cx, cy + d), new PointF(cx + 5 * u, cy - d) }); } continue; }
                    g.DrawString(Label(kind), f, b, new RectangleF(r.X + 50 * u, r.Y, r.Width - 52 * u, r.Height), v); if (kind.StartsWith("comb")) { Comb0(g, kind, new RectangleF(r.X + 6 * u, r.Y + r.Height / 2 - 9 * u, 38 * u, 18 * u)); continue; }
                    var k = ModKind.Of(kind); float mh = Math.Min(r.Height, 42 * u) - 6 * u, mw = Math.Min(40 * u, mh * k.W / MH); Face(g, new Mod { Kind = k.Id, A = k.A }, new RectangleF(r.X + 4 * u + (40 * u - mw) / 2, r.Y + 3 * u, mw, mh), false, false);
                }
                g.Restore(st); if (palTall > Height) { float lane = Height - 96 * u; using (var s = new SolidBrush(Ink.Edge)) using (var p = Ink.Round(new RectangleF(box.Right - 6 * u, 78 * u + palScroll / palTall * lane, 3 * u, Math.Max(20 * u, lane * Height / palTall)), 1.5f * u)) g.FillPath(s, p); }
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
            using var calm = Still(); if (Whole) { DrawForest(g); return; } if (!Any) return; if (Scheme) { DrawTree(g); return; } Lay(); var b = B; float s = S; RectangleF R(float x, float y, float w, float h) { var p = Px(x, y); return new RectangleF(p.X, p.Y, w * s, h * s); }
            var box = R(0, head, W, body - head); if (b.Mount == "in") using (var pen = new Pen(Ink.Edge, U) { DashStyle = DashStyle.Dash }) using (var p = Ink.Round(R(-0.22f, head - 0.22f, W + 0.44f, body - head + 0.44f), 0.4f * s)) g.DrawPath(pen, p); else Ink.Card(g, box, 0.3f * s, Ink.Panel, 0.09f * s);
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
                    int n = Cores(q.key).Length; bool pale = Live != null ? q.l != null && Live.Flows.TryGetValue(q.l.Key, out var lf) && !lf.On : Focused0 && !(SelLine != null && q.l?.Key == SelLine); var tag = Tag(q); if (plug == q.key && Moved) { tag.X = mouse.X - tag.Width / 2; tag.Y = mouse.Y - tag.Height / 2; } var a = R(tag.X, tag.Y, tag.Width, tag.Height); using (var p = Ink.Round(a, 0.1f * s)) using (var br = new SolidBrush(Color.FromArgb(pale ? 90 : 255, q.key.StartsWith("e:") ? Core("PE") : q.key.StartsWith("s:") ? Core(Cores(q.key)[0]) : q.key.StartsWith("x:") ? Color.FromArgb(150, 92, 30) : q.l == null ? Color.FromArgb(70, 84, 81) : Ink.Of(q.l)))) g.FillPath(br, p);
                    if (q.key.StartsWith("e:"))
                    {
                        // Знак заземлення й куди веде провід за межами щита.
                        float cx = a.X + a.Width / 2, cy = a.Y + a.Height * 0.3f, z = a.Height * 0.16f; using (var pen = new Pen(Color.White, Math.Max(1, 0.05f * s))) { g.DrawLine(pen, cx, cy - z, cx, cy); for (int i = 0; i < 3; i++) g.DrawLine(pen, cx - z * (1.3f - 0.45f * i), cy + i * z * 0.55f, cx + z * (1.3f - 0.45f * i), cy + i * z * 0.55f); }
                        string brief = BoardSpec.Earthing.First(w => "e:" + w.id == q.key).brief; using (var ef = new Font("Segoe UI Semibold", Math.Max(1, Math.Min(0.3f * s, a.Width / (brief.Length * 0.62f))), GraphicsUnit.Pixel)) g.DrawString(brief, ef, white, cx, a.Y + a.Height * 0.74f, c); continue;
                    }
                    var port = Net.Cur.Ports.FirstOrDefault(w => w.Key == q.key); if (port != null) { int len = port.Brief.Split('\n').Max(w => w.Length); float across = Math.Min(0.34f * s, 0.94f * a.Width / (len * 0.62f)), along = Math.Min(Math.Min(0.34f * s, 0.94f * a.Height / (len * 0.62f)), a.Width * 0.75f); bool turn = len > 2 && along > across * 1.15f; using (var ef = new Font("Segoe UI Semibold", Math.Max(1, turn ? along : across), GraphicsUnit.Pixel)) { var keep = g.Save(); g.TranslateTransform(a.X + a.Width / 2, a.Y + a.Height / 2); if (turn) g.RotateTransform(-90); g.DrawString(port.Brief, ef, white, 0, 0, c); g.Restore(keep); } continue; }
                    string t = q.l == null ? "Ввід" : q.l.No + (q.key[0] == 'd' ? " св." : ""); using (var w = new SolidBrush(Ink.Dark && q.l != null ? Ink.OnPetrol : Color.White)) g.DrawString(t, f, w, a.X + a.Width / 2, a.Y + a.Height / 2, c);
                }
            }
            Cards(g); if (busDrag != 0 && Moved) using (var pen = new Pen(Ink.Tape, 3 * U) { DashStyle = DashStyle.Dash }) { float z = BusTo(mouse.Y).y; g.DrawLine(pen, Px(Duct - 0.2f, z), Px(W - DuctR + 0.2f, z)); }
            if (plug != null && Moved) using (var pen = new Pen(Ink.Tape, 2.5f * U) { DashStyle = DashStyle.Dash }) { bool up = mouse.Y < (head + body) / 2; g.DrawLine(pen, Px(Duct, up ? head : body), Px(W - DuctR, up ? head : body)); }
            Combs(g); foreach (var r in runs.Where(r => Seen(r.W)).OrderBy(r => Hot(r.W)).ThenBy(r => r.W.Pole == "L" ? 1 : 0)) Cord(g, r.P.Select(q => Px(q.X, q.Y)).ToArray(), r.W.Pole, r.W == SelWire, Live != null ? !Alive(r.W) : Focused0 && !Hot(r.W), (float)Math.Sqrt(r.W.S / 4));
            if (Live != null && Boost > 1) Flowing(g);
            if (Live == null || Boost > 1) Nodes(g); if (from != null && Boost <= 1) { var a = nodes.First(n => n.id == from); using (var pen = new Pen(Core(a.pole), 3 * U) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round }) { var t = Ortho(a.p, draft, mouse, false); if (t.Length > 1) g.DrawLines(pen, t.Select(q => Px(q.X, q.Y)).ToArray()); } using (var dot = new SolidBrush(Ink.Tape)) foreach (var q in draft) { var z = Px(q.X, q.Y); g.FillEllipse(dot, z.X - 4 * U, z.Y - 4 * U, 8 * U, 8 * U); } }
            if ((pull != null || sprout != null) && Moved) { string far = sprout ?? (pull.Value.a ? pull.Value.w.B : pull.Value.w.A); var a = nodes.First(n => n.id == far); var t = NodeAt(mouse); var z = t != null && nodes.First(n => n.id == t).pole == a.pole ? nodes.First(n => n.id == t).p : mouse; using (var pen = new Pen(Core(a.pole), 3 * U) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, Px(a.p.X, a.p.Y), Px(z.X, z.Y)); using (var pen = new Pen(Ink.Tape, 2.5f * U)) { var q = Px(z.X, z.Y); g.DrawEllipse(pen, q.X - 9 * U, q.Y - 9 * U, 18 * U, 18 * U); } }
            if (moved != null) Face(g, moved, R(ModX(moved) + mouse.X - grab.X, RailY(moved.Rail) + mouse.Y - grab.Y, moved.K.W - 0.04f, MH), true, true); else if (flock) foreach (var q in b.Mods.Where(q => Many.Contains(q.Id))) Face(g, q, R(ModX(q) + mouse.X - grab.X, RailY(q.Rail) + mouse.Y - grab.Y, q.K.W - 0.04f, MH), true, true); else if (fresh != null && fresh.StartsWith("comb") && Moved) { var z = Px(mouse.X, mouse.Y); Comb0(g, fresh, new RectangleF(z.X - 2 * s, z.Y - 0.3f * s, 4 * s, 0.6f * s)); var t = Target(fresh, mouse); if (t != null) foreach (var q in fresh == "comb3" ? b.Solid(t) : b.Row(t)) using (var pen = new Pen(Ink.Tape, 2.5f * U)) { var y = R(ModX(q) + 0.05f, RailY(q.Rail), q.K.W - 0.1f, MH); g.DrawRectangle(pen, y.X, y.Y, y.Width, y.Height); } } else if (fresh != null && Moved) { var k = ModKind.Of(fresh); Face(g, new Mod { Kind = fresh, A = k.A }, R(mouse.X - k.W / 2f, mouse.Y - MH / 2, k.W - 0.04f, MH), true, true); }
        }
        /// Коли щось вибрано, решта проводів блідне.
        bool Focused0 => SelWire != null || SelMod != null && Many.Count == 0 || SelLine != null;
        bool Hot(Wire w) => w == SelWire || SelMod != null && (BoardNet.ModOf(w.A) == SelMod.Id || BoardNet.ModOf(w.B) == SelMod.Id) || SelLine != null && new[] { w.A, w.B }.Any(n => n.StartsWith("c:" + SelLine + ":") || n.StartsWith("d:" + SelLine + ":"));
        void Cord(Graphics g, PointF[] p, string pole, bool on, bool pale, float thick)
        {
            float w = Math.Max(1.6f * U, 0.075f * S * Math.Min(1.35f, thick)); using (var way = Soft(p, 0.17f * S)) { var col = Color.FromArgb(pale ? 55 : 255, Core(pole));
            if (on) using (var pen = new Pen(Ink.Tape, w + 5 * U) { LineJoin = LineJoin.Round }) g.DrawPath(pen, way); if (!pale) using (var pen = new Pen(Color.FromArgb(230, Ink.Dark ? Color.FromArgb(38, 51, 54) : Color.FromArgb(238, 242, 239)), w + 3.2f * U) { LineJoin = LineJoin.Round }) g.DrawPath(pen, way);
            using (var pen = new Pen(col, w) { LineJoin = LineJoin.Round }) g.DrawPath(pen, way); if (pole == "PE") using (var pen = new Pen(Color.FromArgb(pale ? 55 : 255, 240, 205, 60), w * 0.5f) { LineJoin = LineJoin.Round, DashPattern = new[] { 5f, 5f } }) g.DrawPath(pen, way); }
        }
        void Nodes(Graphics g)
        {
            var used = new HashSet<string>(B.Wires.SelectMany(w => new[] { w.A, w.B })); string want = from == null ? null : BoardNet.PoleOf(B, from);
            using (var metal = new SolidBrush(Color.FromArgb(196, 203, 200))) using (var slot = new Pen(Color.FromArgb(89, 99, 95), Math.Max(1, 0.04f * S)))
                foreach (var n in nodes)
                {
                    if (n.id.StartsWith("e:") || n.id.StartsWith("c:") || n.id.StartsWith("d:") || n.id.StartsWith("in:") || n.id.StartsWith("x:") || n.id.StartsWith("s:")) { if (used.Contains(n.id) && n.id != over && n.id != from) continue; }
                    bool mod = n.id.StartsWith("m"), full = used.Contains(n.id); var p = Px(n.p.X, n.p.Y); bool hole = n.id.StartsWith("b:"); float k = (mod ? 0.17f : hole ? Math.Min(0.2f, 0.42f * (n.pole == "PE" ? stepP : stepN)) : 0.12f) * S; if (n.id == over || n.id == from) using (var b = new SolidBrush(Ink.Tape)) g.FillEllipse(b, p.X - k * 1.7f, p.Y - k * 1.7f, 3.4f * k, 3.4f * k);
                    else if (want == n.pole && from != n.id && B.Load(n.id) < B.Limit(n.id)) using (var pen = new Pen(Ink.Tape, 2 * U)) g.DrawEllipse(pen, p.X - k * 1.5f, p.Y - k * 1.5f, 3 * k, 3 * k);
                    if (hole) { using (var b = new SolidBrush(full ? Color.FromArgb(252, 253, 252) : Color.FromArgb(178, 255, 255, 255))) g.FillEllipse(b, p.X - k, p.Y - k, 2 * k, 2 * k); if (full) using (var pen = new Pen(Color.FromArgb(34, 48, 47), Math.Max(1, 0.04f * S))) g.DrawEllipse(pen, p.X - k, p.Y - k, 2 * k, 2 * k); string no = (int.Parse(n.id.Substring(n.id.LastIndexOf(':') + 1)) + 1).ToString(); using (var nf = new Font("Segoe UI Semibold", Math.Max(1, k * (no.Length > 1 ? 1.15f : 1.4f)), GraphicsUnit.Pixel)) using (var nb = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var nc = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip }) g.DrawString(no, nf, nb, p.X, p.Y + k * 0.06f, nc); continue; }
                    using (var b = new SolidBrush(full || !mod ? Core(n.pole) : Color.FromArgb(196, 203, 200))) g.FillEllipse(b, p.X - k, p.Y - k, 2 * k, 2 * k); float q = k * (full ? 0.62f : mod ? 1 : 0.6f); g.FillEllipse(metal, p.X - q, p.Y - q, 2 * q, 2 * q); if (mod) g.DrawLine(slot, p.X - q * 0.5f, p.Y - q * 0.5f, p.X + q * 0.5f, p.Y + q * 0.5f);
                    // Порожня клема помітна: червоний обідок.
                    if (mod && !full && Boost <= 1 && B.Mods.FirstOrDefault(m => m.Id == BoardNet.ModOf(n.id))?.K is ModKind nk && !nk.Spread && (nk.Face != "port" || nk.Terms.Any(t => t.Id == BoardNet.TermOf(n.id) && nk.Must(t)))) using (var pen = new Pen(Color.FromArgb(200, 70, 40), Math.Max(1.2f, 0.045f * S))) g.DrawEllipse(pen, p.X - k, p.Y - k, 2 * k, 2 * k);
                }
        }

        void Face(Graphics g, Mod m, RectangleF r, bool on, bool full)
        {
            float s = r.Height / MH; var l = Net.Cur.Lines.FirstOrDefault(x => x.Key == m.Line); var k = m.K; var col = l != null ? Ink.Of(l) : k.Rcd ? Ink.Petrol : Color.FromArgb(70, 84, 81); RectangleF P(float x, float y, float w, float h) => new RectangleF(r.X + x, r.Y + y * s, w, h * s);
            using (var sh = new SolidBrush(Color.FromArgb(45, 0, 0, 0))) using (var p = Ink.Round(new RectangleF(r.X + 0.05f * s, r.Y + 0.08f * s, r.Width, r.Height), 0.08f * s)) g.FillPath(sh, p);
            using (var p = Ink.Round(r, 0.08f * s)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb(253, 253, 251), Color.FromArgb(219, 225, 222), 90f)) using (var e = new Pen(on ? Ink.Tape : Color.FromArgb(127, 138, 135), on ? Math.Max(2.5f * U, 0.1f * s) : Math.Max(0.8f, 0.03f * s))) { g.FillPath(b, p); g.DrawPath(e, p); }
            string id = full && Live != null ? Net.Cur.Id + ":" + m.Id : null; bool down = id != null && !Live.Closed(Net.Cur, m), hit = id != null && Live.Hit.Contains(id); if (hit) using (var p = Ink.Round(RectangleF.Inflate(r, 0.05f * s, 0.05f * s), 0.12f * s)) using (var e = new Pen(Color.FromArgb(214, 84, 40), Math.Max(2 * U, 0.1f * s))) g.DrawPath(e, p);
            if (k.W == 1) using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f)); else using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f));
            if (k.Spread)
            {
                // Шина: смуга кольору свого проводу між двома рядами отворів.
                var tone = Core(k.Terms[0].Pole); using (var d = new SolidBrush(tone)) using (var p = Ink.Round(P(0.12f * s, 1.25f, r.Width - 0.24f * s, 0.8f), 0.08f * s)) g.FillPath(d, p); if (!full) return;
                using (var f = new Font("Segoe UI Semibold", 0.32f * s, GraphicsUnit.Pixel)) using (var tf = new Font("Segoe UI Semibold", 0.24f * s, GraphicsUnit.Pixel)) using (var w = new SolidBrush(Color.White)) using (var t = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) { g.DrawString(k.Bar ? k.Terms[0].Pole : "L", f, w, P(0, 1.25f, r.Width, 0.8f), c); foreach (var q in k.Terms) g.DrawString(q.Label, tf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (q.Top ? 0.5f : MH - 0.84f) * s, 2.4f * s, 0.34f * s), c); } return;
            }
            bool lever = (k.Breaks || k.Rcd) && k.Face != "fuse" || k.Face == "lever"; float lw = (k.W > 1 ? 0.8f : 0.46f) * s, lx = (r.Width - lw) / 2;
            if (lever) { using (var d = new SolidBrush(Color.FromArgb(65, 76, 73))) using (var p = Ink.Round(P(lx, 1.45f, lw, 0.6f), 0.06f * s)) g.FillPath(d, p); using (var d = new SolidBrush(hit ? Color.FromArgb(214, 84, 40) : down ? Color.FromArgb(150, 160, 157) : col)) using (var p = Ink.Round(P(lx + lw * 0.09f, down ? 1.77f : 1.5f, lw * 0.82f, 0.25f), 0.04f * s)) g.FillPath(d, p); }
            else if (m.Kind.StartsWith("volt") || m.Kind == "meter" || m.Kind == "meter3")
            {
                using (var d = new SolidBrush(Color.FromArgb(27, 43, 38))) using (var p = Ink.Round(P(r.Width * 0.14f, 1.42f, r.Width * (m.Kind.StartsWith("meter") ? 0.72f : 0.56f), 0.66f), 0.06f * s)) g.FillPath(d, p);
                if (!m.Kind.StartsWith("meter")) using (var d = new SolidBrush(Color.FromArgb(150, 162, 158))) foreach (float y in new[] { 1.46f, 1.8f }) using (var p = Ink.Round(P(r.Width * 0.77f, y, 0.3f * s, 0.24f), 0.05f * s)) g.FillPath(d, p);
                using (var d = new SolidBrush(m.Kind.StartsWith("meter") ? Color.FromArgb(214, 62, 48) : Color.FromArgb(80, 200, 130))) { var q = P(r.Width * (m.Kind.StartsWith("meter") ? 0.91f : 0.2f), m.Kind.StartsWith("meter") ? 1.68f : 1.14f, 0.13f * s, 0.13f); g.FillEllipse(d, q); }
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
            else Front(g, k, m, r, s, P);
            // У ПЗВ і дифавтомата є кнопка «Тест».
            if (k.Rcd) using (var d = new SolidBrush(Color.FromArgb(240, 196, 60))) using (var e = new Pen(Color.FromArgb(120, 104, 50), Math.Max(0.7f, 0.02f * s))) using (var p = Ink.Round(P(r.Width - 0.36f * s, 1.62f, 0.24f * s, 0.28f), 0.05f * s)) { g.FillPath(d, p); g.DrawPath(e, p); }
            if (!full) return; using (var big = new Font("Segoe UI Semibold", 0.34f * s, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 0.24f * s, GraphicsUnit.Pixel)) using (var tf = new Font("Segoe UI Semibold", 0.25f * s, GraphicsUnit.Pixel)) using (var t = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                string a = Mark(m, l); if (k.Rcd) a += k.W > 1 ? ", " + Leak(m) : ""; if (k.Psu && m.Volt > 0) a = m.Volt + " В, " + a; if (m.Kind == "sock") { g.DrawString($"Розетка {m.A} А", tf, t, P(0, 0.42f, r.Width, 0.4f), c); foreach (var q in k.Terms) g.DrawString(q.Label, tf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (MH - 0.84f) * s, 2.4f * s, 0.34f * s), c); return; }
                if (a != "") { float need = g.MeasureString(a, k.Rcd ? tf : big).Width, sc = Math.Min(1, (r.Width + 2) / Math.Max(1, need)); using (var af = new Font("Segoe UI Semibold", Math.Max(1, (k.Rcd ? 0.25f : 0.34f) * s * sc), GraphicsUnit.Pixel)) g.DrawString(a, af, t, P(-3, 1.0f, r.Width + 6, 0.42f), c); }
                if (m.Kind.StartsWith("volt")) using (var d = new SolidBrush(Color.FromArgb(127, 224, 165))) g.DrawString(id != null ? (Live.Volt <= 0 ? "– – –" : $"{(Net.Cur.Phased == 3 ? Live.Phases.Max() : Live.Phases[0]):0} В") : "230 В", tf, d, P(r.Width * 0.14f, 1.42f, r.Width * 0.56f, 0.66f), c); if (m.Kind == "meter" || m.Kind == "meter3") using (var d = new SolidBrush(Color.FromArgb(170, 226, 190))) g.DrawString("000000 кВт·год", tf, d, P(r.Width * 0.14f, 1.42f, r.Width * 0.72f, 0.66f), c);
                string name = l != null ? k.W == 1 ? "№ " + l.No : l.No + ". " + l.Name : !string.IsNullOrEmpty(m.Note) ? m.Note : k.Serves ? "Резерв" : m.Kind == "rcd" ? "ПЗВ " + (B.Mods.Where(x => x.Kind == "rcd").OrderBy(x => x.Id).ToList().IndexOf(m) + 1) : !string.IsNullOrEmpty(m.Note) ? m.Note : k.W == 1 && k.Short.Length > 8 ? "" : k.Short; g.DrawString(name + (Net.Cur.Phased == 3 && l != null ? $" L{l.Ph + 1}" : ""), f, t, P(1, 2.08f, r.Width - 2, 0.55f), c);
                // Позначення клем – одразу біля гвинта; де тісно, дрібніше.
                foreach (bool top in new[] { true, false }) { var side = k.Terms.Where(q => q.Top == top).OrderBy(q => q.X).ToList(); if (side.Count == 0) continue; double gap = side.Count < 2 ? 1 : Enumerable.Range(1, side.Count - 1).Min(i => side[i].X - side[i - 1].X); float cell = (float)gap * r.Width, sz = Math.Min(0.25f * s, cell / Math.Max(1, side.Max(q => q.Label.Length) * 0.62f)); if (sz < 1) continue; using (var sf = new Font("Segoe UI Semibold", sz, GraphicsUnit.Pixel)) foreach (var q in side) g.DrawString(q.Label, sf, t, new RectangleF(r.X + (float)q.X * r.Width - 1.2f * s, r.Y + (top ? 0.5f : MH - 0.84f) * s, 2.4f * s, 0.34f * s), c); }
            }
        }

        /// Лице модулів із каталогу: впізнаване, але без марок.
        static void Front(Graphics g, ModKind k, Mod m, RectangleF r, float s, Func<float, float, float, float, RectangleF> P)
        {
            var dark = Color.FromArgb(65, 76, 73); void Box(float x, float y, float w, float h, Color c, float q = 0.06f) { using (var d = new SolidBrush(c)) using (var p = Ink.Round(P(x, y, w, h), q * s)) g.FillPath(d, p); } float W = r.Width; var steel = Color.FromArgb(150, 162, 158);
            if (k.Face == "fuse") { int n = Math.Max(1, k.W); for (int i = 0; i < n; i++) { float x = W * (i + 0.5f) / n; Box(x - 0.24f * s, 1.38f, 0.48f * s, 0.74f, Color.FromArgb(226, 230, 228)); using (var e = new Pen(steel, Math.Max(0.7f, 0.03f * s))) { var q = P(x - 0.24f * s, 1.38f, 0.48f * s, 0.74f); g.DrawRectangle(e, q.X, q.Y, q.Width, q.Height); } Box(x - 0.1f * s, 1.48f, 0.2f * s, 0.54f, steel, 0.04f); } }
            else if (k.Face == "screen") { Box(W * 0.1f, 1.42f, W * 0.8f, 0.42f, Color.FromArgb(27, 43, 38)); for (int i = 0; i < Math.Min(4, k.W + 1); i++) Box(W * (i + 1) / (Math.Min(4, k.W + 1) + 1f) - 0.08f * s, 1.92f, 0.16f * s, 0.14f, steel, 0.03f); }
            else if (k.Face == "button") { var q = P(W / 2 - 0.3f * s, 1.44f, 0.6f * s, 0.6f); using (var d = new SolidBrush(Color.FromArgb(64, 148, 92))) g.FillEllipse(d, q); }
            else if (k.Face == "light") { int n = m.Kind == "lamp3" ? 3 : 1; for (int i = 0; i < n; i++) { float z = 0.22f; using (var d = new SolidBrush(new[] { Color.FromArgb(214, 62, 48), Color.FromArgb(240, 190, 52), Color.FromArgb(64, 168, 98) }[i])) g.FillEllipse(d, P(W / 2 - z / 2 * s, n == 1 ? 1.62f : 1.38f + i * 0.27f, z * s, z)); } }
            else if (k.Face == "smart") { Box(W * 0.12f, 1.4f, W * 0.76f, 0.7f, Color.FromArgb(32, 96, 104)); using (var e = new Pen(Color.White, Math.Max(1, 0.05f * s))) for (int i = 1; i < 4; i++) { float z = 0.13f * i; var q = P(W / 2 - z * s, 1.95f - z, 2 * z * s, 2 * z); g.DrawArc(e, q, 225, 90); } }
            else if (k.Face == "psu") { for (int i = 0; i < 4; i++) Box(W * 0.14f, 1.4f + i * 0.14f, W * 0.72f, 0.07f, steel, 0.03f); using (var d = new SolidBrush(Color.FromArgb(64, 188, 108))) g.FillEllipse(d, P(W * 0.14f, 1.98f, 0.12f * s, 0.12f)); }
            else if (k.Face == "select") { var q = P(W / 2 - 0.36f * s, 1.38f, 0.72f * s, 0.72f); using (var d = new SolidBrush(dark)) g.FillEllipse(d, q); using (var d = new SolidBrush(Color.FromArgb(214, 62, 48))) using (var p = Ink.Round(P(W / 2 - 0.08f * s, 1.42f, 0.16f * s, 0.64f), 0.05f * s)) g.FillPath(d, p); if (r.Width > 30) using (var f = new Font("Segoe UI Semibold", Math.Max(1, 0.26f * s), GraphicsUnit.Pixel)) using (var b = new SolidBrush(dark)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) { g.DrawString("I", f, b, P(W / 2 - 0.86f * s, 1.54f, 0.5f * s, 0.4f), c); g.DrawString("II", f, b, P(W / 2 + 0.36f * s, 1.54f, 0.5f * s, 0.4f), c); } }
            else if (k.Face == "bars") { var poles = k.Terms.Where(t => t.Top).Select(t => t.Pole).ToList(); for (int i = 0; i < poles.Count; i++) { float w = W / poles.Count; Box(w * i + w * 0.14f, 1.34f, w * 0.72f, 0.78f, Core(poles[i])); } }
            else if (k.Face == "port") { int n = Math.Max(1, Math.Min(8, k.Terms.Count(t => !t.Top))); float w = W * 0.84f / n; for (int i = 0; i < n; i++) { Box(W * 0.08f + w * i + w * 0.1f, 1.5f, w * 0.8f, 0.46f, Color.FromArgb(38, 46, 48), 0.04f); using (var d = new SolidBrush(Color.FromArgb(70, 200, 120))) g.FillRectangle(d, P(W * 0.08f + w * i + w * 0.2f, 1.38f, w * 0.2f, 0.07f)); } }
            else { Box(W / 2 - 0.42f * Math.Min(1, k.W) * s * (k.W == 1 ? 0.8f : 1), 1.45f, 0.84f * s * (k.W == 1 ? 0.8f : 1), 0.6f, dark); Box(W / 2 - 0.14f * s, 1.52f, 0.28f * s, 0.46f, Color.FromArgb(240, 176, 52), 0.04f); }
        }
        /// Характеристика й номінал так, як їх пишуть на корпусі.
        string Mark(Mod m, Line l) => m.Kind.StartsWith("spd") ? "УЗІП" : m.A == 0 ? "" : m.K.Breaks && m.Kind != "fuse" ? (m.Curve ?? (l?.Lit == true ? "B" : "C")) + m.A : m.A + " " + m.K.Unit;
        static string Leak(Mod m) => (m.Leak > 0 ? m.Leak : 30) + " мА" + (string.IsNullOrEmpty(m.Type) ? "" : ", " + m.Type);

        // MARK: однолінійна схема

        readonly List<(Mod m, string parent, float x, float y)> tree = new List<(Mod, string, float, float)>(); float treeW, treeH; object treed;
        void Tree()
        {
            if (treed == (object)Net && !dirty) return; treed = Net; dirty = false; tree.Clear(); var b = B; var ids = new HashSet<int>(); float next = 1; int deep = 0;
            // Хто від кого живиться: від вводу через фазні проводи.
            var near = new Dictionary<string, List<string>>(); void E(string p, string q) { if (!near.TryGetValue(p, out var l)) near[p] = l = new List<string>(); l.Add(q); } bool all = Net.Cur.Low; foreach (var w in b.Wires.Where(w => w.Pole == "L" || all && w.Pole != "N" && w.Pole != "PE" && w.Pole != "V-")) { E(w.A, w.B); E(w.B, w.A); }
            List<Mod> Kids(IEnumerable<string> outs)
            {
                var o = new List<Mod>(); var seen = new HashSet<string>(outs); var q = new Queue<string>(seen); while (q.Count > 0) { var n = q.Dequeue(); if (!near.TryGetValue(n, out var l)) continue; foreach (var x in l) if (seen.Add(x)) { var m = b.Mods.FirstOrDefault(z => z.Id == BoardNet.ModOf(x)); if (m != null && ids.Add(m.Id)) o.Add(m); q.Enqueue(x); } } return o;
            }
            float Walk(Mod m, string parent, int d)
            {
                deep = Math.Max(deep, d); var kids = Kids(all ? m.K.Terms.Where(z => z.Pole != "N" && z.Pole != "PE" && z.Pole != "V-").Select(z => $"m{m.Id}:{z.Id}") : m.K.Links.Select(z => $"m{m.Id}:{z.b}").Where(n => BoardNet.PoleOf(b, n) == "L")); int at = tree.Count; tree.Add((m, parent, 0, 0)); float x; if (kids.Count == 0) { x = next; next += 2; } else { var xs = kids.Select(k => Walk(k, "m" + m.Id, d + 1)).ToList(); x = (xs.First() + xs.Last()) / 2; } tree[at] = (m, parent, x, 1.3f + d * 2.9f); return x;
            }
            foreach (var m in Kids(b.Wires.SelectMany(w => new[] { w.A, w.B }).Where(n => n.StartsWith("in:L")).Distinct())) Walk(m, "in", 0); foreach (var p in Net.Cur.Ports.Where(p => p.Cores.Contains("L"))) foreach (var m in Kids(new[] { p.Key + ":L" })) Walk(m, p.Key, 0);
            // Перемикач живиться з двох боків: другий бік малюємо окремою лінією.
            sides.Clear(); foreach (var m in b.Mods.Where(m => m.K.Selects)) { var own = tree.FirstOrDefault(q => q.m == m).parent; foreach (var t in m.K.Terms.Where(t => t.Top && t.Pole == "L")) foreach (var w in b.Wires.Where(w => w.Has($"m{m.Id}:{t.Id}"))) { int z = BoardNet.ModOf(w.Other($"m{m.Id}:{t.Id}")); if (z != 0 && "m" + z != own) sides.Add((z, m.Id)); } }
            foreach (var m in b.Mods.Where(m => !ids.Contains(m.Id)).ToList()) if (ids.Add(m.Id)) Walk(m, null, 0);
            treeW = Math.Max(8, next); treeH = 1.3f + deep * 2.9f + 3f;
        }
        void DrawTree(Graphics g)
        {
            Tree(); float s = S; PointF P(float x, float y) => Px(x, y); using (var pen = new Pen(Ink.Text, Math.Max(1.4f * U, 0.045f * s))) using (var f = new Font("Segoe UI Semibold", 0.27f * s, GraphicsUnit.Pixel)) using (var t = new Font("Segoe UI", 0.23f * s, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Ink.Text)) using (var c = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                foreach (var n in tree)
                {
                    var l = Net.Cur.Lines.FirstOrDefault(x => x.Key == n.m.Line); var col = l != null ? Ink.Of(l) : Ink.Text; if (n.m == SelMod) using (var q = new SolidBrush(Color.FromArgb(90, Ink.Tape))) using (var p = Ink.Round(new RectangleF(P(n.x - 0.9f, n.y - 0.7f).X, P(0, n.y - 0.7f).Y, 1.8f * s, 2.4f * s), 0.15f * s)) g.FillPath(q, p);
                    if (n.parent != null && n.parent.StartsWith("x:")) { g.DrawLine(pen, P(n.x, n.y - 1.2f), P(n.x, n.y - 0.5f)); g.DrawString(Net.Cur.Ports.First(q => q.Key == n.parent).Name, f, b, P(n.x + 0.1f, n.y - 1.25f)); } else if (n.parent == "in") { g.DrawLine(pen, P(n.x, n.y - 1.2f), P(n.x, n.y - 0.5f)); g.DrawString("Ввід", f, b, P(n.x + 0.1f, n.y - 1.25f)); } else if (n.parent != null) { var p = tree.First(q => "m" + q.m.Id == n.parent); g.DrawLines(pen, new[] { P(p.x, p.y + 0.6f), P(p.x, n.y - 1.0f), P(n.x, n.y - 1.0f), P(n.x, n.y - 0.5f) }); }
                    using (var k = new Pen(col, Math.Max(1.8f * U, 0.06f * s))) using (var field = new SolidBrush(Ink.Field))
                    {
                        if (n.m.K.Breaks || n.m.K.Rcd || n.m.Kind == "cont") { g.DrawLine(k, P(n.x, n.y - 0.5f), P(n.x, n.y - 0.2f)); g.DrawLines(k, new[] { P(n.x, n.y + 0.6f), P(n.x, n.y + 0.3f), P(n.x - 0.28f, n.y - 0.15f) }); if (n.m.K.Breaks) { g.DrawLine(k, P(n.x - 0.1f, n.y - 0.28f), P(n.x + 0.1f, n.y - 0.12f)); g.DrawLine(k, P(n.x + 0.1f, n.y - 0.28f), P(n.x - 0.1f, n.y - 0.12f)); } if (n.m.K.Rcd) { var e = P(n.x - 0.24f, n.y + 0.36f); g.DrawEllipse(k, e.X, e.Y, 0.48f * s, 0.18f * s); } }
                        else { var q = P(n.x - 0.26f, n.y - 0.5f); g.FillRectangle(field, q.X, q.Y, 0.52f * s, 1.1f * s); g.DrawRectangle(k, q.X, q.Y, 0.52f * s, 1.1f * s); }
                        if (l != null) { g.DrawLine(k, P(n.x, n.y + 0.6f), P(n.x, n.y + 0.95f)); var q = P(n.x - 0.98f, n.y + 1.0f); g.DrawString($"{l.No}. {l.Name}", f, b, new RectangleF(q.X, q.Y, 1.96f * s, 0.8f * s), c); g.DrawString($"{l.Cable}\n{Net.Am(l.I)}", t, b, new RectangleF(q.X, q.Y + (g.MeasureString($"{l.No}. {l.Name}", f).Width > 1.9f * s ? 0.76f : 0.4f) * s, 1.96f * s, 1.0f * s), c); }
                    }
                    string a = Mark(n.m, l); foreach (var z in sides.Where(z => z.to == n.m.Id)) { var p = tree.First(q => q.m.Id == z.from); float y0 = Math.Max(p.y + 1.35f, n.y - 1.35f); g.DrawLines(pen, new[] { P(p.x, p.y + 0.6f), P(p.x, n.y - 0.8f), P(n.x - 0.15f, n.y - 0.8f), P(n.x - 0.15f, n.y - 0.5f) }); }
                    g.DrawString(a + (n.m.K.Rcd ? "\n" + Leak(n.m) : n.m.Kind.StartsWith("volt") ? "\nреле U" : n.m.K.Breaks || n.m.Kind.StartsWith("main") || n.m.Kind.StartsWith("spd") ? "" : "\n" + (n.m.Note ?? n.m.K.Short)) + (n.m.K.Breaks && n.m.Note != null ? "\n" + n.m.Note : ""), f, b, P(n.x + 0.32f, n.y - 0.3f));
                }
        }

        // MARK: усі щити

        readonly List<(int from, int to)> sides = new List<(int, int)>(); readonly List<(PanelNode n, RectangleF r)> forest = new List<(PanelNode, RectangleF)>(); float wideW, wideH; object grown;
        /// Розкладка дерева: головний угорі, під ним ті, що від нього живляться.
        void Forest()
        {
            if (grown == (object)Net) return; grown = Net; forest.Clear(); const float w = 6f, h = 2.5f, gx = 0.7f, gy = 2.1f; float next = 0; int deep = 0;
            float Walk(PanelNode n) { deep = Math.Max(deep, n.Depth); var at = forest.Count; forest.Add((n, RectangleF.Empty)); float x; if (n.Kids.Count == 0) { x = next; next += w + gx; } else { var xs = n.Kids.Select(Walk).ToList(); x = (xs.First() + xs.Last()) / 2; } forest[at] = (n, new RectangleF(x, n.Depth * (h + gy), w, h)); return x; }
            Walk(Net.Root); if (Net.Rack != null && Net.Rack.M.Kind != "Щит" && !Net.Nodes.Any(n => n.Low)) { forest.Add((null, new RectangleF(next, 0, w, h))); next += w + gx; } wideW = Math.Max(w, next - gx); wideH = deep * (h + gy) + h;
        }
        void DrawForest(Graphics g)
        {
            Forest(); float s = S; using (var big = new Font("Segoe UI Semibold", 0.42f * s, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 0.31f * s, GraphicsUnit.Pixel)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var pen = new Pen(Core("L"), Math.Max(1.6f * U, 0.07f * s)) { LineJoin = LineJoin.Round }) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                foreach (var (n, q) in forest)
                {
                    var o = Px(q.X, q.Y); var r = new RectangleF(o.X, o.Y, q.Width * s, q.Height * s); float x = r.X + 0.28f * s, w = r.Width - 0.5f * s;
                    if (n?.Parent != null) { var p = forest.First(z => z.n == n.Parent).r; var a = Px(p.X + p.Width / 2, p.Bottom); var b = Px(q.X + q.Width / 2, q.Y); float my = a.Y + 0.35f * s; g.DrawLines(pen, new[] { a, new PointF(a.X, my), new PointF(b.X, my), b }); g.DrawString($"{n.Feeder.Curve}, {n.Feeder.Cable}", f, t, b.X + 0.15f * s, my + 0.2f * s); g.DrawString($"{Ink.One(n.Feeder.Length)} м, втрата {Ink.One(n.Up)}%", f, soft, b.X + 0.15f * s, my + 0.62f * s); }
                    Ink.Card(g, r, 0.22f * s, Ink.Field, U); if (n != null && n == Net.Cur && Boost <= 1) using (var p = Ink.Round(r, 0.22f * s)) using (var k = new Pen(Ink.Petrol, 2 * U)) g.DrawPath(k, p); string where = n == null ? Net.Rack.R.Title : n.Dot == null ? "не поставлено на план" : n.Dot.R.Title;
                    g.DrawString(n?.Name ?? "Слабкострумова шафа", big, t, new RectangleF(x, r.Y + 0.2f * s, w, 0.6f * s), cut); g.DrawString(where, f, soft, new RectangleF(x, r.Y + 0.8f * s, w, 0.45f * s), cut); g.DrawString(n == null ? $"слабкострумових ліній: {Net.Low.Count}" : n.Low ? $"приладів: {Net.Low.Count}, живлення {Net.Kw(n.Extra)}" : $"ввід C{n.Main}, {Net.Kw(n.Demand)}", f, t, new RectangleF(x, r.Y + 1.25f * s, w, 0.45f * s), cut); if (n != null) g.DrawString((n.Low ? "" : $"ліній: {n.Lines.Count(l => !l.Feeder)}, ") + $"модулів: {n.Modules}" + (n.Board.Problems.Count > 0 ? $", зауважень: {n.Board.Problems.Count}" : ""), f, t, new RectangleF(x, r.Y + 1.68f * s, w, 0.45f * s), cut);
                }
        }
    }
}
