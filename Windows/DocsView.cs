using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Документ пакета. Text – текстовий, Sheets – креслення.
    class Doc { public string Id, Group, Name, What; public Func<Pages> Text; public Func<List<Bitmap>> Sheets; public bool Measured; }

    /// Сторінка «Документи»: ліворуч мініатюри пакета, посередині аркуші один під одним. Поля змінюються просто на аркуші.
    class DocsView : Control
    {
        class Leaf { public Bitmap B, Thumb, Crisp; public void Free() { B.Dispose(); Thumb.Dispose(); Crisp?.Dispose(); } public int W, H; public List<Spot> Spots; }
        class Cache { public List<Leaf> P; public bool Old = true, Busy; public int Ver, Bad; }
        public static readonly (string id, string name)[] Packs = { ("client", "Клієнту"), ("work", "Монтажнику"), ("end", "Здача") }; public string Pack = "client";
        public List<Doc> All = new List<Doc>(); public HashSet<string> On = new HashSet<string>(); public string Sel = "title"; public event Action Changed; public event Action<string> Tick, Packed, Press; public Func<Doc, List<Bitmap>> Make; /// Складає документ у фоні й повертає готове у потік вікна; false – фону немає, складати тут.
        public Func<string, Func<List<Bitmap>, object>, Action<object>, bool> Later; public event Func<string, string, bool> Edit;
        readonly Dictionary<string, Cache> made = new Dictionary<string, Cache>(); readonly Dictionary<string, float> tops = new Dictionary<string, float>(); float listY, pageY, listH, pageH; readonly List<(RectangleF r, string what, string id)> hits = new List<(RectangleF, string, string)>(); readonly List<(RectangleF r, Spot s, string doc)> spots = new List<(RectangleF, Spot, string)>(); readonly Timer idle = new Timer { Interval = 20 }; string lit; TextBox box; Spot editing;
        public DocsView() { DoubleBuffered = true; ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; Gpu.Take(this); idle.Tick += (s, e) => { if (!Visible) return; if (!Next()) idle.Stop(); }; }
        public Doc Now => All.FirstOrDefault(d => d.Id == Sel) ?? All.FirstOrDefault(); float U => DeviceDpi / 96f; float ListW => Math.Min(286 * U * Ink.Scale, Width * 0.38f); string Key(Doc d) => Pack + "|" + d.Id;
        /// Порожні поля документа, які варто заповнити.
        public List<Spot> Empty(Doc d) => d != null && made.TryGetValue(Key(d), out var c) && c.P != null ? c.P.SelectMany(p => p.Spots).Where(s => s.Value == "" && s.Hint != "").GroupBy(s => s.Key).Select(g => g.First()).ToList() : new List<Spot>();
        public void Stale() { foreach (var c in made.Values) { c.Old = true; c.Ver++; } if (Visible) idle.Start(); Invalidate(); }
        static void Drop(Cache c) { if (c.P != null) foreach (var p in c.P) p.Free(); c.P = null; }
        protected override void Dispose(bool d) { if (d) { idle.Dispose(); foreach (var c in made.Values) Drop(c); } base.Dispose(d); }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible) idle.Start(); else Close0(false); }
        /// Складає один документ, найближчий до видимого. false – усе готово.
        bool Next() { var d = All.Where(q => !made.TryGetValue(Key(q), out var c) || c.Old).OrderBy(q => q.Id == Sel ? 0 : 1).ThenBy(q => tops.TryGetValue(q.Id, out var t) ? Math.Abs(t - pageY) : 1e6).FirstOrDefault(); if (d == null || Make == null) return false; if (Ask(d)) return made.Values.Any(c => c.Busy) ? false : true; Build(d); Invalidate(); if (d.Id == Sel) Changed?.Invoke(); return true; }
        /// Замовляє документ у фоні. Поки він складається, на екрані лишається попередній.
        bool Ask(Doc d)
        {
            if (Later == null || still) return false; if (made.Values.Any(q => q.Busy)) return true; if (!made.TryGetValue(Key(d), out var c)) made[Key(d)] = c = new Cache(); int ver = c.Ver; float u = U, k = Ink.Scale; c.Busy = true;
            bool went = Later(d.Id, l => Leaves(l, u, k), o => { c.Busy = false; if (IsDisposed) { if (o is List<Leaf> x) foreach (var p in x) p.Free(); return; } if (o is List<Leaf> now) { Drop(c); c.P = now; c.Old = c.Ver != ver; c.Bad = 0; } else if (++c.Bad > 2) { c.Old = false; c.P = c.P ?? new List<Leaf>(); } if (Visible) idle.Start(); Invalidate(); if (d.Id == Sel) Changed?.Invoke(); });
            if (!went) c.Busy = false; return went;
        }
        /// Чи складається зараз щось у фоні.
        public bool Working => made.Values.Any(c => c.Busy) || Visible && All.Any(q => !made.TryGetValue(Key(q), out var c) || c.Old);
        bool still; public void Finish() { still = true; try { while (Next()) { } } finally { still = false; } }
        void Build(Doc d)
        {
            if (!made.TryGetValue(Key(d), out var c)) made[Key(d)] = c = new Cache(); Drop(c); c.Old = false; c.P = Leaves(Make(d), U, Ink.Scale);
        }
        static List<Leaf> Leaves(List<Bitmap> made, float U, float k)
        {
            var o = new List<Leaf>(); foreach (var b in made) using (b) { int w = (int)Math.Min(b.Width, (b.Width > b.Height ? 1250 : 900) * Math.Max(1, U)), h = b.Height * w / b.Width, tw = (int)(110 * U * k * (b.Width > b.Height ? 1 : 0.82f)), th = Math.Max(1, b.Height * tw / b.Width); o.Add(new Leaf { B = Fit(b, w, h), Thumb = Fit(b, tw, th), W = b.Width, H = b.Height, Spots = b.Tag as List<Spot> ?? new List<Spot>() }); } return o;
        }
        static Bitmap Fit(Bitmap b, int w, int h) { var o = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format24bppRgb); using (var g = System.Drawing.Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; using (var a = new System.Drawing.Imaging.ImageAttributes()) { a.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a); } } return o; }

        protected override void OnMouseWheel(MouseEventArgs e) { Close0(true); if (e.X < ListW) listY = Math.Max(0, Math.Min(Math.Max(0, listH - Height + 20 * U), listY - e.Delta * 0.6f)); else Scroll0(pageY - e.Delta * 0.9f); Invalidate(); }
        void Scroll0(float y) { pageY = Math.Max(0, Math.Min(Math.Max(0, pageH - Height + 20 * U), y)); var at = All.Where(d => tops.ContainsKey(d.Id) && tops[d.Id] <= pageY + Height * 0.35f).LastOrDefault(); if (at != null && at.Id != Sel) { Sel = at.Id; See(); Changed?.Invoke(); } Invalidate(); }
        /// Мініатюра вибраного документа має бути на видноті.
        void See() { int i = All.FindIndex(d => d.Id == Sel) / 2; float h = Cell, y = 62 * U * Ink.Scale + i * h; if (y - listY < 50 * U) listY = Math.Max(0, y - 60 * U); else if (y + h - listY > Height) listY = y + h - Height + 10 * U; }
        float Cell => 176 * U * Ink.Scale;
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); Close0(true); Focus(); var h = hits.LastOrDefault(x => x.r.Contains(e.Location)); if (h.what == "pack") { if (h.id != Pack) Packed?.Invoke(h.id); return; } if (h.what == "tick") { Tick?.Invoke(h.id); return; } if (h.what == "doc") { Go(h.id); return; }
            if (e.X < ListW) return; var s = spots.Where(x => RectangleF.Inflate(x.r, 3 * U, 3 * U).Contains(e.Location)).OrderBy(x => x.r.Width * x.r.Height).FirstOrDefault(); if (s.s == null) return; if (s.s.Key == "firm") { Press?.Invoke("firm"); return; } Open0(s.s, s.r);
        }
        void Open0(Spot s, RectangleF r)
        {
            editing = s; box = new TextBox { Text = s.Value, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", Math.Max(9f, r.Height * 0.5f / U * 0.75f > 14 ? 14 : 10.5f)), BackColor = Ink.Field, ForeColor = Ink.Text, AccessibleName = s.Hint }; box.Width = (int)Math.Max(90 * U, Math.Min(r.Width, 420 * U)); box.Location = new Point((int)Math.Min(r.X - 3, Width - box.Width - 8), (int)(r.Y - 2)); box.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Close0(true); Focus(); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Close0(false); Focus(); } }; box.LostFocus += (o, e) => Close0(true); Controls.Add(box); box.Focus(); box.SelectAll();
        }
        public void Press0(string key) { var s = spots.FirstOrDefault(x => x.s.Key == key); if (s.s != null) Open0(s.s, s.r); }
        /// Для перевірки без миші.
        public bool Type0(string key, string value) => Edit?.Invoke(key, value) == true;
        void Close0(bool keep) { if (box == null) return; var b = box; var s = editing; box = null; editing = null; string v = b.Text.Trim(); Controls.Remove(b); b.Dispose(); if (keep && s != null && v != s.Value) Edit?.Invoke(s.Key, v); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); var h = hits.LastOrDefault(x => x.r.Contains(e.Location)); string now = h.what == null ? null : h.what + h.id; var s = h.what == null && e.X >= ListW ? spots.Where(x => x.r.Contains(e.Location)).OrderBy(x => x.r.Width * x.r.Height).FirstOrDefault().s : null; if (s != null) now = "s" + s.Key; if (now != lit) { lit = now; Invalidate(); } Cursor = h.what != null || s?.Key == "firm" ? Cursors.Hand : s != null ? Cursors.IBeam : Cursors.Default;
        }
        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || k == Keys.PageUp || k == Keys.PageDown || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int i = All.FindIndex(d => d.Id == Sel), d0 = e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.Up ? -1 : 0; if (d0 != 0 && All.Count > 0) Go(All[Math.Max(0, Math.Min(All.Count - 1, i + d0))].Id); else if (e.KeyCode == Keys.Space) Tick?.Invoke(Sel); else if (e.KeyCode == Keys.PageDown) Scroll0(pageY + Height * 0.85f); else if (e.KeyCode == Keys.PageUp) Scroll0(pageY - Height * 0.85f); }
        public void Go(string id) { Sel = id; var d = Now; if (d != null && (!made.TryGetValue(Key(d), out var c) || c.Old)) { if (!Ask(d)) Build(d); Measure0(); if (Visible) idle.Start(); } if (tops.TryGetValue(id, out var y)) pageY = Math.Max(0, Math.Min(Math.Max(0, pageH - Height + 20 * U), y - 12 * U)); See(); Changed?.Invoke(); Invalidate(); }

        float Left => ListW + 20 * U; float Room0 => Math.Max(50, Width - Left - 22 * U);
        (float w, float h) SizeOf(Leaf p) { float w = Math.Min(Room0, (p.W > p.H ? 1180 : 800) * U); return (w, w * p.H / p.W); }
        /// Висоти всіх аркушів; ще не складені вважаємо одним аркушем.
        void Measure0() { tops.Clear(); float y = 16 * U; foreach (var d in All) { tops[d.Id] = y; if (made.TryGetValue(Key(d), out var c) && c.P != null) { if (c.P.Count == 0) y += 90 * U; foreach (var p in c.P) y += SizeOf(p).h + 16 * U; } else y += Math.Min(Room0, 800 * U) * 1.414f + 16 * U; } pageH = y; }
        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Paper); hits.Clear(); spots.Clear(); var now = Now; if (now != null && Later != null && !still && (!made.TryGetValue(Key(now), out var nc) || nc.Old)) idle.Start(); else if (now != null && !made.ContainsKey(Key(now))) { var was = tops.TryGetValue(now.Id, out var t0) ? pageY - t0 : 0; Build(now); Measure0(); pageY = Math.Max(0, tops[now.Id] + was); if (now == All[0]) pageY = 0; idle.Start(); }
            { float was = now != null && tops.TryGetValue(now.Id, out var t0) ? pageY - t0 : 0; Measure0(); if (now != null) pageY = Math.Max(0, tops[now.Id] + was); }
            float u = U, k = u * Ink.Scale, lw = ListW; using (var st = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter }) using (var text = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var small = new Font("Segoe UI", Font.Size * 0.92f))
            {
                // Аркуші.
                bool sharpened = false, more = false; g.SetClip(new RectangleF(lw, 0, Width - lw, Height)); foreach (var d in All)
                {
                    float y = tops[d.Id] - pageY; if (!made.TryGetValue(Key(d), out var c) || c.P == null) { float w = Math.Min(Room0, 800 * u), h = w * 1.414f; if (y < Height && y + h > 0) { Ink.Card(g, new RectangleF(Left + (Room0 - w) / 2, y, w, h), 3 * u, Color.White, u); g.DrawString(d.Name + "\nскладається…", bold, Brushes.Gray, new RectangleF(Left, Math.Max(y, 0), Room0, Math.Min(h, Height)), st); } continue; }
                    if (c.P.Count == 0 && y < Height && y > -90 * u) g.DrawString(d.Name + ": ще немає даних. Постав на плані розетки, світло й щит.", Font, soft, new RectangleF(Left, y, Room0, 80 * u), st); foreach (var p in c.P) { var (w, h) = SizeOf(p); var r = new RectangleF(Left + (Room0 - w) / 2, y, w, h); if (r.Bottom > 0 && r.Y < Height) { Ink.Card(g, r, 3 * u, Color.White, u); g.InterpolationMode = InterpolationMode.HighQualityBilinear; int cw0 = (int)Math.Round(w), ch0 = (int)Math.Round(h); if (p.B.Width > w * 1.04f && (p.Crisp == null || p.Crisp.Width != cw0)) { if (sharpened) more = true; else { p.Crisp?.Dispose(); p.Crisp = Fit(p.B, cw0, ch0); sharpened = true; } } if (p.Crisp != null && p.Crisp.Width == cw0) g.DrawImage(p.Crisp, (float)Math.Round(r.X), (float)Math.Round(r.Y)); else g.DrawImage(p.B, r); float z = w / p.W; foreach (var s in p.Spots) { var q = new RectangleF(r.X + s.R.X * z, r.Y + s.R.Y * z, s.R.Width * z, s.R.Height * z); spots.Add((q, s, d.Id)); if (lit == "s" + s.Key) using (var pen = new Pen(Color.FromArgb(11, 100, 112), 1.4f * u)) using (var path = Ink.Round(RectangleF.Inflate(q, 3 * u, 1 * u), 4 * u)) g.DrawPath(pen, path); } } y += h + 16 * u; }
                }
                g.ResetClip(); if (more && IsHandleCreated) BeginInvoke(new Action(Invalidate));
                // Мініатюри.
                using (var b = new SolidBrush(Ink.Panel)) g.FillRectangle(b, 0, 0, lw, Height); using (var p = new Pen(Ink.Line, u)) g.DrawLine(p, lw, 0, lw, Height); float top = 56 * k, cw = (lw - 42 * u) / 2, ch = Cell, y0 = top + 8 * k - listY; g.SetClip(new RectangleF(0, top, lw, Height - top)); for (int i = 0; i < All.Count; i++)
                {
                    var d = All[i]; var r = new RectangleF(14 * u + i % 2 * (cw + 14 * u), y0 + i / 2 * ch, cw, ch - 40 * k); if (r.Bottom + 40 * k < top || r.Y > Height) continue; bool sel = d == now, on = On.Contains(d.Id); using (var path = Ink.Round(r, 9 * u)) { using (var b = new SolidBrush(sel ? Ink.Dark ? Color.FromArgb(40, 78, 82) : Color.FromArgb(207, 227, 227) : lit == "doc" + d.Id ? Ink.Line : Ink.Paper)) g.FillPath(b, path); if (sel) using (var p = new Pen(Ink.Petrol, 2 * u)) g.DrawPath(p, path); }
                    hits.Add((new RectangleF(r.X, r.Y, r.Width, ch - 4 * k), "doc", d.Id)); var t = made.TryGetValue(Key(d), out var c) && c.P?.Count > 0 ? c.P[0].Thumb : null; if (t != null) { float z = Math.Min((r.Width - 16 * u) / t.Width, (r.Height - 14 * u) / t.Height); var q = new RectangleF(r.X + (r.Width - t.Width * z) / 2, r.Y + (r.Height - t.Height * z) / 2, t.Width * z, t.Height * z); if (c.P.Count > 1) { g.FillRectangle(Brushes.White, q.X + 4 * u, q.Y + 4 * u, q.Width, q.Height); using (var p = new Pen(Ink.Edge, u * 0.7f)) g.DrawRectangle(p, q.X + 4 * u, q.Y + 4 * u, q.Width, q.Height); } g.DrawImage(t, q); using (var p = new Pen(Ink.Line, u)) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height); if (!on) using (var b = new SolidBrush(Color.FromArgb(170, Ink.Paper))) g.FillRectangle(b, q); }
                    float s = 17 * k; var box = new RectangleF(r.X + 6 * u, r.Y + 6 * u, s, s); hits.Add((RectangleF.Inflate(box, 6 * u, 6 * u), "tick", d.Id)); using (var path = Ink.Round(box, 4 * u)) { using (var b = new SolidBrush(on ? Ink.Petrol : Ink.Field)) g.FillPath(b, path); using (var p = new Pen(on ? Ink.Petrol : Ink.Edge, 1.2f * u)) g.DrawPath(p, path); } if (on) using (var p = new Pen(Ink.OnPetrol, 2 * u) { LineJoin = LineJoin.Round }) g.DrawLines(p, new[] { new PointF(box.X + s * 0.22f, box.Y + s * 0.52f), new PointF(box.X + s * 0.43f, box.Y + s * 0.72f), new PointF(box.X + s * 0.78f, box.Y + s * 0.3f) });
                    g.DrawString(d.Name, small, sel ? text : soft, new RectangleF(r.X - 4 * u, r.Bottom + 2 * u, r.Width + 8 * u, 36 * k), new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord });
                }
                listH = top + 8 * k + (All.Count + 1) / 2 * ch; g.ResetClip(); var bar = new RectangleF(12 * u, 12 * k, lw - 24 * u, 36 * k); using (var path = Ink.Round(bar, 9 * u)) using (var b = new SolidBrush(Ink.Line)) g.FillPath(b, path); float x = bar.X + 3 * u; var ws = Packs.Select(p => g.MeasureString(p.name, bold).Width + 10 * u).ToArray(); float sc = (bar.Width - 6 * u) / ws.Sum(); for (int i = 0; i < Packs.Length; i++) { var q = new RectangleF(x, bar.Y + 3 * u, ws[i] * sc, bar.Height - 6 * u); hits.Add((q, "pack", Packs[i].id)); bool on = Packs[i].id == Pack; if (on) using (var path = Ink.Round(q, 7 * u)) using (var b = new SolidBrush(Ink.Field)) g.FillPath(b, path); g.DrawString(Packs[i].name, on ? bold : Font, text, q, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }); x += q.Width; }
            }
        }
    }

    partial class RoomPage
    {
        public readonly DocsView Docs = new DocsView { Dock = DockStyle.Fill, Visible = false }; public string Pack = "client";
        static readonly Dictionary<string, string[]> Sets = new Dictionary<string, string[]> { ["client"] = new[] { "title", "offer", "estimate", "contract", "general", "light", "memo" }, ["work"] = new[] { "title", "list", "notes", "general", "plans", "light", "lamps", "heat", "heats", "loads", "boards", "joints", "cables", "faults", "boxes", "reserve", "spec", "legend", "labels" }, ["end"] = new[] { "hidden", "hiddenpics", "passport", "insul", "loop", "rcd", "earth", "handover", "done", "memo" } };
        List<Doc> PackOf(string pack) { var all = DocList(); return Sets[pack].Select(id => all.FirstOrDefault(d => d.Id == id)).Where(d => d != null).ToList(); }
        /// Відкриває документ у тому пакеті, де він є.
        public void GoDoc(string id) { if (!Sets[Pack].Contains(id)) { Pack = Sets.First(q => q.Value.Contains(id)).Key; FillDocs(); } Docs.Go(id); }
        /// Наповнення для знімків: світло сіткою, короб, тепла підлога, колектор.
        public void Demo5() { bool first = true; foreach (var r in net.Rooms.Where(r => r.Loop > 2).ToList()) { r.Edit(() => { r.Marks.RemoveAll(Ceiling.IsLight); r.Ceil = "gyp"; r.Drop = 6; foreach (var q in Ceiling.Grid(r, 630)) { var m = new Mark { Kind = "Світильник", Fit = "spot", Lamp = "led", Watts = 7, Temp = 4000 }; r.Put(m, q); r.Marks.Add(m); } Control0.Auto(r, net.Rooms); if (first) { var b = r.Box(); r.Up.Add(new Piece { Id = 1, Kind = "level", X = 0, Y = 0, W = b.size.X, D = 0.5, H = 12 }); r.Down.Add(new Piece { Id = 1, Kind = "heat", Way = "water", X = 0, Y = 0, W = b.size.X, D = b.size.Y }); Heat.Sync(r); } }); first = false; } Manifold(); Fresh(); Tools(); Side(); }
        bool On(Doc d) => set.Skip == null || !set.Skip.Contains(Pack + ":" + d.Id);
        void TickDoc(string id) { var l = set.Skip ?? new List<string>(); string k = Pack + ":" + id; if (!l.Remove(k)) l.Add(k); Settings(() => set.Skip = l.Count == 0 ? null : l); Docs.On = new HashSet<string>(Docs.All.Where(On).Select(d => d.Id)); Docs.Invalidate(); Side(); }
        void FillDocs() { Docs.Pack = Pack; Docs.All = net == null ? new List<Doc>() : PackOf(Pack); Docs.On = new HashSet<string>(Docs.All.Where(On).Select(d => d.Id)); if (!Docs.All.Any(d => d.Id == Docs.Sel)) Docs.Go(Docs.All.FirstOrDefault()?.Id ?? "title"); Docs.Stale(); }

        /// Підставляє поля, які можна змінити на аркуші: дані клієнта, ціни, порожні рядки бланків.
        Pages Filled(Doc d)
        {
            var p = d.Text(); var d0 = Deal0; foreach (var b in p)
            {
                if (b.Kind == "field" && !Inlay.Is(b.Right))
                {
                    if (b.Text == "Адреса") b.Right = Inlay.Of("address", set.Address, "впиши адресу"); else if (b.Text == "Замовник") b.Right = Inlay.Of("client", set.Client, "впиши замовника"); else if (b.Text == "Дата початку робіт") b.Right = Inlay.Of("start", d0.Start); else if (b.Text == "Дата закінчення робіт") b.Right = Inlay.Of("end", d0.End); else if (b.Text == "Дата" && d.Id == "contract") b.Right = Inlay.Of("date", d0.Date, "впиши дату"); else if (b.Text == "Виконавець" && Firm.Me.Name == "") b.Right = Inlay.Of("firm", "", "впиши назву фірми");
                    else if (b.Right == "") { string k = d.Id + ":" + b.Text; b.Right = Inlay.Of("free:" + k, d0.Free != null && d0.Free.TryGetValue(k, out var v) ? v : ""); }
                }
                if (b.Kind == "table") { int name = Array.IndexOf(b.Cols, "Назва"), price = Array.IndexOf(b.Cols, "Ціна, грн"); if (name >= 0 && price >= 0) foreach (var r in b.Rows.Where(r => r[0] != "∑")) r[price] = Inlay.Of("price:" + r[name], r[price], "впиши ціну"); if (d.Measured) b.Blank = true; }
            }
            return p;
        }
        bool EditSlot(string key, string v)
        {
            if (key.StartsWith("price:")) { string n = key.Substring(6); double? q = v == "" ? 0 : Ink.Number(v.Replace("\u00a0", "").Replace(" ", "")); if (q == null || q < 0) { Say?.Invoke("Ціна: впиши число"); return false; } var own = set.Extras?.FirstOrDefault(x => x.Name == n); if (own != null) Settings(() => own.Price = q.Value); else { if (q > 0) Firm.Me.Prices[n] = q.Value; else Firm.Me.Prices.Remove(n); Try(() => Firm.Me.Save()); } }
            else Settings(() => { switch (key) { case "address": set.Address = v; break; case "client": set.Client = v; break; case "start": Deal0.Start = v; break; case "end": Deal0.End = v; break; case "date": Deal0.Date = v; break; case "pn": { var m = System.Text.RegularExpressions.Regex.Match(v, @"^\s*№?\s*([^,]*?)\s*(?:,\s*версія\s*(.*))?$"); Deal0.Number = m.Groups[1].Value; if (m.Groups[2].Value != "") Deal0.Version = m.Groups[2].Value.Trim(); break; } default: if (key.StartsWith("free:")) { if (Deal0.Free == null) Deal0.Free = new Dictionary<string, string>(); if (v == "") Deal0.Free.Remove(key.Substring(5)); else Deal0.Free[key.Substring(5)] = v; } break; } });
            Docs.Stale(); Side(); return true;
        }

        void DocsSide(Fields f, Doc d)
        {
            f.Text(d.Name, true, null); f.Text(d.What, false, null); if (d.Measured) f.Text("Програма готує бланк: виміряні числа вписує електролабораторія. Вигадувати їх не можна.", false, Ink.Alert); var empty = Docs.Empty(d); if (empty.Count > 0) { int price = empty.Count(s => s.Key.StartsWith("price:")); var l = empty.Where(s => !s.Key.StartsWith("price:")).Select(s => s.Hint.Replace("впиши ", "")).ToList(); if (price > 0) l.Add("цін – " + price); f.Text("Не заповнено: " + string.Join(", ", l) + ". Клацни жовте поле на аркуші.", false, Ink.Alert); }
            f.Add(Btn("Дані клієнта й фірми…", AskClient)); if (d.Id == "estimate" || d.Id == "offer" || d.Id == "contract" || d.Id == "done") { var m = Money(); if (m.sum > 0) f.Row("Разом", Papers.Uah(m.sum) + " грн"); f.Add(Btn("Ціни й свої роботи…", AskPrices)); f.Add(Btn("Забрати ціни з Excel…", TakePrices)); f.Num("Знижка, %", Deal0.Off, 0, 90, v => { Settings(() => Deal0.Off = v); Docs.Stale(); }, "0.#"); } if (d.Id == "contract") { f.Text("Це зразок. Перед підписанням покажи договір юристу.", false, Ink.Alert); f.Add(Btn("За своїм шаблоном Word…", OwnForm)); } if (d.Id == "plans" || d.Id == "general") f.Add(Btn("План кімнати у DXF", () => Export("План.dxf", "DXF|*.dxf", p => File.WriteAllText(p, room.Dxf(), System.Text.Encoding.ASCII))));
            string nm = d.Name.Replace("«", "").Replace("»", "").Replace("–", "-"); f.Text("Лише цей документ", true, null); f.Add(Btn("Зберегти у PDF", () => Behind(nm + ".pdf", "PDF|*.pdf", q => q.OnePdf(q.DocOf(d.Id))))); f.Add(Btn("Відкрити у Word", () => Behind(nm + ".docx", "Word|*.docx", q => q.WordOf(new List<Doc> { q.DocOf(d.Id) })))); if (d.Text != null && d.Text().Any(x => x.Kind == "table")) f.Add(Btn("Відкрити в Excel", () => Behind(nm + ".xlsx", "Excel|*.xlsx", q => Xlsx.Make(new[] { (nm, q.Filled(q.DocOf(d.Id))) }))));
            var on = PackOf(Pack).Where(On).ToList(); string pack = DocsView.Packs.First(q => q.id == Pack).name; f.Text($"Увесь пакет «{pack}»", true, null); f.Text("Галочка на мініатюрі – що ввійде. Аркуші нумеруються самі.", false, null); f.Add(Btn($"Зберегти пакет у PDF: {on.Count}", () => Behind(pack + ".pdf", "PDF|*.pdf", q => q.PackPdf()), true, on.Count > 0)); f.Add(Btn("Пакет у Word", () => Behind(pack + ".docx", "Word|*.docx", q => q.WordOf(q.PackOf(q.Pack).Where(q.On).ToList())), false, on.Count > 0)); f.Add(Btn("Таблиці в Excel", () => Behind("Таблиці.xlsx", "Excel|*.xlsx", q => q.ExcelAll()), false, net.Lines.Count > 0));
        }
        /// Відкриває файл програмою, яка за нього відповідає на цьому комп'ютері.
        void Launch(string path) { if (Quiet) return; try { System.Diagnostics.Process.Start(path); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException || e is FileNotFoundException) { Say?.Invoke("Збережено, але програми для цього файлу на комп'ютері немає: " + Path.GetFileName(path)); } }
        public static bool Quiet;
        /// Документи одним файлом Word.
        public byte[] WordOf(List<Doc> docs)
        {
            var parts = docs.Where(d => !Bare(d)).Select(d => new WordPack.Part { Name = d.Name, Text = d.Text != null ? d.Id == "list" ? DocIndex(docs.Select(q => (q.Name, 0, 0)).ToList()) : Filled(d) : null, Pics = d.Text == null ? d.Sheets().Select(Press).Select(l => l.Jpg).ToList() : null }).ToList(); return WordPack.Make(parts, J(Firm.Me.Name, Cur?.Title ?? room.Title, ProjectNo), Today);
        }
        /// Поля, які розуміє свій шаблон.
        public Dictionary<string, string> Marks0() { var f = Firm.Me; var m = Money(); var d = Deal0; return new Dictionary<string, string> { ["фірма"] = f.Name, ["код фірми"] = f.Code, ["адреса фірми"] = f.Address, ["телефон фірми"] = f.Phone, ["пошта фірми"] = f.Mail, ["iban"] = f.Iban, ["банк"] = f.Bank, ["підписує"] = f.Person, ["посада"] = f.Post, ["замовник"] = set.Client, ["код замовника"] = d.Code, ["телефон замовника"] = d.Phone, ["об'єкт"] = Cur?.Title ?? room.Title, ["адреса"] = set.Address, ["номер договору"] = d.No, ["дата договору"] = d.Date, ["номер проєкту"] = NumberOf, ["дата"] = Today, ["початок"] = d.Start, ["закінчення"] = d.End, ["днів"] = d.Days, ["передоплата"] = d.Ahead.ToString("0") + "%", ["гарантія"] = d.Guard.ToString("0"), ["сума"] = m.sum > 0 ? Papers.Uah(m.sum) + " грн" : "", ["сума словами"] = m.sum > 0 ? Papers.Words(m.sum) : "", ["площа"] = Dec(net.Rooms.Where(r => !r.Yard).Sum(r => r.Area)) + " м²", ["потужність"] = Net.Kw(net.Demand) }; }
        void OwnForm()
        {
            var v = Marks0(); if (MessageBox.Show(FindForm(), "У своєму файлі Word постав замість даних поля в подвійних дужках, наприклад {{замовник}}. Програма впише туди дані й відкриє готовий договір. Оформлення не зміниться.\n\nПоля: " + string.Join(", ", v.Keys) + ", кошторис.", "Свій шаблон", MessageBoxButtons.OKCancel) != DialogResult.OK) return; string from; using (var d = new OpenFileDialog { Title = "Твій шаблон", Filter = "Word|*.docx" }) { if (d.ShowDialog(this) != DialogResult.OK) return; from = d.FileName; }
            byte[] done = null; int n = 0; try { done = WordPack.Fill(File.ReadAllBytes(from), v, EstimateTables(new Pages()), out n); } catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { Say?.Invoke("Шаблон не відкрився. Якщо він відкритий у Word, закрий його там"); return; } if (n == 0) { Say?.Invoke("У файлі немає жодного поля в подвійних дужках, наприклад {{замовник}}"); return; } Export("Договір.docx", "Word|*.docx", p => { File.WriteAllBytes(p, done); Launch(p); });
        }
        void TakePrices()
        {
            string from; using (var d = new OpenFileDialog { Title = "Кошторис із цінами", Filter = "Excel|*.xlsx" }) { if (d.ShowDialog(this) != DialogResult.OK) return; from = d.FileName; } try { int n = PricesFrom(File.ReadAllBytes(from)); Say?.Invoke(n > 0 ? "Ціни оновлено: " + n : "У файлі немає нових цін для цього кошторису"); } catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is System.Xml.XmlException) { Say?.Invoke("Файл не відкрився. Якщо він відкритий в Excel, закрий його там"); }
        }
        public int PricesFrom(byte[] file)
        {
            int n = 0; var known = new HashSet<string>(Works().Select(w => w.name).Concat(net.Bill().Select(b => b.name))); foreach (var (name, price) in Xlsx.Prices(file)) { var own = set.Extras?.FirstOrDefault(x => x.Name == name); if (own != null) { if (Math.Abs(own.Price - price) > 0.001) { Settings(() => own.Price = price); n++; } } else if (known.Contains(name) && price >= 0 && Math.Abs(Firm.Me.Price(name) - price) > 0.001) { Firm.Me.Prices[name] = price; n++; } } if (n > 0) { Try(() => Firm.Me.Save()); Docs.Stale(); Side(); } return n;
        }
        void AskClient()
        {
            using (var f = Dialog("Дані клієнта"))
            {
                int w = LogicalToDeviceUnits(300); var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(16) }; var get = new List<Action>(); var d = Deal0; void E(string t, string v, Action<string> put) { var box = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0, 0, 14, 4) }; box.Controls.Add(new Label { Text = t, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 4, 3, 1) }); var e = new Entry(v, Font) { Width = w }; box.Controls.Add(e); p.Controls.Add(box); get.Add(() => put(e.Box.Text.Trim())); } void N(string t, double v, Action<double> put) => E(t, v.ToString("0.#").Replace('.', ','), s => { var q = Ink.Number(s); if (q >= 0) put(q.Value); });
                E("Замовник", set.Client, v => set.Client = v); E("Адреса об'єкта", set.Address, v => set.Address = v); E("Код замовника", d.Code, v => d.Code = v); E("Телефон замовника", d.Phone, v => d.Phone = v); E("Номер договору", d.No, v => d.No = v); E("Дата договору", d.Date, v => d.Date = v); E("Початок робіт", d.Start, v => d.Start = v); E("Закінчення робіт", d.End, v => d.End = v); E("Робочих днів", d.Days, v => d.Days = v); N("Передоплата, %", d.Ahead, v => d.Ahead = Math.Min(100, v)); N("Гарантія, місяців", d.Guard, v => d.Guard = v); E("Номер проєкту", NumberOf, v => d.Number = v); E("Версія проєкту", d.Version, v => d.Version = v);
                var firm = Btn("Реквізити фірми…", AskFirm); p.Controls.Add(firm); var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Зберегти", () => f.DialogResult = DialogResult.OK, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; if (f.ShowDialog(FindForm()) != DialogResult.OK) return; Settings(() => { foreach (var a in get) a(); }); Docs.Stale(); Side();
            }
        }
    }
}
