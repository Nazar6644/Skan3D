using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Полотно в метрах: коліщатко – масштаб, тягнути – рухати, F – вмістити все.
    abstract class Sheet : Control
    {
        protected float Zoom = 1, Dx, Dy; protected bool Moved; Point last; bool pan;
        public Room Room;
        protected Sheet() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ink.Paper; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        protected abstract RectangleF World { get; }
        protected virtual bool Grab(PointF m) => false;
        protected virtual void Drag(PointF m) { }
        protected virtual void Drop(PointF m) { }
        protected virtual void Pick(PointF m) { }
        protected virtual void Menu(PointF m, Point at) { }
        /// Для аркуша на друк усе малюється більшим.
        public float Boost = 1;
        protected float U => DeviceDpi / 96f * Boost;
        protected float Scale0 { get { var w = World; return Math.Max(1, Math.Min((Width - 24 * U) / Math.Max(0.1f, w.Width), (Height - 24 * U) / Math.Max(0.1f, w.Height))); } }
        protected float S => Scale0 * Zoom;
        protected PointF Px(double x, double y) { var w = World; return new PointF(Width / 2f + ((float)x - w.X - w.Width / 2) * S + Dx, Height / 2f + ((float)y - w.Y - w.Height / 2) * S + Dy); }
        protected PointF At(Point p) { var w = World; return new PointF((p.X - Width / 2f - Dx) / S + w.X + w.Width / 2, (p.Y - Height / 2f - Dy) / S + w.Y + w.Height / 2); }
        public void Fit() { Zoom = 1; Dx = Dy = 0; Invalidate(); }
        public void ZoomBy(float k, Point at)
        {
            var a = At(at); Zoom = Math.Max(1, Math.Min(20, Zoom * k)); if (Zoom == 1) { Dx = Dy = 0; }
            else { var b = Px(a.X, a.Y); Dx += at.X - b.X; Dy += at.Y - b.Y; }
            Invalidate();
        }
        protected override void OnMouseWheel(MouseEventArgs e) => ZoomBy(e.Delta > 0 ? 1.2f : 1 / 1.2f, e.Location);
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (FindForm()?.ContainsFocus == true && !(FindForm().ActiveControl is TextBoxBase)) Focus(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); last = e.Location; Moved = false; if (Room == null) return; pan = e.Button != MouseButtons.Left || !Grab(At(e.Location)); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button == MouseButtons.None || Room == null) return;
            if (!Moved && Math.Abs(e.X - last.X) + Math.Abs(e.Y - last.Y) < 4 * U) return;
            Moved = true;
            if (pan) { Dx += e.X - last.X; Dy += e.Y - last.Y; last = e.Location; Invalidate(); } else Drag(At(e.Location));
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (Room == null) return; if (!Moved && e.Button == MouseButtons.Left) Pick(At(e.Location)); else if (!Moved && e.Button == MouseButtons.Right) Menu(At(e.Location), e.Location); else if (!pan) Drop(At(e.Location)); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.F) Fit(); }
        protected Font F(float size, bool bold = false) => new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size * Boost * Ink.Scale);
        protected void Empty(Graphics g, string t) { using (var f = F(12)) using (var b = new SolidBrush(Ink.Soft)) using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(t, f, b, new RectangleF(40, 0, Math.Max(1, Width - 80), Height), s); }
        /// Напис по центру, повернутий уздовж лінії й завжди читабельний.
        protected static void Label(Graphics g, string t, Font f, Color c, PointF p, double deg, bool halo)
        {
            if (deg > 90.5) deg -= 180; else if (deg < -89.5) deg += 180;
            var st = g.Save(); g.TranslateTransform(p.X, p.Y); g.RotateTransform((float)deg); var z = g.MeasureString(t, f);
            if (halo) using (var h = new SolidBrush(Color.FromArgb(225, Ink.Paper))) g.FillRectangle(h, -z.Width / 2, -z.Height / 2, z.Width, z.Height);
            using (var b = new SolidBrush(c)) g.DrawString(t, f, b, -z.Width / 2, -z.Height / 2); g.Restore(st);
        }
    }

    class PlanView : Sheet
    {
        public Wall Sel; public Mark SelMark; public bool ShowThings = true, ShowDims = true, ShowPower = true, ShowLight = true, ShowLow = true, ShowCables = true;
        public Net Net; public Line SelLine; public string Tool; Mark drag, was;
        public event Action<Mark, Point> WantMenu;
        public event Action Changed, OpenWall;
        protected override RectangleF World
        {
            get
            {
                if (Room == null || Room.Walls.Count == 0) return new RectangleF(0, 0, 4, 3);
                var p = Room.Walls.SelectMany(w => new[] { w.A, w.B }).ToArray(); float a = (float)p.Min(q => q.X) - 0.6f, b = (float)p.Min(q => q.Y) - 0.6f;
                return new RectangleF(a, b, (float)p.Max(q => q.X) + 0.6f - a, (float)p.Max(q => q.Y) + 0.6f - b);
            }
        }
        bool Shown(Mark m) { var k = Kind.Of(m.Kind); return k.Low || m.Kind == "Слабкострумова шафа" ? ShowLow : m.Kind == "Вимикач" || m.Kind == "Світильник" || m.Kind == "Вивід світла" ? ShowLight : k.Name == "Розетка" ? ShowPower : true; }
        /// Позначки стоять трохи всередині кімнати, щоб не ховатися за стіною.
        PointF Icon(Mark m) { var c = Px(Room.Place(m).X, Room.Place(m).Y); if (m.Wall < 0) return c; var w = Room.Walls[m.Wall]; var u = (w.B - w.A).Unit; return new PointF(c.X - (float)u.Y * 8 * U, c.Y + (float)u.X * 8 * U); }
        Mark Near(PointF m)
        {
            var p = Px(m.X, m.Y); return Room.Marks.Where(Shown).Select(x => { var c = Icon(x); return new { x, d = Math.Sqrt(Math.Pow(c.X - p.X, 2) + Math.Pow(c.Y - p.Y, 2)) }; }).Where(x => x.d < 15 * U).OrderBy(x => x.d).FirstOrDefault()?.x;
        }
        protected override bool Grab(PointF m) { if (Tool != null) return false; drag = Near(m); if (drag == null) return false; was = drag.Copy(); SelMark = drag; return true; }
        protected override void Drag(PointF m) { if (drag == null) return; Room.Put(drag, new P2(m.X, m.Y)); Invalidate(); }
        protected override void Drop(PointF m)
        {
            if (drag == null) return; var now = drag.Copy(); int i = Room.Marks.IndexOf(drag); drag.Wall = was.Wall; drag.X = was.X; drag.Y = was.Y; drag = null; if (i < 0) return;
            Room.Edit(() => { var x = Room.Marks[i]; x.Wall = now.Wall; x.X = now.X; x.Y = now.Y; }); Sel = now.Wall < 0 ? null : Room.Walls[now.Wall]; Invalidate(); Changed?.Invoke();
        }
        protected override void Menu(PointF m, Point at) { var k = Near(m); if (k == null) return; SelMark = k; Sel = k.Wall < 0 ? null : Room.Walls[k.Wall]; Invalidate(); Changed?.Invoke(); WantMenu?.Invoke(k, at); }
        protected override void Pick(PointF m)
        {
            drag = null; var q = new P2(m.X, m.Y);
            if (Tool != null)
            {
                if (!Room.Walls.Any(w => w.Real) || Tool == "Світильник" && Room.Loop > 2 && !Room.Inside(q)) return;
                var kind = Kind.Of(Tool); var add = new Mark { Kind = Tool, Y = kind.H }; if (kind.Name == "Розетка" && (Room.IsWet || (Room.Name ?? "").ToLower().Contains("кухн"))) add.Y = 1.1;
                Room.Put(add, q); Room.Edit(() => Room.Marks.Add(add)); SelMark = add; Sel = add.Wall < 0 ? null : Room.Walls[add.Wall]; Invalidate(); Changed?.Invoke(); return;
            }
            SelMark = null; Sel = null; SelLine = null; float r = 14 * U / S;
            var k = Near(m);
            if (k != null) { SelMark = k; Sel = k.Wall < 0 ? null : Room.Walls[k.Wall]; }
            else
            {
                var w = Room.Walls.Where(x => x.Real).Select(x => { var u = (x.B - x.A).Unit; double t = Math.Max(0, Math.Min(x.Length, (q - x.A).Dot(u))); return new { x, d = (x.A + u * t - q).Length }; }).OrderBy(x => x.d).FirstOrDefault();
                if (w != null && w.d < Math.Max(r, 0.2)) Sel = w.x;
            }
            Invalidate(); Changed?.Invoke();
        }
        protected override void OnDoubleClick(EventArgs e) { base.OnDoubleClick(e); if (Sel != null) OpenWall?.Invoke(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Room == null) { Empty(g, "Кімнат ще немає.\nЗіскануй кімнату телефоном або відкрий приклад у меню «Кімната»."); return; }
            Draw(g);
        }
        public void Draw(Graphics g)
        {
            PointF P(P2 p) => Px(p.X, p.Y);
            var loop = Room.Walls.Take(Room.Loop).Select(w => P(w.A)).ToArray();
            if (loop.Length > 2) using (var b = new SolidBrush(Ink.Floor)) g.FillPolygon(b, loop);
            using (var small = F(9.5f)) using (var dim = F(11, true)) using (var thing = new Pen(Ink.Edge, U)) using (var fill = new SolidBrush(Ink.Thing))
            {
                if (ShowThings) foreach (var t in Room.Things.Select(Room.Placed))
                    {
                        var c = t.Corners.Select(P).ToArray(); g.FillPolygon(fill, c); g.DrawPolygon(thing, c);
                        Label(g, t.Name, small, Ink.Soft, new PointF((c[0].X + c[2].X) / 2, (c[0].Y + c[2].Y) / 2), 0, false);
                    }
                float th = Math.Max(4 * U, 0.1f * S);
                foreach (var w in Room.Walls)
                {
                    if (!w.Real) { using (var p = new Pen(Ink.Soft, U) { DashStyle = DashStyle.Dash }) g.DrawLine(p, P(w.A), P(w.B)); continue; }
                    using (var p = new Pen(w == Sel ? Ink.Petrol : Ink.Wall, th) { StartCap = LineCap.Square, EndCap = LineCap.Square }) g.DrawLine(p, P(w.A), P(w.B));
                    var u = (w.B - w.A).Unit;
                    foreach (var h in w.Holes)
                    {
                        PointF a = P(w.A + u * (h.X * w.K)), b = P(w.A + u * ((h.X + h.W) * w.K));
                        using (var p = new Pen(Ink.Floor, th + 2 * U)) g.DrawLine(p, a, b);
                        if (h.Kind == "windows") using (var p = new Pen(Ink.Petrol, Math.Max(2 * U, th / 3))) g.DrawLine(p, a, b); else using (var p = new Pen(Ink.Soft, U)) g.DrawLine(p, a, b);
                    }
                }
                if (ShowDims) foreach (var w in Room.Walls.Where(w => w.Real && w.Length > 0.25))
                    {
                        var u = (w.B - w.A).Unit; var n = new P2(u.Y, -u.X); float off = th / 2 + 16 * U; PointF a = P(w.A), b = P(w.B); a.X += (float)n.X * off; a.Y += (float)n.Y * off; b.X += (float)n.X * off; b.Y += (float)n.Y * off;
                        using (var p = new Pen(Ink.Text, U)) { g.DrawLine(p, a, b); foreach (var q in new[] { a, b }) g.DrawLine(p, q.X - 4 * U, q.Y + 4 * U, q.X + 4 * U, q.Y - 4 * U); }
                        Label(g, Ink.M(w.Length) + (w.Tape.HasValue ? " ✓" : ""), dim, w.Tape.HasValue ? Ink.Petrol : Ink.Text, new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2), Math.Atan2(u.Y, u.X) * 180 / Math.PI, true);
                    }
                var hot = SelLine ?? Net?.Lines.FirstOrDefault(l => SelMark != null && l.Dots.Any(d => d.M == SelMark));
                if (ShowCables && Net != null) Cables(g, hot);
                using (var no = F(8.5f, true)) foreach (var m in Room.Marks.Where(Shown))
                    {
                        var c = Icon(m); var l = Net?.Lines.FirstOrDefault(x => x.Dots.Any(d => d.M == m)); bool pale = hot != null && l != hot && Kind.Of(m.Kind).Power;
                        Ink.Mark(g, m.Kind, c.X, c.Y, 8 * U, m == SelMark, l != null ? Color.FromArgb(pale ? 110 : 255, Ink.Of(l)) : (Color?)null);
                        if (l != null && Kind.Of(m.Kind).Name == "Розетка") using (var b = new SolidBrush(Ink.Of(l))) {
                                // Номер – збоку від розетки вздовж стіни, щоб його не ховала стіна.
                                var t = m.Wall < 0 ? new P2(1, 0) : (Room.Walls[m.Wall].B - Room.Walls[m.Wall].A).Unit; Label(g, l.No.ToString(), no, Ink.Of(l), new PointF(c.X + (float)t.X * 16 * U, c.Y + (float)t.Y * 17 * U), 0, false);
                            }
                    }
            }
        }

        /// Траси кабелю: колір і пунктир групи, вибрана група яскрава, решта бліда.
        void Cables(Graphics g, Line hot)
        {
            // Кабель біля стіни малюємо з її внутрішнього боку, там, де й позначки.
            P2 In(P2 q)
            {
                var o = q; foreach (var w in Room.Walls.Where(w => w.Real)) { var u = (w.B - w.A).Unit; double t = (q - w.A).Dot(u); if (Math.Abs(u.Cross(q - w.A)) < 0.02 && t > -0.02 && t < w.Length + 0.02) o = o + new P2(-u.Y, u.X) * (0.08 + 8 * U / S); }
                return o;
            }
            void Run(P2[] path, Color c, float[] dash, float off, float w)
            {
                if (path.Length < 2) return;
                var at = path.Select(In).ToArray();
                // Кінці відсунуто від стін, тож кут ставимо заново, щоб траса лишалася прямою.
                if (path.Length == 3) { if (path[1].X == path[0].X && path[1].Y == path[2].Y) at[1] = new P2(at[0].X, at[2].Y); else if (path[1].X == path[2].X && path[1].Y == path[0].Y) at[1] = new P2(at[2].X, at[0].Y); }
                using (var p = new Pen(c, w) { LineJoin = LineJoin.Round }) { if (dash != null) p.DashPattern = dash; g.DrawLines(p, at.Select(k => { var x = Px(k.X, k.Y); return new PointF(x.X + off, x.Y + off); }).ToArray()); }
            }
            int n = Net.Lines.Count;
            foreach (var l in Net.Lines.Where(l => l.Lit ? ShowLight : ShowPower).OrderBy(l => l == hot)) foreach (var s in l.Path.Where(s => s.r == Room)) Run(s.path, Color.FromArgb(hot != null && hot != l ? 60 : 230, Ink.Of(l)), Ink.Dash(l), (l.No - (n + 1) / 2f) * 2.6f * U, (l == hot ? 2.6f : 1.6f) * U);
            if (ShowLow) foreach (var s in Net.Low.Where(s => s.D.R == Room)) Run(s.Path, Color.FromArgb(hot != null ? 60 : 200, Ink.Low), new[] { 1.5f, 3f }, -(n + 2) * 1.5f * U, 1.4f * U);
        }
    }

    class WallView : Sheet
    {
        public Wall Wall; public WallPhoto Photo; public Mark Sel; public string Tool; public bool Busy;
        public PointF? Spot, From, To;
        public Net Net; public event Action Changed; Mark drag; PointF was;
        double L => Wall == null ? 4 : Wall.Length;
        double Hh => Wall == null ? 2.7 : Wall.Height * Room.Hk;
        protected override RectangleF World => new RectangleF(-0.15f, -0.2f, (float)L + 0.3f, (float)Hh + 0.65f);
        PointF Pos(Mark m) => new PointF((float)(m.X * Wall.K), (float)(Hh - m.Y * Room.Hk));
        Mark Near(PointF p) => Room.Marks.Where(m => m.Wall == Wall.Id).Select(m => new { m, d = Math.Sqrt(Math.Pow(Pos(m).X - p.X, 2) + Math.Pow(Pos(m).Y - p.Y, 2)) }).Where(x => x.d < 14 * U / S).OrderBy(x => x.d).FirstOrDefault()?.m;
        PointF Clamp(PointF p) => new PointF(Math.Max(0, Math.Min((float)L, p.X)), Math.Max(0, Math.Min((float)Hh, p.Y)));
        protected override bool Grab(PointF p)
        {
            if (Wall == null) return false;
            if (Tool == "measure") { From = To = Clamp(p); return true; }
            drag = Near(p); if (drag == null) return false;
            was = new PointF((float)drag.X, (float)drag.Y); Sel = drag; Changed?.Invoke(); Invalidate(); return true;
        }
        void Put(Mark m, PointF p) { p = Clamp(p); m.X = Math.Round(p.X / Wall.K, 3); m.Y = Math.Round((Hh - p.Y) / Room.Hk, 3); }
        protected override void Drag(PointF p) { if (Tool == "measure") To = Clamp(p); else if (drag != null) Put(drag, p); Invalidate(); }
        protected override void Drop(PointF p)
        {
            if (Tool == "measure") { Changed?.Invoke(); return; }
            if (drag == null) return;
            var m = drag; double x = m.X, y = m.Y; m.X = was.X; m.Y = was.Y; int i = Room.Marks.IndexOf(m);
            Room.Edit(() => { Room.Marks[i].X = x; Room.Marks[i].Y = y; }); Spot = Pos(m); drag = null; Changed?.Invoke(); Invalidate();
        }
        protected override void Pick(PointF p)
        {
            if (Wall == null || Tool == "measure") return;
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
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            if (Wall == null) { Empty(g, Room == null ? "Кімнат ще немає." : "У цьому скані немає стін."); return; }
            PointF a = Px(0, 0), b = Px(L, Hh); var box = RectangleF.FromLTRB(a.X, a.Y, b.X, b.Y);
            if (Photo != null) { g.InterpolationMode = S * WallPhoto.Pixel < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(Photo.Image, box); }
            else { using (var br = new SolidBrush(Ink.Floor)) g.FillRectangle(br, box); foreach (var h in Wall.Holes) { var p = Px(h.X * Wall.K, Hh - (h.Bottom + h.H) * Room.Hk); using (var pen = new Pen(Ink.Edge)) g.DrawRectangle(pen, p.X, p.Y, (float)(h.W * Wall.K * S), (float)(h.H * Room.Hk * S)); } }
            using (var p = new Pen(Ink.Wall, 2 * U)) g.DrawRectangle(p, box.X, box.Y, box.Width, box.Height);
            if (Photo == null) Empty(g, Busy ? "Складаю рівне фото стіни…" : "Для цієї стіни немає фото.");
            using (var f = F(10)) using (var fb = F(12, true)) using (var dash = new Pen(Color.FromArgb(200, Ink.Petrol), U) { DashStyle = DashStyle.Dash }) using (var line = new Pen(Ink.Text, U))
            {
                Label(g, Ink.M(L) + " м", fb, Ink.Text, new PointF((a.X + b.X) / 2, a.Y - 13 * U), 0, false);
                foreach (var m in Room.Marks.Where(m => m.Wall == Wall.Id))
                {
                    var c = Px(Pos(m).X, Pos(m).Y);
                    if (m == Sel)
                    {
                        float y = b.Y + 18 * U; g.DrawLine(dash, c.X, c.Y, c.X, y); g.DrawLine(line, a.X, y, c.X, y); g.DrawLine(dash, a.X, c.Y, c.X, c.Y);
                        Label(g, Ink.M(m.X * Wall.K), f, Ink.Text, new PointF((a.X + c.X) / 2, y), 0, true);
                        Label(g, "↕ " + Ink.M(m.Y * Room.Hk), f, Ink.Text, new PointF(c.X + 36 * U, (c.Y + b.Y) / 2), 0, true);
                    }
                    var ln = Net?.Lines.FirstOrDefault(l => l.Dots.Any(d => d.M == m)); Ink.Mark(g, m.Kind, c.X, c.Y, 10 * U, m == Sel, ln != null ? Ink.Of(ln) : (Color?)null);
                }
                if (Spot.HasValue && Sel == null) { var c = Px(Spot.Value.X, Spot.Value.Y); using (var p = new Pen(Ink.Tape, 2 * U)) g.DrawEllipse(p, c.X - 8 * U, c.Y - 8 * U, 16 * U, 16 * U); }
                if (Tool == "measure" && From.HasValue && To.HasValue && From != To)
                {
                    PointF p = Px(From.Value.X, From.Value.Y), q = Px(To.Value.X, To.Value.Y); using (var w = new Pen(Ink.Field, 5 * U)) g.DrawLine(w, p, q); using (var t = new Pen(Ink.Alert, 2 * U)) g.DrawLine(t, p, q);
                    double d = Math.Sqrt(Math.Pow(From.Value.X - To.Value.X, 2) + Math.Pow(From.Value.Y - To.Value.Y, 2));
                    Label(g, Ink.M(d) + " м", fb, Ink.Alert, new PointF((p.X + q.X) / 2, (p.Y + q.Y) / 2 - 16 * U), 0, true);
                }
            }
        }
    }
}
