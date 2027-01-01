using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Малювання таблиць: однаково на екрані й на друк.
    static class Table
    {
        public class Col { public string Head; public bool Right; public int Drop; public Col(string h, bool r = false, int drop = 0) { Head = h; Right = r; Drop = drop; } }
        public class Row { public string[] Cells; public Line Line; }

        /// Повертає низ намальованого й прямокутники рядків.
        public static float Draw(Graphics g, RectangleF box, Font f, Font bold, Col[] cols, IList<Row> rows, int skip, Line sel, List<(RectangleF, Line)> hits)
        {
            float pad = f.Height * 0.5f, h = f.Height * 1.75f, badge = f.Height * 1.5f; bool lines = rows.Any(r => r.Line != null); var w = new float[cols.Length];
            for (int c = 0; c < cols.Length; c++) w[c] = Math.Max(g.MeasureString(cols[c].Head, bold).Width, rows.Count == 0 ? 0 : rows.Max(r => g.MeasureString(r.Cells[c], f).Width)) + 2 * pad + (c == 0 && lines ? badge : 0);
            // У вузькому вікні зайві стовпці ховаються: усе про лінію є праворуч після клацання.
            var drop = cols.Select((c, i) => new { c.Drop, i }).Where(c => c.Drop > 0).OrderBy(c => c.Drop).FirstOrDefault();
            if (w.Sum() > box.Width && drop != null) return Draw(g, box, f, bold, cols.Where((c, i) => i != drop.i).ToArray(), rows.Select(r => new Row { Line = r.Line, Cells = r.Cells.Where((c, i) => i != drop.i).ToArray() }).ToList(), skip, sel, hits);
            float extra = box.Width - w.Sum(); if (extra > 0) for (int c = 0; c < w.Length; c++) w[c] += extra * (c == 0 ? 0.4f : 0.6f / (w.Length - 1)); else w[0] = Math.Max(badge * 3, w[0] + extra);
            int n = Math.Min(rows.Count - skip, Math.Max(0, (int)((box.Height - h) / h))); var all = new RectangleF(box.X, box.Y, box.Width, h * (n + 1));
            using (var field = new SolidBrush(Ink.Field)) using (var head = new SolidBrush(Ink.Panel)) using (var text = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var rule = new Pen(Ink.Line)) using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillRectangle(field, all); g.FillRectangle(head, all.X, all.Y, all.Width, h);
                for (int r = -1; r < n; r++)
                {
                    var row = r < 0 ? null : rows[skip + r]; float x = box.X, y = box.Y + h * (r + 1);
                    if (row?.Line != null && row.Line == sel) using (var b = new SolidBrush(Color.FromArgb(70, Ink.Tape))) g.FillRectangle(b, box.X, y, box.Width, h);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        float lead = c == 0 && lines ? badge : 0; if (row?.Line != null && c == 0) Badge(g, row.Line, x + pad, y + (h - f.Height * 1.2f) / 2, f.Height * 1.2f);
                        sf.Alignment = cols[c].Right ? StringAlignment.Far : StringAlignment.Near;
                        g.DrawString(r < 0 ? cols[c].Head : row.Cells[c], r < 0 ? bold : f, r < 0 ? soft : text, new RectangleF(x + pad + lead, y, w[c] - 2 * pad - lead + 2, h), sf); x += w[c];
                    }
                    g.DrawLine(rule, box.X, y + h, box.Right, y + h); if (row != null) hits?.Add((new RectangleF(box.X, y, box.Width, h), row.Line));
                }
                g.DrawRectangle(rule, all.X, all.Y, all.Width, all.Height);
            }
            return all.Bottom;
        }
        public static void Badge(Graphics g, Line l, float x, float y, float s)
        {
            using (var b = new SolidBrush(Ink.Of(l))) using (var p = RailButton.Round(new RectangleF(x, y, s, s), s * 0.2f)) g.FillPath(b, p);
            using (var f = new Font("Segoe UI Semibold", s * 0.6f, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Ink.Dark ? Color.FromArgb(19, 32, 34) : Color.White)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(l.No.ToString(), f, b, new RectangleF(x - s, y, 3 * s, s), sf);
        }

        public static readonly Col[] LineCols = { new Col("Група"), new Col("Потужність", true, 4), new Col("Струм", true), new Col("Автомат", true), new Col("Кабель"), new Col("Довжина", true, 3), new Col("Втрата", true, 2), new Col("З'єднання", false, 1) };
        public static List<Row> Lines(Net n) => n.Lines.Select(l => new Row { Line = l, Cells = new[] { l.Name + (n.Set.Phases == 3 ? $"  L{l.Phase + 1}" : ""), Net.Kw(l.P), Net.Am(l.I), l.Curve, l.Cable, Ink.One(l.Length) + " м", Ink.One(l.Drop) + "%", Net.Topos[l.Topo] } }).ToList();
        public static readonly Col[] BillCols = { new Col("Назва"), new Col("Кількість", true), new Col("Од.") };
        public static List<Row> Bill(Net n) => n.Bill().Select(b => new Row { Cells = new[] { b.name, b.count, b.unit } }).ToList();
    }

    /// Навантаження, щит і документи: спільне полотно без власних елементів.
    class NetView : Control
    {
        public Net Net; public string Page = "load"; public Line Sel; public event Action Changed; int skip; readonly List<(RectangleF box, Line line)> hits = new List<(RectangleF, Line)>();
        public NetView() { DoubleBuffered = true; ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); }
        public void Top0() { skip = 0; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { int n = Page == "load" ? Net?.Lines.Count ?? 0 : Page == "docs" ? Net?.Bill().Count ?? 0 : 0; int fit = Math.Max(1, (int)((Height - 40) / (Font.Height * 1.75f)) - (Page == "load" ? 4 : 1)); skip = Math.Max(0, Math.Min(Math.Max(0, n - fit), skip - Math.Sign(e.Delta) * 2)); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var h = hits.LastOrDefault(x => x.box.Contains(e.Location)); Sel = h.line == Sel ? null : h.line; Invalidate(); Changed?.Invoke(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Paper); hits.Clear(); float u = DeviceDpi / 96f, m = 16 * u; var box = new RectangleF(m, m, Width - 2 * m, Height - 2 * m);
            using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var soft = new SolidBrush(Ink.Soft))
            {
                if (Net == null || Net.Lines.Count == 0) { using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("Постав на плані розетки, світло й щит –\nтут з'являться групи, кабелі та автомати.", Font, soft, box, s); return; }
                if (Page == "load") { float y = Kpi(g, box, Net, Font.Size, hits: true); Table.Draw(g, new RectangleF(box.X, y, box.Width, box.Bottom - y), Font, bold, Table.LineCols, Table.Lines(Net), Math.Min(skip, Net.Lines.Count - 1), Sel, hits); }
                else if (Page == "board") Board(g, box, Net, Sel, hits);
                else Table.Draw(g, new RectangleF(box.X, box.Y, Math.Min(box.Width, 760 * u * Ink.Scale), box.Height), Font, bold, Table.BillCols, Table.Bill(Net), Math.Min(skip, Net.Bill().Count - 1), null, null);
            }
        }
        public static float Kpi(Graphics g, RectangleF box, Net n, float size, bool hits)
        {
            using (var big = new Font("Segoe UI Semibold", size * 1.9f)) using (var f = new Font("Segoe UI", size)) using (var t = new SolidBrush(Ink.Text)) using (var s = new SolidBrush(Ink.Soft))
            {
                float x = box.X; void One(string a, string b) { if (x + Math.Max(g.MeasureString(a, big).Width, g.MeasureString(b, f).Width) > box.Right) return; g.DrawString(a, big, t, x - 4, box.Y); g.DrawString(b, f, s, x, box.Y + big.Height); x += Math.Max(g.MeasureString(a, big).Width, g.MeasureString(b, f).Width) + size * 3; }
                One(Net.Kw(n.Demand), "розрахункова з " + Net.Kw(n.Installed)); One("C" + n.Main, "ввідний автомат, " + Net.Am(n.Current));
                if (n.Set.Phases == 3) One(string.Join(" / ", n.Phases.Select(p => Ink.One(p / 1000))), "кВт на L1, L2, L3"); else One(Math.Ceiling(n.Lines.Sum(l => l.Length)) + " м", "силового кабелю");
                return box.Y + big.Height + f.Height * 1.8f;
            }
        }
        /// Щит рядами по 12 модулів, як на DIN-рейці.
        public static void Board(Graphics g, RectangleF box, Net n, Line sel, List<(RectangleF, Line)> hits)
        {
            var rows = new List<List<Module>> { new List<Module>() }; int used = 0; foreach (var m in n.Board) { if (used + m.Width > 12) { rows.Add(new List<Module>()); used = 0; } rows.Last().Add(m); used += m.Width; }
            float w = Math.Min(box.Width / 12.3f, box.Height / rows.Count / 2.55f), h = w * 2.3f, left = box.X + (box.Width - w * 12) / 2, step = w * 2.55f, top = box.Y + Math.Max(0, (box.Height - step * rows.Count) / 2); int no = 0;
            using (var rail = new SolidBrush(Ink.Line)) using (var field = new SolidBrush(Ink.Field)) using (var text = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var a = new Font("Segoe UI Semibold", w * 0.24f, GraphicsUnit.Pixel)) using (var b = new Font("Segoe UI", w * 0.185f, GraphicsUnit.Pixel)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                for (int r = 0; r < rows.Count; r++)
                {
                    float x = left, y = top + r * step; g.FillRectangle(rail, left - w * 0.15f, y + h * 0.44f, w * 12.3f, h * 0.12f);
                    foreach (var m in rows[r])
                    {
                        no++; var q = new RectangleF(x + w * 0.03f, y, m.Width * w - w * 0.06f, h); var col = m.Line != null ? Ink.Of(m.Line) : m.What == "Ввід" ? Ink.Text : m.What == "ПЗВ" ? Ink.Petrol : Ink.Soft;
                        using (var br = new SolidBrush(col)) using (var p = new Pen(m.Line != null && m.Line == sel ? Ink.Tape : col, m.Line != null && m.Line == sel ? w * 0.08f : w * 0.035f)) { g.FillRectangle(field, q); g.FillRectangle(br, q.X, q.Y, q.Width, h * 0.07f); g.FillRectangle(br, q.X + q.Width / 2 - w * 0.1f, y + h * 0.4f, w * 0.2f, h * 0.17f); g.DrawRectangle(p, q.X, q.Y, q.Width, q.Height); }
                        g.DrawString(m.Rating.Replace("Диф ", "").Replace(" 30 мА", m.Width > 1 ? "\n30 мА" : ""), a, text, new RectangleF(q.X - 2, y + h * 0.08f, q.Width + 4, h * 0.31f), c);
                        g.DrawString((m.Line != null ? m.Line.No + ". " : "") + m.What + (n.Set.Phases == 3 && m.Phase >= 0 ? $"\nL{m.Phase + 1}" : ""), b, m.Line != null ? text : soft, new RectangleF(q.X + 1, y + h * 0.58f, q.Width - 2, h * 0.41f), c);
                        if (m.Line != null) hits?.Add((q, m.Line)); x += m.Width * w;
                    }
                }
        }
    }
}
