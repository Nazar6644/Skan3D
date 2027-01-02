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
        [ThreadStatic] static Bitmap logo; /// Знак програми, найбільший із тих, що є в значку.
        public static Bitmap Logo { get { if (logo != null) return logo; using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico")) { if (s == null) return null; var b = new byte[s.Length]; s.Read(b, 0, b.Length); int best = 0; long big = 0; for (int i = 0; i < BitConverter.ToUInt16(b, 4); i++) { long n = BitConverter.ToUInt32(b, 6 + 16 * i + 8); if (n > big) { big = n; best = i; } } using (var m = new System.IO.MemoryStream(b, BitConverter.ToInt32(b, 6 + 16 * best + 12), (int)big)) using (var t = new Bitmap(m)) return logo = new Bitmap(t); } } }
        // Аркуші складаються у фоні у світлій темі, поки екран живе у своїй: кольори в кожного потоку свої.
        [ThreadStatic] public static Color Paper, Panel, Field, Floor, Text, Soft, Line, Edge, Petrol, OnPetrol, Rail, RailText, Tape, Alert, Wall, Thing;
        [ThreadStatic] public static Color Wood, Wood2, Tile, Tile2, Obj, Obj2, ObjWood, Glass, Plaster, Shadow, Bad, Good, GoodText;
        /// Групи: розрізняються й при дальтонізмі, а ще мають номери та різний пунктир.
        [ThreadStatic] public static Color[] Groups; [ThreadStatic] public static Color Light, Low;
        [ThreadStatic] public static bool Dark; [ThreadStatic] static float scale; public static float Scale { get => scale == 0 ? 1 : scale; set => scale = value; }
        static Ink() { Use(false); }

        static Color C(int rgb) => Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255);
        static Color[] All() => new[] { Paper, Panel, Field, Floor, Text, Soft, Line, Edge, Petrol, OnPetrol, Rail, RailText, Tape, Alert, Wall, Thing };
        /// Повертає відповідність «старий колір – новий» для вже створених елементів.
        public static Dictionary<int, Color> Use(bool dark)
        {
            var was = All(); Dark = dark; Tape = C(0xf0b429); RailText = C(0xeaf3f1);
            Paper = C(dark ? 0x151d1f : 0xdfe7e1); Panel = C(dark ? 0x1d282a : 0xeff4f0); Field = C(dark ? 0x253133 : 0xfefefe); Floor = C(dark ? 0x2b373a : 0xfffffe); Text = C(dark ? 0xe3ebe9 : 0x1d2b2a); Soft = C(dark ? 0xa6b7b4 : 0x4b5d5a);
            Line = C(dark ? 0x3a4a4c : 0xcfd9d3); Edge = C(dark ? 0x778a87 : 0x7a8b87); Petrol = C(dark ? 0x7cc7c9 : 0x0b6470); OnPetrol = C(dark ? 0x102022 : 0xffffff); Rail = C(dark ? 0x0e2326 : 0x12474f); Alert = C(dark ? 0xf5a78a : 0xa63a1c); Wall = C(dark ? 0xaebcb8 : 0x3b4a48); Thing = C(dark ? 0x2f3b3d : 0xe8edea);
            Wood = C(dark ? 0x4a3e2f : 0xe6cfa9); Wood2 = C(dark ? 0x3c3227 : 0xd8bd92); Tile = C(dark ? 0x2f4044 : 0xd5e3e6); Tile2 = C(dark ? 0x3d5156 : 0xbdd0d4); Obj = C(dark ? 0x5b6866 : 0xfbfaf6); Obj2 = C(dark ? 0x39504f : 0x8fa8a3); ObjWood = C(dark ? 0x77583a : 0xc69a63); Glass = C(dark ? 0x8fd0dc : 0x4d9fb0); Plaster = C(dark ? 0x39403b : 0xf4eedf); Shadow = Color.FromArgb(dark ? 110 : 60, 20, 25, 22);
            Bad = C(dark ? 0x46291f : 0xfbe6dd); Good = C(dark ? 0x1e3a2c : 0xdff1e6); GoodText = C(dark ? 0xb4eacc : 0x145636);
            Groups = (dark ? new[] { 0x6db7e6, 0xf0995a, 0x4fc3a1, 0xe29cc0, 0xa9a1ec, 0xd3bd62 } : new[] { 0x0067a3, 0xb34700, 0x00755a, 0x97406f, 0x5a4fb0, 0x6d5a12 }).Select(C).ToArray(); Light = C(dark ? 0xe6b84d : 0x8f6200); Low = C(dark ? 0x8fc0c6 : 0x3f6f77);
            var map = new Dictionary<int, Color>(); var now = All(); for (int i = 0; i < was.Length; i++) if (was[i].A > 0) map[was[i].ToArgb()] = now[i]; return map;
        }
        public static Color Of(Line l) => l == null ? Petrol : l.Tint >= 0 ? Groups[l.Tint % 6] : l.Lit ? Light : Groups[(l.No - 1) % 6];
        /// Після шести кольорів починається новий вид пунктиру.
        public static float[] Dash(Line l) => l.Lit ? new[] { 4f, 3f } : new[] { null, new[] { 9f, 3f }, new[] { 5f, 3f }, new[] { 2f, 2f }, new[] { 9f, 2f, 2f, 2f } }[(l.No - 1) / 6 % 5];

        public static void Repaint(Control c, Dictionary<int, Color> map)
        {
            if (map.TryGetValue(c.BackColor.ToArgb(), out var b)) c.BackColor = b;
            if (map.TryGetValue(c.ForeColor.ToArgb(), out var f)) c.ForeColor = f;
            if (c is Button x && map.TryGetValue(x.FlatAppearance.BorderColor.ToArgb(), out var e)) x.FlatAppearance.BorderColor = e;
            foreach (Control k in c.Controls) Repaint(k, map); c.Invalidate();
        }
        static ToolTip tip;
        public static void Tip(Control c, string t) { tip = tip ?? new ToolTip { InitialDelay = 350, ReshowDelay = 80, AutoPopDelay = 9000 }; if (tip.GetToolTip(c) != (t ?? "")) tip.SetToolTip(c, t ?? ""); }
        /// Одна висота для кнопок, списків і полів.
        public static int Row(Control c) => (int)(34 * c.DeviceDpi / 96f * Scale);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string a, string b);
        /// Смуга прокрутки в кольорах теми.
        public static void Bars(Control c) { try { if (c.IsHandleCreated) SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { } }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        /// Поки панель збирається, вікно її не перемальовує.
        public static void Hold(Control c, bool on) { try { if (!c.IsHandleCreated) return; SendMessage(c.Handle, 0x000B, (IntPtr)(on ? 0 : 1), IntPtr.Zero); if (!on) c.Invalidate(true); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { } }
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

        public static string IconOf(Mark m)
        {
            var k = Kind.Of(m.Kind); if (k.Name == "Розетка") return Icons.ContainsKey("a-" + m.Load) ? "a-" + m.Load : "a-gen"; if (Ceiling.IsLight(m) && m.Fit != "" && Fixture.Of(m).Dark) return m.Fit == "fan" ? "a-hood" : m.Fit == "proj" ? "cam" : m.Fit == "curt" ? "gap" : "misc"; return k.Icon;
        }
        /// Прилад на плані: значок у кольоровому кружку; слабкий струм – у квадраті.
        public static void Badge(Graphics g, Mark m, float x, float y, float r, bool on, Color color, float seen = 1)
        {
            int A(int a) => (int)(a * seen); bool sq = Kind.Of(m.Kind).Low || m.Kind == Net.BoxKind || m.Kind == "Слабкострумова шафа"; var box = new RectangleF(x - r, y - r, 2 * r, 2 * r);
            GraphicsPath Shape(float k) { var b = RectangleF.Inflate(box, k, k); if (sq) return Round(b, r * 0.45f); var p = new GraphicsPath(); p.AddEllipse(b); return p; }
            if (!sq)
            {
                if (on) using (var pen = new Pen(Tape, r * 0.3f)) g.DrawEllipse(pen, RectangleF.Inflate(box, r * 0.32f, r * 0.32f)); using (var sh = new SolidBrush(Color.FromArgb(A(Shadow.A), Shadow))) g.FillEllipse(sh, box.X + r * 0.1f, box.Y + r * 0.16f, 2 * r, 2 * r); using (var b = new SolidBrush(Color.FromArgb(A(255), color))) g.FillEllipse(b, box); using (var pen = new Pen(Color.FromArgb(A(255), Field), r * 0.15f)) g.DrawEllipse(pen, box);
                Icon(g, IconOf(m), x - r * 0.7f, y - r * 0.7f, r * 1.4f, Color.FromArgb(A(255), Dark ? OnPetrol : Color.White)); return;
            }
            if (on) using (var p = Shape(r * 0.32f)) using (var pen = new Pen(Tape, r * 0.3f)) g.DrawPath(pen, p);
            using (var p = Shape(0)) using (var m1 = new Matrix()) using (var b = new SolidBrush(Color.FromArgb(A(255), color))) using (var sh = new SolidBrush(Color.FromArgb(A(Shadow.A), Shadow))) using (var pen = new Pen(Color.FromArgb(A(255), Field), r * 0.15f))
            {
                using (var q = (GraphicsPath)p.Clone()) { m1.Translate(r * 0.1f, r * 0.16f); q.Transform(m1); g.FillPath(sh, q); }
                g.FillPath(b, p); g.DrawPath(pen, p);
            }
            Icon(g, IconOf(m), x - r * 0.7f, y - r * 0.7f, r * 1.4f, Color.FromArgb(A(255), Dark ? OnPetrol : Color.White));
        }
        public static GraphicsPath Round(RectangleF r, float k) { var p = new GraphicsPath(); k = Math.Min(k, Math.Min(r.Width, r.Height) / 2.01f) * 2; p.AddArc(r.X, r.Y, k, k, 180, 90); p.AddArc(r.Right - k, r.Y, k, k, 270, 90); p.AddArc(r.Right - k, r.Bottom - k, k, k, 0, 90); p.AddArc(r.X, r.Bottom - k, k, k, 90, 90); p.CloseFigure(); return p; }
        /// Картка: біле поле зі скругленими кутами й тінню.
        public static void Card(Graphics g, RectangleF r, float k, Color c, float u)
        {
            // Під самою карткою тіні не видно, тому середину не зафарбовуємо: на великих картках це втричі швидше.
            for (int i = 4; i > 0; i--) using (var p = Round(new RectangleF(r.X - i * u * 0.6f, r.Y + u, r.Width + i * u * 1.2f, r.Height + i * u * 0.9f), k + i * u * 0.6f)) using (var b = new SolidBrush(Color.FromArgb(Dark ? 26 : 11, 0, 0, 0))) { var hole = RectangleF.Inflate(r, -k * 0.5f - u, -k * 0.5f - u); if (hole.Width > 2 && hole.Height > 2) p.AddRectangle(hole); g.FillPath(b, p); }
            using (var p = Round(r, k)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        /// Значки з макета, поле 22 × 22: прямі, криві Q і кола O (центр, радіус).
        public static readonly Dictionary<string, string> Icons = new Dictionary<string, string> {
            ["draw"] = "M4 18l1 -4L15 4l3 3L8 17zM13 6l3 3", ["room"] = "M3 4h16v14H3z", ["cut"] = "M3 4h16v14H3zM11 4v14", ["yard"] = "M11 2l5 7h-3l4 6H5l4 -6H6zM11 15v4", ["poly"] = "M4 18V4h8v7h6v7z", ["win"] = "M3 7h16v8H3zM11 7v8", ["gap"] = "M2 11h5M15 11h5M7 7v8M15 7v8", ["mirror"] = "M11 3v16M8 6L3 16h5zM14 6l5 10h-5z", ["under"] = "M3 4h16v14H3zM3 15l5 -5l4 4l3 -3l4 4",
            ["home"] = "M3 10l8 -7l8 7v9H3zM8 19v-6h6v6", ["plan"] = "M3 3h16v16H3zM3 11h7M10 3v5M10 14v5", ["wall"] = "M3 4h16v14H3zM3 9h16M3 14h16M9 4v5M14 9v5M9 14v4", ["load"] = "M12 2L5 13h6l-1 7l7 -11h-6z", ["board"] = "M3 3h16v16H3zM7 6v10M11 6v10M15 6v10",
            ["docs"] = "M5 2h8l4 4v14H5zM8 11h6M8 15h6", ["work"] = "M3 5l2 2l3 -3M11 5h8M3 11l2 2l3 -3M11 11h8M3 17l2 2l3 -3M11 17h8", ["phone"] = "M6 2h10v18H6zM10 17h2", ["look"] = "M3 6h9M16 6h3M3 11h3M10 11h9M3 16h9M16 16h3M12 4v4h4V4zM6 9v4h4V9zM12 14v4h4v-4z",
            ["find"] = "O9.5 9.5 6M14 14l5 5", ["hist"] = "M11 3Q19 3 19 11Q19 19 11 19Q3 19 3 11M3 11l-2 -3M3 11l3 -2M11 7v4l3 2", ["undo"] = "M8 5L4 9l4 4M4 9h9Q18 9 18 14Q18 19 13 19h-3", ["redo"] = "M14 5l4 4l-4 4M18 9H9Q4 9 4 14Q4 19 9 19h3", ["arrow"] = "M5 3l12 8l-6 1l-3 6z", ["more"] = "M5 11h0.1M11 11h0.1M17 11h0.1", ["plus"] = "M11 4v14M4 11h14", ["minus"] = "M4 11h14", ["fit"] = "M3 8V3h5M14 3h5v5M19 14v5h-5M8 19H3v-5", ["ruler"] = "M2 14L14 2l6 6L8 20zM6 10l2 2M9 7l3 3M12 4l2 2", ["del"] = "M4 6h14M8 6V4h6v2M6 6l1 13h8l1 -13", ["copy"] = "M4 4h10v10H4zM8 14v4h10V8h-4", ["left"] = "M13 5l-6 6l6 6", ["right"] = "M9 5l6 6l-6 6",
            ["a-gen"] = "O11 11 8M8 11h0.1M14 11h0.1", ["a-fridge"] = "M6 2h10v18H6zM6 9h10M8 5v2M8 11v3", ["a-kettle"] = "M6 8h9l1 10H5zM8 8Q10.5 3 13 8M15 10h3v5M6 10L3 8", ["a-micro"] = "M3 5h16v12H3zM5 7h9v8H5zM16.5 8h0.1M16.5 11h0.1", ["a-dish"] = "M4 3h14v16H4zM4 7h14M7 5h2O11 13 3", ["a-oven"] = "M4 3h14v16H4zM4 8h14M7 11h8v5H7zM7 5.5h1M11 5.5h1", ["a-hob"] = "M3 3h16v16H3zO7.5 7.5 2O14.5 7.5 2O7.5 14.5 2O14.5 14.5 2", ["a-hood"] = "M9 3h4v6l5 5v3H4v-3l5 -5z",
            ["a-wash"] = "M4 3h14v16H4zM7 5.5h2O11 12 4", ["a-boiler"] = "M7 2h8v15H7zM9 17v3M13 17v3O11 12 2", ["a-ac"] = "M2 5h18v7H2zM5 9h12M6 15v3M11 15v4M16 15v3", ["a-floor"] = "M3 5h13Q19 5 19 8Q19 11 16 11H6Q3 11 3 14Q3 17 6 17h13", ["a-tvs"] = "M2 4h18v11H2zM8 19h6M11 15v4", ["a-pc"] = "M3 4h16v10H3zM8 18h6M11 14v4", ["a-gas"] = "M5 2h12v15H5zO11 8 3M8 17v3M14 17v3", ["a-router"] = "M3 12h16v6H3zM6 12V5M16 12V5M6 15h0.1M9 15h0.1",
            ["a-iron"] = "M3 16h16V10Q19 7 15 7H9M3 16Q3 10 11 10h8", ["a-hair"] = "O9 8 5M14 6l5 2l-5 2M8 13v6h3v-6", ["a-heater"] = "M3 6h16v11H3zM7 6v11M11 6v11M15 6v11M5 17v2M17 17v2", ["a-printer"] = "M4 3h14v16H4zM4 6h14M11 6v4M9 10h4M7 13h8v3H7z", ["a-pump"] = "O10 12 6M10 6V3h8M7 12h6M10 9v6", ["a-ev"] = "M3 13l2 -5h12l2 5v4H3zO7 17 1.6O15 17 1.6M11 2v4M9 4h4",
            ["sock"] = "O11 11 8M8 11h0.1M14 11h0.1", ["sw"] = "M5 3h12v16H5zM11 3v16", ["light"] = "M9 15Q9 13 7.5 11.5Q6 10 7 7Q8 4 11 4Q14 4 15 7Q16 10 14.5 11.5Q13 13 13 15zM9 18h4", ["panel"] = "M4 2h14v18H4zM7 6h8M7 10h8M7 14h8", ["meter"] = "M4 3h14v16H4zM7 6h8v4H7zO11 14 2", ["eth"] = "M4 5h14v12H4zM8 17v-4h6v4M8 5v3M11 5v3M14 5v3", ["wifi"] = "M3 9Q11 2 19 9M6 12Q11 8 16 12M11 16h0.1", ["cam"] = "M3 6h11v8H3zM14 9l5 -2v6l-5 -2",
            ["door"] = "M6 2h10v18H6zO11 6 1.5M9 11h4M9 14h4", ["move"] = "O11 11 2M6 6Q2 11 6 16M16 6Q20 11 16 16", ["leak"] = "M11 3Q17 11 17 14Q17 19 11 19Q5 19 5 14Q5 11 11 3z", ["temp"] = "M9 3h4v9Q15 13.5 15 15.5Q15 19 11 19Q7 19 7 15.5Q7 13.5 9 12z", ["pipe"] = "M7 2v7h8v11", ["alert"] = "M11 3L20 19H2zM11 9v4M11 16h0.1", ["jbox"] = "M6 6h10v10H6zM11 2v4M11 16v4M2 11h4M16 11h4O11 11 1.5", ["smoke"] = "M4 8h14v4H4zM7 15v2M11 15v4M15 15v2", ["gas"] = "M11 3Q17 9 17 14Q17 19 11 19Q5 19 5 14Q5 11 8 9Q9 11 10 10Q12 7 11 3z", ["sound"] = "M4 9h4l5 -4v13l-5 -4H4zM16 9Q18 11.5 16 14", ["mani"] = "M3 6h16M3 16h16M6 6v10M11 6v10M16 6v10", ["misc"] = "O11 11 7M11 7v4M11 15h0.1" };
        [ThreadStatic] static Dictionary<string, GraphicsPath> units;
        public static void Icon(Graphics g, string name, float x, float y, float size, Color c)
        {
            if (units == null) units = new Dictionary<string, GraphicsPath>(); if (!units.TryGetValue(name, out var path))
            {
                units[name] = path = new GraphicsPath();
                float px = 0, py = 0, sx = 0, sy = 0; var t = Regex.Matches(Icons[name], @"[A-Za-z]|-?\d+(\.\d+)?").Cast<Match>().Select(m => m.Value).ToArray(); char cmd = 'M'; int i = 0; float N() => float.Parse(t[i++], CultureInfo.InvariantCulture);
                while (i < t.Length)
                {
                    if (char.IsLetter(t[i][0])) cmd = t[i++][0]; if (cmd == 'O') { float ox = N(), oy = N(), or = N(); path.AddEllipse(ox - or, oy - or, 2 * or, 2 * or); continue; }
                    if (cmd == 'Q') { float ax = N(), ay = N(), qx = N(), qy = N(); path.AddBezier(px, py, px + (ax - px) * 2 / 3, py + (ay - py) * 2 / 3, qx + (ax - qx) * 2 / 3, qy + (ay - qy) * 2 / 3, qx, qy); px = qx; py = qy; continue; }
                    float nx = px, ny = py; bool rel = char.IsLower(cmd);
                    switch (char.ToUpper(cmd)) { case 'Z': path.CloseFigure(); px = sx; py = sy; continue; case 'H': nx = N() + (rel ? px : 0); break; case 'V': ny = N() + (rel ? py : 0); break; default: nx = N() + (rel ? px : 0); ny = N() + (rel ? py : 0); break; }
                    if (char.ToUpper(cmd) == 'M') { path.StartFigure(); sx = nx; sy = ny; cmd = rel ? 'l' : 'L'; } else path.AddLine(px, py, nx, ny);
                    px = nx; py = ny;
                }
            }
            g.Glyph(name, path, x, y, size, c);
        }
    }

    /// Верхня смуга: кроки роботи, скасування й вигляд.
    class TopBar : Control
    {
        public (string id, string name)[] Steps = new (string, string)[0]; public string On; public bool CanUndo, CanRedo; public Func<string, string> Hint; /// Стан зв'язку з телефоном – у правому кутку.
        public string Pill = ""; public bool Live;
        public event Action<string> Go; readonly List<(RectangleF r, string id)> hits = new List<(RectangleF, string)>(); string hot; float need;
        public TopBar() { DoubleBuffered = true; Gpu.Take(this); ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; AccessibleRole = AccessibleRole.PageTabList; AccessibleName = "Розділи"; }
        float U => DeviceDpi / 96f * Ink.Scale;
        public void Fix() { Height = (int)(50 * (IsHandleCreated ? U : Ink.Scale)); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var h = At(e.Location); if (h != hot) { hot = h; Ink.Tip(this, h == null ? null : Hint?.Invoke(h)); Cursor = h == null ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = null; Invalidate(); }
        string At(Point p) { var h = hits.FirstOrDefault(x => x.r.Contains(p)).id; return h == "undo" && !CanUndo || h == "redo" && !CanRedo || h == "hist" && !CanUndo && !CanRedo ? null : h; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); var h = At(e.Location); if (h != null && e.Button == MouseButtons.Left) Go?.Invoke(h); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0, i = Array.FindIndex(Steps, s => s.id == On); if (d != 0) Go?.Invoke(Steps[(i + d + Steps.Length) % Steps.Length].id); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        public Rectangle Spot(string id) => Rectangle.Round(hits.FirstOrDefault(h => h.id == id).r);
        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Ink.Rail); hits.Clear(); float u = U, h = 36 * u, y = (Height - h) / 2, x = 14 * u;
            using (var f = new Font("Segoe UI", 10f * Ink.Scale)) using (var b = new Font("Segoe UI Semibold", 10f * Ink.Scale)) using (var logo = new Font("Segoe UI Semibold", 11f * Ink.Scale)) using (var t = new SolidBrush(Ink.RailText)) using (var on = new SolidBrush(Ink.RailText)) using (var dark = new SolidBrush(Color.FromArgb(18, 71, 79))) using (var hv = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
            {
                float W(string s, bool sel) => g.MeasureString(s, sel ? b : f).Width + 46 * u; float pw = Pill == "" ? 0 : Width > 1000 * u ? g.MeasureString(Pill, f).Width + 40 * u : 44 * u, right = Width - 5 * 40 * u - 10 * u - (pw > 0 ? pw + 8 * u : 0), left = x + g.MeasureString("VOLTUM", logo).Width + 14 * u; need = Steps.Sum(s => W(s.name, s.id == On));
                bool tight = need > right - left; var mid = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                g.DrawString("VOLTUM", logo, t, new RectangleF(x, 0, left, Height), mid); x = tight ? left : left + (right - left - need) / 2;
                foreach (var s in Steps)
                {
                    bool sel = s.id == On; float w = tight && !sel ? 42 * u : W(s.name, sel); var r = new RectangleF(x, y, w - 2 * u, h); hits.Add((r, s.id));
                    if (sel || hot == s.id) using (var p = Ink.Round(r, h / 2)) g.FillPath(sel ? on : hv, p);
                    Ink.Icon(g, s.id, x + 12 * u, Height / 2f - 9.5f * u, 19 * u, sel ? dark.Color : Ink.RailText);
                    if (!tight || sel) g.DrawString(s.name, sel ? b : f, sel ? dark : t, new RectangleF(x + 35 * u, 0, w, Height), mid);
                    if (sel && Focused && ShowFocusCues) using (var p = Ink.Round(RectangleF.Inflate(r, 2 * u, 2 * u), h / 2)) using (var pen = new Pen(Ink.Tape, 2 * u)) g.DrawPath(pen, p);
                    x += w;
                }
                if (pw > 0) { var r = new RectangleF(right, y + 3 * u, pw, h - 6 * u); hits.Add((r, "phone")); bool sel = On == "phone"; using (var p = Ink.Round(r, r.Height / 2)) g.FillPath(sel ? on : hv, p); if (hot == "phone" && !sel) using (var p = Ink.Round(r, r.Height / 2)) g.FillPath(hv, p); using (var b0 = new SolidBrush(Live ? Color.FromArgb(70, 200, 130) : Color.FromArgb(170, 150, 165, 165))) g.FillEllipse(b0, r.X + 12 * u, Height / 2f - 4 * u, 8 * u, 8 * u); if (pw > 50 * u) g.DrawString(Pill, f, sel ? dark : t, new RectangleF(r.X + 26 * u, 0, pw, Height), mid); else Ink.Icon(g, "phone", r.X + 22 * u, Height / 2f - 8 * u, 16 * u, sel ? dark.Color : Ink.RailText); right += pw + 8 * u; }
                x = right; foreach (var id in new[] { "find", "undo", "redo", "hist", "look" })
                {
                    var r = new RectangleF(x, y, h, h); hits.Add((r, id)); bool can = id == "look" || id == "find" || (id == "undo" ? CanUndo : id == "redo" ? CanRedo : CanUndo || CanRedo); if (can && (hot == id || id != "look" && id != "find")) g.FillEllipse(hv, r); if (hot == id && can) g.FillEllipse(hv, r);
                    Ink.Icon(g, id, x + h / 2 - 9.5f * u, Height / 2f - 9.5f * u, 19 * u, Color.FromArgb(can ? 255 : 90, Ink.RailText)); x += 40 * u;
                }
            }
        }
    }

    /// Праворуч: біла картка на кольоровому полі.
    class CardPanel : Panel
    {
        public CardPanel() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Ink.Field; }
        /// Панель з усіма полями з'являється одним кадром, а не поле за полем.
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x02000000; return c; } }
        protected override void OnPaintBackground(PaintEventArgs e) { var g = e.Graphics; g.Clear(Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; float u = DeviceDpi / 96f; Ink.Card(g, new RectangleF(3 * u, 2 * u, Width - 7 * u, Height - 8 * u), 11 * u, BackColor, u); }
    }

    /// Кнопка зі скругленими кутами; вимкнену в темній темі теж видно.
    class FlatBtn : Button
    {
        bool hot, held;
        public override Size GetPreferredSize(Size s) { var z = base.GetPreferredSize(s); return new Size(z.Width, Ink.Row(this)); }
        public FlatBtn() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { hot = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hot = held = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { held = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { held = false; base.OnMouseUp(e); Invalidate(); }
        static Color Mix(Color a, Color b, float k) => Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float u = DeviceDpi / 96f; g.Clear(Parent?.BackColor ?? Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; var back = held ? Mix(BackColor, Ink.Text, 0.16f) : hot && Enabled ? Mix(BackColor, Ink.Petrol, 0.1f) : BackColor;
            using (var p = Ink.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 7 * u)) using (var b = new SolidBrush(back)) using (var pen = new Pen(Enabled ? hot ? Ink.Petrol : FlatAppearance.BorderColor : Ink.Line, u)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            if (Focused && ShowFocusCues) using (var p = Ink.Round(new RectangleF(2.5f * u, 2.5f * u, Width - 5.5f * u, Height - 5.5f * u), 5 * u)) using (var pen = new Pen(Ink.Tape, 1.5f * u)) g.DrawPath(pen, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Mix(BackColor, Ink.Soft, 0.55f), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    /// Список із рамкою як у полів: стандартний не вміє темної теми.
class Pick : ComboBox
    {
        public Pick() { DropDownStyle = ComboBoxStyle.DropDownList; DrawMode = DrawMode.OwnerDrawFixed; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Ink.Field; ForeColor = Ink.Text; ItemHeight = Ink.Row(this) - 6; }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); ItemHeight = Ink.Row(this) - 6; Invalidate(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ItemHeight = Ink.Row(this) - 6; }
        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return; bool on = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(on ? Ink.Petrol : Ink.Field)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, Rectangle.Inflate(e.Bounds, -5, 0), on ? Ink.OnPetrol : Ink.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float u = DeviceDpi / 96f; g.Clear(Parent?.BackColor ?? Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; int a = Font.Height; float x = Width - a * 0.8f, y = Height / 2f, k = a * 0.2f;
            using (var p = Ink.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 7 * u)) using (var b = new SolidBrush(Ink.Field)) using (var pen = new Pen(Focused ? Ink.Petrol : Ink.Edge, u)) { g.FillPath(b, p); g.DrawPath(pen, p); }
            TextRenderer.DrawText(g, SelectedItem?.ToString() ?? "", Font, new Rectangle((int)(7 * u), 0, Width - a - (int)(12 * u), Height), Ink.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (var p = new Pen(Ink.Soft, a / 11f)) g.DrawLines(p, new[] { new PointF(x - k, y - k / 2), new PointF(x, y + k / 2), new PointF(x + k, y - k / 2) });
        }
    }

    /// Рядок «назва – значення» одним елементом: бокова панель збирається швидше, ніж із трьох.
    class Duo : Control
    {
        readonly Font bold; readonly string left, right; const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        public Duo(string a, string b, int w, Font f)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; BackColor = Color.Transparent; left = a; right = b; Font = f; bold = new Font("Segoe UI Semibold", f.Size); Margin = new Padding(0, 0, 0, 2); AccessibleName = a + ": " + b; AccessibleRole = AccessibleRole.StaticText;
            int l = (int)(w * 0.55f), r = w - l; Size = new Size(w, Math.Max(TextRenderer.MeasureText(a == "" ? " " : a, f, new Size(l, 0), Wrap).Height, TextRenderer.MeasureText(b == "" ? " " : b, bold, new Size(r, 0), Wrap).Height));
        }
        protected override void Dispose(bool d) { if (d) bold.Dispose(); base.Dispose(d); }
        protected override void OnPaint(PaintEventArgs e) { int l = (int)(Width * 0.55f); TextRenderer.DrawText(e.Graphics, left, Font, new Rectangle(0, 0, l, Height), Ink.Soft, Wrap); TextRenderer.DrawText(e.Graphics, right, bold, new Rectangle(l, 0, Width - l, Height), Ink.Text, Wrap | TextFormatFlags.Right); }
    }
    /// Підпис ліворуч, поле або список праворуч.
    class Slot : Panel
    {
        readonly string label; const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        public Slot(string t, Control c, int w, Font f)
        {
            DoubleBuffered = true; label = t; Font = f; Margin = new Padding(0, 0, 0, 3); if (c is Button bt) { bt.Font = f; int tall = bt.PreferredSize.Height; bt.AutoSize = false; bt.AutoEllipsis = true; bt.Height = tall; } c.Width = (int)(w * 0.55f); if (string.IsNullOrEmpty(c.AccessibleName)) c.AccessibleName = t; int l = (int)(w * 0.44f), h = TextRenderer.MeasureText(t, f, new Size(l, 0), Wrap).Height; Size = new Size(w, Math.Max(h, c.Height + 2)); c.Location = new Point(l, Math.Max(0, (Height - c.Height) / 2)); Controls.Add(c);
        }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); int l = (int)(Width * 0.44f); var z = TextRenderer.MeasureText(label, Font, new Size(l, 0), Wrap); TextRenderer.DrawText(e.Graphics, label, Font, new Rectangle(0, Math.Max(0, (Height - z.Height) / 2), l, Height), Ink.Soft, Wrap); }
    }
    /// Поле вводу такої самої висоти й форми, як списки та кнопки; текст – посередині.
    /// Перемикач із кількох частин в одній рамці.
    class Segments : Control
    {
        readonly (string id, string name, string tip)[] items; readonly string on; readonly Action<string> go; int hot = -1; readonly int[] ends;
        public Segments((string, string, string)[] items, string on, Action<string> go, Font f) { this.items = items; this.on = on; this.go = go; Font = f; DoubleBuffered = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; Cursor = Cursors.Hand; Margin = new Padding(3, 2, 6, 2); AccessibleRole = AccessibleRole.PageTabList; AccessibleName = "Шар"; ends = new int[items.Length]; int x = 0, u = (int)(24 * DeviceDpi / 96f * Ink.Scale); using (var b = new Font("Segoe UI Semibold", f.Size)) for (int i = 0; i < items.Length; i++) ends[i] = x += TextRenderer.MeasureText(this.items[i].name, b).Width + u; Size = new Size(x + 1, Ink.Row(this)); }
        int At(int x) => Array.FindIndex(ends, e => x < e); int On => Array.FindIndex(items, q => q.id == on);
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = At(e.X); if (i != hot) { hot = i; Ink.Tip(this, i < 0 ? null : items[i].tip); Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = -1; Invalidate(); } protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); int i = At(e.X); if (i >= 0 && e.Button == MouseButtons.Left) go(items[i].id); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || base.IsInputKey(k); protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0; if (d != 0) go(items[(On + d + items.Length) % items.Length].id); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); } protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float u = DeviceDpi / 96f; g.Clear(Parent?.BackColor ?? Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Ink.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8 * u)) using (var b = new SolidBrush(Ink.Line)) g.FillPath(b, p); using (var bold = new Font("Segoe UI Semibold", Font.Size)) for (int i = 0; i < items.Length; i++)
            {
                int x = i == 0 ? 0 : ends[i - 1]; var r = new Rectangle(x, 0, ends[i] - x, Height); bool sel = items[i].id == on; if (sel || hot == i) using (var p = Ink.Round(new RectangleF(x + 2.5f * u, 2.5f * u, r.Width - 5 * u, Height - 6 * u), 6 * u)) using (var b = new SolidBrush(sel ? Ink.Petrol : Color.FromArgb(120, Ink.Field))) g.FillPath(b, p); if (sel && Focused && ShowFocusCues) using (var p = Ink.Round(new RectangleF(x + 5 * u, 5 * u, r.Width - 10 * u, Height - 11 * u), 4 * u)) using (var pen = new Pen(Ink.Tape, 1.5f * u)) g.DrawPath(pen, p);
                TextRenderer.DrawText(g, items[i].name, sel ? bold : Font, r, sel ? Ink.OnPetrol : Ink.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    class Entry : Panel
    {
        public readonly TextBox Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Ink.Field, ForeColor = Ink.Text };
        public Entry(string text, Font f) { DoubleBuffered = true; ResizeRedraw = true; Font = f; Box.Text = text; Box.Font = f; Controls.Add(Box); Height = Math.Max(Ink.Row(this), Box.Height + 12); Box.GotFocus += (s, e) => Invalidate(); Box.LostFocus += (s, e) => Invalidate(); Click += (s, e) => Box.Focus(); Cursor = Cursors.IBeam; }
        protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); int p = (int)(9 * DeviceDpi / 96f); Box.SetBounds(p, Math.Max(1, (Height - Box.Height) / 2), Math.Max(10, Width - 2 * p), Box.Height); }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics; float u = DeviceDpi / 96f; g.Clear(Parent?.BackColor ?? Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Ink.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 7 * u)) using (var b = new SolidBrush(Ink.Field)) using (var pen = new Pen(Box.Focused ? Ink.Petrol : Ink.Edge, u)) { g.FillPath(b, p); g.DrawPath(pen, p); }
        }
    }

    class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Ink.Field; public override Color ImageMarginGradientBegin => Ink.Field; public override Color ImageMarginGradientMiddle => Ink.Field; public override Color ImageMarginGradientEnd => Ink.Field;
        public override Color MenuItemSelected => Ink.Panel; public override Color MenuItemSelectedGradientBegin => Ink.Panel; public override Color MenuItemSelectedGradientEnd => Ink.Panel; public override Color MenuItemBorder => Ink.Line; public override Color MenuBorder => Ink.Line;
        public override Color SeparatorDark => Ink.Line; public override Color SeparatorLight => Ink.Line; public override Color CheckBackground => Ink.Panel; public override Color CheckSelectedBackground => Ink.Panel; public override Color CheckPressedBackground => Ink.Panel; public override Color ButtonSelectedBorder => Ink.Line;
        static Control skip; static int when;
        /// Клацання на кнопці з відкритим меню лише закриває його: Windows закриває меню сама ще до клацання.
        public static void Open(ContextMenuStrip m, Control b, int x, int y, Rectangle? zone = null)
        {
            bool again = skip == b && unchecked(Environment.TickCount - when) < 1500; skip = null; if (again) { m.Dispose(); return; }
            m.Closed += (s, e) => { if (e.CloseReason == ToolStripDropDownCloseReason.AppClicked && !b.IsDisposed && (zone ?? b.ClientRectangle).Contains(b.PointToClient(Cursor.Position))) { skip = b; when = Environment.TickCount; } };
            m.Show(b, x, y);
        }
        public static ContextMenuStrip Make(Font f) { var m = new ContextMenuStrip { Font = f, Renderer = new ToolStripProfessionalRenderer(new MenuColors()), BackColor = Ink.Field, ForeColor = Ink.Text }; return m; }
        public static ToolStripMenuItem Item(ContextMenuStrip m, string t, Action a, bool on = true, bool check = false) { var i = new ToolStripMenuItem(t, null, (s, e) => a()) { Enabled = on, Checked = check, ForeColor = Ink.Text }; m.Items.Add(i); return i; }
        /// Підпис розділу: не натискається, лише ділить список.
        public static void Head(ContextMenuStrip m, string t) { if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator()); m.Items.Add(new ToolStripLabel(t) { ForeColor = Ink.Soft, Font = new Font(m.Font.FontFamily, m.Font.Size * 0.88f, FontStyle.Bold), Margin = new Padding(0, 3, 0, 2) }); }
    }
}

namespace Skan3D
{
    /// Вузька смужка між аркушем і бічною панеллю: потягни – змінить ширину, клацни – згорне чи розгорне.
    class Grip : Control
    {
        public Action Start; public Action<int> Pull; public Action<bool> Done; public bool Shut; int x0; bool down, moved, near;
        public Grip() { Width = 14; DoubleBuffered = true; ResizeRedraw = true; Cursor = Cursors.SizeWE; AccessibleName = "Ширина панелі"; Ink.Tip(this, "Потягни, щоб змінити ширину. Клацни, щоб згорнути"); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return; down = true; moved = false; x0 = MousePosition.X; Start?.Invoke(); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (!down) return; int d = x0 - MousePosition.X; if (!moved && Math.Abs(d) < 4) return; moved = true; Pull?.Invoke(d); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (!down) return; down = false; Done?.Invoke(moved); }
        protected override void OnMouseEnter(EventArgs e) { near = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { near = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; float u = DeviceDpi / 96f, cx = Width / 2f, cy = Height / 2f; var r = new RectangleF(cx - 5 * u, cy - 24 * u, 10 * u, 48 * u);
            using (var b = new SolidBrush(near ? Ink.Petrol : Ink.Line)) using (var p = Ink.Round(r, 5 * u)) g.FillPath(b, p); float d = Shut ? -2 * u : 2 * u; using (var pen = new Pen(near ? Ink.OnPetrol : Ink.Soft, 1.6f * u)) g.DrawLines(pen, new[] { new PointF(cx - d, cy - 4 * u), new PointF(cx + d, cy), new PointF(cx - d, cy + 4 * u) });
        }
    }
}
