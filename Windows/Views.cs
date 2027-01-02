using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Кнопка, намальована поверх плану.
    class Tip { public string Icon, Text, Hint; public bool On, Gap; public Action Do; public RectangleF R; }

    /// Полотно в метрах: коліщатко – масштаб, тягнути – рухати, F – вмістити все.
    abstract class Sheet : Control
    {
        protected float Zoom = 1, Dx, Dy; protected bool Moved; Point last; bool pan, framing, space; protected bool spaceOn => space; PointF corner, edge;
        /// Рамка й Shift або Ctrl: вибір кількох предметів.
        protected static bool Plus => (ModifierKeys & (Keys.Control | Keys.Shift)) != 0; protected virtual bool Framed => false; protected virtual void Frame(RectangleF box, bool add) { }
        /// Де зараз миша, в координатах креслення; null – не над ним.
        public PointF? Mouse0 { get { var p = PointToClient(MousePosition); return ClientRectangle.Contains(p) ? At(p) : (PointF?)null; } }
        /// Точний розмір з клавіатури: Ask пояснює, що саме вводять.
        public string Typed = ""; public bool Second; public virtual string Ask => null; protected virtual void Exact(double cm) { }
        public void Type(char c) { if (Ask == null) return; if (c == '.') c = ','; if (char.IsDigit(c) && Typed.Length < 6 || c == ',' && Typed != "" && !Typed.Contains(",")) { Typed += c; Invalidate(); } }
        public void Enter0() { var v = Ink.Number(Typed); Typed = ""; if (v != null && Ask != null) Exact(v.Value); Invalidate(); }
        protected override void OnKeyPress(KeyPressEventArgs e) { base.OnKeyPress(e); if (char.IsDigit(e.KeyChar) || e.KeyChar == ',' || e.KeyChar == '.') { Type(e.KeyChar); e.Handled = true; } }
        protected override void OnKeyUp(KeyEventArgs e) { base.OnKeyUp(e); if (e.KeyCode == Keys.Space) { space = false; Cursor = Cursors.Default; } }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); space = false; }
        public Room Room;
        /// Інструменти внизу й дії біля вибраного.
        public Func<List<Tip>> Kit, Near1; List<Tip> tips = new List<Tip>(); Tip hot, down;
        protected virtual RectangleF? Chosen => null;
        public string FitHint = "Показати все";
        protected float PadB => Kit == null || Boost > 1 ? 0 : 74 * U * Ink.Scale;
        /// Ліворуч може стояти панель – креслення центрується в решті вікна.
        protected virtual float PadL => 0;
        protected int H0 => (int)Math.Max(50, Height - PadB);
        protected Sheet() { DoubleBuffered = true; Gpu.Take(this); ResizeRedraw = true; BackColor = Ink.Paper; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected abstract RectangleF World { get; }
        protected virtual bool Grab(PointF m) => false;
        protected virtual void Drag(PointF m) { }
        protected virtual void Drop(PointF m) { }
        protected virtual void Pick(PointF m) { }
        protected virtual void Menu(PointF m, Point at) { }
        /// Для аркуша на друк усе малюється більшим.
        public float Boost = 1;
        protected float U => DeviceDpi / 96f * Boost;
        protected float Scale0 { get { var w = World; return Math.Max(1, Math.Min((Width - PadL - 24 * U) / Math.Max(0.1f, w.Width), (H0 - 24 * U) / Math.Max(0.1f, w.Height))); } }
        /// Поки триває один кадр чи одна дія миші, межі й масштаб креслення незмінні: рахуємо їх раз, а не для кожної точки.
        int still; RectangleF world1; float s1; protected RectangleF Seen1 => still > 0 ? world1 : World; protected Calm Still() { if (still == 0) { world1 = World; s1 = Scale0 * Zoom; } still++; return new Calm { V = this }; } protected struct Calm : IDisposable { public Sheet V; public void Dispose() => V.still--; }
        protected float S => still > 0 ? s1 : Scale0 * Zoom;
        protected PointF Px(double x, double y) { var w = Seen1; return new PointF((Width + PadL) / 2f + ((float)x - w.X - w.Width / 2) * S + Dx, H0 / 2f + ((float)y - w.Y - w.Height / 2) * S + Dy); }
        protected PointF At(Point p) { var w = Seen1; return new PointF((p.X - (Width + PadL) / 2f - Dx) / S + w.X + w.Width / 2, (p.Y - H0 / 2f - Dy) / S + w.Y + w.Height / 2); }
        public void Fit() { Zoom = 1; Dx = Dy = 0; Invalidate(); }
        public void ZoomBy(float k, Point at)
        {
            var a = At(at); Zoom = Math.Max(1, Math.Min(20, Zoom * k)); if (Zoom == 1) { Dx = Dy = 0; }
            else { var b = Px(a.X, a.Y); Dx += at.X - b.X; Dy += at.Y - b.Y; }
            Invalidate();
        }
        /// Номер стіни в кружку.
        protected void Number(Graphics g, int no, PointF c, bool hot) { float r = 9.5f * U; using (var b = new SolidBrush(hot ? Ink.Petrol : Color.FromArgb(215, Ink.Field))) g.FillEllipse(b, c.X - r, c.Y - r, 2 * r, 2 * r); using (var p = new Pen(hot ? Ink.Petrol : Ink.Edge, U)) g.DrawEllipse(p, c.X - r, c.Y - r, 2 * r, 2 * r); using (var f = new Font("Segoe UI Semibold", 10.5f * U, GraphicsUnit.Pixel)) using (var b = new SolidBrush(hot ? Ink.OnPetrol : Ink.Soft)) using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(no.ToString(), f, b, c.X, c.Y + 0.5f * U, s); }
        protected override void OnMouseWheel(MouseEventArgs e) => ZoomBy(e.Delta > 0 ? 1.2f : 1 / 1.2f, e.Location);
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (FindForm()?.ContainsFocus == true && !(FindForm().ActiveControl is TextBoxBase)) Focus(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); last = e.Location; Moved = false; if (Room == null) return; down = Hit(e.Location); if (down != null) return; framing = false; pan = e.Button != MouseButtons.Left || space || !Grab(At(e.Location)); if (pan && e.Button == MouseButtons.Left && !space && Framed) { pan = false; framing = true; corner = edge = At(e.Location); } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (e.Button == MouseButtons.None) { var h = Hit(e.Location); if (h?.Text != hot?.Text) { hot = h; Cursor = h == null ? Cursors.Default : Cursors.Hand; Ink.Tip(this, h?.Hint); Invalidate(); } } if (down != null) return;
            if (e.Button == MouseButtons.None || Room == null) return;
            if (!Moved && Math.Abs(e.X - last.X) + Math.Abs(e.Y - last.Y) < 4 * U) return;
            Moved = true;
            if (pan) { Dx += e.X - last.X; Dy += e.Y - last.Y; last = e.Location; Invalidate(); } else if (framing) { edge = At(e.Location); Invalidate(); } else Drag(At(e.Location));
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); if (Room == null) return; if (framing && Moved && e.Button == MouseButtons.Left) { framing = false; Frame(RectangleF.FromLTRB(Math.Min(corner.X, edge.X), Math.Min(corner.Y, edge.Y), Math.Max(corner.X, edge.X), Math.Max(corner.Y, edge.Y)), Plus); Invalidate(); return; } framing = false; if (space && e.Button == MouseButtons.Left) return; if (down != null) { var t = down; down = null; if (Hit(e.Location) == t && e.Button == MouseButtons.Left) t.Do(); return; } if (!Moved && e.Button == MouseButtons.Left) Pick(At(e.Location)); else if (!Moved && e.Button == MouseButtons.Right) Menu(At(e.Location), e.Location); else if (!pan) Drop(At(e.Location));
        }
        protected bool OnTip(Point p) => Hit(p) != null; Tip Hit(Point p) => tips.LastOrDefault(t => t.R.Contains(p));
        public Rectangle Spot(string text) => Rectangle.Round(tips.FirstOrDefault(t => t.Text == text)?.R ?? RectangleF.Empty);

        /// Панель інструментів унизу та дії над вибраним предметом.
        protected void Over(Graphics g)
        {
            tips = new List<Tip>(); if (Room == null || Kit == null || Boost > 1) return; float u = U * Ink.Scale;
            using (var f = new Font("Segoe UI", 9.5f * Ink.Scale)) using (var mid = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            {
                var all = Kit(); bool none = all.Count == 0; float[] w = all.Select(t => Math.Max(64 * u, g.MeasureString(t.Text, f).Width + 14 * u)).ToArray(); float gap = all.Count(t => t.Gap) * 9 * u, sum = w.Sum() + gap + 12 * u, k = Math.Min(1, (Width - PadL - 16 * u) / sum), h = 62 * u, x = PadL + (Width - PadL - sum * k) / 2, y = Height - h - 8 * u;
                if (!none) Ink.Card(g, new RectangleF(x, y, sum * k, h), 13 * u, Ink.Field, U); x += 6 * u;
                for (int i = 0; i < all.Count; i++)
                {
                    var t = all[i]; if (t.Gap) { using (var p = new Pen(Ink.Line, U)) g.DrawLine(p, x + 4 * u, y + 12 * u, x + 4 * u, y + h - 12 * u); x += 9 * u * k; }
                    t.R = new RectangleF(x, y + 6 * u, w[i] * k - 2 * u, h - 12 * u); tips.Add(t); var c = t.On ? Ink.OnPetrol : Ink.Text;
                    if (t.On || hot?.Text == t.Text) using (var p = Ink.Round(t.R, 9 * u)) using (var b = new SolidBrush(t.On ? Ink.Petrol : Ink.Panel)) g.FillPath(b, p);
                    Ink.Icon(g, t.Icon, t.R.X + t.R.Width / 2 - 10.5f * u, t.R.Y + 5 * u, 21 * u, c); using (var b = new SolidBrush(c)) g.DrawString(t.Text, f, b, t.R.X + t.R.Width / 2, t.R.Y + 28 * u, mid); x += w[i] * k;
                }
                // Масштаб – у правому верхньому куті креслення.
                float zx = Width - 44 * u, zy = 6 * u, z0 = 34 * u; Ink.Card(g, new RectangleF(zx, zy, z0, 3 * z0), 9 * u, Ink.Field, U); int zi = 0;
                foreach (var t in new[] { new Tip { Icon = "plus", Text = "+", Hint = "Наблизити", Do = () => ZoomBy(1.3f, new Point((int)(Width + PadL) / 2, H0 / 2)) }, new Tip { Icon = "minus", Text = "−", Hint = "Віддалити", Do = () => ZoomBy(1 / 1.3f, new Point((int)(Width + PadL) / 2, H0 / 2)) }, new Tip { Icon = "fit", Text = "fit", Hint = FitHint + " (F)", Do = Fit } })
                {
                    t.R = new RectangleF(zx, zy + zi++ * z0, z0, z0); tips.Add(t); if (hot?.Text == t.Text) using (var p = Ink.Round(RectangleF.Inflate(t.R, -3 * u, -3 * u), 6 * u)) using (var b = new SolidBrush(Ink.Panel)) g.FillPath(b, p); Ink.Icon(g, t.Icon, t.R.X + 8 * u, t.R.Y + 8 * u, 18 * u, Ink.Text);
                }
                if (framing && Moved) { var a = Px(corner.X, corner.Y); var b = Px(edge.X, edge.Y); var q = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)); using (var s = new SolidBrush(Color.FromArgb(36, Ink.Petrol))) g.FillRectangle(s, q); using (var p = new Pen(Ink.Petrol, 1.4f * U) { DashStyle = DashStyle.Dash }) g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height); }
                if (Typed != "" && Ask != null)
                {
                    using (var fb = new Font("Segoe UI Semibold", 13f * Ink.Scale)) { string t = $"{Ask}, {Typed} см", n = "Enter – поставити, Tab – інший розмір, Esc – ні"; float tw = Math.Max(g.MeasureString(t, fb).Width, g.MeasureString(n, f).Width) + 28 * u; var q = new RectangleF(PadL + (Width - PadL - tw) / 2, 8 * u, tw, fb.Height + f.Height + 18 * u); Ink.Card(g, q, 10 * u, Ink.Field, U); using (var b = new SolidBrush(Ink.Text)) g.DrawString(t, fb, b, q.X + tw / 2, q.Y + 7 * u, mid); using (var b = new SolidBrush(Ink.Soft)) g.DrawString(n, f, b, q.X + tw / 2, q.Y + 9 * u + fb.Height, mid); }
                }
                if (Typed == "" && Chosen is RectangleF at && !Moved && Near1?.Invoke() is List<Tip> near && near.Count > 0)
                {
                    w = near.Select(t => g.MeasureString(t.Text, f).Width + 42 * u).ToArray(); sum = w.Sum(); h = 36 * u; x = Math.Max(6 * u, Math.Min(Width - sum - 6 * u, at.X + at.Width / 2 - sum / 2)); float y1 = at.Y - h - 8 * u; if (y1 < 4 * u) y1 = at.Bottom + 8 * u; if (y1 + h > y - 4 * u) y1 = Math.Max(4 * u, at.Y - h - 8 * u);
                    var back = Ink.Text; var fore = Ink.Dark ? Color.FromArgb(21, 41, 43) : Color.White; Ink.Card(g, new RectangleF(x, y1, sum, h), 9 * u, back, U);
                    for (int i = 0; i < near.Count; i++)
                    {
                        var t = near[i]; t.R = new RectangleF(x, y1, w[i], h); tips.Add(t); if (hot?.Text == t.Text) using (var p = Ink.Round(RectangleF.Inflate(t.R, -3 * u, -3 * u), 7 * u)) using (var b = new SolidBrush(Color.FromArgb(50, fore))) g.FillPath(b, p);
                        Ink.Icon(g, t.Icon, x + 11 * u, y1 + 9.5f * u, 17 * u, fore); using (var b = new SolidBrush(fore)) using (var v = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(t.Text, f, b, new RectangleF(x + 32 * u, y1, w[i], h), v);
                        if (i > 0) using (var p = new Pen(Color.FromArgb(70, fore), U)) g.DrawLine(p, x, y1 + 6 * u, x, y1 + h - 6 * u); x += w[i];
                    }
                }
            }
        }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.F && !e.Control) Fit(); if (e.KeyCode == Keys.Space) { space = true; Cursor = Cursors.Hand; } }
        TextureBrush grain; (int, float) grainOf;
        /// Спокійне тло з крапками: видно, що полотно їздить і наближається.
        protected void Dots0(Graphics g)
        {
            int step = (int)(22 * U); var key = (Ink.Line.ToArgb() ^ Ink.Paper.ToArgb() * 7, U); if (grain == null || grainOf != key) { grain?.Dispose(); using (var b = new Bitmap(step, step, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) { using (var q = Graphics.FromImage(b)) { q.SmoothingMode = SmoothingMode.AntiAlias; q.Clear(Ink.Paper); using (var c = new SolidBrush(Ink.Line)) q.FillEllipse(c, step / 2f - 1.1f * U, step / 2f - 1.1f * U, 2.2f * U, 2.2f * U); } grain = new TextureBrush(b, WrapMode.Tile); } grainOf = key; }
            grain.ResetTransform(); grain.TranslateTransform((int)Dx % step, (int)Dy % step); var was = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None; g.CompositingMode = CompositingMode.SourceCopy; g.FillRectangle(grain, ClientRectangle); g.CompositingMode = CompositingMode.SourceOver; g.SmoothingMode = was;
        }
        protected Font F(float size, bool bold = false) => new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size * Boost * Ink.Scale);
        protected void Empty(Graphics g, string t) { using (var f = F(12)) using (var b = new SolidBrush(Ink.Soft)) using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(t, f, b, new RectangleF(40, 0, Math.Max(1, Width - 80), H0), s); }
        /// Напис по центру, повернутий уздовж лінії й завжди читабельний.
        protected void Label(Graphics g, string t, Font f, Color c, PointF p, double deg, bool halo)
        {
            if (deg > 90.5) deg -= 180; else if (deg < -89.5) deg += 180;
            var st = g.Save(); g.TranslateTransform(p.X, p.Y); g.RotateTransform((float)deg); var z = g.MeasureString(t, f);
            if (halo) using (var h = new SolidBrush(Color.FromArgb(225, Boost > 1 ? Color.White : Ink.Paper))) g.FillRectangle(h, -z.Width / 2, -z.Height / 2, z.Width, z.Height);
            using (var b = new SolidBrush(c)) g.DrawString(t, f, b, -z.Width / 2, -z.Height / 2); g.Restore(st);
        }
    }

    partial class PlanView : Sheet
    {
        public Wall Sel; public Mark SelMark; public bool ShowThings = true, ShowDims = true, ShowPower = true, ShowLight = true, ShowLow = true, ShowCables = true;
        public Net Net; public Line SelLine; public string Tool; Mark drag; /// Креслення для друку: без виділення робочої кімнати.
        public bool Paper;
        public event Action<Mark, Point> WantMenu;
        /// Кілька вибраних точок: Ctrl і клацання.
        public readonly HashSet<Mark> Many = new HashSet<Mark>(); static bool Ctrl => Plus; readonly Dictionary<Mark, Mark> held = new Dictionary<Mark, Mark>(); PointF start;
        protected override bool Framed => Tool == null;
        protected override void Frame(RectangleF box, bool add)
        {
            SelPiece = null; if (!add) Many.Clear(); else if (Many.Count == 0 && SelMark != null) Many.Add(SelMark); foreach (var m in Room.Marks.Where(Shown)) { var c = Icon(m); var a = Px(box.X, box.Y); var b = Px(box.Right, box.Bottom); if (c.X >= a.X && c.X <= b.X && c.Y >= a.Y && c.Y <= b.Y) Many.Add(m); } Settle();
        }
        /// Один вибраний – це звичайний вибір, кілька – група.
        public void Settle() { SelLine = null; SelMark = Many.Count == 1 ? Many.First() : null; Sel = SelMark?.Wall >= 0 ? Room.Walls[SelMark.Wall] : null; if (Many.Count < 2) Many.Clear(); Invalidate(); Changed?.Invoke(); }
        /// Вибір поставлено з програми, а не мишею.
        public void Settle0() { Invalidate(); Changed?.Invoke(); }
        public override string Ask => SelMark == null || SelMark.Wall < 0 ? null : "Від: " + Room.Ref(SelMark, !Second).name;
        protected override void Exact(double cm)
        {
            var m = SelMark; if (m == null) return; var now = m.Copy(); if (drag == m) Back(); drag = null; int i = Room.Marks.IndexOf(m); if (i < 0) return; Room.Edit(() => { var x = Room.Marks[i]; x.Wall = now.Wall; x.X = now.X; x.Y = now.Y; Room.Away(x, !Second, cm / 100); }); Changed?.Invoke();
        }
        void Back() { foreach (var h in held) { h.Key.Wall = h.Value.Wall; h.Key.X = h.Value.X; h.Key.Y = h.Value.Y; } }
        public event Action Changed, OpenWall;
        protected override RectangleF World
        {
            get
            {
                if (pinned != null) return pinned.Value; if (Room == null || Room.Walls.Count == 0) return new RectangleF(0, 0, 4, 3); if (All) return Bounds0();
                var p = Room.Walls.SelectMany(w => new[] { w.A, w.B }).ToArray(); float a = (float)p.Min(q => q.X) - 0.6f, b = (float)p.Min(q => q.Y) - 0.6f;
                return new RectangleF(a, b, (float)p.Max(q => q.X) + 0.6f - a, (float)p.Max(q => q.Y) + 0.6f - b);
            }
        }
        protected override RectangleF? Chosen { get { if (SelMark != null && Room.Marks.Contains(SelMark)) { var c = Icon(SelMark); return new RectangleF(c.X - R * 1.4f, c.Y - R * 1.4f, R * 2.8f, R * 2.8f); } if (Sel != null) { var a = Px(Sel.A.X, Sel.A.Y); var b = Px(Sel.B.X, Sel.B.Y); return new RectangleF((a.X + b.X) / 2 - 20 * U, (a.Y + b.Y) / 2 - 34 * U, 40 * U, 68 * U); } return null; } }
        /// Радіус значка приладу.
        float R => 12 * U * (Boost > 1 ? 0.8f * Fine : Small ? 0.58f : 1);
        /// На друкованому плані всієї квартири значки й підписи дрібніші.
        float Fine => Paper && Around.Count > 0 ? 0.68f : 1;
        /// Мініатюра: дрібні значки без слабкого струму.
        public bool Small;
        bool Shown(Mark m) { if (Layer == "top" || Layer == "floor") return OnLayer(m); var k = Kind.Of(m.Kind); return k.Low || m.Kind == "Слабкострумова шафа" ? ShowLow : m.Kind == "Вимикач" || m.Kind == "Світильник" || m.Kind == "Вивід світла" ? ShowLight : k.Name == "Розетка" ? ShowPower : m.Kind == Net.BoxKind ? ShowLight || ShowPower : true; }
        /// Позначки стоять трохи всередині кімнати, щоб не ховатися за стіною.
        PointF Icon(Mark m) { var c = Px(Room.Place(m).X, Room.Place(m).Y); if (m.Wall < 0) return c; var w = Room.Walls[m.Wall]; var u = (w.B - w.A).Unit; return new PointF(c.X - (float)u.Y * (R + 2 * U), c.Y + (float)u.X * (R + 2 * U)); }
        Mark Near(PointF m)
        {
            using var calm = Still(); var p = Px(m.X, m.Y); return Room.Marks.Where(Shown).Select(x => { var c = Icon(x); return new { x, d = Math.Sqrt(Math.Pow(c.X - p.X, 2) + Math.Pow(c.Y - p.Y, 2)) }; }).Where(x => x.d < R * 1.3).OrderBy(x => x.d).FirstOrDefault()?.x;
        }
        protected override bool Grab(PointF m) { grip = null; if (PieceTool) return GrabPiece(m); if (Tool != null || Ctrl) return false; bend = null; if (Wire != null) return true; drag = Near(m); if (drag == null) return GrabPiece(m) || Hold(m); SelPiece = null; held.Clear(); start = m; foreach (var x in Many.Contains(drag) ? Many.ToList() : new List<Mark> { drag }) held[x] = x.Copy(); if (held.Count == 1) { Many.Clear(); SelMark = drag; } return true; }
        protected override void Drag(PointF m) { if (grip != null) { DragPiece(m); return; } if (bend != null) { Pull(m); if (bend.L != null) { SelLine = bend.L; SelMark = null; } Invalidate(); return; } if (drag == null) return; if (held.Count == 1) Room.Put(drag, Row(drag, new P2(m.X, m.Y))); else foreach (var h in held) Room.Put(h.Key, Room.Spot(h.Value) + new P2(m.X - start.X, m.Y - start.Y)); Invalidate(); }
        protected override void Drop(PointF m)
        {
            if (grip != null) { DropPiece(true); return; } if (bend != null) { var b = bend; bend = null; var p = Net.Plain(shape); Lay?.Invoke(b.To.M, b.From, p.Skip(1).Take(Math.Max(0, p.Length - 2)).ToList()); Invalidate(); return; }
            if (drag == null) return; var now = held.Keys.Select(x => (i: Room.Marks.IndexOf(x), m: x.Copy())).Where(x => x.i >= 0).ToList(); bool one = held.Count == 1; Back(); drag = null; if (now.Count == 0) return;
            Room.Edit(() => { foreach (var n in now) { var x = Room.Marks[n.i]; x.Wall = n.m.Wall; x.X = n.m.X; x.Y = n.m.Y; } if (now.Any(n => n.m.Kind == "Колектор")) Heat.Follow(Room); }); if (one) Sel = now[0].m.Wall < 0 ? null : Room.Walls[now[0].m.Wall]; Invalidate(); Changed?.Invoke();
        }
        protected override void Menu(PointF m, Point at) { var k = Near(m); if (k == null || Many.Contains(k)) { WantMenu?.Invoke(k, at); return; } Many.Clear(); SelMark = k; Sel = k.Wall < 0 ? null : Room.Walls[k.Wall]; Invalidate(); Changed?.Invoke(); WantMenu?.Invoke(k, at); }
        protected override void Pick(PointF m)
        {
            if (grip != null && Near(m) == null) { DropPiece(false); return; } grip = null; SelPiece = null; drag = null; var q = new P2(m.X, m.Y); var lane = bend; bend = null;
            if (Wire != null) { if (Near(m) == Wire) { EndWire(); return; } if (Room.Loop > 2 && !Room.Inside(q)) return; var was = draft.Count > 0 ? draft[draft.Count - 1] : wireFrom; if (Math.Abs(was.X - q.X) < 10 * U / S) q = new P2(was.X, q.Y); else if (Math.Abs(was.Y - q.Y) < 10 * U / S) q = new P2(q.X, was.Y); draft.Add(new P2(Math.Round(q.X, 2), Math.Round(q.Y, 2))); Invalidate(); return; }
            if (Tool != null)
            {
                if (!Room.Walls.Any(w => w.Real) || (Tool == "Світильник" || Tool.StartsWith("f:") && Tool != "f:bra" && Tool != "f:mirror") && Room.Loop > 2 && !Room.Inside(q)) return;
                var kind = Kind.Of(Tool); string fit = Tool.StartsWith("f:") ? Tool.Substring(2) : null; if (fit != null) kind = Kind.Of("Світильник"); var add = new Mark { Kind = fit == null ? Tool : fit == "bra" || fit == "mirror" ? "Вивід світла" : "Світильник", Y = kind.H }; if (fit != null) { add.Fit = fit; var fx = Fixture.Of(add); add.Lamp = fx.Lamp != "" ? fx.Lamp : "led"; if (fx.Long) add.Len = 2; if (add.Kind == "Вивід світла") add.Y = 1.8; if (Room.IsWet) add.Ip = 44; } if (kind.Name == "Розетка" && (Room.IsWet || (Room.Name ?? "").ToLower().Contains("кухн"))) add.Y = 1.1;
                Room.Put(add, Row(add, q)); Room.Edit(() => Room.Marks.Add(add)); SelMark = add; Sel = add.Wall < 0 ? null : Room.Walls[add.Wall]; Invalidate(); Changed?.Invoke(); return;
            }
            if (Ctrl) { var one = Near(m); if (one == null) return; if (Many.Count == 0 && SelMark != null) Many.Add(SelMark); if (!Many.Remove(one)) Many.Add(one); SelMark = Many.Count == 1 ? Many.First() : null; if (Many.Count < 2) Many.Clear(); Sel = null; Invalidate(); Changed?.Invoke(); return; }
            Many.Clear(); SelMark = null; Sel = null; SelLine = null; float r = 14 * U / S;
            var k = Near(m);
            if (k != null) { SelMark = k; Sel = k.Wall < 0 ? null : Room.Walls[k.Wall]; }
            else if (lane?.L != null) SelLine = lane.L;
            else
            {
                var w = Room.Walls.Where(x => x.Real).Select(x => { var u = (x.B - x.A).Unit; double t = Math.Max(0, Math.Min(x.Length, (q - x.A).Dot(u))); return new { x, d = (x.A + u * t - q).Length }; }).OrderBy(x => x.d).FirstOrDefault();
                if (w != null && w.d < Math.Max(r, 0.2)) Sel = w.x;
            }
            Invalidate(); Changed?.Invoke();
        }
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); if (Wire != null) { if (draft.Count > 1) draft.RemoveAt(draft.Count - 1); EndWire(); return; } if (Sel != null) OpenWall?.Invoke(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Room == null) { Empty(g, "Кімнат ще немає.\nЗіскануй кімнату телефоном або відкрий приклад у меню «Кімната»."); return; }
            Draw(g); DrawPins(g); Halo(g); Over(g);
        }
        public void Draw(Graphics g)
        {
            using var calm = Still(); if (All) { DrawAll(g); return; } PointF P(P2 p) => Px(p.X, p.Y);
            var loop = Room.Walls.Take(Room.Loop).Select(w => P(w.A)).ToArray(); float th = Math.Max(5 * U, 0.13f * S); bool pic = false;
            if (loop.Length > 2)
            {
                using (var sh = new SolidBrush(Ink.Shadow)) using (var pen = new Pen(Ink.Shadow, th) { LineJoin = LineJoin.Round }) { var q = loop.Select(p => new PointF(p.X + 5 * U, p.Y + 7 * U)).ToArray(); g.DrawPolygon(pen, q); }
                pic = Real(g, new List<Room> { Room }).Contains(Room); if (!pic) Floor(g, loop);
            }
            using (var small = F(9.5f)) using (var dim = F(11, true))
            {
                if (!pic && ShowThings && Layer != "top") foreach (var t in Room.Things.Select(Room.Placed)) if (!Furniture.Draw(g, Room, t, P, U)) Label(g, t.Name, small, Ink.Soft, P((t.Corners[0] + t.Corners[2]) * 0.5), 0, false);
                if (Layer != "") Zones(g, true); if (ShowLight && loop.Length > 2 && Layer != "floor" && !pic && !(Paper && Layer != "")) Glow(g, loop);
                foreach (var w in Room.Walls)
                {
                    if (!w.Real) { using (var p = new Pen(Ink.Soft, U) { DashStyle = DashStyle.Dash }) g.DrawLine(p, P(w.A), P(w.B)); continue; }
                    using (var p = new Pen(w == Sel ? Ink.Petrol : Ink.Wall, th) { StartCap = LineCap.Square, EndCap = LineCap.Square }) g.DrawLine(p, P(w.A), P(w.B));
                }
                foreach (var w in Room.Walls.Where(w => w.Real))
                {
                    var u = (w.B - w.A).Unit; var n = new P2(-u.Y, u.X);
                    foreach (var h in w.Holes)
                    {
                        P2 A = w.A + u * (h.X * w.K), B = w.A + u * ((h.X + h.W) * w.K); PointF a = P(A), b = P(B); bool glass = h.Kind == "windows";
                        using (var p = new Pen(glass ? Ink.Field : Ink.Wood, th + U)) g.DrawLine(p, a, b);
                        if (glass) using (var p = new Pen(Ink.Glass, Math.Max(1.5f * U, th / 6))) foreach (var k in new[] { -1, 1 }) { float q = k * th / 4; g.DrawLine(p, a.X + (float)n.X * q, a.Y + (float)n.Y * q, b.X + (float)n.X * q, b.Y + (float)n.Y * q); }
                        else if (h.Kind == "doors")
                        {
                            // Стулка й дуга: куди саме відчиняються двері, скан не знає.
                            float len = (float)(h.W * w.K) * S; var e = P(A + n * (h.W * w.K)); using (var p = new Pen(Ink.Edge, 1.4f * U)) { g.DrawLine(p, a, e); g.DrawArc(p, a.X - len, a.Y - len, 2 * len, 2 * len, (float)(Math.Atan2(u.Y, u.X) * 180 / Math.PI), 90); }
                        }
                    }
                }
                if (Layer == "top" && ShowDims) Chain(g); else if (ShowDims) foreach (var w in Room.Walls.Where(w => w.Real && w.Length > 0.25))
                    {
                        var u = (w.B - w.A).Unit; var n = new P2(u.Y, -u.X); float off = th / 2 + 16 * U; PointF a = P(w.A), b = P(w.B); a.X += (float)n.X * off; a.Y += (float)n.Y * off; b.X += (float)n.X * off; b.Y += (float)n.Y * off;
                        using (var p = new Pen(Ink.Text, U)) { g.DrawLine(p, a, b); foreach (var q in new[] { a, b }) g.DrawLine(p, q.X - 4 * U, q.Y + 4 * U, q.X + 4 * U, q.Y - 4 * U); }
                        if (Room.Walls.Count > 1) Number(g, Room.No(w), new PointF(P((w.A + w.B) * 0.5).X - (float)n.X * (th / 2 + 13 * U), P((w.A + w.B) * 0.5).Y - (float)n.Y * (th / 2 + 13 * U)), w == Sel);
                        Label(g, Ink.M(w.Length) + (w.Tape.HasValue ? " ✓" : ""), dim, w.Tape.HasValue ? Ink.Petrol : Ink.Text, new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2), Math.Atan2(u.Y, u.X) * 180 / Math.PI, true);
                    }
                var hot = SelLine ?? Net?.Lines.FirstOrDefault(l => SelMark != null && l.Dots.Any(d => d.M == SelMark));
                if (ShowCables && Net != null) Cables(g, hot); Marks0(g, hot);
            }
        }
        void Marks0(Graphics g, Line hot)
        {
            if (Layer == "top") { Fixtures(g, hot, live0 == null || live0 == Room); return; }
            {
                using (var no = F(8.5f * Fine, true)) foreach (var m in Room.Marks.Where(Shown))
                    {
                        var c = Icon(m); var l = Net?.LineOf(m); bool pale = hot != null && l != hot && Kind.Of(m.Kind).Power;
                        var color = l != null ? Ink.Of(l) : Kind.Of(m.Kind).Low || m.Kind == "Слабкострумова шафа" ? Ink.Low : m.Kind == "Пошкодження" ? Ink.Alert : m.Kind == "Щит" ? Ink.Text : m.Kind == "Світильник" || m.Kind == "Вимикач" ? Ink.Light : Kind.Of(m.Kind).Name == "Розетка" ? Ink.Groups[2] : Ink.Petrol;
                        Ink.Badge(g, m, c.X, c.Y, R, m == SelMark || Many.Contains(m), color, pale ? 0.4f : 1);
                        if (m.Kind == Net.BoxKind && !Small && Net?.Boxes.FirstOrDefault(b => b.Dot.M == m) is JointBox jb) { var t = m.Wall < 0 ? new P2(0, -1) : (Room.Walls[m.Wall].B - Room.Walls[m.Wall].A).Unit; Label(g, "К" + jb.No, no, Ink.Text, new PointF(c.X - (float)t.Y * (R + 9 * U), c.Y + (float)t.X * (R + 9 * U)), 0, true); }
                        if (l != null && Kind.Of(m.Kind).Name == "Розетка")
                        {
                            // Номер групи – збоку від розетки вздовж стіни, щоб його не ховала стіна.
                            var t = m.Wall < 0 ? new P2(1, 0) : (Room.Walls[m.Wall].B - Room.Walls[m.Wall].A).Unit; Label(g, l.No.ToString(), no, Ink.Of(l), new PointF(c.X + (float)t.X * (R + 9 * U), c.Y + (float)t.Y * (R + 10 * U)), 0, false);
                        }
                    }
            }
        }

        /// Дошки в кімнатах, плитка на кухні та у вологих приміщеннях.
        void Floor(Graphics g, PointF[] loop)
        {
            if (Layer == "top") { using (var b = new SolidBrush(Ink.Field)) g.FillPolygon(b, loop); return; } bool tile = Room.Tiled; float x0 = loop.Min(p => p.X), x1 = loop.Max(p => p.X), y0 = loop.Min(p => p.Y), y1 = loop.Max(p => p.Y); var st = g.Save();
            using (var path = new GraphicsPath()) using (var fill = new SolidBrush(tile ? Ink.Tile : Ink.Wood)) using (var pen = new Pen(tile ? Ink.Tile2 : Ink.Wood2, Math.Max(U * 0.8f, 0.007f * S)))
            {
                path.AddPolygon(loop); g.FillPath(fill, path); g.SetClip(path, CombineMode.Intersect); g.SmoothingMode = SmoothingMode.None; float a = (tile ? 0.33f : 0.16f) * S; int row = 0;
                for (float y = y0; y < y1; y += a, row++) { g.DrawLine(pen, x0, y, x1, y); if (!tile) for (float x = x0 + (row * 0.43f % 1.2f) * S; x < x1; x += 1.2f * S) g.DrawLine(pen, x, y, x, y + a); }
                if (tile) for (float x = x0; x < x1; x += a) g.DrawLine(pen, x, y0, x, y1);
            }
            // Ділянки плитки серед іншого покриття: шви спільні, тож сусідні ділянки зливаються в одну підлогу.
            if (!tile) foreach (var p in Room.Down.Where(p => p.Kind == "tile")) { var r = RectangleF.Intersect(Area0(p), RectangleF.FromLTRB(x0, y0, x1, y1)); if (r.Width < 1 || r.Height < 1) continue; float a = 0.33f * S; using (var b = new SolidBrush(Ink.Tile)) g.FillRectangle(b, r); using (var pen = new Pen(Ink.Tile2, Math.Max(U * 0.8f, 0.007f * S))) { for (float x = x0 + (float)Math.Ceiling((r.X - x0) / a) * a; x < r.Right; x += a) g.DrawLine(pen, x, r.Y, x, r.Bottom); for (float y = y0 + (float)Math.Ceiling((r.Y - y0) / a) * a; y < r.Bottom; y += a) g.DrawLine(pen, r.X, y, r.Right, y); } }
            g.Restore(st);
        }
        void Glow(Graphics g, PointF[] loop)
        {
            var st = g.Save(); using (var path = new GraphicsPath()) { path.AddPolygon(loop); g.SetClip(path, CombineMode.Intersect); }
            foreach (var m in Room.Marks.Where(m => m.Kind == "Світильник" || m.Kind == "Вивід світла")) { var c = Icon(m); float k = (m.Wall < 0 ? 1.3f : 0.8f) * S; g.Spark(c, k, Color.FromArgb(170, 255, 223, 128)); }
            g.Restore(st);
        }

        /// Траси кабелю: колір і пунктир групи, вибрана група яскрава, решта бліда.
        // MARK: траси кабелів

        /// Ділянка кабелю: куди веде, звідки й точки на екрані та в метрах.
        class Lane { public Line L; public Dot To; public int From; public P2[] P; public PointF[] Q; }
        readonly List<Lane> lanes = new List<Lane>(); Lane bend; int part; bool upright; List<P2> shape;
        /// Точка, до якої ведуть кабель рукою; draft – уже поставлені повороти.
        public Mark Wire; readonly List<P2> draft = new List<P2>();
        /// Нова траса до точки: звідки, повороти (null – автоматично).
        public Action<Mark, int, List<P2>> Lay;
        /// Від стіни малюємо з її внутрішнього боку, там, де й позначки.
        P2 In(P2 q)
        {
            var o = q; foreach (var w in Room.Walls.Where(w => w.Real)) { var u = (w.B - w.A).Unit; double t = (q - w.A).Dot(u); if (Math.Abs(u.Cross(q - w.A)) < 0.02 && t > -0.02 && t < w.Length + 0.02) o = o + new P2(-u.Y, u.X) * (0.08 + (R + 2 * U) / S); }
            return o;
        }
        PointF[] Shape(P2[] path, float off)
        {
            var at = path.Select(In).ToArray();
            // Кінці відсунуто від стін, тож сусідні повороти ставимо заново, щоб траса лишалася прямою.
            for (int k = 1; k + 1 < at.Length; k++) { bool v = Math.Abs(path[k - 1].X - path[k].X) < 0.005; at[k] = v ? new P2(at[k - 1].X, at[k].Y) : new P2(at[k].X, at[k - 1].Y); }
            if (at.Length > 2) { int k = at.Length - 2; bool v = Math.Abs(path[k].X - path[k + 1].X) < 0.005, h = Math.Abs(path[k].Y - path[k + 1].Y) < 0.005; if (v) at[k] = new P2(at[k + 1].X, at[k].Y); else if (h) at[k] = new P2(at[k].X, at[k + 1].Y); }
            return at.Select(k => { var x = Px(k.X, k.Y); return new PointF(x.X + off, x.Y + off); }).ToArray();
        }
        void Plot()
        {
            lanes.Clear(); if (Net == null || !ShowCables || Layer != "") return; int n = Net.Lines.Count; foreach (var l in Net.Lines.Where(l => l.Lit ? ShowLight : ShowPower)) foreach (var s in l.Path.Where(s => s.r == Room && s.path.Length > 1)) lanes.Add(new Lane { L = l, To = s.to, From = s.from, P = s.path, Q = Shape(s.path, (l.No - (n + 1) / 2f) * 3f * U) });
            if (ShowLow) foreach (var s in Net.Low.Where(s => s.D.R == Room && s.Path.Length > 1)) lanes.Add(new Lane { To = s.D, P = s.Path, Q = Shape(s.Path, -(n + 2) * 1.5f * U) });
        }
        (Lane l, int i) LaneAt(PointF m)
        {
            using var calm = Still(); Plot(); var p = Px(m.X, m.Y); float best = 6 * U; (Lane, int) o = (null, 0);
            foreach (var l in lanes.OrderBy(l => l.L != null && l.L == SelLine ? 0 : 1)) for (int i = 1; i < l.Q.Length; i++) { PointF a = l.Q[i - 1], b = l.Q[i]; float dx = b.X - a.X, dy = b.Y - a.Y, t = Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / Math.Max(0.01f, dx * dx + dy * dy))), d = (float)Math.Sqrt(Math.Pow(a.X + dx * t - p.X, 2) + Math.Pow(a.Y + dy * t - p.Y, 2)); if (d < best) { best = d; o = (l, i - 1); } }
            return o;
        }
        /// Береться за відрізок траси. Кінці прив'язані до приладів, тож біля них лишається короткий хвіст.
        bool Hold(PointF m)
        {
            var (l, i) = LaneAt(m); if (l == null || l.To == null) return false; var p = l.P.ToList(); upright = Math.Abs(p[i].X - p[i + 1].X) < Math.Abs(p[i].Y - p[i + 1].Y); P2 Near0(P2 a, P2 b) { double d = (b - a).Length, k = Math.Min(0.12, d / 3); return a + (b - a).Unit * k; }
            if (i == p.Count - 2) { var q = Near0(p[i + 1], p[i]); p.Insert(i + 1, q); p.Insert(i + 1, q); } if (i == 0) { var q = Near0(p[0], p[1]); p.Insert(1, q); p.Insert(1, q); i = 2; } bend = l; part = i; shape = p; return true;
        }
        void Pull(PointF m) { double c = upright ? m.X : m.Y; var b = Room.Box(); c = Math.Round(upright ? Math.Max(b.lo.X + 0.03, Math.Min(b.lo.X + b.size.X - 0.03, c)) : Math.Max(b.lo.Y + 0.03, Math.Min(b.lo.Y + b.size.Y - 0.03, c)), 2); foreach (var w in Room.Walls.Where(w => w.Real)) { double u = upright ? w.A.X : w.A.Y, v = upright ? w.B.X : w.B.Y; if (Math.Abs(u - v) < 0.05 && Math.Abs(u - c) < 0.14) c = u; } foreach (int k in new[] { part, part + 1 }) shape[k] = upright ? new P2(c, shape[k].Y) : new P2(shape[k].X, c); }
        /// Початок траси для точки, яку ведуть рукою: звідти ж, звідки вона живиться зараз.
        public bool StartWire(Mark m) { Plot(); var l = lanes.FirstOrDefault(x => x.To?.M == m); if (l == null) return false; Wire = m; draft.Clear(); wireFrom = l.P[0]; wireId = l.From; SelLine = null; SelMark = m; Invalidate(); return true; }
        P2 wireFrom; int wireId; public bool StepBack() { if (Wire == null) return false; if (draft.Count > 0) draft.RemoveAt(draft.Count - 1); else Wire = null; Invalidate(); return true; }
        void EndWire() { var m = Wire; Wire = null; var v = draft.ToList(); draft.Clear(); Lay?.Invoke(m, wireId, v); }

        void Cables(Graphics g, Line hot)
        {
            Plot(); void Run(PointF[] q, Color c, float[] dash, float w, bool edge = false) { if (q.Length < 2) return; if (edge && dash == null) using (var p = new Pen(Ink.Field, w + 3 * U) { LineJoin = LineJoin.Round }) g.DrawLines(p, q); using (var p = new Pen(c, w) { LineJoin = LineJoin.Round }) { if (dash != null) p.DashPattern = dash; g.DrawLines(p, q); } }
            foreach (var s in lanes.Where(s => s.L != null && s != bend).OrderBy(s => s.L == hot)) { var l = s.L; Run(s.Q, Color.FromArgb(hot != null && hot != l ? 60 : 230, Ink.Of(l)), Ink.Dash(l), (l == hot ? 4f : 1.8f + (float)Math.Min(1.7, l.Pc / 2500)) * U, l == hot); }
            foreach (var l in Net.Lines.Where(l => l.Lit ? ShowLight : ShowPower)) foreach (var d in l.Dots.Where(d => d.R == Room && d.Jog > 0)) Run(new[] { d.At, Room.Spot(d.M) }.Select(In).Select(k => Px(k.X, k.Y)).ToArray(), Color.FromArgb(hot != null && hot != l ? 60 : 230, Ink.Of(l)), Ink.Dash(l), 1.8f * U);
            foreach (var s in lanes.Where(s => s.L == null && s != bend)) Run(s.Q, Color.FromArgb(hot != null ? 60 : 200, Ink.Low), new[] { 1.5f, 3f }, 1.4f * U);
            // Підпис вибраної траси: марка, жили, спосіб прокладання, довжина.
            var tell = hot != null ? lanes.Where(s => s.L == hot && s.Q.Length > 1).OrderByDescending(s => Enumerable.Range(1, s.Q.Length - 1).Max(i => Math.Abs(s.Q[i].X - s.Q[i - 1].X) + Math.Abs(s.Q[i].Y - s.Q[i - 1].Y))).FirstOrDefault() : SelMark != null ? lanes.FirstOrDefault(s => s.L == null && s.To?.M == SelMark && s.Q.Length > 1) : null;
            if (tell != null && bend == null) { int k = Enumerable.Range(1, tell.Q.Length - 1).OrderByDescending(i => Math.Abs(tell.Q[i].X - tell.Q[i - 1].X) + Math.Abs(tell.Q[i].Y - tell.Q[i - 1].Y)).First(); var c = new PointF((tell.Q[k].X + tell.Q[k - 1].X) / 2, (tell.Q[k].Y + tell.Q[k - 1].Y) / 2); var low = tell.L != null ? null : Net.Low.FirstOrDefault(q => q.D == tell.To); string t = tell.L != null ? $"{tell.L.No}. {tell.L.Full}, {tell.L.LayText}, {Ink.One(tell.L.Length)} м" : low == null ? "" : $"{low.Cord.Name}, {Cords.Lay(low.Lay).brief}, {Ink.One(low.Length)} м"; if (t != "") using (var f = new Font("Segoe UI Semibold", 11.5f * U, GraphicsUnit.Pixel)) { var z = g.MeasureString(t, f); var r = new RectangleF(Math.Max(PadL + 4 * U, Math.Min(Width - z.Width - 18 * U, c.X - z.Width / 2 - 7 * U)), c.Y - z.Height / 2 - 3 * U, z.Width + 14 * U, z.Height + 6 * U); Ink.Card(g, r, 6 * U, Ink.Field, U); using (var b = new SolidBrush(Ink.Text)) g.DrawString(t, f, b, r.X + 7 * U, r.Y + 3 * U); } }
            if (bend != null) Run(Shape(shape.ToArray(), 0), bend.L == null ? Ink.Low : Ink.Of(bend.L), null, 3.5f * U, true);
            if (Wire != null && Boost <= 1 && Room.Marks.Contains(Wire))
            {
                var at = Mouse0; var v = draft.SelectMany(q => new[] { q.X, q.Y }).ToList(); var end = at == null ? Room.Spot(Wire) : new P2(at.Value.X, at.Value.Y); var q0 = Net.Square(wireFrom, v, end).Select(k => Px(k.X, k.Y)).ToArray(); if (q0.Length > 1) using (var pen = new Pen(Ink.Tape, 3 * U) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round }) g.DrawLines(pen, q0);
                using (var b = new SolidBrush(Ink.Tape)) foreach (var d in draft) { var z = Px(d.X, d.Y); g.FillEllipse(b, z.X - 4 * U, z.Y - 4 * U, 8 * U, 8 * U); } var c = Icon(Wire); using (var pen = new Pen(Ink.Tape, 2.5f * U)) g.DrawEllipse(pen, c.X - R * 1.5f, c.Y - R * 1.5f, 3 * R, 3 * R);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (Room == null || Small) return; if (Wire != null) { Invalidate(); return; } if (e.Button != MouseButtons.None || Tool != null || Cursor == Cursors.Hand && spaceOn) { Lit(null, null); return; } var m = At(e.Location); var (hr, hm) = OnTip(e.Location) ? (null, null) : Below(m); Lit(hr, hm); if (hm != null) { Cursor = Cursors.Hand; Ink.Tip(this, Tell(hm)); return; } var (l, i) = Near(m) == null ? LaneAt(m) : (null, 0);
            Cursor = l == null ? Cursors.Default : Math.Abs(l.P[i].X - l.P[i + 1].X) < Math.Abs(l.P[i].Y - l.P[i + 1].Y) ? Cursors.SizeWE : Cursors.SizeNS; Ink.Tip(this, l == null ? null : (l.L == null ? l.To.Title : l.L.No + ". " + l.L.Name) + ". Потягни, щоб прокласти по-своєму");
        }
    }

    class WallView : Sheet
    {
        public Wall Wall; public WallPhoto Photo; public Mark Sel; public string Tool; public bool Busy;
        public PointF? Spot, From, To;
        public Net Net; public event Action Changed; public event Action<Mark, Point> WantMenu; Mark drag; PointF start; readonly Dictionary<Mark, PointF> held = new Dictionary<Mark, PointF>();
        /// Вибір кількох спільний із планом.
        public HashSet<Mark> Many = new HashSet<Mark>(); protected override bool Framed => Tool == null && Wall != null;
        protected override void Frame(RectangleF box, bool add) { if (!add) Many.Clear(); else if (Many.Count == 0 && Sel != null) Many.Add(Sel); var a = Px(box.X, box.Y); var b = Px(box.Right, box.Bottom); var q = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y); foreach (var m in Room.Marks.Where(m => m.Wall == Wall.Id && Body(m).IntersectsWith(q))) Many.Add(m); Settle(); }
        public void Settle() { Sel = Many.Count == 1 ? Many.First() : null; if (Many.Count < 2) Many.Clear(); Spot = null; Invalidate(); Changed?.Invoke(); }
        protected override void Menu(PointF p, Point at) { if (Wall == null) return; var k = Near(p); if (k != null && !Many.Contains(k)) { Many.Clear(); Sel = k; Spot = Pos(k); Invalidate(); Changed?.Invoke(); } WantMenu?.Invoke(k, at); }
        public override string Ask => Sel == null || Wall == null || Sel.Wall != Wall.Id ? null : "Від: " + Room.Ref(Sel, !Second).name;
        protected override void Exact(double cm) { var m = Sel; if (m == null) return; double x = m.X, y = m.Y; if (drag == m) Back(); drag = null; int i = Room.Marks.IndexOf(m); if (i < 0) return; Room.Edit(() => { var q = Room.Marks[i]; q.X = x; q.Y = y; Room.Away(q, !Second, cm / 100); }); Spot = Pos(m); Changed?.Invoke(); }
        void Back() { foreach (var h in held) { h.Key.X = h.Value.X; h.Key.Y = h.Value.Y; } }
        double L => Wall == null ? 4 : Wall.Length;
        double Hh => Wall == null ? 2.7 : Wall.Height * Room.Hk;
        protected override RectangleF World => new RectangleF(-0.35f, -0.3f, (float)L + 0.7f, (float)Hh + 0.55f);
        string pill; (double?, double?) pillWas; public event Action OpenPanel;
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); if (Sel?.Kind == "Щит") OpenPanel?.Invoke(); }
        string refs; (string id, double v, string name)? aim; Mark slide; bool lift; float tug;
        /// Спуск кабелю відсунуто вбік (метри від приладу) або змінено висоту траси на стіні.
        public Action<Mark, double> Jogged; public Action<double> Lifted;
        /// Прямовисний кабель під мишею.
        Mark RiserAt(PointF p) { if (Net == null || Wall == null) return null; var q = Px(p.X, p.Y); float top = Px(0, Hh - Net.Level(Room, Wall)).Y; return Room.Marks.Where(m => m.Wall == Wall.Id && Net.Dots.Any(d => d.M == m) && (Net.Lines.Any(l => l.Dots.Any(d => d.M == m)) || Net.Low.Any(l => l.D.M == m))).FirstOrDefault(m => { var b = Body(m); float mid = b.Y + b.Height / 2; return Math.Abs(Riser(m) - q.X) < 6 * U && q.Y > Math.Min(top, mid) && q.Y < Math.Max(top, mid); }); }
        bool LevelAt(PointF p) { if (Net == null || Wall == null || Net.Lines.Count == 0) return false; var q = Px(p.X, p.Y); return Math.Abs(Px(0, Hh - Net.Level(Room, Wall)).Y - q.Y) < 8 * U && p.X > 0 && p.X < L; }
        protected override RectangleF? Chosen { get { if (Sel == null || Wall == null || Sel.Wall != Wall.Id) return null; var q = Body(Sel); var d = Place(Sel); foreach (var p in new[] { d.PillX, d.PillY }) if (p.Right > q.Left - 90 * U && p.Left < q.Right + 90 * U) q = RectangleF.Union(q, p); return q; } }

        /// Прямокутник предмета на екрані.
        RectangleF Body(Mark m)
        {
            var c = Px(Pos(m).X, Pos(m).Y); if (Kind.Of(m.Kind).Name == "Розетка" || m.Kind == "Вимикач") { float one = Math.Max(17 * U, 0.071f * S), h = one * 1.25f, w = one * m.Places + h - one; return new RectangleF(c.X - w / 2, c.Y - h / 2, w, h); }
            var z = Room.SizeOf(m); float a = Math.Max(18 * U, (float)z.w * S), b = Math.Max(18 * U, (float)z.h * S); return new RectangleF(c.X - a / 2, c.Y - b / 2, a, b);
        }
        /// Розміри вибраного: лінії, числа й кінці, за які їх перечіплюють.
        class Dim { public float LineY, LineX, X0, X1, Y0, Y1; public PointF KnobX, KnobY; public RectangleF PillX, PillY; }
        /// Де на екрані йде прямовисна ділянка кабелю цього приладу.
        PanelNode Node(Mark m) => Net?.Nodes.FirstOrDefault(n => n.Id == m.Panel);
        float Riser(Mark m) { var d = Net?.Dots.FirstOrDefault(x => x.M == m); return Px(d == null ? Pos(m).X : (d.At - Wall.A).Dot((Wall.B - Wall.A).Unit), 0).X; }
        /// Шукає вільне місце: не на дверях, вікнах, приладах, кабелях та інших числах.
        Dim Place(Mark m)
        {
            var d = new Dim(); var q = Body(m); var c = Px(Pos(m).X, Pos(m).Y); PointF a0 = Px(0, 0), b0 = Px(L, Hh); var rx = Room.Ref(m, true); var ry = Room.Ref(m, false); float ax = Px(rx.v, 0).X, by = Px(0, Hh - ry.v).Y; bool bigX = Room.SizeOf(m).w >= 0.15, bigY = Room.SizeOf(m).h >= 0.15;
            float ex = bigX ? (ax < c.X ? q.Left : q.Right) : c.X, ey = bigY ? (by < c.Y ? q.Top : q.Bottom) : c.Y, h = 21 * U * Ink.Scale; float Wide(double v) => (Ink.M(v).Length * 7.4f + 14) * U * Ink.Scale; float wx = Wide(Room.Gap(m, true)), wy = Wide(Room.Gap(m, false));
            var bad = new List<(RectangleF r, float k)> { (RectangleF.Inflate(q, 6 * U, 6 * U), 6) }; if (Photo == null) foreach (var o in Wall.Holes) { var p = Px(o.X * Wall.K, Hh - (o.Bottom + o.H) * Room.Hk); bad.Add((RectangleF.Inflate(new RectangleF(p.X, p.Y, (float)(o.W * Wall.K * S), (float)(o.H * Room.Hk * S)), 0.05f * S, 0), 4)); }
            foreach (var o in Room.Marks.Where(o => o != m && o.Wall == Wall.Id)) { bad.Add((RectangleF.Inflate(Body(o), 4 * U, 4 * U), 5)); if (Net?.Lines.Any(l => l.Dots.Any(x => x.M == o)) == true) { float rise = Riser(o); bad.Add((new RectangleF(rise - 3 * U, a0.Y, 6 * U, Body(o).Top - a0.Y), 1.5f)); float ox = Px(Pos(o).X, 0).X, oy = Body(o).Y + Body(o).Height / 2; if (Math.Abs(ox - rise) > 2) bad.Add((RectangleF.FromLTRB(Math.Min(ox, rise), oy - 3 * U, Math.Max(ox, rise), oy + 3 * U), 1.5f)); } }
            bad.Add((new RectangleF(Riser(m) - 3 * U, a0.Y, 6 * U, Math.Max(0, q.Top - a0.Y)), 1)); bad.Add((new RectangleF((a0.X + b0.X) / 2 - 40 * U, a0.Y - 28 * U, 80 * U, 26 * U), 6)); bad.Add((new RectangleF(0, H0, Width, Height), 8));
            float Cost(RectangleF r) { float s = 0; foreach (var (o, k) in bad) { var z = RectangleF.Intersect(o, r); if (z.Width > 0 && z.Height > 0) s += k * (z.Width * z.Height) / (r.Width * r.Height); } return s + (r.Left < 2 * U || r.Right > Width - 50 * U || r.Top < 2 * U ? 9 : 0); }
            float best = 1e9f; bool tight = Math.Abs(ex - ax) < wx + 20 * U;
            var ys = m.Ox.HasValue ? new[] { c.Y + (float)m.Ox.Value * S } : new[] { -30, 30, -56, 56, -82, 82, -110, 110 }.Select(o => o < 0 ? q.Top + o * U : q.Bottom + o * U).Where(v => v > a0.Y + 8 * U && v < b0.Y - 8 * U).Concat(new[] { b0.Y + 26 * U }).ToArray();
            for (int i = 0; i < ys.Length; i++) foreach (float px in tight ? new[] { Math.Max(ax, ex) + wx / 2 + 12 * U, Math.Min(ax, ex) - wx / 2 - 12 * U } : new[] { (ax + ex) / 2 }) { var r = new RectangleF(px - wx / 2, ys[i] - h / 2, wx, h); float s = Cost(r) + i * 0.12f + (ys[i] > b0.Y ? 0.5f : 0) + 0.5f * Cost(RectangleF.FromLTRB(Math.Min(ax, ex), ys[i] - U, Math.Max(ax, ex) + U, ys[i] + U)); if (s < best) { best = s; d.LineY = ys[i]; d.PillX = r; } }
            d.X0 = ax; d.X1 = ex; d.KnobX = new PointF(ax, d.LineY); bad.Add((RectangleF.Inflate(d.PillX, 4 * U, 4 * U), 7)); bad.Add((new RectangleF(ax - 8 * U, d.LineY - 8 * U, 16 * U, 16 * U), 5)); best = 1e9f; tight = Math.Abs(ey - by) < h + 22 * U;
            var xs = m.Oy.HasValue ? new[] { c.X + (float)m.Oy.Value * S } : new[] { 40, -40, 70, -70, 100, -100, 135, -135 }.Select(o => o < 0 ? q.Left + o * U : q.Right + o * U).Where(v => v > a0.X + 8 * U && v < b0.X - 8 * U).Concat(new[] { b0.X + 32 * U, a0.X - 32 * U }).ToArray();
            for (int i = 0; i < xs.Length; i++) foreach (float cy in tight ? new[] { Math.Min(by, ey) - h / 2 - 10 * U, Math.Max(by, ey) + h / 2 + 10 * U } : new[] { (by + ey) / 2, by + (ey - by) * 0.3f, by + (ey - by) * 0.7f }) { var r = new RectangleF(xs[i] - wy / 2, cy - h / 2, wy, h); bool outside = xs[i] > b0.X || xs[i] < a0.X; float s = Cost(r) + i * 0.1f + (outside ? 0.5f : 0) + 0.8f * Cost(RectangleF.FromLTRB(xs[i] - U, Math.Min(by, ey), xs[i] + U, Math.Max(by, ey) + U)); if (s < best) { best = s; d.LineX = xs[i]; d.PillY = r; } }
            d.Y0 = by; d.Y1 = ey; d.KnobY = new PointF(d.LineX, by); return d;
        }
        PointF Pos(Mark m) => new PointF((float)(m.X * Wall.K), (float)(Hh - m.Y * Room.Hk));
        Mark Near(PointF p) { var q = Px(p.X, p.Y); return Room.Marks.Where(m => m.Wall == Wall.Id && RectangleF.Inflate(Body(m), 4 * U, 4 * U).Contains(q)).OrderBy(m => Body(m).Width * Body(m).Height).FirstOrDefault(); }
        PointF Clamp(PointF p) => new PointF(Math.Max(0, Math.Min((float)L, p.X)), Math.Max(0, Math.Min((float)Hh, p.Y)));
        protected override bool Grab(PointF p)
        {
            if (Wall == null) return false;
            if (Tool == "measure") { From = To = Clamp(p); return true; }
            if (Sel != null && Sel.Wall == Wall.Id) { var d = Place(Sel); var q = Px(p.X, p.Y); bool On(PointF a) => Math.Abs(a.X - q.X) + Math.Abs(a.Y - q.Y) < 16 * U; refs = On(d.KnobX) ? "x" : On(d.KnobY) ? "y" : null; if (refs != null) { aim = null; return true; } pill = d.PillX.Contains(q) ? "x" : d.PillY.Contains(q) ? "y" : null; if (pill != null) { pillWas = (Sel.Ox, Sel.Oy); return true; } }
            if (Plus) return false; slide = null; lift = false; drag = Near(p); if (drag == null && Tool == null) { slide = RiserAt(p); if (slide == null) lift = LevelAt(p); tug = slide != null ? p.X : p.Y; return slide != null || lift; } if (drag == null) return false; held.Clear(); start = p; bool many = Many.Contains(drag); foreach (var m in many ? Many.Where(m => m.Wall == Wall.Id).ToList() : new List<Mark> { drag }) held[m] = new PointF((float)m.X, (float)m.Y); if (many) return true;
            Many.Clear(); Sel = drag; Changed?.Invoke(); Invalidate(); return true;
        }
        void Put(Mark m, PointF p) { p = Clamp(p); m.X = Math.Round(p.X / Wall.K, 3); m.Y = Math.Round((Hh - p.Y) / Room.Hk, 3); }
        protected override void Drag(PointF p) { if (slide != null || lift) { tug = slide != null ? Clamp(p).X : Clamp(p).Y; Invalidate(); return; } if (Tool == "measure") To = Clamp(p); else if (pill != null) { if (pill == "x") Sel.Ox = Math.Round(p.Y - Pos(Sel).Y, 3); else Sel.Oy = Math.Round(p.X - Pos(Sel).X, 3); } else if (refs != null) { double v = refs == "x" ? p.X : Hh - p.Y; aim = Room.Refs(Sel, refs == "x").OrderBy(r => Math.Abs(r.v - v)).First(); } else if (drag != null) { if (held.Count == 1) Put(drag, p); else foreach (var h in held) Put(h.Key, new PointF((float)(h.Value.X * Wall.K) + p.X - start.X, (float)(Hh - h.Value.Y * Room.Hk) + p.Y - start.Y)); } Invalidate(); }
        protected override void Drop(PointF p)
        {
            if (slide != null) { var m0 = slide; slide = null; Jogged?.Invoke(m0, Math.Round(tug - Pos(m0).X, 3)); Invalidate(); return; } if (lift) { lift = false; Lifted?.Invoke(Math.Round(Hh - tug, 3)); Invalidate(); return; }
            if (Tool == "measure") { Changed?.Invoke(); return; }
            if (pill != null) { pill = null; double? nx = Sel.Ox, nyy = Sel.Oy; Sel.Ox = pillWas.Item1; Sel.Oy = pillWas.Item2; int k = Room.Marks.IndexOf(Sel); Room.Edit(() => { Room.Marks[k].Ox = nx; Room.Marks[k].Oy = nyy; }); Changed?.Invoke(); Invalidate(); return; }
            if (refs != null) { bool x1 = refs == "x"; refs = null; if (aim is var a && a.HasValue) { int k = Room.Marks.IndexOf(Sel); Room.Edit(() => { if (x1) { Room.Marks[k].Rx = a.Value.id; Room.Marks[k].Ox = null; } else { Room.Marks[k].Ry = a.Value.id; Room.Marks[k].Oy = null; } }); } aim = null; Changed?.Invoke(); Invalidate(); return; }
            if (drag == null) return;
            var now = held.Keys.Select(x => (i: Room.Marks.IndexOf(x), x.X, x.Y)).Where(x => x.i >= 0).ToList(); var m = drag; Back(); drag = null;
            Room.Edit(() => { foreach (var n in now) { Room.Marks[n.i].X = n.X; Room.Marks[n.i].Y = n.Y; } }); if (held.Count == 1) Spot = Pos(m); Changed?.Invoke(); Invalidate();
        }
        protected override void Pick(PointF p)
        {
            if (Wall == null || Tool == "measure" || refs != null || pill != null) { refs = null; pill = null; return; }
            drag = null; slide = null; lift = false; if (Plus && Tool == null) { var one = Near(p); if (one == null) return; if (Many.Count == 0 && Sel != null) Many.Add(Sel); if (!Many.Remove(one)) Many.Add(one); Settle(); return; } Many.Clear();
            if (p.X < 0 || p.Y < 0 || p.X > L || p.Y > Hh) { Sel = null; Spot = null; }
            else if (Tool != null && Near(p) == null)
            {
                var m = new Mark { Wall = Wall.Id, Kind = Tool }; Put(m, p); Room.Edit(() => Room.Marks.Add(m)); Sel = m; Spot = Pos(m);
            }
            else { Sel = Near(p); Spot = Sel != null ? Pos(Sel) : p; }
            Changed?.Invoke(); Invalidate();
        }
        /// Місце на стіні в координатах скану: для пошуку оригінального фото.
        public (double x, double h)? SpotScan => Spot.HasValue && Wall != null ? (Spot.Value.X / Wall.K, (Hh - Spot.Value.Y) / Room.Hk) : ((double, double)?)null;

        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Wall == null) { Empty(g, Room == null ? "Кімнат ще немає." : "У цьому скані немає стін."); return; }
            using var calm = Still(); PointF a = Px(0, 0), b = Px(L, Hh); var box = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            if (Photo != null) { g.InterpolationMode = S * WallPhoto.Pixel < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(Photo.Image, box); }
            else Paint(g, box);
            using (var p = new Pen(Ink.Wall, 3 * U)) g.DrawRectangle(p, box.X, box.Y, box.Width, box.Height);
            if (Photo == null && Boost <= 1) using (var f = F(9.5f)) Label(g, Busy ? "Складаю рівне фото стіни…" : "", f, Ink.Soft, new PointF((a.X + b.X) / 2, b.Y - 14 * U), 0, false);
            using (var f = F(10)) using (var fb = F(12, true)) using (var dash = new Pen(Color.FromArgb(200, Ink.Petrol), U) { DashStyle = DashStyle.Dash }) using (var line = new Pen(Ink.Text, U))
            {
                Label(g, Ink.M(L) + " м" + (Photo == null && !Busy && Boost <= 1 ? ", без фото" : ""), fb, Ink.Text, new PointF((a.X + b.X) / 2, a.Y - 15 * U), 0, false);
                var here = Room.Marks.Where(m => m.Wall == Wall.Id).ToList(); if (Net != null) Cables(g, here);
                if ((slide != null || lift) && Moved) using (var pen = new Pen(Ink.Tape, 3 * U) { DashStyle = DashStyle.Dash }) { var z = Px(tug, tug); if (slide != null) { g.DrawLine(pen, z.X, a.Y, z.X, b.Y); Label(g, Ink.M(Math.Abs(tug - Pos(slide).X)) + " м від приладу", f, Ink.Text, new PointF(z.X, a.Y + 16 * U), 0, true); } else { g.DrawLine(pen, a.X, z.Y, b.X, z.Y); Label(g, "висота " + Ink.M(Hh - tug) + " м", f, Ink.Text, new PointF((a.X + b.X) / 2, z.Y - 14 * U), 0, true); } }
                foreach (var m in here) Plate(g, m, Px(Pos(m).X, Pos(m).Y), m == Sel || Many.Contains(m));
                if (Sel != null && here.Contains(Sel)) Dims(g, Sel, f);
                if (Spot.HasValue && Sel == null) { var c = Px(Spot.Value.X, Spot.Value.Y); using (var p = new Pen(Ink.Tape, 2 * U)) g.DrawEllipse(p, c.X - 8 * U, c.Y - 8 * U, 16 * U, 16 * U); }
                if (Tool == "measure" && From.HasValue && To.HasValue && From != To)
                {
                    PointF p = Px(From.Value.X, From.Value.Y), q = Px(To.Value.X, To.Value.Y); using (var w = new Pen(Ink.Field, 5 * U)) g.DrawLine(w, p, q); using (var t = new Pen(Ink.Alert, 2 * U)) g.DrawLine(t, p, q);
                    double d = Math.Sqrt(Math.Pow(From.Value.X - To.Value.X, 2) + Math.Pow(From.Value.Y - To.Value.Y, 2));
                    Label(g, Ink.M(d) + " м", fb, Ink.Alert, new PointF((p.X + q.X) / 2, (p.Y + q.Y) / 2 - 16 * U), 0, true);
                }
            }
            Over(g);
        }

        /// Увесь шлях кабелю цією стіною: від приладу до траси, далі вздовж стіни до кута чи щита або на стелю.
        void Cables(Graphics g, List<Mark> here)
        {
            var u = (Wall.B - Wall.A).Unit; double level = Net.Level(Room, Wall), edge = Net.Set.Way == "floor" ? Hh : 0; var panel = here.FirstOrDefault(m => m.Kind == "Щит"); var rack = here.FirstOrDefault(m => m.Kind == "Слабкострумова шафа") ?? panel; int all = Net.Lines.Count, low = 0;
            P2 Up(Mark m) => Net.Dots.First(d => d.M == m).At; float Xu(Mark m) => Px((Up(m) - Wall.A).Dot(u), 0).X;
            /// Від приладу до прямовисної ділянки: рівно над ним або вбік, повз вікно.
            void Foot(Pen p, Mark m, float x, float y) { var q = Body(m); if (Math.Abs(Xu(m) - Px(Pos(m).X, 0).X) < 2) { g.DrawLine(p, x, y, x, Net.Set.Way == "floor" ? q.Bottom : q.Top); return; } float h = q.Y + q.Height / 2; g.DrawLines(p, new[] { new PointF(x, y), new PointF(x, h), new PointF(x < q.X ? q.X : q.Right, h) }); }
            bool On(P2 p, out double t) { t = (p - Wall.A).Dot(u); return Math.Abs(u.Cross(p - Wall.A)) < 0.02 && t > -0.02 && t < L + 0.02; }
            void Go(P2[] path, Mark end, Color c, float shift, Mark hub, bool first)
            {
                float y = Px(0, Hh - level).Y + shift; using (var p = new Pen(c, 2.4f * U) { DashPattern = new[] { 3f, 1.6f } })
                {
                    float X(int i, double t) => Px(t, 0).X + (i == 0 && first && hub != null ? shift : 0);
                    for (int i = 0; i < path.Length; i++)
                    {
                        if (!On(path[i], out var t)) continue; float x = X(i, t); bool next = i + 1 < path.Length, mine = next && On(path[i + 1], out _), before = i > 0 && On(path[i - 1], out _), same = next && (path[i + 1] - path[i]).Length < 0.01;
                        if (mine) { On(path[i + 1], out var t2); g.DrawLine(p, x, y, X(i + 1, t2), y); }
                        // Тут траса покидає стіну: на стелю або в підлогу.
                        if (next && !mine && t > 0.03 && t < L - 0.03 || i > 0 && !before && t > 0.03 && t < L - 0.03) g.DrawLine(p, x, y, x, Px(0, edge).Y);
                        if (i == 0 && first && hub != null) Foot(p, hub, x, y);
                    }
                    if (end != null && here.Contains(end)) Foot(p, end, Xu(end), y);
                }
            }
            foreach (var l in Net.Lines)
            {
                float shift = Math.Max(-9, Math.Min(9, (l.No - (all + 1) / 2f) * 3)) * U; var c = Ink.Of(l);
                foreach (var s in l.Path.Where(s => s.r == Room)) { var end = s.to?.R == Room ? s.to : null; var hub = l.Home.Dot?.M; if (hub != null && !here.Contains(hub)) hub = null; bool start = hub != null && (Up(hub) - s.path[0]).Length < 0.01; Go(s.path, end?.M, c, shift, hub, start); }
            }
            foreach (var s in Net.Low.Where(s => s.D.R == Room)) Go(s.Path, s.D.M, Ink.Low, (12 + low++ % 3 * 3) * U, rack, rack != null && (Up(rack) - s.Path[0]).Length < 0.01);
        }

        /// Стіна без фото: штукатурка, вікна й двері.
        void Paint(Graphics g, RectangleF box)
        {
            using (var b = new SolidBrush(Ink.Plaster)) g.FillRectangle(b, box);
            if (Wall.Tile) { using (var b = new SolidBrush(Ink.Tile)) g.FillRectangle(b, box); float z = 0.3f * S; using (var pen = new Pen(Ink.Tile2, Math.Max(U * 0.8f, 0.005f * S))) { for (float x = box.X + z; x < box.Right; x += z) g.DrawLine(pen, x, box.Y, x, box.Bottom); for (float y = box.Bottom - z; y > box.Y; y -= z) g.DrawLine(pen, box.X, y, box.Right, y); } }
            foreach (var h in Wall.Holes)
            {
                var p = Px(h.X * Wall.K, Hh - (h.Bottom + h.H) * Room.Hk); var q = new RectangleF(p.X, p.Y, (float)(h.W * Wall.K * S), (float)(h.H * Room.Hk * S)); float e = 0.05f * S; using (var pen = new Pen(Ink.Edge, U)) using (var frame = new SolidBrush(Ink.Field))
                {
                    var o = h.Kind == "windows" ? RectangleF.Inflate(q, e, e) : new RectangleF(q.X - e, q.Y - e, q.Width + 2 * e, q.Height + e); g.FillRectangle(frame, o); g.DrawRectangle(pen, o.X, o.Y, o.Width, o.Height);
                    if (h.Kind == "windows") { using (var sky = new LinearGradientBrush(RectangleF.Inflate(q, 1, 1), Ink.Dark ? Color.FromArgb(39, 80, 92) : Color.FromArgb(150, 208, 224), Ink.Dark ? Color.FromArgb(58, 104, 112) : Color.FromArgb(214, 236, 240), 90f)) g.FillRectangle(sky, q); g.FillRectangle(frame, q.X + q.Width / 2 - e / 2, q.Y, e, q.Height); }
                    else if (h.Kind == "doors") { using (var wood = new SolidBrush(Ink.ObjWood)) g.FillRectangle(wood, q); using (var knob = new SolidBrush(Ink.Dark ? Color.FromArgb(176, 186, 183) : Color.FromArgb(96, 104, 102))) using (var k = Ink.Round(new RectangleF(q.Right - 0.17f * S, q.Y + q.Height * 0.52f, 0.13f * S, 0.03f * S), 0.015f * S)) g.FillPath(knob, k); }
                    else using (var dark = new SolidBrush(Ink.Paper)) g.FillRectangle(dark, q);
                }
            }
        }

        /// Розетки й вимикачі – рамкою на потрібну кількість місць, решта – значком.
        void Plate(Graphics g, Mark m, PointF c, bool on)
        {
            var ln = Net?.LineOf(m); var color = ln != null ? Ink.Of(ln) : Kind.Of(m.Kind).Low ? Ink.Low : m.Kind == "Щит" ? Ink.Text : Ink.Petrol; bool sock = Kind.Of(m.Kind).Name == "Розетка";
            if (!sock && m.Kind != "Вимикач") { Thing(g, m, Body(m), on, color); return; }
            float one = Math.Max(17 * U, 0.071f * S), h = one * 1.25f, w = one * m.Places + h - one; var q = new RectangleF(c.X - w / 2, c.Y - h / 2, w, h);
            if (on) using (var p = Ink.Round(RectangleF.Inflate(q, 4 * U, 4 * U), h * 0.3f)) using (var pen = new Pen(Ink.Tape, 4 * U)) g.DrawPath(pen, p);
            using (var p = Ink.Round(q, h * 0.16f)) using (var b = new SolidBrush(Color.FromArgb(250, 250, 248))) using (var pen = new Pen(color, 2.2f * U)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            using (var gray = new Pen(Color.FromArgb(124, 137, 133), U)) using (var well = new SolidBrush(Color.FromArgb(222, 228, 225))) using (var dot = new SolidBrush(Color.FromArgb(40, 48, 46)))
                for (int i = 0; i < m.Places; i++)
                {
                    float x = c.X + (i - (m.Places - 1) / 2f) * one, k = one * 0.4f;
                    if (sock) { g.FillEllipse(well, x - k, c.Y - k, 2 * k, 2 * k); g.DrawEllipse(gray, x - k, c.Y - k, 2 * k, 2 * k); foreach (var s in new[] { -1, 1 }) g.FillEllipse(dot, x + s * k * 0.45f - k * 0.16f, c.Y - k * 0.16f, k * 0.32f, k * 0.32f); }
                    else if (m.Switch == "d") { g.FillEllipse(well, x - k * 0.7f, c.Y - k * 0.7f, k * 1.4f, k * 1.4f); g.DrawEllipse(gray, x - k * 0.7f, c.Y - k * 0.7f, k * 1.4f, k * 1.4f); g.DrawLine(gray, x, c.Y, x, c.Y - k * 0.7f); }
                    else { g.DrawRectangle(gray, x - k, c.Y - k, 2 * k, 2 * k); if (m.Switch == "2" || m.Switch == "p2" || m.Switch == "bl") g.DrawLine(gray, x, c.Y - k, x, c.Y + k); else if (m.Switch == "3") foreach (int z in new[] { -1, 1 }) g.DrawLine(gray, x + z * k / 3, c.Y - k, x + z * k / 3, c.Y + k); else if (m.Switch == "m" || m.Switch == "t" || m.Switch == "b") g.DrawEllipse(gray, x - k * 0.45f, c.Y - k * 0.45f, k * 0.9f, k * 0.9f); else if (m.Switch == "p" || m.Switch == "x") { g.DrawLine(gray, x - k * 0.5f, c.Y, x + k * 0.5f, c.Y - k * 0.4f); g.DrawLine(gray, x - k * 0.5f, c.Y, x + k * 0.5f, c.Y + k * 0.4f); } }
                }
        }

        /// Щит, лічильник, батарея та інше – в розмірі стіни.
        void Thing(Graphics g, Mark m, RectangleF q, bool on, Color color)
        {
            if (new[] { "Стояк", "Труби", "Пошкодження", "Інше", Net.BoxKind }.Contains(m.Kind)) { Ink.Badge(g, m, q.X + q.Width / 2, q.Y + q.Height / 2, 12 * U, on, color); return; }
            bool round = m.Kind == "Точка Wi-Fi" || m.Kind == "Камера" || m.Kind.StartsWith("Датчик"), door = m.Kind == "Щит" || m.Kind == "Слабкострумова шафа"; float k = round ? q.Width / 2 : Math.Min(6 * U, q.Width * 0.12f); bool inside = door && (m.Kind != "Щит" || Node(m)?.Board.Spec.Mount != "out");
            if (on) using (var p = Ink.Round(RectangleF.Inflate(q, 4 * U, 4 * U), k + 4 * U)) using (var pen = new Pen(Ink.Tape, 4 * U)) g.DrawPath(pen, p);
            // Накладний відкидає тінь, вбудований сидить у рамці ніші.
            if (!inside) using (var s = new SolidBrush(Ink.Shadow)) using (var p = Ink.Round(new RectangleF(q.X + 3 * U, q.Y + 4 * U, q.Width, q.Height), k)) g.FillPath(s, p); else using (var pen = new Pen(Ink.Edge, U) { DashStyle = DashStyle.Dash }) { var n = RectangleF.Inflate(q, 3 * U, 3 * U); g.DrawRectangle(pen, n.X, n.Y, n.Width, n.Height); }
            using (var p = Ink.Round(q, k)) using (var b = new LinearGradientBrush(RectangleF.Inflate(q, 1, 1), Color.FromArgb(252, 252, 250), Color.FromArgb(222, 228, 225), 90f)) using (var pen = new Pen(Color.FromArgb(110, 124, 120), 1.5f * U)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            using (var gray = new Pen(Color.FromArgb(124, 137, 133), U)) using (var dark = new SolidBrush(Color.FromArgb(70, 84, 81)))
            {
                if (m.Kind == "Батарея") { int n = Math.Max(4, (int)(q.Width / (9 * U))); for (int i = 1; i < n; i++) g.DrawLine(gray, q.X + q.Width * i / n, q.Y + 3 * U, q.X + q.Width * i / n, q.Bottom - 3 * U); return; }
                if (door)
                {
                    var i = RectangleF.Inflate(q, -q.Width * 0.08f, -q.Height * 0.08f); g.DrawRectangle(gray, i.X, i.Y, i.Width, i.Height); using (var h = Ink.Round(new RectangleF(i.Right - q.Width * 0.09f, q.Y + q.Height * 0.45f, q.Width * 0.04f, q.Height * 0.1f), 2 * U)) g.FillPath(dark, h);
                    // Смужки дверцят – за кількістю рейок.
                    int n = m.Kind == "Щит" ? Math.Max(1, Node(m)?.Board.Spec.Rails ?? 1) : 1; if (m.Kind == "Щит" && q.Height > 40 * U) using (var w = new SolidBrush(Color.FromArgb(60, color == Ink.Text ? Ink.Petrol : color))) for (int a = 0; a < n; a++) g.FillRectangle(w, i.X + i.Width * 0.1f, i.Y + i.Height * (a + 0.3f) / n, i.Width * 0.66f, i.Height * 0.4f / n);
                }
                float z = Math.Min(Math.Min(q.Width, q.Height) * (door ? 0.34f : 0.7f), 26 * U); Ink.Icon(g, Ink.IconOf(m), q.X + (q.Width - z) / 2, q.Y + (q.Height - z) / 2, z, Color.FromArgb(50, 62, 60));
            }
        }

        /// Розміри вибраної точки. Жовтий кінець можна перетягнути: до кута, вікна, дверей чи іншої розетки.
        void Dims(Graphics g, Mark m, Font f)
        {
            var d = Place(m); var q0 = Body(m); float Cl(float v, float a, float b) => Math.Max(a, Math.Min(b, v));
            using (var p = new Pen(Ink.Petrol, 1.6f * U)) using (var thin = new Pen(Color.FromArgb(150, Ink.Petrol), U))
            {
                // Тонкі виноски ведуть від предмета й точки відліку до розмірної лінії.
                g.DrawLine(p, d.X0, d.LineY, d.X1, d.LineY); g.DrawLine(thin, d.X1, Cl(d.LineY, q0.Top, q0.Bottom), d.X1, d.LineY + (d.LineY > q0.Bottom ? 5 : -5) * U); if (d.LineY > Px(0, Hh).Y) g.DrawLine(thin, d.X0, Px(0, Hh).Y, d.X0, d.LineY);
                g.DrawLine(p, d.LineX, d.Y0, d.LineX, d.Y1); g.DrawLine(thin, Cl(d.LineX, q0.Left, q0.Right), d.Y1, d.LineX + (d.LineX > q0.Right ? 5 : -5) * U, d.Y1); var e0 = Px(0, 0).X; var e1 = Px(L, 0).X; if (d.LineX > e1 || d.LineX < e0) g.DrawLine(thin, Cl(d.LineX, e0, e1), d.Y0, d.LineX, d.Y0);
            }
            void Pill(string a, float px, float py) { var z = g.MeasureString(a, f); var q = new RectangleF(px - z.Width / 2 - 5 * U, py - z.Height / 2 - U, z.Width + 10 * U, z.Height + 2 * U); using (var k = Ink.Round(q, q.Height / 2)) using (var b = new SolidBrush(Ink.Petrol)) g.FillPath(b, k); using (var b = new SolidBrush(Ink.OnPetrol)) g.DrawString(a, f, b, px - z.Width / 2, py - z.Height / 2); }
            void Knob(PointF q) { using (var b = new SolidBrush(Ink.Tape)) using (var p = new Pen(Ink.Petrol, 2 * U)) { g.FillEllipse(b, q.X - 6 * U, q.Y - 6 * U, 12 * U, 12 * U); g.DrawEllipse(p, q.X - 6 * U, q.Y - 6 * U, 12 * U, 12 * U); } }
            Knob(d.KnobX); Knob(d.KnobY); Pill(Ink.M(Room.Gap(m, true)), d.PillX.X + d.PillX.Width / 2, d.LineY); Pill(Ink.M(Room.Gap(m, false)), d.LineX, d.PillY.Y + d.PillY.Height / 2);
            if (refs == null) return; bool side = refs == "x"; PointF a0 = Px(0, 0), b0 = Px(L, Hh);
            foreach (var r in Room.Refs(m, side)) { bool hit = aim.HasValue && aim.Value.id == r.id; using (var p = new Pen(Ink.Tape, (hit ? 3.5f : 1.4f) * U)) { if (!hit) p.DashPattern = new[] { 4f, 4f }; if (side) { float q = Px(r.v, 0).X; g.DrawLine(p, q, a0.Y - 6 * U, q, b0.Y); } else { float q = Px(0, Hh - r.v).Y; g.DrawLine(p, a0.X, q, b0.X + 6 * U, q); } } }
            if (aim.HasValue) Pill("Від: " + aim.Value.name, (a0.X + b0.X) / 2, a0.Y + 18 * U);
        }
    }
}
