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
        public Net Net; public Mod SelMod; public Wire SelWire; public string SelLine; public bool Scheme, ShowL = true, ShowN = true, ShowPe = true;
        public event Action Changed; public event Action<string> Say;
        /// Правка щита: сторінка сама переводить його в ручний режим і зберігає.
        public Action<Action<BoardSpec>> Edit; string from; PointF mouse; Mod drag; string fresh; PointF grab; string over;
        BoardSpec B => Net?.Board.Spec; bool Any => Net != null && (Net.Lines.Count > 0 || B.Mods.Count > 0);
        const float MH = 3.3f, Duct = 1.9f, Lane = 0.15f, Cap = 0.8f; static readonly string[] Palette = { "main", "volt", "spd", "rcd", "cb", "rcbo", "meter", "cont", "sock" }; static readonly string[] Palette3 = { "main4", "volt4", "spd4", "rcd", "cb", "rcbo", "meter", "cont", "sock" };

        protected override float PadL => Boost > 1 || Scheme || Width < 620 * U ? 0 : 158 * U * Ink.Scale;
        protected override RectangleF World { get { if (!Any) return new RectangleF(0, 0, 16, 8); if (Scheme) { Tree(); return new RectangleF(-0.2f, -0.2f, treeW + 0.4f, treeH + 0.4f); } Lay(); return new RectangleF(-0.35f, -0.35f, W + 0.7f, total + 0.5f); } }

        // MARK: розкладка

        class Run { public Wire W; public int Ga, Gb; public float Xa, Xb, Duct; public int La, Lb; public PointF[] P; }
        object laid; float W, total, body; float[] gapY, gapH; readonly List<Run> runs = new List<Run>(); readonly List<(string id, PointF p, string pole)> nodes = new List<(string, PointF, string)>(); List<(string bus, float x, int holes)> nbus; int peHoles; float ny, py; List<(string key, Line l, float x)> glands;
        float RailY(int r) => gapY[r] + gapH[r];
        static float ModX(Mod m) => Duct + m.Pos;

        void Lay()
        {
            if (laid == (object)Net && !dirty) return; laid = Net; dirty = false; runs.Clear(); nodes.Clear(); var b = B; W = b.Per + 2 * Duct; int rails = b.Rails, buses = Net.Board.Buses;
            int Need(string bus, int min) { var h = b.Wires.SelectMany(w => new[] { w.A, w.B }).Where(n => n.StartsWith("b:" + bus + ":")).Select(n => int.Parse(n.Substring(n.LastIndexOf(':') + 1))).DefaultIfEmpty(-1).Max() + 2; return Math.Max(min, h); }
            // Нульові шини в ряд: спершу загальна, далі своя після кожного ПЗВ.
            var holes = Enumerable.Range(0, buses).Select(i => Need("N" + i, 6)).ToArray(); float step = Math.Min(0.62f, (b.Per - Cap * buses - 0.3f * (buses - 1)) / holes.Sum()), x = Duct + Cap; nbus = new List<(string, float, int)>(); for (int i = 0; i < buses; i++) { nbus.Add(("N" + i, x, holes[i])); x += holes[i] * step + 0.3f + Cap; }
            stepN = step; peHoles = Need("PE", 12); stepP = Math.Min(0.62f, (b.Per - Cap) / peHoles);
            var cables = new List<(string, Line)> { ("in", null) }; foreach (var l in Net.Lines) foreach (var c in BoardNet.Cables(l)) cables.Add((c, l)); float cw = W / cables.Count; glands = cables.Select((c, i) => (c.Item1, c.Item2, cw * (i + 0.5f))).ToList();
            (int gap, float x) End(string n, string other)
            {
                if (n.StartsWith("m")) { var m = b.Mods.FirstOrDefault(q => q.Id == BoardNet.ModOf(n)); var t = m?.K.Terms.FirstOrDefault(q => q.Id == BoardNet.TermOf(n)); return t == null ? (-1, 0) : (t.Top ? m.Rail : m.Rail + 1, ModX(m) + (float)t.X * m.K.W); }
                if (n.StartsWith("b:")) { bool low = other == null || !other.StartsWith("m"); int h = int.Parse(n.Substring(n.LastIndexOf(':') + 1)); if (n.StartsWith("b:PE")) return (low ? rails + 2 : rails + 1, Duct + Cap + (h + 0.5f) * stepP); var bus = nbus.FirstOrDefault(q => n.StartsWith("b:" + q.bus + ":")); return bus.bus == null ? (-1, 0) : (low ? rails + 1 : rails, bus.x + (h + 0.5f) * stepN); }
                int k = n.LastIndexOf(':'); var g = glands.FirstOrDefault(q => q.key == n.Substring(0, k)); if (g.key == null) return (-1, 0); var e = Cores(g.key); int i = Array.IndexOf(e, n.Substring(k + 1)); return (rails + 2, g.x + (i - (e.Length - 1) / 2f) * 0.3f);
            }
            foreach (var w in b.Wires) { var p = End(w.A, w.B); var q = End(w.B, w.A); if (p.gap < 0 || q.gap < 0) continue; runs.Add(new Run { W = w, Ga = p.gap, Xa = p.x, Gb = q.gap, Xb = q.x }); }
            // Вертикалі – в бічних каналах: фаза ліворуч, нуль і земля праворуч.
            var ducts = new List<(bool left, int lane, int a, int b)>(); foreach (var r in runs.Where(r => r.Ga != r.Gb).OrderBy(r => Math.Abs(r.Ga - r.Gb))) { bool left = r.W.Pole == "L"; int lo = Math.Min(r.Ga, r.Gb), hi = Math.Max(r.Ga, r.Gb), k = 0; while (ducts.Any(d => d.left == left && d.lane == k && lo < d.b && d.a < hi)) k++; ducts.Add((left, k, lo, hi)); float off = Duct - 0.32f - (k * Lane) % (Duct - 0.5f); r.Duct = left ? off : W - off; }
            gapY = new float[rails + 3]; gapH = new float[rails + 3];
            for (int gap = 0; gap < rails + 3; gap++)
            {
                var busy = new List<(float a, float b, int lane)>(); int top = 0;
                int Place(float p, float q) { float lo = Math.Min(p, q) - 0.06f, hi = Math.Max(p, q) + 0.06f; int k = 0; while (busy.Any(z => z.lane == k && lo < z.b && z.a < hi)) k++; busy.Add((lo, hi, k)); top = Math.Max(top, k + 1); return k; }
                foreach (var r in runs.Where(r => r.Ga == gap || r.Gb == gap).OrderBy(r => r.Ga == r.Gb ? Math.Abs(r.Xa - r.Xb) : 50)) { if (r.Ga == r.Gb) r.La = r.Lb = Place(r.Xa, r.Xb); else if (r.Ga == gap) r.La = Place(r.Xa, r.Duct); else r.Lb = Place(r.Xb, r.Duct); }
                gapH[gap] = 0.5f + top * Lane;
            }
            float y = 0.15f; for (int i = 0; i < rails; i++) { gapY[i] = y; y += gapH[i] + MH; } gapY[rails] = y; ny = y + gapH[rails]; y = ny + 0.5f; gapY[rails + 1] = y; py = y + gapH[rails + 1]; y = py + 0.5f; gapY[rails + 2] = y; body = y + gapH[rails + 2]; total = body + 1.25f;
            float EndY(string n, int gap) { if (n.StartsWith("m")) { var m = b.Mods.First(q => q.Id == BoardNet.ModOf(n)); return m.Rail == gap ? RailY(gap) + 0.3f : RailY(m.Rail) + MH - 0.3f; } if (n.StartsWith("b:")) return (n.StartsWith("b:PE") ? py : ny) + 0.25f; return body + 0.3f; }
            float LaneY(int gap, int k) => gapY[gap] + 0.25f + k * Lane;
            foreach (var r in runs)
            {
                float ya = EndY(r.W.A, r.Ga), yb = EndY(r.W.B, r.Gb), la = LaneY(r.Ga, r.La), lb = LaneY(r.Gb, r.Lb);
                r.P = r.Ga == r.Gb ? new[] { new PointF(r.Xa, ya), new PointF(r.Xa, la), new PointF(r.Xb, la), new PointF(r.Xb, yb) } : new[] { new PointF(r.Xa, ya), new PointF(r.Xa, la), new PointF(r.Duct, la), new PointF(r.Duct, lb), new PointF(r.Xb, lb), new PointF(r.Xb, yb) };
            }
            foreach (var m in b.Mods) foreach (var t in m.K.Terms) nodes.Add(($"m{m.Id}:{t.Id}", new PointF(ModX(m) + (float)t.X * m.K.W, t.Top ? RailY(m.Rail) + 0.3f : RailY(m.Rail) + MH - 0.3f), t.Pole));
            foreach (var n in nbus) for (int i = 0; i < n.holes; i++) nodes.Add(($"b:{n.bus}:{i}", new PointF(n.x + (i + 0.5f) * stepN, ny + 0.25f), "N")); for (int i = 0; i < peHoles; i++) nodes.Add(($"b:PE:{i}", new PointF(Duct + Cap + (i + 0.5f) * stepP, py + 0.25f), "PE"));
            foreach (var g in glands) { var e = Cores(g.key); for (int i = 0; i < e.Length; i++) nodes.Add((g.key + ":" + e[i], new PointF(g.x + (i - (e.Length - 1) / 2f) * 0.3f, body + 0.3f), e[i].StartsWith("L") ? "L" : e[i])); }
        }
        float stepN, stepP; bool dirty; public void Stale() { dirty = true; laid = null; Invalidate(); }
        string[] Cores(string key) => key == "in" && Net.Set.Phases == 3 ? new[] { "L1", "L2", "L3", "N", "PE" } : new[] { "L", "N", "PE" };

        // MARK: миша

        string NodeAt(PointF p) { float k = Math.Max(0.17f, 8 * U / S); return nodes.Select(n => (n.id, d: Math.Max(Math.Abs(n.p.X - p.X), Math.Abs(n.p.Y - p.Y)))).Where(n => n.d < k).OrderBy(n => n.d).FirstOrDefault().id; }
        Mod ModAt(PointF p) => B.Mods.FirstOrDefault(m => p.X >= ModX(m) && p.X < ModX(m) + m.K.W && p.Y >= RailY(m.Rail) && p.Y < RailY(m.Rail) + MH);
        bool Seen(Wire w) => w.Pole == "L" ? ShowL : w.Pole == "N" ? ShowN : ShowPe;
        Wire WireAt(PointF p)
        {
            float best = 5 * U / S; Wire o = null; foreach (var r in runs.Where(r => Seen(r.W))) for (int i = 1; i < r.P.Length; i++) { PointF a = r.P[i - 1], b = r.P[i]; float dx = Math.Max(Math.Max(Math.Min(a.X, b.X) - p.X, 0), p.X - Math.Max(a.X, b.X)), dy = Math.Max(Math.Max(Math.Min(a.Y, b.Y) - p.Y, 0), p.Y - Math.Max(a.Y, b.Y)), d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < best) { best = d; o = r.W; } }
            return o;
        }
        RectangleF Chip(int i) { float u = U * Ink.Scale, n = Palette.Length, h = Math.Min(48 * u, (Height - 54 * u) / n); return new RectangleF(10 * u, 42 * u + i * h, 138 * u, h - 3 * u); }
        string[] Kinds => Net?.Set.Phases == 3 ? Palette3 : Palette;
        protected override bool Grab(PointF m)
        {
            if (!Any || Scheme) return false; Lay(); grab = m; drag = null; fresh = null; var px = Px(m.X, m.Y);
            if (PadL > 0) for (int i = 0; i < Kinds.Length; i++) if (Chip(i).Contains(px)) { fresh = Kinds[i]; mouse = m; return true; }
            if (from != null || NodeAt(m) != null) return true; drag = ModAt(m); return drag != null;
        }
        protected override void Drag(PointF m) { mouse = m; Invalidate(); }
        protected override void Drop(PointF m)
        {
            var d = drag; var k = fresh; drag = null; fresh = null; if (d == null && k == null) { Invalidate(); return; }
            int w = d != null ? d.K.W : ModKind.Of(k).W, rail = -1; for (int r = 0; r < B.Rails; r++) if (m.Y > RailY(r) - 0.6f && m.Y < RailY(r) + MH + 0.6f) rail = r;
            float left = d != null ? ModX(d) + m.X - grab.X : m.X - w / 2f; if (rail < 0 || m.X < 0 || m.X > W) { Say?.Invoke("Постав модуль на рейку"); Invalidate(); return; }
            var at = B.Free(w, rail, Math.Max(0, Math.Min(B.Per - w, (int)Math.Round(left - Duct))), d?.Id ?? 0); if (at == null) { Say?.Invoke("На цій рейці немає місця"); Invalidate(); return; }
            if (d != null) { if (at.Value == (d.Rail, d.Pos)) { Invalidate(); return; } int id = d.Id; Edit(s => { var x = s.Mods.First(q => q.Id == id); x.Rail = at.Value.rail; x.Pos = at.Value.pos; }); } else Add(k, at.Value);
        }
        public void Add(string kind, (int rail, int pos)? at = null)
        {
            var k = ModKind.Of(kind); at = at ?? B.Free(k.W); if (at == null) { Say?.Invoke("Немає місця: додай рейку в корпусі"); return; } int id = B.NextId; Edit(s => s.Mods.Add(new Mod { Id = id, Kind = kind, A = k.A, Rail = at.Value.rail, Pos = at.Value.pos }));
            SelMod = B.Mods.FirstOrDefault(m => m.Id == id); SelWire = null; SelLine = null; Changed?.Invoke();
        }
        protected override void Pick(PointF m)
        {
            drag = null; fresh = null; if (!Any) return; if (Scheme) { var s = tree.FirstOrDefault(t => Math.Abs(m.X - t.x) < 0.9f && Math.Abs(m.Y - t.y) < 0.9f); Choose(s.m, null, null); return; }
            var n = NodeAt(m); if (n != null) { if (from == null) { from = n; mouse = m; Choose(null, null, null); Say?.Invoke($"Від: {Title(n)}. Клацни другу клему. Esc – скасувати"); } else Join(from, n); return; }
            if (from != null) { from = null; Say?.Invoke("З'єднання скасовано"); Invalidate(); return; }
            var mod = ModAt(m); if (mod != null) { Choose(mod, null, null); return; } var w = WireAt(m); if (w != null) { Choose(null, w, null); return; }
            var g = glands.FirstOrDefault(q => q.l != null && Math.Abs(q.x - m.X) < 0.55f && m.Y > body); Choose(null, null, g.l?.Key);
        }
        void Choose(Mod m, Wire w, string l) { SelMod = m; SelWire = w; SelLine = l; Changed?.Invoke(); Invalidate(); }
        public bool Cancel() { if (from == null && SelMod == null && SelWire == null && SelLine == null) return false; from = null; Choose(null, null, null); return true; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (!Any || Scheme || Room == null) return; var m = At(e.Location); Lay(); var n = NodeAt(m); if (from != null) { mouse = m; Invalidate(); }
            var hm = n == null ? ModAt(m) : null; string key = n ?? (hm == null ? null : "@" + hm.Id);
            if (key != over) { over = key; if (n != null) Cursor = Cursors.Hand; else if (e.Button == MouseButtons.None) Cursor = Cursors.Default; var hl = Net.Lines.FirstOrDefault(x => x.Key == hm?.Line); if (n != null) Ink.Tip(this, Title(n)); else if (hm != null) Ink.Tip(this, hl != null ? $"{hl.No}. {hl.Name}: {hl.Curve}, {hl.Cable}" : hm.K.Name); Invalidate(); }
        }
        public string Title(string n)
        {
            if (n.StartsWith("m")) { var m = B.Mods.First(q => q.Id == BoardNet.ModOf(n)); return $"{Net.Board.NameOf(m)}, клема {m.K.Terms.First(t => t.Id == BoardNet.TermOf(n)).Label}"; }
            if (n.StartsWith("b:")) { int i = n.LastIndexOf(':'); string b = n.Substring(2, i - 2); return $"{(b == "PE" ? "шина PE" : b == "N0" ? "загальна шина N" : "шина " + b + " після ПЗВ " + b.Substring(1))}, отвір {int.Parse(n.Substring(i + 1)) + 1}"; }
            string e = n.Substring(n.LastIndexOf(':') + 1), core = e.StartsWith("L") ? "фаза" : e == "N" ? "нуль" : "земля"; if (n.StartsWith("in:")) return "ввід, " + core; var l = Net.Lines.FirstOrDefault(q => n.StartsWith("c:" + q.Key + ":") || n.StartsWith("d:" + q.Key + ":")); return $"кабель «{l?.Name}»{(n[0] == 'd' ? " до світла" : "")}, {core}";
        }
        void Join(string a, string b)
        {
            from = null; string pa = BoardNet.PoleOf(B, a), pb = BoardNet.PoleOf(B, b); Invalidate(); if (a == b) return;
            if (pa != pb) { string N(string p) => p == "L" ? "фазу" : p == "N" ? "нуль" : "землю"; Say?.Invoke($"Так не можна: це з'єднає {N(pa)} і {N(pb)}"); return; }
            if (BoardNet.ModOf(a) != 0 && BoardNet.ModOf(a) == BoardNet.ModOf(b)) { Say?.Invoke("Це клеми одного модуля"); return; } if (B.Wires.Any(w => w.Has(a) && w.Has(b))) { Say?.Invoke("Ці клеми вже з'єднано"); return; }
            foreach (var n in new[] { a, b }) if (B.Wires.Count(w => w.Has(n)) >= BoardNet.Limit(n)) { Say?.Invoke(n.StartsWith("m") ? $"{Title(n)}: тут уже два проводи, більше не можна" : $"{Title(n)}: уже зайнято"); return; }
            var line = Net.Lines.FirstOrDefault(l => new[] { a, b }.Any(n => n.StartsWith("c:" + l.Key + ":") || n.StartsWith("d:" + l.Key + ":"))); bool cable = line != null || a.StartsWith("in:") || b.StartsWith("in:");
            double s = line != null ? (a[0] == 'd' || b[0] == 'd' ? line.Thin : line.Section) : BoardNet.Section(Net.Main); int id = B.NextId; Edit(x => x.Wires.Add(new Wire { Id = id, A = a, B = b, Pole = pa, S = s, Flex = !cable })); SelWire = B.Wires.FirstOrDefault(w => w.Id == id); SelMod = null; Changed?.Invoke(); Say?.Invoke("З'єднано");
        }
        protected override RectangleF? Chosen
        {
            get
            {
                if (!Any || Scheme) return null; if (SelMod != null && B.Mods.Contains(SelMod)) { var p = Px(ModX(SelMod), RailY(SelMod.Rail)); return new RectangleF(p.X, p.Y, SelMod.K.W * S, MH * S); }
                var r = SelWire == null ? null : runs.FirstOrDefault(q => q.W == SelWire); if (r == null) return null; var a = r.P[r.P.Length / 2 - 1]; var b = r.P[r.P.Length / 2]; var m = Px((a.X + b.X) / 2, (a.Y + b.Y) / 2); return new RectangleF(m.X - 10 * U, m.Y - 10 * U, 20 * U, 20 * U);
            }
        }

        // MARK: малювання

        static Color Core(string pole) => pole == "L" ? (Ink.Dark ? Color.FromArgb(206, 128, 78) : Color.FromArgb(140, 76, 36)) : pole == "N" ? Color.FromArgb(47, 121, 184) : Color.FromArgb(77, 154, 60);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Room == null || !Any) { Empty(g, "Постав на плані розетки, світло й щит –\nтут з'явиться зібраний щит."); return; }
            Draw(g); if (PadL > 0) Chips(g); Over(g);
        }
        void Chips(Graphics g)
        {
            float u = U * Ink.Scale; var box = new RectangleF(5 * u, 4 * u, 148 * u, Height - 12 * u); Ink.Card(g, box, 11 * u, Ink.Field, U);
            using (var b = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var h = new Font("Segoe UI Semibold", 10f * Ink.Scale)) using (var f = new Font("Segoe UI", 8.5f * Ink.Scale)) using (var v = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                g.DrawString("Тягни на рейку", h, b, 14 * u, 13 * u);
                for (int i = 0; i < Kinds.Length; i++) { var r = Chip(i); var k = ModKind.Of(Kinds[i]); if (fresh == Kinds[i]) using (var p = Ink.Round(r, 6 * u)) using (var s = new SolidBrush(Ink.Panel)) g.FillPath(s, p); float mh = r.Height - 6 * u, mw = Math.Min(40 * u, mh * k.W / MH); Face(g, new Mod { Kind = k.Id, A = k.A }, new RectangleF(r.X + 4 * u + (40 * u - mw) / 2, r.Y + 3 * u, mw, mh), false, false); g.DrawString(k.Short, f, b, new RectangleF(r.X + 50 * u, r.Y, r.Width - 50 * u, r.Height), v); }
            }
        }

        public void Draw(Graphics g)
        {
            if (!Any) return; if (Scheme) { DrawTree(g); return; } Lay(); var b = B; float s = S; RectangleF R(float x, float y, float w, float h) { var p = Px(x, y); return new RectangleF(p.X, p.Y, w * s, h * s); }
            var box = R(0, 0, W, body); if (b.Mount == "in") using (var pen = new Pen(Ink.Edge, U) { DashStyle = DashStyle.Dash }) using (var p = Ink.Round(R(-0.22f, -0.22f, W + 0.44f, body + 0.44f), 0.4f * s)) g.DrawPath(pen, p); else Ink.Card(g, box, 0.3f * s, Ink.Panel, 0.09f * s);
            bool metal = b.Mat == "metal"; using (var p = Ink.Round(box, (metal ? 0.1f : 0.3f) * s)) using (var br = new LinearGradientBrush(RectangleF.Inflate(box, 2, 2), Ink.Dark ? Color.FromArgb(50, 65, 68) : metal ? Color.FromArgb(226, 230, 229) : Color.FromArgb(248, 249, 247), Ink.Dark ? Color.FromArgb(36, 48, 51) : metal ? Color.FromArgb(198, 205, 203) : Color.FromArgb(222, 229, 225), 90f)) using (var e = new Pen(Ink.Edge, Math.Max(1, 0.05f * s))) { g.FillPath(br, p); g.DrawPath(e, p); }
            using (var rail = new SolidBrush(Color.FromArgb(170, 180, 177))) using (var groove = new Pen(Color.FromArgb(125, 137, 133), Math.Max(1, 0.03f * s))) for (int i = 0; i < b.Rails; i++) { float y = RailY(i); g.FillRectangle(rail, R(Duct - 0.2f, y + 1.3f, b.Per + 0.4f, 0.7f)); foreach (float q in new[] { 1.45f, 1.85f }) { var a = Px(Duct - 0.2f, y + q); var c = Px(Duct + b.Per + 0.2f, y + q); g.DrawLine(groove, a, c); } }
            // Куди стане модуль, який тягнуть.
            var moved = drag != null && Moved ? drag : null; if (moved != null || fresh != null && Moved) using (var pen = new Pen(Ink.Petrol, U) { DashStyle = DashStyle.Dash }) for (int i = 0; i < b.Rails; i++) for (int x = 0; x < b.Per; x++) { var q = R(Duct + x + 0.04f, RailY(i), 0.92f, MH); g.DrawRectangle(pen, q.X, q.Y, q.Width, q.Height); }
            foreach (var m in b.Mods) if (m != moved) Face(g, m, R(ModX(m) + 0.02f, RailY(m.Rail), m.K.W - 0.04f, MH), m == SelMod || SelLine != null && m.Line == SelLine, true);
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
            foreach (var r in runs.Where(r => Seen(r.W)).OrderBy(r => Hot(r.W))) Cord(g, r.P.Select(q => Px(q.X, q.Y)).ToArray(), r.W.Pole, r.W == SelWire, Focused0 && !Hot(r.W), (float)Math.Sqrt(r.W.S / 4));
            Nodes(g); if (from != null && Boost <= 1) { var a = nodes.First(n => n.id == from); using (var pen = new Pen(Core(a.pole), 3 * U) { DashStyle = DashStyle.Dash }) g.DrawLine(pen, Px(a.p.X, a.p.Y), Px(mouse.X, mouse.Y)); }
            if (moved != null) Face(g, moved, R(ModX(moved) + mouse.X - grab.X, RailY(moved.Rail) + mouse.Y - grab.Y, moved.K.W - 0.04f, MH), true, true); else if (fresh != null && Moved) { var k = ModKind.Of(fresh); Face(g, new Mod { Kind = fresh, A = k.A }, R(mouse.X - k.W / 2f, mouse.Y - MH / 2, k.W - 0.04f, MH), true, true); }
        }
        /// Коли щось вибрано, решта проводів блідне.
        bool Focused0 => SelWire != null || SelMod != null || SelLine != null;
        bool Hot(Wire w) => w == SelWire || SelMod != null && (BoardNet.ModOf(w.A) == SelMod.Id || BoardNet.ModOf(w.B) == SelMod.Id) || SelLine != null && new[] { w.A, w.B }.Any(n => n.StartsWith("c:" + SelLine + ":") || n.StartsWith("d:" + SelLine + ":"));
        void Cord(Graphics g, PointF[] p, string pole, bool on, bool pale, float thick)
        {
            float w = Math.Max(1.6f * U, 0.075f * S * Math.Min(1.35f, thick)); var col = Color.FromArgb(pale ? 55 : 255, Core(pole));
            if (on) using (var pen = new Pen(Ink.Tape, w + 5 * U) { LineJoin = LineJoin.Round }) g.DrawLines(pen, p); if (!pale) using (var pen = new Pen(Color.FromArgb(150, Ink.Dark ? Color.Black : Color.White), w + 1.6f * U) { LineJoin = LineJoin.Round }) g.DrawLines(pen, p);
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
                    else if (want == n.pole && from != n.id && B.Wires.Count(w => w.Has(n.id)) < BoardNet.Limit(n.id)) using (var pen = new Pen(Ink.Tape, 2 * U)) g.DrawEllipse(pen, p.X - k * 1.5f, p.Y - k * 1.5f, 3 * k, 3 * k);
                    using (var b = new SolidBrush(full || !mod ? Core(n.pole) : Color.FromArgb(196, 203, 200))) g.FillEllipse(b, p.X - k, p.Y - k, 2 * k, 2 * k); float q = k * (full ? 0.62f : mod ? 1 : 0.6f); g.FillEllipse(metal, p.X - q, p.Y - q, 2 * q, 2 * q); if (mod) g.DrawLine(slot, p.X - q * 0.5f, p.Y - q * 0.5f, p.X + q * 0.5f, p.Y + q * 0.5f);
                    // Порожня клема помітна: червоний обідок.
                    if (mod && !full && Boost <= 1) using (var pen = new Pen(Color.FromArgb(200, 70, 40), Math.Max(1.2f, 0.045f * S))) g.DrawEllipse(pen, p.X - k, p.Y - k, 2 * k, 2 * k);
                }
        }

        void Face(Graphics g, Mod m, RectangleF r, bool on, bool full)
        {
            float s = r.Height / MH; var l = Net.Lines.FirstOrDefault(x => x.Key == m.Line); var k = m.K; var col = l != null ? Ink.Of(l) : k.Rcd ? Ink.Petrol : Color.FromArgb(70, 84, 81); RectangleF P(float x, float y, float w, float h) => new RectangleF(r.X + x, r.Y + y * s, w, h * s);
            using (var sh = new SolidBrush(Color.FromArgb(45, 0, 0, 0))) using (var p = Ink.Round(new RectangleF(r.X + 0.05f * s, r.Y + 0.08f * s, r.Width, r.Height), 0.08f * s)) g.FillPath(sh, p);
            using (var p = Ink.Round(r, 0.08f * s)) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.FromArgb(253, 253, 251), Color.FromArgb(219, 225, 222), 90f)) using (var e = new Pen(on ? Ink.Tape : Color.FromArgb(127, 138, 135), on ? Math.Max(2.5f * U, 0.1f * s) : Math.Max(0.8f, 0.03f * s))) { g.FillPath(b, p); g.DrawPath(e, p); }
            if (k.W == 1) using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f)); else using (var b = new SolidBrush(col)) g.FillRectangle(b, P(0, 0.9f, r.Width, 0.09f));
            bool lever = k.Breaks || k.Rcd; float lw = (k.W > 1 ? 0.8f : 0.46f) * s, lx = (r.Width - lw) / 2;
            if (lever) { using (var d = new SolidBrush(Color.FromArgb(65, 76, 73))) using (var p = Ink.Round(P(lx, 1.45f, lw, 0.6f), 0.06f * s)) g.FillPath(d, p); using (var d = new SolidBrush(col)) using (var p = Ink.Round(P(lx + lw * 0.09f, 1.5f, lw * 0.82f, 0.25f), 0.04f * s)) g.FillPath(d, p); }
            else if (m.Kind.StartsWith("volt") || m.Kind == "meter") using (var d = new SolidBrush(Color.FromArgb(27, 43, 38))) using (var p = Ink.Round(P(r.Width * 0.18f, 1.42f, r.Width * 0.64f, 0.66f), 0.06f * s)) g.FillPath(d, p);
            else if (m.Kind == "sock") using (var d = new SolidBrush(Color.FromArgb(207, 214, 211))) using (var e = new Pen(Color.FromArgb(127, 138, 135), 0.04f * s)) { var q = P(r.Width / 2 - 0.45f * s, 1.3f, 0.9f * s, 0.9f); g.FillEllipse(d, q); g.DrawEllipse(e, q); }
            else using (var d = new SolidBrush(Color.FromArgb(60, 143, 99))) using (var p = Ink.Round(P(r.Width / 2 - 0.35f * s, 1.45f, 0.7f * s, 0.55f), 0.06f * s)) g.FillPath(d, p);
            if (!full) return; using (var big = new Font("Segoe UI Semibold", 0.34f * s, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 0.24f * s, GraphicsUnit.Pixel)) using (var tf = new Font("Segoe UI Semibold", 0.25f * s, GraphicsUnit.Pixel)) using (var t = new SolidBrush(Color.FromArgb(34, 48, 47))) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            {
                string a = m.Kind.StartsWith("spd") ? "УЗІП" : k.Breaks ? (l?.Lit == true ? "B" : "C") + m.A : m.A + " А"; if (k.Rcd) a += k.W > 1 ? ", 30 мА" : ""; g.DrawString(a, k.Rcd ? tf : big, t, P(-3, 1.0f, r.Width + 6, 0.42f), c);
                if (m.Kind.StartsWith("volt")) using (var d = new SolidBrush(Color.FromArgb(127, 224, 165))) g.DrawString("230", big, d, P(0, 1.46f, r.Width, 0.6f), c);
                string name = l != null ? k.W == 1 ? "№ " + l.No : l.No + ". " + l.Name : m.Kind == "cb" || m.Kind == "rcbo" ? "Резерв" : m.Kind == "rcd" ? "ПЗВ " + (B.Mods.Where(x => x.Kind == "rcd").OrderBy(x => x.Id).ToList().IndexOf(m) + 1) : k.Short; g.DrawString(name + (Net.Set.Phases == 3 && l != null ? $" L{l.Phase + 1}" : ""), f, t, P(1, 2.08f, r.Width - 2, 0.55f), c);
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
                    var l = Net.Lines.FirstOrDefault(x => x.Key == n.m.Line); var col = l != null ? Ink.Of(l) : Ink.Text; if (n.m == SelMod) using (var q = new SolidBrush(Color.FromArgb(90, Ink.Tape))) using (var p = Ink.Round(new RectangleF(P(n.x - 0.9f, n.y - 0.7f).X, P(0, n.y - 0.7f).Y, 1.8f * s, 2.4f * s), 0.15f * s)) g.FillPath(q, p);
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
    }
}
