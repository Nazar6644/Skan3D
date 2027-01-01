using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Картки кімнат із мініатюрами планів.
    class Gallery : Control
    {
        public List<(string folder, string title, Room room)> Items = new List<(string, string, Room)>(); public string Current; public event Action<string> Open;
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>(); readonly List<(RectangleF r, string folder)> hits = new List<(RectangleF, string)>(); string hot; float scroll, tall;
        public Gallery() { DoubleBuffered = true; ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public void Forget(string folder = null) { foreach (var k in thumbs.Keys.Where(k => folder == null || k == folder).ToArray()) { thumbs[k].Dispose(); thumbs.Remove(k); } Invalidate(); }
        protected override void Dispose(bool d) { if (d) Forget(); base.Dispose(d); }
        string At(Point p) => hits.FirstOrDefault(h => h.r.Contains(p)).folder;
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var h = At(e.Location); if (h != hot) { hot = h; Cursor = h == null ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hot = null; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); var h = At(e.Location); if (h != null && e.Button == MouseButtons.Left) Open?.Invoke(h); }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll = Math.Max(0, Math.Min(Math.Max(0, tall - Height), scroll - e.Delta * 0.6f)); Invalidate(); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || k == Keys.Enter || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (Items.Count == 0) return; int i = Items.FindIndex(x => x.folder == (hot ?? Current)), d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0;
            if (d != 0) { hot = Items[(i + d + Items.Count) % Items.Count].folder; Invalidate(); } else if (e.KeyCode == Keys.Enter && i >= 0) Open?.Invoke(Items[i].folder);
        }

        Bitmap Thumb(Room r, string folder, int w, int h)
        {
            if (thumbs.TryGetValue(folder, out var b) && b.Width == w && b.Height == h) return b; b?.Dispose();
            b = new Bitmap(Math.Max(1, w), Math.Max(1, h)); using (var g = Graphics.FromImage(b)) { g.Clear(Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; using (var v = new PlanView { Room = r, Size = b.Size, ShowDims = false, ShowCables = false, ShowLow = false, Small = true }) v.Draw(g); }
            return thumbs[folder] = b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(Ink.Paper); hits.Clear(); float u = DeviceDpi / 96f, s = u * Ink.Scale, m = 22 * u, gap = 18 * u;
            using (var big = new Font("Segoe UI Semibold", 17f * Ink.Scale)) using (var name = new Font("Segoe UI Semibold", 11.5f * Ink.Scale)) using (var f = new Font("Segoe UI", 9.5f * Ink.Scale)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                float y = 18 * u - scroll; g.DrawString(Items.Count == 0 ? "Кімнат ще немає" : "Твої кімнати", big, t, m - 4 * u, y); y += big.Height + 14 * u;
                if (Items.Count == 0) { g.DrawString("Зіскануй кімнату телефоном: вона прийде сюди сама.\nПодивитися, як усе працює, можна на прикладі – кнопка «Кімната» на плані.", f, soft, m, y); return; }
                int n = Math.Max(1, (int)((Width - 2 * m + gap) / (265 * s + gap))); float w = (Width - 2 * m - gap * (n - 1)) / n, pic = w * 0.62f, h = pic + 62 * s;
                for (int i = 0; i < Items.Count; i++)
                {
                    var x = Items[i]; var r = new RectangleF(m + i % n * (w + gap), y + i / n * (h + gap), w, h); if (hot == x.folder) r.Offset(0, -2 * u); hits.Add((r, x.folder)); if (r.Bottom < 0 || r.Y > Height) continue;
                    Ink.Card(g, r, 13 * u, Ink.Field, u); var st = g.Save();
                    using (var p = Ink.Round(r, 13 * u))
                    {
                        g.SetClip(p); if (x.room != null && x.room.Walls.Count > 0) g.DrawImageUnscaled(Thumb(x.room, x.folder, (int)w, (int)pic), (int)r.X, (int)r.Y); else using (var b = new SolidBrush(Ink.Panel)) g.FillRectangle(b, r.X, r.Y, w, pic);
                        g.Restore(st); if (x.folder == Current || hot == x.folder) using (var pen = new Pen(x.folder == Current ? Ink.Petrol : Ink.Line, 2 * u)) g.DrawPath(pen, p);
                    }
                    float left = r.X + 14 * u, ty = r.Y + pic + 9 * s, wide = w - 28 * u; var q = x.room; g.DrawString(q?.Title ?? x.title, name, t, new RectangleF(left - 3 * u, ty, wide, name.Height), cut);
                    string info = q == null ? "" : string.Join(", ", new[] { q.Object, q.Area > 0 ? Ink.One(q.Area) + " м²" : "", q.Photos.Count > 0 ? "фото: " + q.Photos.Count : "", q.Marks.Count > 0 ? "точок: " + q.Marks.Count : "" }.Where(a => !string.IsNullOrEmpty(a))); g.DrawString(info, f, soft, new RectangleF(left - 2 * u, ty + name.Height + 2 * s, wide, f.Height + 2), cut);
                }
                tall = y + scroll + ((Items.Count + n - 1) / n) * (h + gap) + m;
                if (tall > Height) using (var b = new SolidBrush(Ink.Edge)) using (var p = Ink.Round(new RectangleF(Width - 8 * u, 4 * u + scroll / tall * (Height - 8 * u), 4 * u, Height / tall * (Height - 8 * u)), 2 * u)) g.FillPath(b, p);
            }
        }
    }
}
