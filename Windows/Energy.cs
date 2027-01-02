using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Добове споживання, графік відключень, заряд батареї й паливо. Усе орієнтовно: за типовим часом роботи приладів.
    class Energy
    {
        public static readonly (string name, string mask)[] Plans = { ("Без відключень", new string('0', 24)), ("2 години зранку і 2 ввечері", "000000001100000000110000"), ("4 без світла, 8 зі світлом", "111100000000111100000000"), ("4 через 4", "111100001111000011110000"), ("6 без світла, 3 зі світлом", "111111000111111000111111"), ("Удень немає, 8–20", "000000001111111111110000"), ("Добу без світла", new string('1', 24)) };
        public static string Mask(NetSettings s) => s.Outage != null && s.Outage.Length == 24 ? s.Outage : Plans[0].mask;
        public static double Day(Dot d) => d.W / 1000 * (d.M.Day ?? (d.Light ? 5 : d.A.Day));
        public readonly double Kwh, Month, Cost, Load, Fuel, FuelHours, Rate; public readonly double[] Soc = new double[24]; public readonly bool[] Off = new bool[24]; public readonly int Dark, Empty; public readonly List<(string name, double kwh)> Top;
        public Energy(Net n)
        {
            var s = n.Set; var all = n.Dots.Where(d => d.W > 0).ToList(); Kwh = all.Sum(Day); Month = Kwh * 30; Cost = Month * s.Tariff; Top = all.GroupBy(d => d.Title).Select(g => (g.Key, g.Sum(Day))).OrderByDescending(g => g.Item2).Take(4).ToList(); var mask = Mask(s); for (int i = 0; i < 24; i++) Off[i] = mask[i] == '1'; Dark = Off.Count(x => x);
            var r = n.Backed; if (r == null) return; Load = r.Load * 0.4 / 1000; bool store = r.Inv || r.Station; double cap = store ? r.Kwh * r.Deep : 0, soc = cap, fill = r.Inv ? r.ChargeW * 0.9 / 1000 : r.Station ? Math.Min(1.5, r.Kwh / 1.5) : 0; Rate = r.Engine ? 0.1 * r.GenW / 1000 + 0.58 * Load : 0;
            // Друга доба показує звичний стан: чи встигає батарея зарядитися між відключеннями.
            for (int h = 0; h < 48; h++) { int i = h % 24; if (h == 24) Empty = 0; if (Off[i]) { double need = Load / 0.85; if (store && soc >= need) soc -= need; else { soc = 0; if (h >= 24) { if (r.Engine) FuelHours++; else Empty++; } if (r.Engine && r.Inv) soc = Math.Min(cap, soc + fill); } } else soc = Math.Min(cap, soc + fill); if (h >= 24) Soc[i] = cap > 0 ? soc / cap : 0; } Fuel = FuelHours * Rate;
        }
        public IEnumerable<(string what, string value, bool bad)> Rows(Net n)
        {
            yield return ("За добу", Ink.One(Kwh) + " кВт·год", false); yield return ("За місяць", $"{Month:0} кВт·год", false); if (n.Set.Tariff > 0) yield return ("Рахунок за місяць", $"{Cost:0} грн", false); var r = n.Backed; if (r == null) { if (Dark > 0) yield return ("Без світла за добу", Dark + " год", true); yield break; }
            yield return ("Резерв споживає в середньому", Net.Kw(Load * 1000), false); if (Dark == 0) yield break; if (r.Inv || r.Station) yield return ("Найменший заряд", $"{Soc.Min() * 100:0}%", Soc.Min() < 0.1); if (r.Engine) { yield return ("Генератор працює", FuelHours + " год на добу", false); yield return ("Пальне", $"{Ink.One(Fuel)} л на добу", false); } else yield return ("Зовсім без живлення", Empty + " год на добу", Empty > 0);
        }
    }

    /// Доба по годинах: темні клітинки – світла немає, стовпчики – заряд батареї. Клацай або веди мишею.
    class DayView : Control
    {
        readonly Energy e; readonly Action<string> set; readonly char[] mask; char paint; bool on; int hot = -1; readonly bool store;
        public DayView(Energy e, string m, bool store, Action<string> set) { this.e = e; this.set = set; this.store = store; mask = m.ToCharArray(); DoubleBuffered = true; ResizeRedraw = true; BackColor = Ink.Field; Cursor = Cursors.Hand; }
        float Cell => (Width - 2f) / 24; int At(int x) => Math.Max(0, Math.Min(23, (int)((x - 1) / Cell)));
        protected override void OnMouseDown(MouseEventArgs a) { base.OnMouseDown(a); int i = At(a.X); paint = mask[i] == '1' ? '0' : '1'; on = true; mask[i] = paint; Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs a) { base.OnMouseMove(a); int i = At(a.X); if (on) mask[i] = paint; if (i != hot) { hot = i; Ink.Tip(this, $"{i}:00–{i + 1}:00, {(mask[i] == '1' ? "світла немає" : "світло є")}{(store ? $", заряд {e.Soc[i] * 100:0}%" : "")}"); } Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs a) { base.OnMouseUp(a); if (!on) return; on = false; set(new string(mask)); }
        protected override void OnMouseLeave(EventArgs a) { base.OnMouseLeave(a); hot = -1; Invalidate(); }
        protected override void OnPaint(PaintEventArgs p)
        {
            var g = p.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float foot = Font.Height + 4, h = Height - foot, c = Cell; using (var dark = new SolidBrush(Ink.Dark ? Color.FromArgb(16, 24, 27) : Color.FromArgb(70, 88, 94))) using (var lit = new SolidBrush(Ink.Dark ? Color.FromArgb(92, 80, 42) : Color.FromArgb(253, 236, 180))) using (var bar = new SolidBrush(Color.FromArgb(215, 46, 150, 96))) using (var low = new SolidBrush(Color.FromArgb(225, 214, 84, 40))) using (var soft = new SolidBrush(Ink.Soft))
            {
                for (int i = 0; i < 24; i++) { var r = new RectangleF(1 + i * c + 0.7f, 1, c - 1.4f, h - 2); using (var q = Ink.Round(r, 3)) g.FillPath(mask[i] == '1' ? dark : lit, q); if (store) { float t = (float)(e.Soc[i] * (h - 8)); if (t > 1) g.FillRectangle(e.Soc[i] < 0.15 ? low : bar, r.X + c * 0.18f, h - 3 - t, r.Width - c * 0.36f, t); } if (i == hot) using (var pen = new Pen(Ink.Tape, 2)) g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height); }
                foreach (int i in new[] { 0, 6, 12, 18 }) g.DrawString(i + ":00", Font, soft, 1 + i * c - 2, h);
            }
        }
    }
}
