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
            using (var b = new SolidBrush(Ink.Of(l))) using (var p = Ink.Round(new RectangleF(x, y, s, s), s * 0.2f)) g.FillPath(b, p);
            using (var f = new Font("Segoe UI Semibold", s * 0.6f, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Ink.Dark ? Color.FromArgb(19, 32, 34) : Color.White)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(l.No.ToString(), f, b, new RectangleF(x - s, y, 3 * s, s), sf);
        }

        public static readonly Col[] LineCols = { new Col("Група"), new Col("Потужність", true, 4), new Col("Струм", true), new Col("Автомат", true), new Col("Кабель"), new Col("Довжина", true, 3), new Col("Втрата", true, 2), new Col("З'єднання", false, 1) };
        public static List<Row> Lines(Net n) => n.Lines.Select(l => new Row { Line = l, Cells = new[] { l.Name + (n.Set.Phases == 3 ? $"  L{l.Ph + 1}" : ""), Net.Kw(l.P), Net.Am(l.I), l.Curve, l.Cable, Ink.One(l.Length) + " м", Ink.One(l.Fall) + "%", Net.Topos[l.Topo] } }).ToList();
        public static readonly Col[] JointCols = { new Col("№"), new Col("Звідки"), new Col("Куди"), new Col("Жила"), new Col("Переріз", true), new Col("Чим") };
        /// Усі проводи щита списком: збирати можна рядок за рядком.
        public static List<Row> Joints(PanelNode n)
        {
            var b = n.Board.Spec; var o = new List<string[]>(); string Pole(string p) => p == "L" ? "фаза" : p == "N" ? "нуль" : "земля"; int Rank(string x) => x.StartsWith("in:") ? 0 : BoardNet.ModOf(x) != 0 ? 1 : x.StartsWith("b:") ? 2 : x.StartsWith("e:") && x != "e:loop:PE" ? 2 : 3;
            foreach (var w in b.Wires.Where(w => !w.Comb).OrderBy(w => w.Pole == "L" ? 0 : w.Pole == "N" ? 1 : 2).ThenBy(w => Math.Max(Rank(w.A), Rank(w.B))).ThenBy(w => w.Id)) { bool turn = Rank(w.B) < Rank(w.A); string x = turn ? w.B : w.A, y = turn ? w.A : w.B; bool cable = Rank(x) == 0 || Rank(y) == 3; o.Add(new[] { "", n.Board.Code(x), n.Board.Code(y), Pole(w.Pole), Net.Mm(w.S), cable ? "жила кабелю" : w.Flex ? "ПВ-3, наконечники" : "моножила" }); }
            foreach (var c in b.Combs()) { var u = b.Under(c[0]); string Top(Mod m) => n.Board.Code($"m{m.Id}:1"); o.Add(new[] { "", Top(u[0]), Top(u[u.Count - 1]), c[0].Bar > 0 ? "три фази" : c.Any(w => w.Pole == "N") ? "фаза й нуль" : "фаза", Net.Mm(c[0].S), $"гребінка, модулів: {u.Sum(m => m.K.W)}" }); }
            for (int i = 0; i < o.Count; i++) o[i][0] = (i + 1).ToString(); return o.Select(x => new Row { Cells = x }).ToList();
        }
        public static readonly Col[] BillCols = { new Col("Назва"), new Col("Кількість", true), new Col("Од.") };
        public static List<Row> Bill(Net n) => n.Bill().Select(b => new Row { Cells = new[] { b.name, b.count, b.unit } }).ToList();
    }

    /// Навантаження, щит і документи: спільне полотно без власних елементів.
    class NetView : Control
    {
        public Net Net; public string Page = "load"; public Line Sel; public event Action Changed; int skip; readonly List<(RectangleF box, Line line)> hits = new List<(RectangleF, Line)>();
        public NetView() { DoubleBuffered = true; Gpu.Take(this); ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); }
        public void Top0() { skip = 0; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { int n = Page == "load" ? Net?.Lines.Count ?? 0 : Page == "docs" ? Net?.Bill().Count ?? 0 : 0; int fit = Math.Max(1, Page == "load" ? (int)((Height - Font.Height * 8) / (Font.Height * 3.4f)) : (int)((Height - 40) / (Font.Height * 1.75f)) - 1); skip = Math.Max(0, Math.Min(Math.Max(0, n - fit), skip - Math.Sign(e.Delta) * 2)); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var h = hits.LastOrDefault(x => x.box.Contains(e.Location)); Sel = h.line == Sel ? null : h.line; Invalidate(); Changed?.Invoke(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Paper); hits.Clear(); float u = DeviceDpi / 96f, m = 16 * u; var box = new RectangleF(m, m, Width - 2 * m, Height - 2 * m);
            using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var soft = new SolidBrush(Ink.Soft))
            {
                if (Net == null || Net.Lines.Count == 0) { using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("Постав на плані розетки, світло й щит –\nтут з'являться групи, кабелі та автомати.", Font, soft, box, s); return; }
                if (Page == "load") { float y = Kpi(g, box, Net, Font.Size, hits: true); y = Total(g, box, y, u); Bars(g, new RectangleF(box.X, y, box.Width, box.Bottom - y)); }
                else Table.Draw(g, new RectangleF(box.X, box.Y, Math.Min(box.Width, 760 * u * Ink.Scale), box.Height), Font, bold, Table.BillCols, Table.Bill(Net), Math.Min(skip, Net.Bill().Count - 1), null, null);
            }
        }
        /// Скільки зайнято з дозволеного.
        float Total(Graphics g, RectangleF box, float y, float u)
        {
            float k = (float)(Net.Demand / 1000 / Math.Max(0.1, Net.Set.Limit)); Bar(g, new RectangleF(box.X, y, box.Width, 16 * u), k, Ink.Petrol); using (var b = new SolidBrush(Ink.Soft)) g.DrawString($"Зайнято {k * 100:0}% з дозволених {Net.Set.Limit:0.#} кВт", Font, b, box.X - 2, y + 20 * u); return y + 20 * u + Font.Height * 1.9f;
        }
        static void Bar(Graphics g, RectangleF r, float k, Color c)
        {
            using (var b = new SolidBrush(Ink.Line)) using (var p = Ink.Round(r, r.Height / 2)) g.FillPath(b, p); if (k <= 0) return;
            using (var b = new SolidBrush(k > 1 ? Ink.Alert : k > 0.9 ? Ink.Tape : c)) using (var p = Ink.Round(new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * Math.Min(1, k)), r.Height), r.Height / 2)) g.FillPath(b, p);
        }
        /// Лінії картками: смужка показує, яку частину автомата вже зайнято.
        void Bars(Graphics g, RectangleF box)
        {
            float u = DeviceDpi / 96f, h = Font.Height * 3f, step = Font.Height * 3.4f, y = box.Y; int n = Net.Lines.Count;
            using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }) using (var end = new StringFormat { Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
            {
                float right = Math.Max(g.MeasureString("3×2,5 мм², 100,0 м", Font).Width, 100 * u) + 8 * u, name = Math.Max(150 * u, box.Width * 0.3f);
                for (int i = Math.Min(skip, n - 1); i < n && y + h <= box.Bottom + 2; i++, y += step)
                {
                    var l = Net.Lines[i]; var r = new RectangleF(box.X + 2 * u, y, box.Width - 4 * u, h); Ink.Card(g, r, 10 * u, Ink.Field, u); if (l == Sel) using (var p = Ink.Round(r, 10 * u)) using (var pen = new Pen(Ink.Tape, 2.5f * u)) g.DrawPath(pen, p);
                    float s = Font.Height * 1.5f, x = r.X + 12 * u; Table.Badge(g, l, x, r.Y + (h - s) / 2, s); x += s + 11 * u; float top = r.Y + (h - 2 * Font.Height) / 2;
                    g.DrawString(l.Name + (Net.Set.Phases == 3 ? $", L{l.Ph + 1}" : ""), bold, t, new RectangleF(x, top, name, Font.Height + 2), cut); g.DrawString($"{Net.Kw(l.P)}, точок: {l.Dots.Count}", Font, soft, new RectangleF(x, top + Font.Height, name, Font.Height + 2), cut);
                    float bx = x + name + 10 * u, bw = r.Right - right - 14 * u - bx; if (bw > 50 * u) Bar(g, new RectangleF(bx, r.Y + h / 2 - 5.5f * u, bw, 11 * u), (float)(l.I / l.Breaker), Ink.Of(l));
                    g.DrawString($"{l.I.ToString("0.0").Replace('.', ',')} з {l.Breaker} А", bold, t, new RectangleF(r.Right - right - 10 * u, top, right, Font.Height + 2), end); string cable = $"{l.Cable}, {Ink.One(l.Length)} м"; float cw = Math.Max(right, g.MeasureString(cable, Font).Width + 4); g.DrawString(cable, Font, soft, new RectangleF(r.Right - cw - 10 * u, top + Font.Height, cw, Font.Height + 2), end); hits.Add((r, l));
                }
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
    }
}
