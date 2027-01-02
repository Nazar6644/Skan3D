using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Skan3D
{
    /// Об'ємний вигляд проєкту в самій програмі: крутити, наближати, дивитися одну групу.
    class SpaceView : Control
    {
        public List<Solid> Scene = new List<Solid>(); /// Номер групи, яку показуємо; 0 – усі.
        public int Only; /// Висота зрізу стін, м; 0 – повні.
        public double Cut; public bool Gear = true; public event Action<Solid> Picked; double yaw = 0.7, pitch = 0.95, dist = 12; (double x, double y, double z) aim; Point last; bool moved; MouseButtons held; Bitmap pic; int[] ids = new int[0]; int iw, ih; bool rough; readonly Timer calm = new Timer { Interval = 160 }; Solid hot;
        public SpaceView() { DoubleBuffered = true; ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; Gpu.Take(this); calm.Tick += (s, e) => { calm.Stop(); rough = false; Redo(); }; }
        protected override void Dispose(bool d) { if (d) { calm.Dispose(); pic?.Dispose(); } base.Dispose(d); }
        void Redo() { pic?.Dispose(); pic = null; Invalidate(); } void Fast() { rough = true; calm.Stop(); calm.Start(); Redo(); }
        bool due; public void Set(List<Solid> s, bool fit) { Scene = s; due |= fit; Redo(); }
        public void Again() => Redo();
        public void Fit() { due = false; var b = Bounds0(); aim = ((b[0] + b[3]) / 2, (b[1] + b[4]) / 2, (b[2] + b[5]) / 2); double w0 = b[3] - b[0], d0 = b[5] - b[2], h0 = b[4] - b[1], all = Math.Sqrt(w0 * w0 + d0 * d0 + h0 * h0), f0 = Math.Min(Width, Height * 1.5) * 1.15; dist = Math.Max(3, all * f0 / Math.Max(60, Math.Min(Width, Height * 1.25)) * 1.12); yaw = 0.6; pitch = 0.95; Redo(); }
        public void Top() { Fit(); yaw = 0; pitch = Math.PI / 2 - 0.001; Redo(); }
        float[] Bounds0() { var b = new[] { 1e9f, 1e9f, 1e9f, -1e9f, -1e9f, -1e9f }; foreach (var s in Scene.Where(s => s.V.Length > 0)) for (int i = 0; i < 3; i++) { b[i] = Math.Min(b[i], s.Box[i]); b[i + 3] = Math.Max(b[i + 3], s.Box[i + 3]); } return b[0] > b[3] ? new float[] { 0, 0, 0, 4, 2.7f, 4 } : b; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); last = e.Location; moved = false; held = e.Button; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (e.Button == MouseButtons.None) { var s = At(e.Location); if (s != hot) { hot = s; Ink.Tip(this, s == null ? null : System.Text.RegularExpressions.Regex.Replace(s.Name, @"\.\d+$", "") + (s.Group != "" ? "\n" + s.Group : "")); } return; } int dx = e.X - last.X, dy = e.Y - last.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return; moved = true; last = e.Location;
            if (held == MouseButtons.Left && (ModifierKeys & Keys.Shift) == 0) { yaw -= dx * 0.008; pitch = Math.Max(0.05, Math.Min(Math.PI / 2 - 0.001, pitch + dy * 0.006)); } else { double k = dist / Math.Max(1, Height) * 1.1; aim.x -= (Math.Cos(yaw) * dx + Math.Sin(yaw) * dy) * k; aim.z -= (-Math.Sin(yaw) * dx + Math.Cos(yaw) * dy) * k; } Fast();
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (!moved && e.Button == MouseButtons.Left) { var s = At(e.Location); if (s != null) Picked?.Invoke(s); } held = MouseButtons.None; }
        protected override void OnMouseWheel(MouseEventArgs e) { dist = Math.Max(1, Math.Min(120, dist * (e.Delta > 0 ? 0.87 : 1.15))); Fast(); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Left) yaw += 0.12; else if (e.KeyCode == Keys.Right) yaw -= 0.12; else if (e.KeyCode == Keys.Up) pitch = Math.Min(Math.PI / 2 - 0.001, pitch + 0.08); else if (e.KeyCode == Keys.Down) pitch = Math.Max(0.05, pitch - 0.08); else if (e.KeyCode == Keys.Add || e.KeyCode == Keys.Oemplus) dist *= 0.87; else if (e.KeyCode == Keys.Subtract || e.KeyCode == Keys.OemMinus) dist *= 1.15; else if (e.KeyCode == Keys.F) { Fit(); return; } else return; Fast(); }
        Solid At(Point p) { if (iw == 0 || Width == 0) return null; int x = p.X * iw / Width, y = p.Y * ih / Math.Max(1, Height), k = y * iw + x; return x >= 0 && y >= 0 && x < iw && y < ih && k < ids.Length && ids[k] > 0 && ids[k] <= painter.All.Count ? painter.All[ids[k] - 1] : null; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Redo(); }
        protected override void OnPaint(PaintEventArgs e)
        {
             if (Width < 10 || Height < 10) return; if (due) Fit(); using var g = Gpu.Begin(this, e); if (pic == null) pic = Draw(rough ? Math.Max(1, Width / 2) : Width, rough ? Math.Max(1, Height / 2) : Height); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; g.DrawImage(pic, ClientRectangle);
            using (var f = new Font("Segoe UI", 9.5f * Ink.Scale)) using (var b = new SolidBrush(Ink.Soft)) g.DrawString(Scene.Count == 0 ? "Спершу накресли або імпортуй кімнати" : "Тягни – крутити, правою кнопкою – рухати, коліщатко – ближче. Клацни предмет, щоб знайти його на плані", f, b, new RectangleF(12, Height - 2 * f.Height - 14, Width - 24, 2 * f.Height + 8), new StringFormat { LineAlignment = StringAlignment.Far });
        }
        /// Тіло, яке не належить вибраній групі, блідне.
        int Line0(Solid s) { bool cable = s.Name.StartsWith("Кабель "); int i = cable ? 0 : s.Name.IndexOf("(лінія ", StringComparison.Ordinal); if (i < 0) return s.Note.StartsWith("{") ? -1 : 0; int n = 0; i += 7; if (cable && !char.IsDigit(s.Name[i])) return -1; for (; i < s.Name.Length && char.IsDigit(s.Name[i]); i++) n = n * 10 + s.Name[i] - '0'; return n; }
        readonly Painter painter = new Painter(); List<Solid> ready; double cut0;
        public Bitmap Draw(int w, int h)
        {
            if (ready != Scene || cut0 != Cut) { painter.Set(Scene, Cut); ready = Scene; cut0 = Cut; }
            // Те, що не належить вибраній групі, блідне; чужі кабелі ховаємо.
            painter.Look = s => { if (!Gear && (s.Note.StartsWith("gear:") || s.Model && (s.Role == 0 || s.Role == 3) && s.Box[4] - s.Lift > 0.05f)) return 0; if (Only <= 0) return 2; int line = Line0(s); return line == 0 && !s.Model ? 2 : line == Only ? 2 : s.Name.StartsWith("Кабель") ? 0 : 1; }; iw = w; ih = h; return painter.View(w, h, yaw, pitch, dist, aim, Ink.Paper, out ids);
        }
    }

    partial class RoomPage
    {
        public readonly SpaceView Space = new SpaceView { Dock = DockStyle.Fill, Visible = false }; public bool Solid3 => plan && Plan.Layer == "3d"; public bool CutWalls = true; bool oneFloor = true; string shown3;
        /// Будує об'єм заново, лише коли його видно.
        void Space0(bool fit = false)
        {
            Space.Visible = Solid3; Plan.Visible = plan && !Solid3; if (Solid3 && room == null) { Space.Set(new List<Solid>(), false); shown3 = ""; } if (!Solid3 || room == null) return; var rooms = new[] { room }.Concat(mates).Where(r => !oneFloor || r.Storey == room.Storey).OrderBy(r => r.Floor).ThenBy(r => r.Folder).ToList(); string key = (Cur?.Key ?? room.Folder) + CutWalls + oneFloor; bool real = HasModel && UseModel; key += real; var s = Mixed(rooms, CutWalls ? 1.25 : 0, false);
            Space.Cut = real && CutWalls ? 1.25 : 0; Space.Set(s, fit || shown3 != key); shown3 = key;
        }
        void SpaceTools()
        {
            if (HasModel) { var md = Btn("Як у Blender", () => Real0(!UseModel), UseModel); Ink.Tip(md, "Справжня модель із файлу або проста схема з креслення"); tools.Controls.Add(md); } var cut = Btn("Стіни зрізати", () => { CutWalls = !CutWalls; Space0(); Tools(); }, CutWalls); Ink.Tip(cut, "Стіни до 1,25 м: видно все всередині"); tools.Controls.Add(cut); tools.Controls.Add(Btn("Меблі", () => { Space.Gear = !Space.Gear; Space.Again(); Tools(); }, Space.Gear)); if (net.Rooms.Select(r => r.Storey).Distinct().Count() > 1) tools.Controls.Add(Btn("Лише цей поверх", () => { oneFloor = !oneFloor; Space0(true); Tools(); }, oneFloor));
            var one = net.Lines.FirstOrDefault(l => l.No == Space.Only); tools.Controls.Add(Menu(one == null ? "Усі групи ▾" : $"Група {one.No} ▾", m => { Item(m, "Усі групи", true, () => { Space.Only = 0; Space.Again(); Tools(); }, one == null); m.Items.Add(new ToolStripSeparator()); foreach (var l in net.Lines.Where(l => !l.Feeder)) { int n = l.No; Item(m, n + ". " + l.Name, true, () => { Space.Only = n; Space.Again(); Tools(); }, n == Space.Only); } })); tools.Controls.Add(Btn("Згори", () => Space.Top())); tools.Controls.Add(Btn("Показати все", () => Space.Fit()));
        }
        /// Клацнутий прилад відкриваємо на плані.
        void FindSolid(Solid s)
        {
            if (!s.Note.StartsWith("{")) return; var id = System.Text.RegularExpressions.Regex.Match(s.Note, "\"id\":(\\d+)"); if (!id.Success) return; int no = int.Parse(id.Groups[1].Value); foreach (var r in net.Rooms) { string g = s.Group; if (g != r.Title && !g.StartsWith(r.Title + ",") && !g.StartsWith(r.Title + " ")) continue; var m = r.Marks.FirstOrDefault(q => q.Id == no); if (m == null) continue; if (r != room) Plan.Step(r); Plan.Layer = ""; Space0(); Plan.SelMark = m; Plan.Sel = m.Wall >= 0 ? r.Walls[m.Wall] : null; Plan.Invalidate(); Tools(); Side(); return; }
        }
    }
}
