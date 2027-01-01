using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Skan3D
{
    /// Кольори програми. Кожна роль має свій колір, щоб тему можна було змінити на ходу.
    static class Ink
    {
        public static Color Paper, Panel, Field, Floor, Text, Soft, Line, Edge, Petrol, OnPetrol, Rail, RailText, Tape, Alert, Wall, Thing;
        /// Групи: розрізняються й при дальтонізмі, а ще мають номери та різний пунктир.
        public static Color[] Groups; public static Color Light, Low;
        public static bool Dark; public static float Scale = 1;
        static Ink() { Use(false); }

        static Color C(int rgb) => Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255);
        static Color[] All() => new[] { Paper, Panel, Field, Floor, Text, Soft, Line, Edge, Petrol, OnPetrol, Rail, RailText, Tape, Alert, Wall, Thing };
        /// Повертає відповідність «старий колір – новий» для вже створених елементів.
        public static Dictionary<int, Color> Use(bool dark)
        {
            var was = All(); Dark = dark; Tape = C(0xf0b429); RailText = C(0xe6eeec);
            Paper = C(dark ? 0x1b2325 : 0xf8f9f7); Panel = C(dark ? 0x242e30 : 0xedf0ed); Field = C(dark ? 0x2d393b : 0xfefefe); Floor = C(dark ? 0x212b2d : 0xfffffe); Text = C(dark ? 0xdde5e3 : 0x22302f); Soft = C(dark ? 0xa8b8b5 : 0x4c5d5b);
            Line = C(dark ? 0x3a4749 : 0xd3dad6); Edge = C(dark ? 0x7f918e : 0x7a8986); Petrol = C(dark ? 0x7cc7c9 : 0x0b6470); OnPetrol = C(dark ? 0x132022 : 0xffffff); Rail = C(dark ? 0x141b1d : 0x2b484c); Alert = C(dark ? 0xf2a184 : 0xa63a1c); Wall = C(dark ? 0xc3cfcc : 0x33413f); Thing = C(dark ? 0x2f3b3d : 0xe8edea);
            Groups = (dark ? new[] { 0x6db7e6, 0xf0995a, 0x4fc3a1, 0xe29cc0, 0xa9a1ec, 0xd3bd62 } : new[] { 0x0067a3, 0xb34700, 0x00755a, 0x97406f, 0x5a4fb0, 0x6d5a12 }).Select(C).ToArray(); Light = C(dark ? 0xe6b84d : 0x8f6200); Low = C(dark ? 0x8fc0c6 : 0x3f6f77);
            var map = new Dictionary<int, Color>(); var now = All(); for (int i = 0; i < was.Length; i++) if (was[i].A > 0) map[was[i].ToArgb()] = now[i]; return map;
        }
        public static Color Of(Line l) => l == null ? Petrol : l.Lit ? Light : Groups[(l.No - 1) % 6];
        /// Після шести кольорів починається новий вид пунктиру.
        public static float[] Dash(Line l) => l.Lit ? new[] { 4f, 3f } : new[] { null, new[] { 9f, 3f }, new[] { 5f, 3f }, new[] { 2f, 2f }, new[] { 9f, 2f, 2f, 2f } }[(l.No - 1) / 6 % 5];

        public static void Repaint(Control c, Dictionary<int, Color> map)
        {
            if (map.TryGetValue(c.BackColor.ToArgb(), out var b)) c.BackColor = b;
            if (map.TryGetValue(c.ForeColor.ToArgb(), out var f)) c.ForeColor = f;
            if (c is Button x && map.TryGetValue(x.FlatAppearance.BorderColor.ToArgb(), out var e)) x.FlatAppearance.BorderColor = e;
            foreach (Control k in c.Controls) Repaint(k, map); c.Invalidate();
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
        public static void Title(Form f) { try { int v = Dark ? 1 : 0; DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { } }

        public static string M(double v) => v.ToString("0.00").Replace('.', ',');
        public static string One(double v) => v.ToString("0.0").Replace('.', ',');
        public static double? Number(string s) => double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !double.IsNaN(v) && !double.IsInfinity(v) ? v : (double?)null;
        /// Число з комою або крапкою; «3,85» – метри, «385» – сантиметри, «3850» – міліметри.
        public static double? Meters(string s)
        {
            s = new string((s ?? "").Where(c => char.IsDigit(c) || c == ',' || c == '.').ToArray()).Replace(',', '.');
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v <= 0) return null;
            return v >= 1000 ? v / 1000 : v >= 30 ? v / 100 : v;
        }

        /// Позначка на плані й на стіні: різна форма, не лише колір.
        public static void Mark(Graphics g, string kind, float x, float y, float r, bool on, Color? color = null)
        {
            var k = Kind.Of(kind); var c = color ?? (k.Low || kind == "Слабкострумова шафа" ? Low : Petrol);
            using (var p = new Pen(on && !Dark ? Text : on ? Color.FromArgb(34, 48, 47) : c, Math.Max(1.5f, r / 4.5f))) using (var b = new SolidBrush(on ? Tape : Field))
            {
                if (k.Name == "Розетка") { g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r); g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r); g.DrawLine(p, x - r, y, x + r, y); }
                else if (kind == "Вимикач") { var q = r * 0.6f; g.FillEllipse(b, x - q, y - q, 2 * q, 2 * q); g.DrawEllipse(p, x - q, y - q, 2 * q, 2 * q); using (var w = new Pen(on && Dark ? Tape : p.Color, p.Width)) g.DrawLine(w, x + q * 0.7f, y - q * 0.7f, x + r * 1.3f, y - r * 1.3f); }
                else if (kind == "Світильник" || kind == "Вивід світла") { float q = r * 0.7f; g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r); g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r); g.DrawLine(p, x - q, y - q, x + q, y + q); g.DrawLine(p, x - q, y + q, x + q, y - q); }
                else if (kind == "Щит" || kind == "Лічильник" || kind == "Слабкострумова шафа") { g.FillRectangle(b, x - r * 1.2f, y - r * 0.8f, r * 2.4f, r * 1.6f); g.DrawRectangle(p, x - r * 1.2f, y - r * 0.8f, r * 2.4f, r * 1.6f); g.DrawLine(p, x - r * 1.2f, y + r * 0.8f, x + r * 1.2f, y - r * 0.8f); }
                else if (k.Low)
                {
                    g.FillRectangle(b, x - r, y - r, 2 * r, 2 * r); g.DrawRectangle(p, x - r, y - r, 2 * r, 2 * r);
                    using (var f = new Font("Segoe UI Semibold", r * 1.05f, GraphicsUnit.Pixel)) using (var t = new SolidBrush(p.Color)) using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(k.Short, f, t, x, y + r * 0.06f, s);
                }
                else { var q = new[] { new PointF(x, y - r * 1.2f), new PointF(x + r * 1.2f, y), new PointF(x, y + r * 1.2f), new PointF(x - r * 1.2f, y) }; g.FillPolygon(b, q); g.DrawPolygon(p, q); }
            }
        }

        /// Прості значки з макета: лише прямі лінії, поле 22 × 22.
        public static readonly Dictionary<string, string> Icons = new Dictionary<string, string> {
            ["plan"] = "M3 3h16v16H3zM3 11h7M10 3v5M10 14v5", ["wall"] = "M3 4h16v14H3zM3 9h16M3 14h16M9 4v5M14 9v5M9 14v4", ["load"] = "M12 2L5 13h6l-1 7 7-11h-6z", ["board"] = "M3 3h16v16H3zM7 6v10M11 6v10M15 6v10",
            ["docs"] = "M5 2h8l4 4v14H5zM8 11h6M8 15h6", ["phone"] = "M6 2h10v18H6zM10 17h2", ["look"] = "M3 6h9M16 6h3M3 11h3M10 11h9M3 16h9M16 16h3M12 4v4h4V4zM6 9v4h4V9zM12 14v4h4v-4z" };
        public static void Icon(Graphics g, string name, float x, float y, float size, Color c)
        {
            using (var p = new Pen(c, size / 13f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) using (var path = new GraphicsPath())
            {
                float px = 0, py = 0, sx = 0, sy = 0; var t = Regex.Matches(Icons[name], @"[A-Za-z]|-?\d+(\.\d+)?").Cast<Match>().Select(m => m.Value).ToArray(); char cmd = 'M'; int i = 0; float N() => float.Parse(t[i++], CultureInfo.InvariantCulture);
                while (i < t.Length)
                {
                    if (char.IsLetter(t[i][0])) cmd = t[i++][0]; float nx = px, ny = py; bool rel = char.IsLower(cmd);
                    switch (char.ToUpper(cmd)) { case 'Z': path.CloseFigure(); px = sx; py = sy; continue; case 'H': nx = N() + (rel ? px : 0); break; case 'V': ny = N() + (rel ? py : 0); break; default: nx = N() + (rel ? px : 0); ny = N() + (rel ? py : 0); break; }
                    if (char.ToUpper(cmd) == 'M') { path.StartFigure(); sx = nx; sy = ny; cmd = rel ? 'l' : 'L'; } else path.AddLine(px, py, nx, ny);
                    px = nx; py = ny;
                }
                using (var m = new Matrix()) { m.Translate(x, y); m.Scale(size / 22, size / 22); path.Transform(m); }
                g.DrawPath(p, path);
            }
        }
    }

    class RailButton : Control
    {
        public string Icon; bool on, hot; public bool On { get => on; set { on = value; Invalidate(); } }
        public RailButton() { DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.PageTab; }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float u = DeviceDpi / 96f; g.Clear(Ink.Rail);
            var fore = on ? Color.FromArgb(34, 48, 47) : Ink.RailText;
            if (on || hot) using (var b = new SolidBrush(on ? Ink.RailText : Color.FromArgb(34, 255, 255, 255))) using (var p = Round(new RectangleF(0, 0, Width - 1, Height - 1), 6 * u)) g.FillPath(b, p);
            Ink.Icon(g, Icon, Width / 2f - 11 * u, 7 * u, 22 * u, fore);
            using (var f = new Font(on ? "Segoe UI Semibold" : "Segoe UI", 9f * Ink.Scale)) using (var b = new SolidBrush(fore)) using (var s = new StringFormat { Alignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) g.DrawString(Text, f, b, Width / 2f, 32 * u, s);
            if (Focused && ShowFocusCues) using (var p = new Pen(Ink.Tape, 2 * u)) g.DrawRectangle(p, u, u, Width - 3 * u, Height - 3 * u);
        }
        public static GraphicsPath Round(RectangleF r, float k) { var p = new GraphicsPath(); k *= 2; p.AddArc(r.X, r.Y, k, k, 180, 90); p.AddArc(r.Right - k, r.Y, k, k, 270, 90); p.AddArc(r.Right - k, r.Bottom - k, k, k, 0, 90); p.AddArc(r.X, r.Bottom - k, k, k, 90, 90); p.CloseFigure(); return p; }
    }

    /// Вимкнена кнопка: Windows пише на ній майже чорним, у темній темі це не читається.
    class FlatBtn : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Enabled) return; var r = Rectangle.Inflate(ClientRectangle, -2, -2);
            using (var b = new SolidBrush(BackColor)) e.Graphics.FillRectangle(b, r);
            TextRenderer.DrawText(e.Graphics, Text, Font, r, Color.FromArgb((BackColor.R + Ink.Soft.R) / 2, (BackColor.G + Ink.Soft.G) / 2, (BackColor.B + Ink.Soft.B) / 2), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// Список із рамкою як у полів: стандартний не вміє темної теми.
    class Pick : ComboBox
    {
        public Pick() { DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Ink.Field; ForeColor = Ink.Text; }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); ItemHeight = Font.Height + 3; Invalidate(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ItemHeight = Font.Height + 3; }
        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return; bool on = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(on ? Ink.Petrol : Ink.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, on ? Ink.OnPetrol : Ink.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Ink.Field); int a = Font.Height; float x = Width - a * 0.75f, y = Height / 2f, k = a * 0.2f;
            TextRenderer.DrawText(g, SelectedItem?.ToString() ?? "", Font, new Rectangle(2, 0, Width - a - 6, Height), Ink.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = new Pen(Ink.Soft, a / 11f)) g.DrawLines(p, new[] { new PointF(x - k, y - k / 2), new PointF(x, y + k / 2), new PointF(x + k, y - k / 2) });
            g.SmoothingMode = SmoothingMode.None; using (var p = new Pen(Focused ? Ink.Petrol : Ink.Edge)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
    }

    class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Ink.Field; public override Color ImageMarginGradientBegin => Ink.Field; public override Color ImageMarginGradientMiddle => Ink.Field; public override Color ImageMarginGradientEnd => Ink.Field;
        public override Color MenuItemSelected => Ink.Panel; public override Color MenuItemSelectedGradientBegin => Ink.Panel; public override Color MenuItemSelectedGradientEnd => Ink.Panel; public override Color MenuItemBorder => Ink.Line; public override Color MenuBorder => Ink.Line;
        public override Color SeparatorDark => Ink.Line; public override Color SeparatorLight => Ink.Line; public override Color CheckBackground => Ink.Panel; public override Color CheckSelectedBackground => Ink.Panel; public override Color CheckPressedBackground => Ink.Panel; public override Color ButtonSelectedBorder => Ink.Line;
        static Control skip; static int when;
        /// Клацання на кнопці з відкритим меню лише закриває його: Windows закриває меню сама ще до клацання.
        public static void Open(ContextMenuStrip m, Control b, int x, int y)
        {
            bool again = skip == b && unchecked(Environment.TickCount - when) < 1500; skip = null; if (again) { m.Dispose(); return; }
            m.Closed += (s, e) => { if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && !b.IsDisposed && b.ClientRectangle.Contains(b.PointToClient(Cursor.Position))) { skip = b; when = Environment.TickCount; } };
            m.Show(b, x, y);
        }
        public static ContextMenuStrip Make(Font f) { var m = new ContextMenuStrip { Font = f, Renderer = new ToolStripProfessionalRenderer(new MenuColors()), BackColor = Ink.Field, ForeColor = Ink.Text }; return m; }
        public static ToolStripMenuItem Item(ContextMenuStrip m, string t, Action a, bool on = true, bool check = false) { var i = new ToolStripMenuItem(t, null, (s, e) => a()) { Enabled = on, Checked = check, ForeColor = Ink.Text }; m.Items.Add(i); return i; }
    }
}
