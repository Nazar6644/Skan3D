using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Картки груп під щитом і живий режим: що в лінії, хто під напругою, клацання вмикає й вимикає.
    partial class BoardView
    {
        /// Живий щит; null – звичайне редагування.
        public Live Live; public static bool ShowLoads = true; public event Action<Dot> Find; class Item0 { public RectangleF R; public string Name = "", Icon = ""; public double W; public List<Dot> Dots = new List<Dot>(); public Line Sub; }
        class Card0 { public Line L; public RectangleF R; public bool Wire; public List<Item0> Items = new List<Item0>(); }
        readonly List<Card0> cards = new List<Card0>(); float deep; string hotItem; float beat; Timer pulse; const float RowH = 0.74f, HeadH = 1.55f;

        void Deal()
        {
            cards.Clear(); deep = 0; if (!ShowLoads || Boost > 1 || Net == null || Net.Cur.Lines.Count == 0) return; var lines = Net.Cur.Lines.OrderBy(l => { int i = glands.FindIndex(g => g.l == l); return i < 0 ? 999 : i; }).ToList(); var low = glands.Where(g => !g.top && g.l != null).ToList();
            int n = Math.Max(1, (int)((W + 0.25f) / 4.6f)); n = Math.Min(n, Math.Max(2, lines.Count)); float w = (W - 0.25f * (n - 1)) / n, y = total + 0.55f; if (lines.Count < n || n == 1) w = Math.Min(6, (W - 0.25f * (lines.Count - 1)) / lines.Count);
            for (int i = 0; i < lines.Count; i += n)
            {
                float tall = 0; for (int k = 0; k < n && i + k < lines.Count; k++)
                {
                    var l = lines[i + k]; var c = new Card0 { L = l, Wire = lines.Count <= n && low.Any(g => g.l == l) }; float x = k * (w + 0.25f), at = y + HeadH;
                    void Put(Item0 q) { q.R = new RectangleF(x + 0.12f, at, w - 0.24f, RowH - 0.06f); at += RowH; c.Items.Add(q); }
                    if (l.Feeder) foreach (var s in l.Feeds.Lines.Take(6)) Put(new Item0 { Name = s.Name, Icon = s.Lit ? "light" : "sock", W = s.Pc, Sub = s });
                    else { bool many = l.Dots.Select(d => d.R).Distinct().Count() > 1; var g = l.Dots.Where(d => d.W > 0 || d.Socket).GroupBy(d => (d.Title, d.R)).OrderByDescending(q => q.Sum(d => d.W)).ToList(); foreach (var q in g.Take(g.Count > 9 ? 8 : 9)) Put(new Item0 { Name = (q.Key.Title == "Звичайна розетка" ? "Розетка" : q.Key.Title) + (q.Count() > 1 ? " × " + q.Count() : "") + (many ? ", " + q.Key.R.Title.ToLower() : ""), Icon = Ink.IconOf(q.First().M), W = q.Sum(d => d.W), Dots = q.ToList() }); if (g.Count > 9) Put(new Item0 { Name = $"Ще {g.Skip(8).Sum(q => q.Count())}", Icon = "more", W = g.Skip(8).Sum(q => q.Sum(d => d.W)), Dots = g.Skip(8).SelectMany(q => q).ToList() }); }
                    c.R = new RectangleF(x, y, w, at - y + 0.1f); cards.Add(c); tall = Math.Max(tall, c.R.Height);
                }
                foreach (var c in cards.Skip(cards.Count - Math.Min(n, lines.Count - i))) c.R.Height = tall; y += tall + 0.25f;
            }
            deep = y - total;
        }
        (Card0 c, Item0 i) CardAt(PointF p) { var c = cards.FirstOrDefault(q => q.R.Contains(p)); return (c, c?.Items.FirstOrDefault(q => q.R.Contains(p))); }
        /// Клацання по картці: прилад – на план або ввімкнути, заголовок – уся лінія.
        bool Tap(PointF p)
        {
            var (c, i) = CardAt(p); if (c == null) return false; if (i == null) { Choose(null, null, c.L.Key); return true; }
            if (i.Sub != null) { OpenPanel?.Invoke(c.L.Feeds.Id); return true; } if (Live != null) { Live.Turn(i.Dots, !i.Dots.All(Live.IsOn)); Live.Settle(); SelLine = c.L.Key; Changed?.Invoke(); Invalidate(); } else Find?.Invoke(i.Dots[0]); return true;
        }
        void Hover(PointF p, bool free)
        {
            var (c, i) = CardAt(p); string k = c == null ? null : c.L.Key + "|" + i?.Name; if (k == hotItem) { if (c != null && free) Cursor = Cursors.Hand; return; } hotItem = k; Invalidate(); if (c == null) return; if (free) Cursor = Cursors.Hand;
            Ink.Tip(this, i == null ? $"{c.L.No}. {c.L.Name}: {c.L.Full}, {c.L.LayText}, {Ink.One(c.L.Length)} м. Клацни, щоб вибрати лінію" : i.Sub != null ? "Відкрити щит «" + c.L.Feeds.Name + "»" : Live != null ? "Увімкнути або вимкнути" : "Показати на плані");
        }
        void Cards(Graphics g)
        {
            if (cards.Count == 0) return; float s = S; RectangleF R(RectangleF q) { var p = Px(q.X, q.Y); return new RectangleF(p.X, p.Y, q.Width * s, q.Height * s); }
            using (var big = new Font("Segoe UI Semibold", Math.Max(1, 0.46f * s), GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", Math.Max(1, 0.37f * s), GraphicsUnit.Pixel)) using (var txt = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var v = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) using (var far = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                foreach (var c in cards)
                {
                    var r = R(c.R); var col = Ink.Of(c.L); var flow = Live != null && Live.Flows.TryGetValue(c.L.Key, out var fl) ? fl : null; bool dead = Live != null && flow?.On != true, sel = SelLine == c.L.Key;
                    if (c.Wire) { var q = glands.First(z => z.l == c.L && !z.top); var tag = Tag(q); var a = Px(q.x, tag.Bottom); var b = new PointF(Math.Max(r.X + 0.6f * s, Math.Min(r.Right - 0.6f * s, a.X)), r.Y); float my = (a.Y + b.Y) / 2; using (var pen = new Pen(Color.FromArgb(dead ? 70 : 255, col), Math.Max(2 * U, 0.11f * s))) using (var p = Soft(new[] { a, new PointF(a.X, my), new PointF(b.X, my), b }, 0.2f * s)) g.DrawPath(pen, p); }
                    Ink.Card(g, r, 0.28f * s, Ink.Field, 0.05f * s); using (var p = Ink.Round(r, 0.28f * s)) using (var pen = new Pen(sel ? Ink.Tape : Ink.Line, sel ? 2.5f * U : U)) g.DrawPath(pen, p);
                    var badge = R(new RectangleF(c.R.X + 0.2f, c.R.Y + 0.22f, 0.86f, 0.86f)); using (var p = Ink.Round(badge, 0.2f * s)) using (var b = new SolidBrush(Color.FromArgb(dead ? 110 : 255, col))) g.FillPath(b, p); using (var b = new SolidBrush(Ink.Dark ? Ink.OnPetrol : Color.White)) g.DrawString(c.L.No.ToString(), big, b, badge, mid);
                    float right = c.R.Width - 1.3f; g.DrawString(Trim(g, c.L.Name, big, right * s), big, dead ? soft : txt, R(new RectangleF(c.R.X + 1.15f, c.R.Y + 0.14f, right, 0.62f)), v); string sub = Live != null ? flow?.On == true ? $"{Net.Am(flow.I)}, {flow.U:0} В{(flow.From == "мережа" ? "" : ", " + flow.From)}" : "без напруги" : $"{c.L.Curve}, {c.L.Cable}"; using (var b = new SolidBrush(Live != null && !dead ? Ink.GoodText : Ink.Soft)) g.DrawString(Trim(g, sub, f, right * s), f, b, R(new RectangleF(c.R.X + 1.15f, c.R.Y + 0.74f, right, 0.56f)), v);
                    using (var pen = new Pen(Ink.Line, U)) { float y = Px(0, c.R.Y + HeadH - 0.12f).Y; g.DrawLine(pen, r.X + 0.2f * s, y, r.Right - 0.2f * s, y); }
                    foreach (var i in c.Items)
                    {
                        var q = R(i.R); bool on = Live == null || i.Sub != null ? !dead : !dead && i.Dots.Any(Live.IsOn), hot = hotItem == c.L.Key + "|" + i.Name; if (hot) using (var p = Ink.Round(q, 0.16f * s)) using (var b = new SolidBrush(Ink.Panel)) g.FillPath(b, p); float x = q.X + 0.1f * s;
                        if (Live != null && i.Sub == null) { bool want = i.Dots.All(Live.IsOn); var t = new RectangleF(x, q.Y + q.Height / 2 - 0.17f * s, 0.62f * s, 0.34f * s); using (var p = Ink.Round(t, 0.17f * s)) using (var b = new SolidBrush(want ? dead ? Ink.Edge : Color.FromArgb(46, 150, 96) : Ink.Line)) g.FillPath(b, p); using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, t.X + (want ? 0.31f : 0.03f) * s, t.Y + 0.03f * s, 0.28f * s, 0.28f * s); x += 0.74f * s; }
                        Ink.Icon(g, i.Icon, x, q.Y + q.Height / 2 - 0.27f * s, 0.54f * s, on ? col : Ink.Soft); x += 0.66f * s; string w = i.W > 0 ? Net.Kw(i.W) : ""; float ww = w == "" ? 0 : g.MeasureString(w, f).Width; g.DrawString(Trim(g, i.Name, f, q.Right - x - ww - 0.1f * s), f, on ? txt : soft, new RectangleF(x, q.Y, Math.Max(1, q.Right - x), q.Height), v); g.DrawString(w, f, soft, new RectangleF(q.X, q.Y, q.Width - 0.04f * s, q.Height), far);
                    }
                }
        }
        static string Trim(Graphics g, string t, Font f, float w) { if (g.MeasureString(t, f).Width <= w) return t; int a = 0, b = t.Length; while (b - a > 1) { int m = (a + b) / 2; if (g.MeasureString(t.Substring(0, m).TrimEnd() + "…", f).Width <= w) a = m; else b = m; } return a == 0 ? "" : t.Substring(0, a).TrimEnd(' ', ',') + "…"; }
        /// Ламана з плавними поворотами.
        public static GraphicsPath Soft(PointF[] p, float r)
        {
            var o = new GraphicsPath(); if (p.Length < 3) { if (p.Length == 2) o.AddLine(p[0], p[1]); return o; } var at = p[0];
            for (int i = 1; i < p.Length - 1; i++)
            {
                PointF a = p[i - 1], b = p[i], c = p[i + 1]; float la = Dist(a, b), lc = Dist(b, c), k = Math.Min(r, Math.Min(i == 1 ? la : la / 2, i == p.Length - 2 ? lc : lc / 2)); if (k < 0.5f || la < 0.5f || lc < 0.5f) { if (Dist(at, b) > 0.01f) o.AddLine(at, b); at = b; continue; }
                var q = new PointF(b.X + (a.X - b.X) * k / la, b.Y + (a.Y - b.Y) * k / la); var z = new PointF(b.X + (c.X - b.X) * k / lc, b.Y + (c.Y - b.Y) * k / lc); if (Dist(at, q) > 0.01f) o.AddLine(at, q); PointF M(PointF u) => new PointF(u.X + (b.X - u.X) * 0.552f, u.Y + (b.Y - u.Y) * 0.552f); o.AddBezier(q, M(q), M(z), z); at = z;
            }
            if (Dist(at, p[p.Length - 1]) > 0.01f) o.AddLine(at, p[p.Length - 1]); return o;
        }
        static float Dist(PointF a, PointF b) => (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        // MARK: живий режим

        public void GoLive(bool on)
        {
            if (on == (Live != null)) return; if (on) { Cancel(); Scheme = Whole = false; Live = new Live(Net); } else Live = null; if (pulse == null) { pulse = new Timer { Interval = 110 }; pulse.Tick += (s, e) => { if (Live == null || !Visible || Boost > 1 || !Live.Flows.Values.Any(f => f.On && f.I > 0.02)) return; beat = (beat + 1) % 1000; Invalidate(); }; } pulse.Enabled = on; Stale(); Changed?.Invoke();
        }
        protected override void Dispose(bool d) { if (d) pulse?.Dispose(); base.Dispose(d); }
        /// Чи йде проводом струм: дивимося на лінію або модуль на його кінцях.
        bool Busy(Wire w) => new[] { w.A, w.B }.Any(n => (n.StartsWith("c:") || n.StartsWith("d:")) && Live.Flows.TryGetValue(n.Substring(2, n.LastIndexOf(':') - 2), out var f) && f.On && f.I > 0.02) || new[] { w.A, w.B }.All(n => !n.StartsWith("m") || B.Mods.FirstOrDefault(m => m.Id == BoardNet.ModOf(n)) is Mod m && (Live.In(Net.Cur, m) > 0.02)) && new[] { w.A, w.B }.Any(n => n.StartsWith("m"));
        bool Alive(Wire w) => w.Pole != "L" || Live.Lit(Net.Cur, w.A) || Live.Lit(Net.Cur, w.B);
    }
}
