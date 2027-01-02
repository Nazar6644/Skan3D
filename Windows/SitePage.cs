using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Skan3D
{
    /// Хід робіт на об'єкті: етапи по кімнатах, нотатки, фото й виміри. Ті самі, що на телефоні.
    class WorkView : Control
    {
        public Work W; public Net Net; public string Dir = ""; public int Stage = 2; public string Sel = ""; public event Action Changed; public event Action<string> Open; public Func<List<(string title, string text, string id)>> Clash;
        readonly List<(RectangleF r, string id)> hits = new List<(RectangleF, string)>(); readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>(); readonly HashSet<string> asked = new HashSet<string>(); float scroll, tall; string hot;
        public WorkView() { DoubleBuffered = true; Gpu.Take(this); ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; AccessibleName = "Роботи"; }
        protected override void Dispose(bool d) { if (d) foreach (var t in thumbs.Values) t?.Dispose(); base.Dispose(d); }
        public void Show0(Work w, Net n, string dir) { foreach (var k in thumbs.Where(x => x.Value == null).Select(x => x.Key).ToList()) { thumbs.Remove(k); asked.Remove(k); } if (dir != Dir) { foreach (var t in thumbs.Values) t?.Dispose(); thumbs.Clear(); asked.Clear(); scroll = 0; Sel = ""; } W = w; Net = n; Dir = dir; Invalidate(); }
        public void Go(string id) { Sel = id; var h = hits.FirstOrDefault(q => q.id == id).r; if (h.Height > 0 && (h.Bottom > Height || h.Top < 0)) scroll = Math.Max(0, Math.Min(Math.Max(0, tall - Height), scroll + h.Top - Height / 3f)); Invalidate(); Changed?.Invoke(); }
        string At(Point p) => hits.LastOrDefault(h => h.r.Contains(p)).id;
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var h = At(e.Location); if (h != hot) { hot = h; Cursor = h == null ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = null; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button != MouseButtons.Left) return; var h = At(e.Location); if (h != null && h.StartsWith("s:")) Stage = int.Parse(h.Substring(2)); Sel = h ?? ""; Invalidate(); Changed?.Invoke(); }
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); if (Sel != "") Open?.Invoke(Sel); }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll = Math.Max(0, Math.Min(Math.Max(0, tall - Height), scroll - e.Delta * 0.6f)); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { using var g = Gpu.Begin(this, e); Draw(g); }

        public static string When(long t) { var d = new DateTime(1970, 1, 1).AddMilliseconds(Math.Abs(t)).ToLocalTime(); return d.Date == DateTime.Today ? "сьогодні, " + d.ToString("HH:mm") : d.ToString("dd.MM.yyyy"); }
        public static string NameOf(Net n, string room) => n?.Rooms.FirstOrDefault(r => Net.DirOf(r) == room)?.Title ?? "";
        /// Мініатюра читається у фоні: сторінка відкривається одразу.
        Bitmap Thumb(string file)
        {
            if (thumbs.TryGetValue(file, out var b)) return b; if (!asked.Add(file)) return null; string f = Path.Combine(Dir, Client.Safe(file)); if (!File.Exists(f)) { asked.Remove(file); return null; } Bitmap Load() { try { return Small(f, 360); } catch (Exception e) when (e is IOException || e is ArgumentException || e is OutOfMemoryException || e is UnauthorizedAccessException) { return null; } }
            if (!RoomPage.Swift || !IsHandleCreated) return thumbs[file] = Load(); string dir = Dir; Task.Run(() => { var t = Load(); try { BeginInvoke(new Action(() => { if (dir == Dir && !IsDisposed) { thumbs[file] = t; Invalidate(); } else t?.Dispose(); })); } catch (InvalidOperationException) { t?.Dispose(); } }); return null;
        }
        /// Зменшене фото, повернуте так, як його знімали.
        public static Bitmap Small(string file, int side)
        {
            using (var s = new MemoryStream(File.ReadAllBytes(file))) using (var b = Image.FromStream(s)) { try { const int Turn = 0x0112; if (b.PropertyIdList.Contains(Turn)) { int o = b.GetPropertyItem(Turn).Value[0]; if (o == 3) b.RotateFlip(RotateFlipType.Rotate180FlipNone); else if (o == 6) b.RotateFlip(RotateFlipType.Rotate90FlipNone); else if (o == 8) b.RotateFlip(RotateFlipType.Rotate270FlipNone); } } catch (Exception e) when (e is ArgumentException || e is NotImplementedException) { }
                double k = Math.Min(1, side / (double)Math.Max(b.Width, b.Height)); var t = new Bitmap(Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))); using (var g = System.Drawing.Graphics.FromImage(t)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, t.Width, t.Height); } return t; }
        }

        public void Draw(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit; g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.Clear(Ink.Paper); hits.Clear(); float u = DeviceDpi / 96f * Ink.Scale, m = 20 * u, wide = Math.Min(Width - 2 * m, 1180 * u), x0 = m, y = m - scroll, H = Font.Height;
            using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var big = new Font("Segoe UI Semibold", Font.Size * 1.35f)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) using (var line = new Pen(Ink.Line, u))
            {
                if (W == null || Net == null) { using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("Відкрий проєкт із кімнатами: тут видно, що вже зроблено на об'єкті.", Font, soft, ClientRectangle, s); return; }
                void Frame(RectangleF r, string id, bool card = true) { if (card) Ink.Card(g, r, 10 * u, Ink.Field, u); if (id == null) return; hits.Add((r, id)); if (Sel == id || hot == id) using (var p = Ink.Round(r, 10 * u)) using (var pen = new Pen(Sel == id ? Ink.Tape : Ink.Line, Sel == id ? 2.5f * u : 1.5f * u)) g.DrawPath(pen, p); }
                void Bar(RectangleF r, double k, Color c) { using (var b = new SolidBrush(Ink.Line)) using (var p = Ink.Round(r, r.Height / 2)) g.FillPath(b, p); if (k > 0) using (var b = new SolidBrush(c)) using (var p = Ink.Round(new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * (float)Math.Min(1, k)), r.Height), r.Height / 2)) g.FillPath(b, p); }
                void Head(string a, string b = "") { y += 10 * u; g.DrawString(a, big, t, x0 - 3 * u, y); if (b != "") g.DrawString(b, Font, soft, x0 + g.MeasureString(a, big).Width + 8 * u, y + big.Height - H - 2 * u); y += big.Height + 8 * u; }
                var dots = Net.Dots.Where(Pocket.Counts).ToList();

                // Розбіжності – найперше: без рішення людини вони не зникнуть.
                var clash = Clash?.Invoke() ?? new List<(string, string, string)>(); if (clash.Count > 0) { Head("Одне місце змінили двічі", "вибери, як правильно"); foreach (var c in clash) { var r = new RectangleF(x0, y, wide, H * 2 + 18 * u); Frame(r, "c:" + c.id); using (var b = new SolidBrush(Ink.Alert)) g.FillRectangle(b, r.X, r.Y + 10 * u, 3 * u, r.Height - 20 * u); g.DrawString(c.title, bold, t, new RectangleF(r.X + 14 * u, r.Y + 9 * u, r.Width - 24 * u, H + 2), cut); g.DrawString(c.text, Font, soft, new RectangleF(r.X + 14 * u, r.Y + 9 * u + H, r.Width - 24 * u, H + 2), cut); y += r.Height + 8 * u; } }

                Head("Етапи", dots.Count == 0 ? "точок на плані ще немає" : ""); float gap = 10 * u, cw = (wide - 4 * gap) / 5, ch = H * 2 + 40 * u; for (int i = 0; i < 5; i++) { int n = dots.Count(d => W.Is(Net.WayKey(d), i)); var r = new RectangleF(x0 + i * (cw + gap), y, cw, ch); Frame(r, "s:" + i); if (i == Stage) using (var p = Ink.Round(r, 10 * u)) using (var pen = new Pen(Ink.Petrol, 2 * u)) g.DrawPath(pen, p); g.DrawString(Work.Stages[i], bold, t, new RectangleF(r.X + 12 * u, r.Y + 9 * u, r.Width - 20 * u, H + 2), cut); g.DrawString($"{n} з {dots.Count}", Font, soft, new RectangleF(r.X + 12 * u, r.Y + 9 * u + H, r.Width - 20 * u, H + 2), cut); Bar(new RectangleF(r.X + 12 * u, r.Bottom - 16 * u, r.Width - 24 * u, 6 * u), dots.Count == 0 ? 0 : n / (double)dots.Count, n == dots.Count && n > 0 ? Ink.GoodText : Ink.Petrol); } y += ch + 12 * u;
                var rooms = Net.Rooms.Where(r => dots.Any(d => d.R == r)).OrderBy(r => r.Floor).ThenBy(r => r.Title).ToList(); if (rooms.Count > 0)
                {
                    float rh = H + 16 * u, first = Math.Max(170 * u, wide * 0.24f), col = (wide - first - 12 * u) / 5; var box = new RectangleF(x0, y, wide, rooms.Count * rh + 8 * u); Ink.Card(g, box, 10 * u, Ink.Field, u); float yy = y + 4 * u; foreach (var q in rooms)
                    {
                        var own = dots.Where(d => d.R == q).ToList(); g.DrawString(q.Title, bold, t, new RectangleF(x0 + 14 * u, yy + 8 * u, first - 16 * u, H + 2), cut);
                        for (int i = 0; i < 5; i++) { int n = own.Count(d => W.Is(Net.WayKey(d), i)); var c = new RectangleF(x0 + first + i * col, yy + 2 * u, col - 6 * u, rh - 4 * u); string id = $"r:{i}:{Net.DirOf(q)}"; hits.Add((c, id)); if (Sel == id || hot == id) using (var p = Ink.Round(c, 7 * u)) using (var b = new SolidBrush(Ink.Panel)) g.FillPath(b, p); if (Sel == id) using (var p = Ink.Round(c, 7 * u)) using (var pen = new Pen(Ink.Tape, 2 * u)) g.DrawPath(pen, p); string s = $"{n} з {own.Count}"; float sw = g.MeasureString("99 з 99", Font).Width + 4 * u; using (var b = new SolidBrush(n == own.Count ? Ink.GoodText : n == 0 ? Ink.Soft : Ink.Text)) g.DrawString(s, n == own.Count ? bold : Font, b, c.X + 6 * u, yy + 8 * u); if (c.Width > sw + 40 * u) Bar(new RectangleF(c.X + sw + 8 * u, yy + rh / 2 - 2.5f * u, c.Width - sw - 20 * u, 5 * u), n / (double)own.Count, n == own.Count ? Ink.GoodText : Ink.Petrol); }
                        yy += rh; if (q != rooms.Last()) g.DrawLine(line, x0 + 14 * u, yy, x0 + wide - 14 * u, yy);
                    }
                    y += box.Height + 10 * u;
                }

                int open = W.notes.Count(n => !W.Shut(n.id)); Head("Нотатки з об'єкта", W.notes.Count == 0 ? "" : open == 0 ? "усе зроблено" : $"не закрито: {open}"); if (W.notes.Count == 0) { g.DrawString("Записані на телефоні зауваження й побажання клієнта з'являться тут і на плані.", Font, soft, x0, y); y += H + 10 * u; }
                float nx = x0, nw = (wide - 2 * gap) / 3, nh = H * 4 + 30 * u; int k = 0; foreach (var n in W.notes.OrderBy(n => W.Shut(n.id)).ThenByDescending(n => n.t))
                {
                    var r = new RectangleF(x0 + k % 3 * (nw + gap), y, nw, nh); Frame(r, "n:" + n.id); bool shut = W.Shut(n.id); float d = 18 * u; var c = new RectangleF(r.X + 12 * u, r.Y + 12 * u, d, d); using (var pen = new Pen(shut ? Ink.GoodText : Ink.Edge, 1.6f * u)) g.DrawEllipse(pen, c); if (shut) using (var pen = new Pen(Ink.GoodText, 2 * u)) g.DrawLines(pen, new[] { new PointF(c.X + 5 * u, c.Y + 9.5f * u), new PointF(c.X + 8 * u, c.Y + 12.5f * u), new PointF(c.X + 13 * u, c.Y + 6 * u) });
                    string room = NameOf(Net, n.room); g.DrawString(room == "" ? "Об'єкт" : room, bold, t, new RectangleF(c.Right + 8 * u, r.Y + 11 * u, r.Right - c.Right - 18 * u, H + 2), cut); using (var wrap = new StringFormat { Trimming = StringTrimming.EllipsisWord }) g.DrawString(n.text == "" ? n.voice != "" ? "Голосова нотатка" : "Фото без підпису" : n.text, Font, shut ? soft : t, new RectangleF(r.X + 12 * u, r.Y + 16 * u + H, r.Width - 22 * u, H * 2 + 4), wrap);
                    g.DrawString(string.Join(", ", new[] { When(n.t), n.client ? "для клієнта" : "", n.photos.Count > 0 ? "фото: " + n.photos.Count : "", n.voice != "" ? "голос" : "" }.Where(s => s != "")), Font, soft, new RectangleF(r.X + 12 * u, r.Bottom - H - 9 * u, r.Width - 22 * u, H + 2), cut); k++; if (k % 3 == 0) y += nh + gap;
                }
                if (k % 3 != 0) y += nh + gap;

                Head("Фото", W.photos.Count == 0 ? "" : $"{W.photos.Count}, в акт прихованих робіт: {W.photos.Count(p => p.hidden)}"); if (W.photos.Count == 0) { g.DrawString("Фото штроб, щита й стояків приходять із телефона самі та прив'язані до стіни.", Font, soft, x0, y); y += H + 10 * u; }
                int per = Math.Max(3, (int)(wide / (190 * u))); float pw = (wide - (per - 1) * gap) / per, ph = pw * 0.72f + H * 2 + 16 * u; k = 0; foreach (var p in W.photos.OrderByDescending(p => p.t))
                {
                    var r = new RectangleF(x0 + k % per * (pw + gap), y, pw, ph); if (r.Bottom > 0 && r.Top < Height) { Frame(r, "p:" + p.id); var pic = new RectangleF(r.X + 5 * u, r.Y + 5 * u, pw - 10 * u, pw * 0.72f - 4 * u); var b = Thumb(p.file); if (b != null) { var st = g.Save(); using (var q = Ink.Round(pic, 7 * u)) g.SetClip(q); float z = Math.Max(pic.Width / b.Width, pic.Height / b.Height); g.DrawImage(b, new RectangleF(pic.X + (pic.Width - b.Width * z) / 2, pic.Y + (pic.Height - b.Height * z) / 2, b.Width * z, b.Height * z)); g.Restore(st); } else using (var q = Ink.Round(pic, 7 * u)) using (var br = new SolidBrush(Ink.Panel)) { g.FillPath(br, q); g.DrawString(File.Exists(Path.Combine(Dir, Client.Safe(p.file))) ? "" : "Ще на телефоні", Font, soft, pic, mid); }
                        if (p.hidden) { var z = g.MeasureString("В акт", Font); var tag = new RectangleF(pic.Right - z.Width - 14 * u, pic.Y + 6 * u, z.Width + 8 * u, H + 4 * u); using (var q = Ink.Round(tag, 6 * u)) using (var br = new SolidBrush(Ink.Good)) g.FillPath(br, q); using (var br = new SolidBrush(Ink.GoodText)) g.DrawString("В акт", Font, br, tag.X + 4 * u, tag.Y + 2 * u); }
                        string room = NameOf(Net, p.room); g.DrawString(room == "" ? "Об'єкт" : room + (p.wall >= 0 && Net.Rooms.FirstOrDefault(q => Net.DirOf(q) == p.room) is Room rr && p.wall < rr.Walls.Count ? ", стіна " + rr.No(rr.Walls[p.wall]) : ""), bold, t, new RectangleF(r.X + 8 * u, r.Bottom - 2 * H - 8 * u, pw - 14 * u, H + 2), cut); g.DrawString(p.text != "" ? p.text : When(p.t), Font, soft, new RectangleF(r.X + 8 * u, r.Bottom - H - 8 * u, pw - 14 * u, H + 2), cut); } k++; if (k % per == 0) y += ph + gap;
                }
                if (k % per != 0) y += ph + gap;

                var lines = Net.Lines.Where(l => !l.Feeder && l.Dots.Count > 0).ToList(); if (lines.Count > 0)
                {
                    int good = lines.Count(l => State(W, l) == true), bad = lines.Count(l => State(W, l) == false); Head("Виміри", $"готово: {good} з {lines.Count}" + (bad > 0 ? $", погано: {bad}" : "")); float rh = H + 14 * u, first = wide * 0.3f, col = (wide - first) / Work.Fields.Length; var box = new RectangleF(x0, y, wide, (lines.Count + 1) * rh + 6 * u); Ink.Card(g, box, 10 * u, Ink.Field, u); for (int i = 0; i < Work.Fields.Length; i++) g.DrawString(Short[i], Font, soft, new RectangleF(x0 + first + i * col, y, col, rh), mid); float yy = y + rh;
                    foreach (var l in lines) { string id = "m:" + l.Key; var r = new RectangleF(x0, yy, wide, rh); hits.Add((r, id)); if (Sel == id || hot == id) using (var b = new SolidBrush(Ink.Panel)) g.FillRectangle(b, x0 + 4 * u, yy + 1, wide - 8 * u, rh - 2); g.DrawLine(line, x0 + 10 * u, yy, x0 + wide - 10 * u, yy); g.DrawString(l.No + ". " + l.Name, Sel == id ? bold : Font, t, new RectangleF(x0 + 12 * u, yy + 7 * u, first - 16 * u, H + 2), cut); for (int i = 0; i < Work.Fields.Length; i++) { var f = Work.Fields[i]; if (i > 3 && Pocket.RcdOf(l) == null) { g.DrawString("–", Font, soft, new RectangleF(x0 + first + i * col, yy, col, rh), mid); continue; } string v = W.Value(l.Key, f.id); var ok = Work.Verdict(v, f.low, LimitOf(l, f.id)); if (ok == null) continue; using (var b = new SolidBrush(ok.Value ? Ink.GoodText : Ink.Alert)) g.DrawString(v, bold, b, new RectangleF(x0 + first + i * col, yy, col, rh), mid); } yy += rh; }
                    y += box.Height + 10 * u;
                }
                tall = y + scroll + m;
            }
        }
        public static readonly string[] Short = { "L–N, МОм", "L–PE, МОм", "N–PE, МОм", "Петля, Ом", "ПЗВ, мс", "ПЗВ, мА" };
        public static double LimitOf(Line l, string field) => field == "loop" ? Math.Round(Pocket.LoopLimit(l), 2) : field == "rcdt" ? 300 : field == "rcdi" ? (Pocket.RcdOf(l) is Mod m && m.Leak > 0 ? m.Leak : 30) : 0.5;
        /// true – усе виміряно й у межах, false – щось погано, null – ще не все.
        public static bool? State(Work w, Line l) { bool all = true; foreach (var f in Work.Fields) { if (f.id.StartsWith("rcd") && Pocket.RcdOf(l) == null) continue; var v = Work.Verdict(w.Value(l.Key, f.id), f.low, LimitOf(l, f.id)); if (v == false) return false; if (v == null) all = false; } return all ? true : (bool?)null; }
    }

    /// Позначка нотатки на плані.
    class Pin { public Room R; public P2 At; public string Id, Text; public bool Client; }

    partial class PlanView
    {
        public List<Pin> Pins = new List<Pin>(); public event Action<string> PinHit; public string PinSel;
        PointF PinAt(Pin p) { PointF q = PointF.Empty; With(null, p.R, () => q = Px(p.At.X, p.At.Y)); return q; }
        IEnumerable<Pin> Seen1Pins => Pins.Where(p => Layer == "" && (p.R == Room || All && Around.Contains(p.R)));
        void DrawPins(Graphics g)
        {
            if (Pins.Count == 0 || Paper || Small) return; using var calm = Still(); foreach (var p in Seen1Pins) { var c = PinAt(p); float r = 13 * U; using (var q = new GraphicsPath()) { q.AddArc(c.X - r, c.Y - 2.35f * r, 2 * r, 2 * r, 145, 250); q.AddLine(c.X + r * 0.82f, c.Y - r * 0.78f, c.X, c.Y); q.CloseFigure(); using (var b = new SolidBrush(p.Client ? Ink.Tape : Ink.Petrol)) g.FillPath(b, q); using (var pen = new Pen(PinSel == p.Id ? Ink.Text : Ink.Field, (PinSel == p.Id ? 2.6f : 1.6f) * U)) g.DrawPath(pen, q); } Ink.Icon(g, "docs", c.X - 7.5f * U, c.Y - 1.35f * r - 7.5f * U, 15 * U, p.Client ? Color.FromArgb(27, 20, 6) : Ink.OnPetrol); }
        }
        bool HitPin(Point at) { if (Pins.Count == 0 || Tool != null || Paper) return false; using var calm = Still(); foreach (var p in Seen1Pins) { var c = PinAt(p); float r = 13 * U; if (Math.Abs(at.X - c.X) < r && at.Y < c.Y && at.Y > c.Y - 2.4f * r) { PinHit?.Invoke(p.Id); return true; } } return false; }
    }

    partial class RoomPage
    {
        public readonly WorkView WorkView = new WorkView { Dock = DockStyle.Fill, Visible = false }; public event Action WantWork;
        void WorkInit() { WorkView.Changed += Side; WorkView.Clash = () => Clashes().Select(c => { var (x, h) = Where0(c.r, c.k); var d = net?.Dots.FirstOrDefault(q => q.M == c.k); return ((d != null ? Pocket.NameOf(d) : c.k.Kind) + ", " + c.r.Title, $"На телефоні: {At0(c.r, c.k, c.m.x, c.m.h)}. На комп'ютері: {At0(c.r, c.k, x, h)}", c.id); }).ToList(); WorkView.Open += id => { if (id.StartsWith("p:")) ShowPhoto(id.Substring(2)); else if (id.StartsWith("n:")) ShowPin(id.Substring(2)); }; Plan.PinHit += id => { WantWork?.Invoke(); WorkView.Go("n:" + id); }; }
        static string At0(Room r, Mark k, double x, double h) => $"висота {Ink.M(h)} м" + (k.Wall < 0 ? "" : $", від лівого кута {Ink.M(x)} м");
        void Work1() { var p = Cur; if (p == null || net == null) { WorkView.Show0(null, null, ""); Plan.Pins = new List<Pin>(); return; } var w = WorkOf(p); WorkView.Show0(w, net, Work.DirOf(Folder, p)); Plan.Pins = PinsOf(w); }
        /// Нотатки записано в координатах поверху; на плані вони стоять у своїй кімнаті.
        List<Pin> PinsOf(Work w) { var o = new List<Pin>(); if (w == null || net == null) return o; var at = new Dictionary<Room, P2>(); foreach (var f in net.Rooms.GroupBy(r => r.Floor)) foreach (var x in Spread(f)) at[x.Key] = x.Value; foreach (var n in w.notes.Where(n => !w.Shut(n.id) && n.room != "")) { var r = net.Rooms.FirstOrDefault(q => Net.DirOf(q) == n.room); if (r != null) o.Add(new Pin { R = r, At = PlanView.Into(r, new P2(n.x, n.y), at.TryGetValue(r, out var a) ? a : new P2()), Id = n.id, Text = n.text, Client = n.client }); } return o; }
        void ShowPhoto(string id) { var p = Work0?.photos.FirstOrDefault(q => q.id == id); if (p == null) return; var f = Path.Combine(WorkView.Dir, Client.Safe(p.file)); if (File.Exists(f)) Launch(f); else Say?.Invoke("Фото ще на телефоні. Воно прийде, щойно телефон буде на зв'язку"); }
        void ShowPin(string id) { var n = Work0?.notes.FirstOrDefault(q => q.id == id); var r = n == null ? null : net?.Rooms.FirstOrDefault(q => Net.DirOf(q) == n.room); if (r == null) return; if (r != room) Choose(r.Folder); Plan.PinSel = id; WantPlan?.Invoke(); Plan.Invalidate(); }

        void WorkSide(Fields f, int wide)
        {
            var w = Work0; if (w == null) { f.Text("Роботи", true, null); f.Text("Відкрий проєкт із кімнатами.", false, null); return; } string id = WorkView.Sel, kind = id.Length > 2 ? id.Substring(0, 2) : "", key = id.Length > 2 ? id.Substring(2) : ""; void Keep1() { KeepWork(Cur); } void Pic(string file) { var path = Path.Combine(WorkView.Dir, Client.Safe(file)); if (!File.Exists(path)) { f.Text("Ще на телефоні", false, null); return; } try { var b = WorkView.Small(path, wide); var x = new PictureBox { Image = b, Size = b.Size, Cursor = Cursors.Hand, Margin = new Padding(0, 2, 0, 8), AccessibleName = "Фото" }; x.Disposed += (s, e) => b.Dispose(); x.Click += (s, e) => Launch(path); f.Add(x); } catch (Exception e) when (e is IOException || e is ArgumentException || e is OutOfMemoryException) { f.Text("Фото не читається", false, Ink.Alert); } }
            if (kind == "n:" && w.notes.FirstOrDefault(q => q.id == key) is WorkNote n)
            {
                f.Text(WorkView.NameOf(net, n.room) is string t0 && t0 != "" ? t0 : "Об'єкт", true, null); f.Text(n.text == "" ? "Без тексту" : n.text, false, Ink.Text); f.Row("Записано", WorkView.When(n.t)); if (n.client) f.Row("Кому", "Для клієнта"); foreach (var q in n.photos) Pic(q); if (n.voice != "") { var v = Path.Combine(WorkView.Dir, Client.Safe(n.voice)); if (File.Exists(v)) f.Add(Btn("Прослухати запис", () => Launch(v))); else f.Text("Голосовий запис ще на телефоні", false, null); }
                bool shut = w.Shut(n.id); f.Add(Btn(shut ? "Відкрити знову" : "Зроблено", () => { w.closed[n.id] = shut ? -Work.Now : Work.Now; Keep1(); }, !shut)); if (n.room != "") f.Add(Btn("Показати на плані", () => ShowPin(n.id))); f.Add(Btn("Видалити нотатку", () => { if (!Sure("Видалити нотатку? На телефоні вона теж зникне.", "Нотатка")) return; w.Drop(n.id); WorkView.Sel = ""; Keep1(); })); return;
            }
            if (kind == "p:" && w.photos.FirstOrDefault(q => q.id == key) is WorkPhoto p)
            {
                var r = net.Rooms.FirstOrDefault(q => Net.DirOf(q) == p.room); f.Text(r?.Title ?? "Об'єкт", true, null); Pic(p.file); f.Row("Знято", WorkView.When(p.t)); if (r != null && p.wall >= 0 && p.wall < r.Walls.Count) { var wl = r.Walls[p.wall]; f.Row("Стіна", r.No(wl).ToString()); f.Row("Від правого кута", Ink.M(Math.Max(0, wl.Length - p.x)) + " м"); } var gs = p.groups.Select(g => net.Lines.FirstOrDefault(l => l.Key == g)).Where(l => l != null).ToList(); if (gs.Count > 0) f.Row("Групи", string.Join(", ", gs.Select(l => l.No))); f.Field("Підпис", p.text, s => { p.text = s.Trim(); p.t = Work.Now; Keep1(); return true; }); f.Tick("До акта прихованих робіт", p.hidden, v => { p.hidden = v; p.t = Work.Now; Keep1(); });
                f.Add(Btn("Відкрити фото", () => ShowPhoto(p.id), true)); f.Add(Btn("Видалити фото", () => { if (!Sure("Прибрати фото з проєкту? Сам файл лишиться в теці.", "Фото")) return; w.Drop(p.id); WorkView.Sel = ""; Keep1(); })); return;
            }
            if (kind == "m:" && net.Lines.FirstOrDefault(l => l.Key == key) is Line ln)
            {
                f.Text(ln.No + ". " + ln.Name, true, null); f.Row("Автомат", ln.Curve); f.Row("Кабель", ln.Cable); f.Row("Петля за розрахунком", N2(Faults.Z(net, ln)) + " Ом"); f.Text("Виміряно", true, null); foreach (var q in Work.Fields) { if (q.id.StartsWith("rcd") && Pocket.RcdOf(ln) == null) continue; string k = ln.Key + "|" + q.id; double lim = WorkView.LimitOf(ln, q.id); f.Field($"{q.name}, {q.unit} ({(q.low ? "від" : "до")} {lim.ToString("0.##").Replace('.', ',')})", w.Value(ln.Key, q.id), s => { s = s.Trim().Replace('.', ','); if (s != "" && Work.Verdict(s, q.low, lim) == null) { Say?.Invoke("Введи число, наприклад 0,85 або >500"); return false; } w.meas[k] = new WorkValue { v = s, t = Work.Now }; Keep1(); return true; }); }
                f.Text("Числа стають у протоколи на сторінці «Документи». Підписує їх електролабораторія.", false, null); return;
            }
            if (kind == "c:" && Clashes().FirstOrDefault(c => c.id == key) is var cl && cl.k != null)
            {
                var (x, h) = Where0(cl.r, cl.k); f.Text("Яке місце правильне?", true, null); f.Text((net.Dots.FirstOrDefault(d => d.M == cl.k) is Dot dd ? Pocket.NameOf(dd) : cl.k.Kind) + ", " + cl.r.Title, false, Ink.Text); f.Row("На телефоні", At0(cl.r, cl.k, cl.m.x, cl.m.h)); f.Add(Btn("Взяти з телефона", () => { WorkView.Sel = ""; Settle(cl.id, true); }, true)); f.Row("На комп'ютері", At0(cl.r, cl.k, x, h)); f.Add(Btn("Лишити як на комп'ютері", () => { WorkView.Sel = ""; Settle(cl.id, false); })); return;
            }
            if (kind == "r:")
            {
                int i = int.Parse(key.Substring(0, 1)); string dir = key.Substring(2); var own = net.Dots.Where(d => Pocket.Counts(d) && Net.DirOf(d.R) == dir).OrderBy(d => net.LineOf(d.M)?.No ?? 999).ThenBy(Pocket.NameOf).ToList(); if (own.Count > 0)
                {
                    f.Text(own[0].R.Title + ": " + Work.Stages[i].ToLower(), true, null); bool all = own.All(d => w.Is(Net.WayKey(d), i)); f.Add(Btn(all ? "Зняти всі позначки" : "Позначити всі", () => { foreach (var d in own) w.Set(Net.WayKey(d), i, !all); Keep1(); }, !all)); foreach (var d in own) { var q = d; var l = net.LineOf(d.M); f.Tick($"{Pocket.NameOf(d)}, {Ink.M(d.H)} м{(l != null ? ", група " + l.No : "")}", w.Is(Net.WayKey(d), i), v => { w.Set(Net.WayKey(q), i, v); Keep1(); }); } return;
                }
            }
            f.Text("Роботи", true, null); int st = WorkView.Stage; var dots = net.Dots.Where(Pocket.Counts).ToList(); f.Row(Work.Stages[st], $"{dots.Count(d => w.Is(Net.WayKey(d), st))} з {dots.Count}"); f.Row("Нотаток відкрито", w.notes.Count(q => !w.Shut(q.id)).ToString()); f.Row("Фото", w.photos.Count.ToString()); f.Text("Клацни кімнату в таблиці, щоб позначити точки. Те саме видно на телефоні в додатку VOLTUM, зміни сходяться самі.", false, null);
            f.Add(Btn("Акт прихованих робіт", () => { WantDocs?.Invoke(); GoDoc("hidden"); })); f.Add(Btn("Протоколи вимірів", () => { WantDocs?.Invoke(); GoDoc("insul"); })); if (Directory.Exists(WorkView.Dir)) f.Add(Btn("Відкрити теку з фото", () => System.Diagnostics.Process.Start("explorer.exe", "\"" + WorkView.Dir + "\"")));
        }
        public event Action WantDocs;
        /// Прийшли фото чи голос: показати їх там, де вже є запис.
        public void Arrived0() { Work1(); if (tab == "work") Side(); }
    }
}
