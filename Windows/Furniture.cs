using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace Skan3D
{
    /// Меблі зверху. Малюються в метрах: x уздовж спинки, y від стіни в кімнату.
    static class Furniture
    {
        static double Near(Room r, P2 p) => r.Walls.Where(w => w.Real).Select(w => { var u = (w.B - w.A).Unit; double t = Math.Max(0, Math.Min(w.Length, (p - w.A).Dot(u))); return (w.A + u * t - p).Length; }).DefaultIfEmpty(0).Min();

        /// Повертає false, коли предмет незнайомий і його треба підписати.
        public static bool Draw(Graphics g, Room r, Thing t, Func<P2, PointF> px, float unit)
        {
            var c = t.Corners; double Len(int i) => (c[(i + 1) % 4] - c[i % 4]).Length;
            // Спинка – той бік, що ближче до стіни: у ліжка короткий, у решти довгий.
            bool bed = t.Name == "Ліжко"; double a = Math.Min(Len(0), Len(1)), b = Math.Max(Len(0), Len(1));
            int back = Enumerable.Range(0, 4).Where(i => b - a < 0.1 * b || (bed ? Len(i) < (a + b) / 2 : Len(i) > (a + b) / 2)).OrderBy(i => Near(r, (c[i] + c[(i + 1) % 4]) * 0.5)).First();
            float w = (float)Len(back), d = (float)Len(back + 1); if (w < 0.02 || d < 0.02) return true;
            PointF p0 = px(c[back]), p1 = px(c[(back + 1) % 4]), p3 = px(c[(back + 3) % 4]);
            // Те, що висить на стіні над стільницею, – лише штриховий контур: під ним має бути видно нижні тумби.
            if (t.Low > 0.5 && t.Name == "Верхня шафа" || t.Low > 1.25 && t.Name != "Телевізор" && t.Name != "Котел") { using (var dash = new Pen(Ink.Edge, 1.2f * unit) { DashPattern = new[] { 5f, 3f } }) g.DrawPolygon(dash, c.Select(px).ToArray()); return true; }
            using (var sh = new SolidBrush(Ink.Shadow)) g.FillPolygon(sh, c.Select(px).Select(p => new PointF(p.X + 3 * unit, p.Y + 4 * unit)).ToArray());
            var st = g.Save(); bool known = true;
            using (var m = new Matrix(new RectangleF(0, 0, w, d), new[] { p0, p1, p3 })) g.MultiplyTransform(m);
            using (var e = new Pen(Ink.Edge, 0.016f)) using (var wood = new SolidBrush(Ink.ObjWood)) using (var white = new SolidBrush(Ink.Obj)) using (var soft = new SolidBrush(Ink.Obj2)) using (var card = new SolidBrush(Ink.Field))
            {
                void Box(Brush f, float x, float y, float ww, float h, float k = 0.05f) { k = Math.Min(k, Math.Min(ww, h) / 2.01f); using (var q = Ink.Round(new RectangleF(x, y, ww, h), k)) { g.FillPath(f, q); g.DrawPath(e, q); } }
                void Ring(float x, float y, float k, Brush f = null) { if (f != null) g.FillEllipse(f, x - k, y - k, 2 * k, 2 * k); g.DrawEllipse(e, x - k, y - k, 2 * k, 2 * k); }
                float s = Math.Min(w, d);
                switch (t.Name)
                {
                    case "Ліжко":
                        Box(white, 0, 0, w, d); int n = w > 1.2f ? 2 : 1; float pw = (w - 0.08f * (n + 1)) / n; for (int i = 0; i < n; i++) Box(card, 0.08f + i * (pw + 0.08f), 0.08f, pw, Math.Min(0.45f, d * 0.25f), 0.1f);
                        Box(soft, 0, d * 0.36f, w, d * 0.64f); g.DrawLine(e, 0, d * 0.45f, w, d * 0.45f); break;
                    case "Диван":
                        Box(soft, 0, 0, w, d, 0.1f); float ar = Math.Min(0.16f, w * 0.12f), bk = d * 0.26f; g.DrawLine(e, ar, bk, w - ar, bk); g.DrawLine(e, ar, bk, ar, d); g.DrawLine(e, w - ar, bk, w - ar, d); int seats = Math.Max(1, (int)Math.Round((w - 2 * ar) / 0.7f)); for (int i = 1; i < seats; i++) g.DrawLine(e, ar + (w - 2 * ar) * i / seats, bk, ar + (w - 2 * ar) * i / seats, d); break;
                    case "Стіл": Box(wood, 0, 0, w, d); if (s > 0.35f) using (var q = Ink.Round(new RectangleF(0.06f, 0.06f, w - 0.12f, d - 0.12f), 0.03f)) g.DrawPath(e, q); break;
                    case "Стілець": Box(soft, w * 0.06f, d * 0.1f, w * 0.88f, d * 0.88f, s * 0.25f); Box(wood, 0, 0, w, d * 0.2f, 0.05f); break;
                    case "Шафа": Box(wood, 0, 0, w, d, 0.02f); int doors = Math.Max(1, (int)Math.Round(w / 0.5f)); for (int i = 1; i < doors; i++) g.DrawLine(e, w * i / doors, 0, w * i / doors, d); g.DrawLine(e, 0, d * 0.86f, w, d * 0.86f); break;
                    case "Верхня шафа": Box(wood, 0, 0, w, d, 0.02f); g.DrawLine(e, 0, 0, w, d); g.DrawLine(e, 0, d, w, 0); break;
                    case "Тумба": Box(wood, 0, 0, w, d, 0.02f); Box(soft, 0, 0, w, d * 0.94f, 0.02f); for (int i = 1, k = (int)Math.Round(w / 0.6f); i < k; i++) g.DrawLine(e, w * i / k, d * 0.94f, w * i / k, d); break;
                    case "Барна стійка": Box(wood, 0, 0, w, d, 0.04f); using (var q = Ink.Round(new RectangleF(0.05f, 0.05f, w - 0.1f, d - 0.1f), 0.03f)) g.DrawPath(e, q); g.DrawLine(e, 0.05f, d / 2, w - 0.05f, d / 2); break;
                    case "Ванна": Box(white, 0, 0, w, d, 0.06f); Box(card, 0.07f, 0.07f, w - 0.14f, d - 0.14f, s * 0.4f); Ring(0.25f, d / 2, 0.03f); break;
                    case "Унітаз": Box(white, 0, 0, w, d * 0.28f, 0.04f); g.FillEllipse(white, w * 0.08f, d * 0.25f, w * 0.84f, d * 0.74f); g.DrawEllipse(e, w * 0.08f, d * 0.25f, w * 0.84f, d * 0.74f); g.DrawEllipse(e, w * 0.24f, d * 0.38f, w * 0.52f, d * 0.48f); break;
                    case "Мийка": Box(white, 0, 0, w, d); g.FillEllipse(card, w * 0.14f, d * 0.24f, w * 0.72f, d * 0.64f); g.DrawEllipse(e, w * 0.14f, d * 0.24f, w * 0.72f, d * 0.64f); g.DrawLine(e, w / 2, d * 0.08f, w / 2, d * 0.45f); break;
                    case "Холодильник": Box(white, 0, 0, w, d); g.DrawLine(e, 0, d * 0.88f, w, d * 0.88f); g.DrawLine(e, w * 0.12f, d * 0.94f, w * 0.35f, d * 0.94f); break;
                    case "Плита": Box(white, 0, 0, w, d, 0.03f); foreach (var x in new[] { 0.28f, 0.72f }) foreach (var y in new[] { 0.28f, 0.7f }) Ring(w * x, d * y, s * 0.15f); break;
                    case "Пральна машина": case "Пральна": Box(white, 0, 0, w, d); Ring(w / 2, d / 2, s * 0.3f); break;
                    case "Посудомийка": case "Духовка": Box(white, 0, 0, w, d); g.DrawLine(e, 0, d * 0.86f, w, d * 0.86f); Box(card, w * 0.15f, d * 0.2f, w * 0.7f, d * 0.5f, 0.03f); break;
                    case "Телевізор": using (var k = new SolidBrush(Ink.Wall)) Box(k, 0, 0, w, d, 0.02f); break;
                    case "Сходи": Box(wood, 0, 0, w, d, 0.01f); for (float x = 0.28f; x < w; x += 0.28f) g.DrawLine(e, x, 0, x, d); break;
                    default: Box(white, 0, 0, w, d); known = false; break;
                }
            }
            g.Restore(st); return known;
        }
    }
}
