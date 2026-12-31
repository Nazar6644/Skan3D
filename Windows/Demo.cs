using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Уявна кімната: для прикладу в програмі й для перевірки, чи рівні фото стін справді рівні.
    static class Demo
    {
        static readonly P2[] V = { new P2(0, 0), new P2(4.86, 0), new P2(4.86, 3.42), new P2(1.6, 3.42), new P2(1.6, 2.7), new P2(0, 2.7) };
        const double High = 2.68, Turn = 0.35;
        class Box { public double X0, Y0, Z0, X1, Y1, Z1; public Color C; }
        static readonly Box[] Boxes = {
            new Box { X0 = 2.3, Z0 = 2.5, X1 = 4.4, Z1 = 3.38, Y1 = 0.45, C = Color.FromArgb(96, 120, 128) }, new Box { X0 = 2.3, Z0 = 3.15, X1 = 4.4, Z1 = 3.38, Y1 = 0.85, C = Color.FromArgb(84, 108, 118) },
            new Box { X0 = 0.05, Z0 = 0.1, X1 = 0.6, Z1 = 1.2, Y1 = 1.9, C = Color.FromArgb(172, 132, 92) } };
        /// Прорізи: стіна, початок, низ, ширина, висота, вид.
        static readonly (int w, double x, double b, double W, double H, string kind)[] Holes = { (0, 1.5, 0.9, 1.7, 1.4, "windows"), (1, 1.2, 0.9, 1.3, 1.4, "windows"), (4, 0.35, 0, 0.85, 2.05, "doors") };
        /// Те, що є на стінах: стіна, місце, висота, вид.
        public static readonly (int w, double x, double h, string kind)[] Points = { (0, 0.9, 0.3, "Розетка"), (0, 3.8, 0.3, "Розетка"), (1, 0.6, 0.3, "Розетка"), (2, 1.63, 1.1, "Розетка"), (4, 1.4, 0.95, "Вимикач"), (5, 0.5, 1.6, "Щит") };

        public static Color Wall(int w, double x, double h)
        {
            foreach (var o in Holes) if (o.w == w && x > o.x && x < o.x + o.W && h > o.b && h < o.b + o.H)
                {
                    double a = x - o.x, b = h - o.b; bool frame = a < 0.06 || b < 0.06 || o.W - a < 0.06 || o.H - b < 0.06;
                    if (o.kind == "doors") return frame ? Color.FromArgb(120, 84, 56) : a > o.W - 0.14 && Math.Abs(b - 1) < 0.02 ? Color.FromArgb(210, 200, 170) : Color.FromArgb(150, 108, 74);
                    return frame || Math.Abs(a - o.W / 2) < 0.03 ? Color.FromArgb(240, 240, 236) : Color.FromArgb(150 + (int)(b * 40), 190 + (int)(b * 20), 215);
                }
            foreach (var p in Points) if (p.w == w)
                {
                    double a = Math.Abs(x - p.x), b = Math.Abs(h - p.h), s = p.kind == "Щит" ? 0.16 : 0.04;
                    if (a < s && b < s * 1.02) return p.kind == "Щит" ? (b < 0.03 && a < 0.12 ? ((int)(x * 60) % 2 == 0 ? Color.FromArgb(40, 60, 70) : Color.FromArgb(200, 205, 205)) : Color.FromArgb(225, 228, 226))
                        : p.kind == "Розетка" && b < 0.006 && Math.Abs(a - 0.0095) < 0.004 ? Color.FromArgb(30, 30, 30) : a > s - 0.005 || b > s - 0.005 ? Color.FromArgb(150, 150, 148) : Color.FromArgb(246, 246, 243);
                }
            if (h < 0.08) return Color.FromArgb(230, 226, 214);
            if (w == 3 && h > 0.9 && h < 1.05 && x > 0.15) return Color.FromArgb(150, 90, 70);
            bool stripe = (int)Math.Floor(x / 0.12) % 2 == 0, dot = Math.Pow((x % 0.24) - 0.12, 2) + Math.Pow((h % 0.3) - 0.15, 2) < 0.0006;
            var c = new[] { Color.FromArgb(214, 206, 188), Color.FromArgb(196, 208, 202), Color.FromArgb(214, 206, 188), Color.FromArgb(196, 208, 202), Color.FromArgb(206, 200, 190), Color.FromArgb(196, 208, 202) }[w];
            int k = dot ? -46 : stripe ? 0 : -14;
            return Color.FromArgb(c.R + k, c.G + k, c.B + k);
        }

        static Color Ray(double ox, double oy, double oz, double dx, double dy, double dz, out double t)
        {
            t = 1e9; var c = Color.Gray;
            if (dy < 0) { t = -oy / dy; double x = ox + dx * t; c = (int)Math.Floor(x / 0.18) % 2 == 0 ? Color.FromArgb(158, 122, 86) : Color.FromArgb(146, 110, 76); }
            else if (dy > 0) { t = (High - oy) / dy; c = Color.FromArgb(236, 236, 232); }
            for (int i = 0; i < V.Length; i++)
            {
                P2 a = V[i], e = V[(i + 1) % V.Length] - a; double q = dx * e.Y - dz * e.X;
                if (Math.Abs(q) < 1e-9) continue;
                double s = ((a.X - ox) * e.Y - (a.Y - oz) * e.X) / q, k = ((a.X - ox) * dz - (a.Y - oz) * dx) / q;
                if (s > 1e-6 && s < t && k >= 0 && k <= 1) { t = s; c = Wall(i, k * e.Length, oy + dy * s); }
            }
            foreach (var b in Boxes)
            {
                double lo = 1e-6, hi = t; int side = 0; bool ok = true;
                var o = new[] { ox, oy, oz }; var d = new[] { dx, dy, dz }; var p0 = new[] { b.X0, b.Y0, b.Z0 }; var p1 = new[] { b.X1, b.Y1, b.Z1 };
                for (int k = 0; k < 3 && ok; k++)
                {
                    if (Math.Abs(d[k]) < 1e-9) { ok = o[k] > p0[k] && o[k] < p1[k]; continue; }
                    double t0 = (p0[k] - o[k]) / d[k], t1 = (p1[k] - o[k]) / d[k]; if (t0 > t1) { var z = t0; t0 = t1; t1 = z; }
                    if (t0 > lo) { lo = t0; side = k; }
                    hi = Math.Min(hi, t1); ok = lo < hi;
                }
                if (ok && lo > 1e-6) { t = lo; double s = side == 1 ? 1.12 : side == 0 ? 0.85 : 1; c = Color.FromArgb((int)(b.C.R * s), (int)(b.C.G * s), (int)(b.C.B * s)); }
            }
            return c;
        }

        static double[] Cross(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static double[] Unit(double[] a) { var l = Math.Sqrt(a.Sum(x => x * x)); return a.Select(x => x / l).ToArray(); }

        /// Пише теку, як її надіслав би телефон. Усе повернуто на кут Turn, бо телефон не знає, де в кімнаті «рівно».
        public static void Make(string dir, int W = 1440, int H = 1080, int count = 40, bool spread = true)
        {
            Directory.CreateDirectory(dir);
            double co = Math.Cos(Turn), si = Math.Sin(Turn);
            P2 World(P2 p) => new P2(p.X * co - p.Y * si, p.X * si + p.Y * co);
            double f = W * 0.755; var photos = new List<object>(); const int dw = 256, dh = 192;
            var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"); var rnd = new Random(7);
            using (var depth = File.Create(Path.Combine(dir, "glybyna.bin")))
                for (int n = 0; n <= count; n++)
                {
                    bool own = n == count; double a = n * 2 * Math.PI / count;
                    double[] eye = own ? new[] { 1.1, 1.6, 2.2 } : new[] { 3.0 + 1.1 * Math.Cos(a), 1.45, 1.55 + 0.75 * Math.Sin(a) };
                    if (!own && n % 5 == 0) eye = new[] { 1.0, 1.5, 1.6 };
                    double[] to = own ? new[] { 0, 1.6, 2.2 } : new[] { eye[0] - Math.Cos(a), 1.45 + (n % 2 == 0 ? -0.24 : 0.16), eye[2] - Math.Sin(a) };
                    double[] fw = Unit(new[] { to[0] - eye[0], to[1] - eye[1], to[2] - eye[2] }), r = Unit(Cross(fw, new double[] { 0, 1, 0 })), up = Cross(r, fw);
                    // Телефон вертикально: вісь x кадру дивиться вниз, y – праворуч.
                    double[] cx = up.Select(q => -q).ToArray(), cy = r, cz = fw.Select(q => -q).ToArray();
                    double gain = spread ? 0.85 + rnd.NextDouble() * 0.3 : 1; string file = $"foto-{n + 1:000}.jpg"; long at = depth.Position;
                    using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
                    {
                        var l = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, b.PixelFormat); var data = new byte[l.Stride * H];
                        Color Shoot(double u, double v, out double d)
                        {
                            double x = (u - W / 2.0) / f, y = -(v - H / 2.0) / f;
                            return Ray(eye[0], eye[1], eye[2], cx[0] * x + cy[0] * y - cz[0], cx[1] * x + cy[1] * y - cz[1], cx[2] * x + cy[2] * y - cz[2], out d);
                        }
                        Parallel.For(0, H, v => { for (int u = 0; u < W; u++) { var c = Shoot(u + 0.5, v + 0.5, out _); int i = v * l.Stride + u * 3; data[i] = (byte)Math.Min(255, c.B * gain); data[i + 1] = (byte)Math.Min(255, c.G * gain); data[i + 2] = (byte)Math.Min(255, c.R * gain); } });
                        Marshal.Copy(data, 0, l.Scan0, data.Length); b.UnlockBits(l);
                        using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L); b.Save(Path.Combine(dir, file), jpeg, q); }
                        var dm = new byte[dw * dh * 2];
                        for (int y = 0; y < dh; y++) for (int x = 0; x < dw; x++) { Shoot((x + 0.5) / dw * W, (y + 0.5) / dh * H, out var d); int mm = (int)(d * 1000); dm[(y * dw + x) * 2] = (byte)mm; dm[(y * dw + x) * 2 + 1] = (byte)(mm >> 8); }
                        depth.Write(dm, 0, dm.Length);
                    }
                    double[] G(double[] q) { var p = World(new P2(q[0], q[2])); return new[] { p.X, q[1], p.Y }; }
                    double[] X = G(cx), Y = G(cy), Z = G(cz), E = G(eye), A = G(to);
                    photos.Add(new Dictionary<string, object> { ["file"] = file, ["t"] = new[] { X[0], X[1], X[2], 0, Y[0], Y[1], Y[2], 0, Z[0], Z[1], Z[2], 0, E[0], E[1], E[2], 1 }, ["k"] = new[] { f, f, W / 2.0, H / 2.0 }, ["w"] = W, ["h"] = H, ["blur"] = 1, ["note"] = own ? "Щит" : "", ["at"] = own ? A : null, ["depth"] = at, ["dw"] = dw, ["dh"] = dh });
                }
            Dictionary<string, object> S(int i, double x, double b, double w, double h)
            {
                var u = (V[(i + 1) % V.Length] - V[i]).Unit; var m = World(V[i] + u * (x + w / 2)); var d = World(u);
                return new Dictionary<string, object> { ["t"] = new[] { d.X, 0, d.Y, 0, 0, 1, 0, 0, -d.Y, 0, d.X, 0, m.X, b + h / 2, m.Y, 1 }, ["w"] = w, ["h"] = h };
            }
            object[] K(string kind) => Holes.Where(h => h.kind == kind).Select(h => (object)S(h.w, h.x, h.b, h.W, h.H)).ToArray();
            object T(string name, Box b, double top)
            {
                var m = World(new P2((b.X0 + b.X1) / 2, (b.Z0 + b.Z1) / 2)); var d = World(new P2(1, 0));
                return new Dictionary<string, object> { ["name"] = name, ["center"] = new[] { m.X, top / 2, m.Y }, ["axis"] = new[] { d.X, 0, d.Y }, ["size"] = new[] { b.X1 - b.X0, top, b.Z1 - b.Z0 } };
            }
            var j = new Dictionary<string, object> { ["format"] = "skan3d-room", ["version"] = 1, ["object"] = "Приклад", ["name"] = "Вітальня", ["created"] = "2026-12-31T12:00:00Z", ["floorY"] = 0,
                ["walls"] = new[] { 3, 0, 5, 1, 4, 2 }.Select(i => S(i, 0, 0, (V[(i + 1) % V.Length] - V[i]).Length, High)).ToArray(), ["doors"] = K("doors"), ["windows"] = K("windows"), ["openings"] = new object[0],
                ["things"] = new[] { T("Диван", Boxes[0], 0.85), T("Шафа", Boxes[2], 1.9) }, ["photos"] = photos };
            File.WriteAllText(Path.Combine(dir, "kimnata.json"), new JavaScriptSerializer { MaxJsonLength = 100000000 }.Serialize(j));
        }

        /// Приклад електрики для уявної вітальні.
        public static void Wire(Room r, int first)
        {
            void A(int wall, double x, double y, string kind, string load = "gen", bool backup = false) => r.Marks.Add(new Mark { Wall = (first + wall) % 6, X = x, Y = y, Kind = kind, Load = load, Backup = backup });
            A(0, 0.9, 0.3, "Розетка", "tvs"); A(0, 3.8, 0.3, "Розетка", "ac"); A(1, 0.6, 0.3, "Розетка"); A(2, 1.63, 1.1, "Розетка", "kettle"); A(2, 0.6, 0.3, "Розетка", "pc", true); A(4, 1.4, 0.95, "Вимикач"); A(5, 1.6, 0.3, "Розетка", "router", true); A(1, 2.9, 0.3, "Інтернет"); A(0, 4.3, 2.3, "Датчик руху"); A(5, 1.0, 1.6, "Слабкострумова шафа");
            foreach (var p in new[] { new P2(1.0, 1.4), new P2(3.4, 1.5) }) { var m = new Mark { Kind = "Світильник", Backup = true }; r.Put(m, p); r.Marks.Add(m); }
        }

        public static void Test(string dir, Action<string> log)
        {
            void Need(bool ok, string what) { log((ok ? "ok " : "FAIL ") + what); if (!ok) throw new Exception(what); }
            var folder = Path.Combine(dir, "Кімната"); if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Make(folder);
            var r = Room.Load(folder);
            Need(r.Loop == 6 && r.Walls.All(w => w.Real), "контур із 6 стін");
            Need(Math.Abs(r.Area - (4.86 * 3.42 - 1.6 * 0.72)) < 0.01, $"площа {r.Area:0.00} м²");
            var lens = r.Walls.Select(w => Math.Round(w.Scan, 2)).ToArray();
            int shift = Enumerable.Range(0, 6).First(s => Enumerable.Range(0, 6).All(i => Math.Abs(lens[(i + s) % 6] - (V[(i + 1) % 6] - V[i]).Length) < 0.02));
            Need(r.Walls.Sum(w => w.Holes.Count) == 3 && r.Walls[shift].Holes[0].Kind == "windows" && Math.Abs(r.Walls[shift].Holes[0].X - 1.5) < 0.01, "вікна й двері на своїх місцях");
            var shield = r.Marks.Single();
            Need(shield.Wall == (5 + shift) % 6 && Math.Abs(shield.X - 0.5) < 0.02 && Math.Abs(shield.Y - 1.6) < 0.02, "«Фото місця» стало позначкою на стіні");

            double worst = 0;
            for (int i = 0; i < 6; i++)
            {
                var w = r.Walls[(i + shift) % 6]; var p = WallPhoto.Render(r, w, 0.004);
                double sum = 0, far = 0; int n = 0, off = 0;
                for (int y = 3; y < p.Image.Height - 3; y += 3) for (int x = 3; x < p.Image.Width - 3; x += 3)
                    {
                        double wx = (x + 0.5) * 0.004, wh = High - (y + 0.5) * 0.004; Color a = p.Image.GetPixel(x, y), b = Wall(i, wx, wh);
                        double e = (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B)) / 3.0; sum += Math.Min(e, 60); n++; if (e > 40) off++;
                    }
                far = off / (double)n; worst = Math.Max(worst, i == 2 || i == 5 ? 0 : far);
                log($"   стіна {i + 1}: видно {p.Seen:P0}, відкрито {p.Clear:P0}, різниця з оригіналом {sum / n:0.0} з 255, помилкових точок {far:P1}");
                Need(p.Seen > 0.93, $"стіна {i + 1} знята");
                p.Image.Dispose();
            }
            Need(worst < 0.05, "фото стін збігаються зі справжніми стінами");
            // Розетка на рівному фото має стояти там, де вона є насправді.
            var w0 = r.Walls[shift]; var full = WallPhoto.Get(r, w0); double sx = 0, sy = 0; int cnt = 0;
            for (int y = 0; y < full.Image.Height; y++) for (int x = 0; x < full.Image.Width; x++)
                {
                    double wx = (x + 0.5) * WallPhoto.Pixel, wh = High - (y + 0.5) * WallPhoto.Pixel; if (Math.Abs(wx - 3.8) > 0.1 || Math.Abs(wh - 0.3) > 0.1) continue;
                    var c = full.Image.GetPixel(x, y); if (c.B > 218) { sx += wx; sy += wh; cnt++; }
                }
            Need(cnt > 200 && Math.Abs(sx / cnt - 3.8) < 0.004 && Math.Abs(sy / cnt - 0.3) < 0.004, $"розетка на фото: {sx / cnt:0.000} м від кута, {sy / cnt:0.000} м від підлоги");
            Need(File.Exists(Path.Combine(folder, $"stina-{w0.Id + 1:00}.jpg")), "фото стіни збережено");
            using (var crop = WallPhoto.Crop(r, w0, 0.9, 0.3, 200, out var from)) Need(from != null && crop.GetPixel(100, 104).G > 200, "вирізка з оригінального фото");

            // Рулетка.
            var opposite = r.Walls[(1 + shift) % 6];
            r.Edit(() => w0.Tape = 4.92);
            Need(Math.Abs(w0.Length - 4.92) < 0.0005, "виміряна стіна стала точною");
            Need(r.Walls.Where(w => w != w0).All(w => Math.Abs(w.Length - w.Scan) < 0.07) && Math.Abs(opposite.Length - 3.42) < 0.005, "решта змінилася якнайменше");
            for (int i = 0; i < 6; i++) Need((r.Walls[i].B - r.Walls[(i + 1) % 6].A).Length < 1e-6, "контур замкнений");
            r.Edit(() => { r.Marks.Add(new Mark { Wall = w0.Id, X = 0.9, Y = 0.3, Kind = "Розетка" }); r.TapeHeight = 2.7; });
            var again = Room.Load(folder);
            Need(Math.Abs(again.Walls[shift].Length - 4.92) < 0.0005 && again.Marks.Count == 2 && Math.Abs(again.Height - 2.7) < 1e-9, "правки збереглися");
            r.Undo(); r.Undo(); Need(Math.Abs(w0.Length - w0.Scan) < 1e-6 && r.Marks.Count == 1, "скасування повертає скан"); r.Redo(); r.Redo(); Need(r.Marks.Count == 2, "повернення");
            r.Edit(() => { foreach (var w in r.Walls) w.Tape = null; r.Walls[(0 + shift) % 6].Tape = 4.86; r.Walls[(2 + shift) % 6].Tape = 3.26; r.Walls[(4 + shift) % 6].Tape = 1.9; });
            Need(r.Conflict > 0.05, $"суперечливі заміри помічено: {r.Conflict * 100:0} см"); r.Undo();
            File.WriteAllText(Path.Combine(dir, "plan.dxf"), r.Dxf());
            // Старий вимір: лише plan.dxf і розміри текстом.
            var old = Path.Combine(dir, "Виміри кімнати 2026-12-31 18-20-06"); Directory.CreateDirectory(old);
            File.WriteAllText(Path.Combine(old, "plan.dxf"), r.Dxf()); File.WriteAllText(Path.Combine(old, "rozmiry.txt"), "Висота: 2.68 м\nУсі стіни 40.0 м²\n\nСтіни\n1. ширина 4.86 м, висота 2.68 м, площа 13.0 м²\n");
            var o = Room.Load(old); Need(o.Simple && o.Loop == 6 && Math.Abs(o.Area - r.Area) < 0.02 && Math.Abs(o.Height - 2.68) < 1e-6 && o.Walls.Sum(w => w.Holes.Count) == 3 && o.Created.Hour == 18, "старий вимір відкривається як план");
            var zip = Path.Combine(dir, "a.zip"); if (File.Exists(zip)) File.Delete(zip); System.IO.Compression.ZipFile.CreateFromDirectory(old, zip, System.IO.Compression.CompressionLevel.Fastest, true);
            var lib = Path.Combine(dir, "Бібліотека"); if (Directory.Exists(lib)) Directory.Delete(lib, true);
            var one = Library.Import(zip, lib); var two = Library.Import(old, lib); Need(Library.IsRoom(one) && one != two && Library.Scans(lib).Count == 2, "скан додається з архіву й теки");
            // Скан без замкненого контуру теж відкривається.
            var open = Path.Combine(dir, "Незамкнена"); Directory.CreateDirectory(open);
            var js = new JavaScriptSerializer { MaxJsonLength = 100000000 }; var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(folder, "kimnata.json")));
            d["walls"] = ((System.Collections.IEnumerable)d["walls"]).Cast<object>().Take(2).ToArray(); d["photos"] = new object[0];
            File.WriteAllText(Path.Combine(open, "kimnata.json"), js.Serialize(d)); var bad = Room.Load(open);
            Need(bad.Loop == 0 && bad.Walls.Count == 2 && bad.Area == 0, "неповний скан відкривається"); bad.Dxf();
        }
    }
}
