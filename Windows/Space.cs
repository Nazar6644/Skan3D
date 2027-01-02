using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Skan3D
{
    /// Об'ємний вигляд проєкту в самій програмі: крутити, наближати, дивитися одну групу. Малює процесор, відеокарта не потрібна.
    class SpaceView : Control
    {
        public List<Solid> Scene = new List<Solid>(); /// Номер групи, яку показуємо; 0 – усі.
        public int Only; public bool Gear = true; public event Action<Solid> Picked; double yaw = 0.7, pitch = 0.95, dist = 12; (double x, double y, double z) aim; Point last; bool moved; MouseButtons held; Bitmap pic; int[] ids = new int[0]; int iw, ih; bool rough; readonly Timer calm = new Timer { Interval = 160 }; Solid hot;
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
            base.OnMouseMove(e); if (e.Button == MouseButtons.None) { var s = At(e.Location); if (s != hot) { hot = s; Ink.Tip(this, s == null ? null : s.Name + (s.Group != "" ? "\n" + s.Group : "")); } return; } int dx = e.X - last.X, dy = e.Y - last.Y; if (!moved && Math.Abs(dx) + Math.Abs(dy) < 4) return; moved = true; last = e.Location;
            if (held == MouseButtons.Left && (ModifierKeys & Keys.Shift) == 0) { yaw -= dx * 0.008; pitch = Math.Max(0.05, Math.Min(Math.PI / 2 - 0.001, pitch + dy * 0.006)); } else { double k = dist / Math.Max(1, Height) * 1.1; aim.x -= (Math.Cos(yaw) * dx + Math.Sin(yaw) * dy) * k; aim.z -= (-Math.Sin(yaw) * dx + Math.Cos(yaw) * dy) * k; } Fast();
        }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (!moved && e.Button == MouseButtons.Left) { var s = At(e.Location); if (s != null) Picked?.Invoke(s); } held = MouseButtons.None; }
        protected override void OnMouseWheel(MouseEventArgs e) { dist = Math.Max(1, Math.Min(120, dist * (e.Delta > 0 ? 0.87 : 1.15))); Fast(); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Left) yaw += 0.12; else if (e.KeyCode == Keys.Right) yaw -= 0.12; else if (e.KeyCode == Keys.Up) pitch = Math.Min(Math.PI / 2 - 0.001, pitch + 0.08); else if (e.KeyCode == Keys.Down) pitch = Math.Max(0.05, pitch - 0.08); else if (e.KeyCode == Keys.Add || e.KeyCode == Keys.Oemplus) dist *= 0.87; else if (e.KeyCode == Keys.Subtract || e.KeyCode == Keys.OemMinus) dist *= 1.15; else if (e.KeyCode == Keys.F) { Fit(); return; } else return; Fast(); }
        Solid At(Point p) { if (iw == 0 || Width == 0) return null; int x = p.X * iw / Width, y = p.Y * ih / Math.Max(1, Height), k = y * iw + x; return x >= 0 && y >= 0 && x < iw && y < ih && k < ids.Length && ids[k] > 0 && ids[k] <= Scene.Count ? Scene[ids[k] - 1] : null; }
        protected override void OnResize(EventArgs e) { base.OnResize(e); Redo(); }
        protected override void OnPaint(PaintEventArgs e)
        {
             if (Width < 10 || Height < 10) return; if (due) Fit(); using var g = Gpu.Begin(this, e); if (pic == null) pic = Draw(rough ? Math.Max(1, Width / 2) : Width, rough ? Math.Max(1, Height / 2) : Height); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half; g.DrawImage(pic, ClientRectangle);
            using (var f = new Font("Segoe UI", 9.5f * Ink.Scale)) using (var b = new SolidBrush(Ink.Soft)) g.DrawString(Scene.Count == 0 ? "Спершу накресли або імпортуй кімнати" : "Тягни – крутити, правою кнопкою – рухати, коліщатко – ближче. Клацни предмет, щоб знайти його на плані", f, b, new RectangleF(12, Height - 2 * f.Height - 14, Width - 24, 2 * f.Height + 8), new StringFormat { LineAlignment = StringAlignment.Far });
        }
        /// Тіло, яке не належить вибраній групі, блідне.
        int Line0(Solid s) { bool cable = s.Name.StartsWith("Кабель "); int i = cable ? 0 : s.Name.IndexOf("(лінія ", StringComparison.Ordinal); if (i < 0) return s.Note.StartsWith("{") ? -1 : 0; int n = 0; i += 7; if (cable && !char.IsDigit(s.Name[i])) return -1; for (; i < s.Name.Length && char.IsDigit(s.Name[i]); i++) n = n * 10 + s.Name[i] - '0'; return n; }
        public Bitmap Draw(int w, int h)
        {
            var c = new int[w * h]; var z = new float[w * h]; var id = new int[w * h]; int back = Ink.Paper.ToArgb(); for (int i = 0; i < c.Length; i++) { c[i] = back; z[i] = float.MaxValue; } double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pitch), sp = Math.Sin(pitch), f = Math.Min(w, h * 1.5) * 1.15;
            // Камера дивиться на aim: вправо r, угору u, уперед d.
            double rx = cy, rz = -sy, dx = -sy * cp, dy = -sp, dz = -cy * cp, ux = -sy * sp, uy = cp, uz = -cy * sp; double ox = aim.x - dx * dist, oy = aim.y - dy * dist, oz = aim.z - dz * dist;
            // Кадр ділиться на смуги: кожне ядро процесора малює свою.
            int bands = Math.Max(1, Math.Min(16, Environment.ProcessorCount * 2)); System.Threading.Tasks.Parallel.For(0, bands, band =>
            {
            int Y0 = h * band / bands, Y1 = h * (band + 1) / bands - 1; var px = new float[3]; var py = new float[3]; var pz = new float[3];
            foreach (bool glass in new[] { false, true }) for (int si = 0; si < Scene.Count; si++)
                {
                    var s = Scene[si]; bool clear = s.Color.Length > 3 && s.Color[3] < 0.95f; if (clear != glass) continue; if (!Gear && s.Note.StartsWith("gear:")) continue; int line = Line0(s); bool pale = Only > 0 && line != 0 && line != Only; if (pale && line != 0 && s.Name.StartsWith("Кабель")) continue; var v = s.V; double cr = Math.Pow(s.Color[0], 0.4545), cg = Math.Pow(s.Color[1], 0.4545), cb = Math.Pow(s.Color[2], 0.4545); if (pale) { cr = cr * 0.25 + 0.6; cg = cg * 0.25 + 0.6; cb = cb * 0.25 + 0.6; }
                    for (int t = 0; t + 8 < v.Length; t += 9)
                    {
                        bool skip = false; for (int k = 0; k < 3; k++) { double x = v[t + 3 * k] - ox, y = v[t + 3 * k + 1] - oy, q = v[t + 3 * k + 2] - oz, far = x * dx + y * dy + q * dz; if (far < 0.15) { skip = true; break; } px[k] = (float)(w / 2.0 + (x * rx + q * rz) * f / far); py[k] = (float)(h / 2.0 - (x * ux + y * uy + q * uz) * f / far); pz[k] = (float)(1 / far); } if (skip) continue;
                        float area = (px[1] - px[0]) * (py[2] - py[0]) - (px[2] - px[0]) * (py[1] - py[0]); if (Math.Abs(area) < 1e-4f) continue; int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(px[0], Math.Min(px[1], px[2])) - 0.5f)), x1 = Math.Min(w - 1, (int)Math.Max(px[0], Math.Max(px[1], px[2]))), y0 = Math.Max(Y0, (int)Math.Ceiling(Math.Min(py[0], Math.Min(py[1], py[2])) - 0.5f)), y1 = Math.Min(Y1, (int)Math.Max(py[0], Math.Max(py[1], py[2]))); if (x0 > x1 || y0 > y1) continue;
                        double ax = v[t + 3] - v[t], ay = v[t + 4] - v[t + 1], az = v[t + 5] - v[t + 2], bx = v[t + 6] - v[t], by = v[t + 7] - v[t + 1], bz = v[t + 8] - v[t + 2], nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, nl = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (nl < 1e-12) continue; nx /= nl; ny /= nl; nz /= nl; if (nx * (v[t] - ox) + ny * (v[t + 1] - oy) + nz * (v[t + 2] - oz) > 0) { nx = -nx; ny = -ny; nz = -nz; } double li = 0.52 + 0.3 * Math.Max(0, ny) + 0.2 * Math.Max(0, nx * 0.55 + nz * 0.83) + 0.08 * Math.Max(0, -nx); li = Math.Min(1.04, li); int R = (int)Math.Min(255, cr * li * 255), G = (int)Math.Min(255, cg * li * 255), B = (int)Math.Min(255, cb * li * 255), col = unchecked((int)0xff000000) | R << 16 | G << 8 | B; float inv = 1 / area;
                        for (int y = y0; y <= y1; y++)
                        {
                            float fy = y + 0.5f; int row = y * w; for (int x = x0; x <= x1; x++)
                            {
                                float fx = x + 0.5f, e0 = ((px[1] - fx) * (py[2] - fy) - (px[2] - fx) * (py[1] - fy)) * inv; if (e0 < 0) continue; float e1 = ((px[2] - fx) * (py[0] - fy) - (px[0] - fx) * (py[2] - fy)) * inv; if (e1 < 0) continue; float e2 = 1 - e0 - e1; if (e2 < 0) continue; float d = -(e0 * pz[0] + e1 * pz[1] + e2 * pz[2]); int k = row + x; if (d >= z[k]) continue; if (glass) { int o = c[k]; c[k] = unchecked((int)0xff000000) | ((o >> 16 & 255) * 3 + R) / 4 << 16 | ((o >> 8 & 255) * 3 + G) / 4 << 8 | ((o & 255) * 3 + B) / 4; continue; } z[k] = d; c[k] = col; id[k] = si + 1;
                            }
                        }
                    }
                }
            });
            // Тонкий контур там, де закінчується предмет або ламається глибина.
            var o0 = (int[])c.Clone(); var thin = Scene.Select(s => s.Name.StartsWith("Кабель ")).ToArray(); bool Wire(int q) => q > 0 && thin[q - 1]; System.Threading.Tasks.Parallel.For(1, Math.Max(1, h), y => { for (int x = 1; x < w; x++) { int k = y * w + x; if (id[k] == id[k - 1] && id[k] == id[k - w] || Wire(id[k]) || Wire(id[k - 1]) || Wire(id[k - w])) continue; int q = o0[k]; c[k] = unchecked((int)0xff000000) | (q >> 16 & 255) * 7 / 10 << 16 | (q >> 8 & 255) * 7 / 10 << 8 | (q & 255) * 7 / 10; } });
            ids = id; iw = w; ih = h; var bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb); var bits = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); for (int y = 0; y < h; y++) Marshal.Copy(c, y * w, bits.Scan0 + y * bits.Stride, w); bmp.UnlockBits(bits); return bmp;
        }
    }

    partial class RoomPage
    {
        public readonly SpaceView Space = new SpaceView { Dock = DockStyle.Fill, Visible = false }; public bool Solid3 => plan && Plan.Layer == "3d"; public bool CutWalls = true; bool oneFloor = true; string shown3;
        /// Будує об'єм заново, лише коли його видно.
        void Space0(bool fit = false)
        {
            Space.Visible = Solid3; Plan.Visible = plan && !Solid3; if (!Solid3 || room == null) return; var rooms = new[] { room }.Concat(mates).Where(r => !oneFloor || r.Storey == room.Storey).OrderBy(r => r.Floor).ThenBy(r => r.Folder).ToList(); string key = (Cur?.Key ?? room.Folder) + CutWalls + oneFloor; var s = Model3.Make(rooms, set, net, CutWalls ? 1.25 : 0); Space.Set(s, fit || shown3 != key); shown3 = key;
        }
        void SpaceTools()
        {
            var cut = Btn("Стіни зрізати", () => { CutWalls = !CutWalls; Space0(); Tools(); }, CutWalls); Ink.Tip(cut, "Стіни до 1,25 м: видно все всередині"); tools.Controls.Add(cut); tools.Controls.Add(Btn("Меблі", () => { Space.Gear = !Space.Gear; Space.Again(); Tools(); }, Space.Gear)); if (net.Rooms.Select(r => r.Storey).Distinct().Count() > 1) tools.Controls.Add(Btn("Лише цей поверх", () => { oneFloor = !oneFloor; Space0(true); Tools(); }, oneFloor));
            var one = net.Lines.FirstOrDefault(l => l.No == Space.Only); tools.Controls.Add(Menu(one == null ? "Усі групи ▾" : $"Група {one.No} ▾", m => { Item(m, "Усі групи", true, () => { Space.Only = 0; Space.Again(); Tools(); }, one == null); m.Items.Add(new ToolStripSeparator()); foreach (var l in net.Lines.Where(l => !l.Feeder)) { int n = l.No; Item(m, n + ". " + l.Name, true, () => { Space.Only = n; Space.Again(); Tools(); }, n == Space.Only); } })); tools.Controls.Add(Btn("Згори", () => Space.Top())); tools.Controls.Add(Btn("Показати все", () => Space.Fit()));
        }
        /// Клацнутий прилад відкриваємо на плані.
        void FindSolid(Solid s)
        {
            if (!s.Note.StartsWith("{")) return; var id = System.Text.RegularExpressions.Regex.Match(s.Note, "\"id\":(\\d+)"); if (!id.Success) return; int no = int.Parse(id.Groups[1].Value); foreach (var r in net.Rooms) { string g = s.Group; if (g != r.Title && !g.StartsWith(r.Title + ",") && !g.StartsWith(r.Title + " ")) continue; var m = r.Marks.FirstOrDefault(q => q.Id == no); if (m == null) continue; if (r != room) Plan.Step(r); Plan.Layer = ""; Space0(); Plan.SelMark = m; Plan.Sel = m.Wall >= 0 ? r.Walls[m.Wall] : null; Plan.Invalidate(); Tools(); Side(); return; }
        }
    }
}
