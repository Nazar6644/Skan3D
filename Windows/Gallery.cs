using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Картка проєкту чи кімнати. Section – заголовок, під яким вона стоїть (поверх).
    class Tile { public string Key, Title = "", Info = "", Note = "", Section = ""; public List<Room> Rooms = new List<Room>(); }

    /// Картки з мініатюрами планів. Картку можна перетягнути на іншу.
    class Gallery : Control
    {
        public List<Tile> Items = new List<Tile>(); public string Current, Empty = ""; public event Action<string> Open; public event Action<string, Point> Menu; public event Action<string> Remove; public event Action<string, string> Dropped; public bool Movable;
        readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>(); readonly List<(RectangleF r, string key)> hits = new List<(RectangleF, string)>(); string hot, held; bool dragging; Point from, at; float scroll, tall;
        public Gallery() { DoubleBuffered = true; Gpu.Take(this); ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public void Forget(string folder = null) { foreach (var k in thumbs.Keys.Where(k => folder == null || k == folder).ToArray()) { thumbs[k].Dispose(); thumbs.Remove(k); } Invalidate(); }
        public void Top0() { scroll = 0; hot = null; Invalidate(); }
        protected override void Dispose(bool d) { if (d) Forget(); base.Dispose(d); }
        string At(Point p) => hits.FirstOrDefault(h => h.r.Contains(p)).key;
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); at = e.Location; if (held != null && Movable && !dragging && Math.Abs(e.X - from.X) + Math.Abs(e.Y - from.Y) > 8) dragging = true;
            var h = At(e.Location); if (h != hot || dragging) { hot = h; Cursor = dragging ? Cursors.SizeAll : h == null ? Cursors.Default : Cursors.Hand; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (dragging) return; hot = null; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); dragging = false; held = e.Button == MouseButtons.Left ? At(e.Location) : null; from = e.Location; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e); var h = At(e.Location); var was = held; bool moved = dragging; held = null; dragging = false; Invalidate();
            if (e.Button == MouseButtons.Right) { if (h != null) Menu?.Invoke(h, e.Location); return; } if (e.Button != MouseButtons.Left) return;
            if (moved) { if (h != null && was != null && h != was) Dropped?.Invoke(was, h); } else if (h != null && h == was) Open?.Invoke(h);
        }
        protected override void OnMouseWheel(MouseEventArgs e) { scroll = Math.Max(0, Math.Min(Math.Max(0, tall - Height), scroll - e.Delta * 0.6f)); Invalidate(); }
        protected override bool IsInputKey(Keys k) => k == Keys.Left || k == Keys.Right || k == Keys.Enter || k == Keys.Delete || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); if (Items.Count == 0) return; int i = Items.FindIndex(x => x.Key == (hot ?? Current)), d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0;
            if (d != 0) { hot = Items[(i + d + Items.Count) % Items.Count].Key; Invalidate(); } else if (e.KeyCode == Keys.Delete && hot != null && i >= 0) Remove?.Invoke(Items[i].Key); else if (e.KeyCode == Keys.Enter && i >= 0) Open?.Invoke(Items[i].Key);
        }

        Bitmap Thumb(Room r, int w, int h)
        {
            if (thumbs.TryGetValue(r.Folder, out var b) && b.Width == w && b.Height == h) return b; b?.Dispose();
            b = new Bitmap(Math.Max(1, w), Math.Max(1, h)); using (var g = Graphics.FromImage(b)) { g.Clear(Ink.Paper); g.SmoothingMode = SmoothingMode.AntiAlias; using (var v = new PlanView { Room = r, Size = b.Size, ShowDims = false, ShowCables = false, ShowLow = false, Small = true }) v.Draw(g); }
            return thumbs[r.Folder] = b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.Clear(Ink.Paper); hits.Clear(); float u = DeviceDpi / 96f, s = u * Ink.Scale, m = 22 * u, gap = 18 * u;
            using (var big = new Font("Segoe UI Semibold", 12.5f * Ink.Scale)) using (var name = new Font("Segoe UI Semibold", 11.5f * Ink.Scale)) using (var f = new Font("Segoe UI", 9.5f * Ink.Scale)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                float y = 10 * u - scroll; if (Items.Count == 0) { g.DrawString(Empty, f, soft, new RectangleF(m, y + 8 * u, Math.Max(1, Width - 2 * m), Height)); tall = 0; return; }
                int n = Math.Max(1, (int)((Width - 2 * m + gap) / (265 * s + gap))); float w = Math.Min(380 * s, (Width - 2 * m - gap * (n - 1)) / n), pic = w * 0.6f, h = pic + (Items.Any(x => x.Note != "") ? 82 : 62) * s;
                foreach (var part in Items.GroupBy(x => x.Section))
                {
                    if (part.Key != "") { g.DrawString(part.Key, big, t, m - 3 * u, y); y += big.Height + 8 * u; } int i = 0;
                    foreach (var x in part)
                    {
                        var r = new RectangleF(m + i % n * (w + gap), y + i / n * (h + gap), w, h); i++; if (hot == x.Key && !dragging) r.Offset(0, -2 * u); hits.Add((r, x.Key)); if (r.Bottom < 0 || r.Y > Height) continue; bool into = dragging && hot == x.Key && held != x.Key;
                        Ink.Card(g, r, 13 * u, Ink.Field, u); var st = g.Save();
                        using (var p = Ink.Round(r, 13 * u))
                        {
                            g.SetClip(p); var q = x.Rooms.Where(a => a.Walls.Count > 0).Take(4).ToList();
                            if (q.Count == 0) { using (var b = new SolidBrush(Ink.Panel)) g.FillRectangle(b, r.X, r.Y, w, pic); using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("Кімнат ще немає", f, soft, new RectangleF(r.X, r.Y, w, pic), c); }
                            else { int cols = q.Count > 1 ? 2 : 1, rows = q.Count > 2 ? 2 : 1, tw = (int)(w / cols), th = (int)(pic / rows); for (int k = 0; k < q.Count; k++) g.DrawImage(Thumb(q[k], tw, th), (int)r.X + k % cols * tw, (int)r.Y + k / cols * th); using (var pen = new Pen(Ink.Line, u)) { if (cols > 1) g.DrawLine(pen, r.X + tw, r.Y, r.X + tw, r.Y + pic); if (rows > 1) g.DrawLine(pen, r.X, r.Y + th, r.Right, r.Y + th); g.DrawLine(pen, r.X, r.Y + pic, r.Right, r.Y + pic); } }
                            g.Restore(st); if (into || x.Key == Current || hot == x.Key) using (var pen = new Pen(into ? Ink.Tape : x.Key == Current ? Ink.Petrol : Ink.Line, (into ? 3 : 2) * u)) g.DrawPath(pen, p);
                        }
                        float left = r.X + 14 * u, ty = r.Y + pic + 9 * s, wide = w - 28 * u; g.DrawString(x.Title, name, t, new RectangleF(left - 3 * u, ty, wide, name.Height), cut); g.DrawString(x.Info, f, soft, new RectangleF(left - 2 * u, ty + name.Height + 2 * s, wide, f.Height + 2), cut); if (x.Note != "") g.DrawString(x.Note, f, soft, new RectangleF(left - 2 * u, ty + name.Height + f.Height + 5 * s, wide, f.Height + 2), cut);
                    }
                    y += (i + n - 1) / n * (h + gap) + 4 * u;
                }
                tall = y + scroll + m;
                if (tall > Height) using (var b = new SolidBrush(Ink.Edge)) using (var p = Ink.Round(new RectangleF(Width - 8 * u, 4 * u + scroll / tall * (Height - 8 * u), 4 * u, Height / tall * (Height - 8 * u)), 2 * u)) g.FillPath(b, p);
                if (dragging) { var x = Items.FirstOrDefault(a => a.Key == held); if (x != null) { var z = g.MeasureString(x.Title, name); var r = new RectangleF(at.X + 12 * u, at.Y + 8 * u, Math.Min(260 * u, z.Width) + 20 * u, z.Height + 12 * u); Ink.Card(g, r, 8 * u, Ink.Petrol, u); using (var b = new SolidBrush(Ink.OnPetrol)) g.DrawString(x.Title, name, b, new RectangleF(r.X + 10 * u, r.Y + 6 * u, r.Width - 16 * u, name.Height), cut); } }
            }
        }
    }
}
