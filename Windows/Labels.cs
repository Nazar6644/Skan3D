using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Skan3D
{
    /// Наліпки на модулі та маркери проводів у справжньому розмірі, умовні позначення для плану.
    partial class RoomPage
    {
        /// Точок на міліметр: аркуш A4 впоперек, 2339 на 297 мм.
        const float Mm0 = 2339f / 297f;
        List<Bitmap> LabelSheets()
        {
            var o = new List<Bitmap>(); var nodes = net.Nodes.OrderBy(Order).Where(n => n.Board.Spec.Mods.Count > 0).ToList(); var was = net.Cur;
            foreach (var n in nodes)
            {
                net.Cur = n; var b = n.Board.Spec; string many = net.Nodes.Count > 1 ? n.Name + ". " : ""; var rails = Enumerable.Range(0, b.Rails).Where(r => b.Mods.Any(m => m.Rail == r)).ToList();
                for (int from = 0; from < rails.Count; from += 6)
                {
                    var part = rails.Skip(from).Take(6).ToList(); o.Add(Sheet(many + "Наліпки на модулі, 1:1", "Друкуй у масштабі 100%, без «припасувати до сторінки». Лінійка згори має бути рівно 50 мм.", (g, box) =>
                    {
                        Scale0(g, box); float y = box.Y + 11 * Mm0; using (var big = new Font("Segoe UI Semibold", 3.4f * Mm0, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 2.1f * Mm0, GraphicsUnit.Pixel)) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord }) using (var cut = new Pen(Color.FromArgb(150, 160, 158), 1.5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash }) foreach (int r in part)
                        {
                            g.DrawString($"Рейка {r + 1}", f, Brushes.DimGray, box.X, y - 4 * Mm0); foreach (var m in b.Mods.Where(m => m.Rail == r))
                            {
                                float cell = 17.5f * Mm0; var q = new RectangleF(box.X + m.Pos * cell, y, m.K.W * cell, 16 * Mm0); if (q.Right > box.Right + 1) q.Width = Math.Max(10, box.Right - q.X); var l = n.Lines.FirstOrDefault(x => x.Key == m.Line); if (l != null) using (var c = new SolidBrush(Ink.Of(l))) g.FillRectangle(c, q.X, q.Y, q.Width, 1.6f * Mm0); g.DrawRectangle(cut, q.X, q.Y, q.Width, q.Height);
                                string head = l != null ? l.No.ToString() : m.K.W > 1 ? m.K.Short : "", tail = l != null ? l.Name : !string.IsNullOrEmpty(m.Note) ? m.Note : m.K.W > 1 ? m.A > 0 ? m.A + " " + m.K.Unit : "" : m.K.Short; using (var h = new Font("Segoe UI Semibold", Math.Min(3.4f, 0.95f * m.K.W * 17.5f / Math.Max(1, head.Length * 0.62f)) * Mm0, GraphicsUnit.Pixel)) g.DrawString(head, h, Brushes.Black, new RectangleF(q.X, q.Y + 1.8f * Mm0, q.Width, 4.4f * Mm0), mid); g.DrawString(tail, f, Brushes.Black, new RectangleF(q.X + 0.3f * Mm0, q.Y + 6.1f * Mm0, q.Width - 0.6f * Mm0, 9.6f * Mm0), mid);
                            }
                            y += 24 * Mm0;
                        }
                    }));
                }
            }
            // Маркери: по два на кожен кінець кабелю, на провід у щиті – адреса клеми на другому кінці.
            net.Cur = was; var tags = new List<string>(); foreach (var n in nodes) { foreach (var l in n.Lines) foreach (var c in new[] { "L", "N", "PE" }) { tags.Add(l.No + ":" + c); tags.Add(l.No + ":" + c); } foreach (var w in n.Board.Spec.Wires.Where(w => !w.Comb && !new[] { w.A, w.B }.Any(x => x.StartsWith("c:") || x.StartsWith("d:")))) { tags.Add(n.Board.Code(w.B)); tags.Add(n.Board.Code(w.A)); } }
            const int Cols = 11, Rows = 24; for (int at = 0; at < tags.Count; at += Cols * Rows)
            {
                var page = tags.Skip(at).Take(Cols * Rows).ToList(); o.Add(Sheet("Маркери проводів, 1:1", "Смужка 24 × 6 мм: обгорни провід біля клеми. «3:L» – фаза лінії 3; «N:2» – другий отвір нульової шини.", (g, box) =>
                {
                    Scale0(g, box); using (var f = new Font("Segoe UI Semibold", 2.5f * Mm0, GraphicsUnit.Pixel)) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) using (var cut = new Pen(Color.FromArgb(170, 178, 176), 1.2f)) for (int i = 0; i < page.Count; i++)
                    {
                        var q = new RectangleF(box.X + i % Cols * 24.5f * Mm0, box.Y + 9 * Mm0 + i / Cols * 6.6f * Mm0, 24 * Mm0, 6 * Mm0); g.DrawRectangle(cut, q.X, q.Y, q.Width, q.Height); var z = g.MeasureString(page[i], f); var st = g.Save(); if (z.Width > q.Width) { g.TranslateTransform(q.X + q.Width / 2, q.Y + q.Height / 2); g.ScaleTransform(q.Width / z.Width, 1); g.DrawString(page[i], f, Brushes.Black, 0, 0, mid); } else g.DrawString(page[i], f, Brushes.Black, q, mid); g.Restore(st);
                    }
                }));
            }
            return o;
        }
        static void Scale0(Graphics g, RectangleF box) { float y = box.Y + 4 * Mm0; using (var p = new Pen(Color.Black, 2)) using (var f = new Font("Segoe UI", 2.4f * Mm0, GraphicsUnit.Pixel)) { g.DrawLine(p, box.X + 60 * Mm0, y, box.X + 110 * Mm0, y); for (int i = 0; i <= 5; i++) g.DrawLine(p, box.X + (60 + 10 * i) * Mm0, y - (i % 5 == 0 ? 1.6f : 1) * Mm0, box.X + (60 + 10 * i) * Mm0, y); g.DrawString("50 мм", f, Brushes.Black, box.X + 111.5f * Mm0, y - 2.6f * Mm0); } }

        /// Умовні позначення: лише те, що є на планах.
        List<Bitmap> LegendSheet()
        {
            var seen = net.Dots.GroupBy(d => d.Socket ? "a" + d.M.Load : d.Light ? "l" : d.M.Kind == "Вимикач" ? "s" + d.M.Switch : d.M.Kind).Select(g => (m: g.First().M, name: g.First().Socket ? g.First().M.Load == "gen" ? "Розетка" : "Розетка: " + g.First().A.Name.ToLower() : g.First().Light ? "Світильник або вивід світла" : g.First().M.Kind == "Вимикач" ? "Вимикач: " + Mounts.Switch(g.First().M.Switch).ToLower() : g.First().M.Kind, n: g.Count(), line: net.Lines.FirstOrDefault(l => l.Dots.Contains(g.First())))).OrderBy(q => q.name).ToList();
            return new List<Bitmap> { Sheet("Умовні позначення", "Колір і номер на плані – група. Кружок – силова точка, квадрат – слабкострумова або коробка.", (g, box) =>
            {
                using (var f = new Font("Segoe UI", 25, GraphicsUnit.Pixel)) using (var h = new Font("Segoe UI Semibold", 27, GraphicsUnit.Pixel))
                {
                    int rows = 20; for (int i = 0; i < seen.Count && i < rows * 2; i++) { float x = box.X + 20 + i / rows * 800, y = box.Y + 40 + i % rows * 66; var q = seen[i]; var k = Kind.Of(q.m.Kind); Ink.Badge(g, q.m, x + 24, y + 18, 22, false, q.line != null ? Ink.Of(q.line) : k.Low ? Ink.Low : q.m.Kind == "Щит" ? Ink.Text : Ink.Petrol); g.DrawString(q.name, f, Brushes.Black, x + 64, y + 2); g.DrawString(q.n + " шт.", f, Brushes.DimGray, x + 620, y + 2); }
                    float lx = box.X + 1640; g.DrawString("Групи", h, Brushes.Black, lx, box.Y + 20); int j = 0; foreach (var l in net.Lines.Take(22)) { float y = box.Y + 74 + j++ * 54; using (var p = new Pen(Ink.Of(l), 7)) { if (Ink.Dash(l) is float[] d) p.DashPattern = d.Select(v => Math.Max(0.5f, v / 3)).ToArray(); g.DrawLine(p, lx, y + 16, lx + 90, y + 16); } string t = l.No + ". " + l.Name; while (t.Length > 4 && g.MeasureString(t, f).Width > box.Right - lx - 104) t = t.Substring(0, t.Length - 2).TrimEnd('…') + "…"; g.DrawString(t, f, Brushes.Black, lx + 104, y); }
                }
            }) };
        }
    }
}
