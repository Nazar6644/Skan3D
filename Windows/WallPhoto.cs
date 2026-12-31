using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Skan3D
{
    /// Рівне фото стіни: кожен піксель береться з фото, які бачать це місце найкраще.
    /// Незняте лишається заштрихованим, нічого не домальовується.
    class WallPhoto
    {
        class Shot { public Photo P; public byte[] Rgb; public int Stride; public ushort[] Depth; public double[] Gain = { 1, 1, 1 }; public double Nx, Nz; }

        public Bitmap Image; public double Seen, Clear;
        public const double Pixel = 0.002;

        static string PathOf(Room r, Wall w) => Path.Combine(r.Folder, $"stina-{w.Id + 1:00}.jpg");

        /// Бере готове фото з диска або складає нове.
        public static WallPhoto Get(Room r, Wall w)
        {
            string file = PathOf(r, w), info = Path.ChangeExtension(file, ".txt");
            if (File.Exists(file) && File.Exists(info))
                try
                {
                    var p = File.ReadAllText(info).Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    using (var m = new MemoryStream(File.ReadAllBytes(file))) using (var b = new Bitmap(m)) return new WallPhoto { Image = new Bitmap(b), Seen = p[0], Clear = p[1] };
                }
                catch (Exception e) when (e is IOException || e is FormatException || e is ArgumentException || e is IndexOutOfRangeException) { }
            var made = Render(r, w);
            var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
            using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L); made.Image.Save(file, jpeg, q); }
            File.WriteAllText(info, FormattableString.Invariant($"{made.Seen:0.000} {made.Clear:0.000}"));
            return made;
        }

        static double Worth(Photo p, double x, double y, double z, double nx, double nz, out double u, out double v, out double d)
        {
            u = v = d = 0;
            double ex = p.T[12] - x, ey = p.T[13] - y, ez = p.T[14] - z, dist = Math.Sqrt(ex * ex + ey * ey + ez * ez);
            if (dist < 0.25 || dist > 7) return 0;
            double facing = (ex * nx + ez * nz) / dist;                       // лише з боку кімнати
            if (facing < 0.2 || !p.Project(x, y, z, out u, out v, out d)) return 0;
            double edge = Math.Min(Math.Min(u, p.W - u) / p.W, Math.Min(v, p.H - v) / p.H);
            return facing * facing / Math.Max(dist * dist, 0.5) * Math.Min(1, edge * 10) / (1 + p.Blur / 3);
        }

        /// Чи щось стоїть між камерою і стіною. Без глибини вважаємо, що ні.
        static bool Hidden(Shot s, double u, double v, double d)
        {
            if (s.Depth == null) return false;
            int x = Math.Min(s.P.Dw - 1, (int)(u / s.P.W * s.P.Dw)), y = Math.Min(s.P.Dh - 1, (int)(v / s.P.H * s.P.Dh));
            int mm = s.Depth[y * s.P.Dw + x];
            return mm > 0 && mm / 1000.0 < d - 0.12 - d * 0.02;
        }

        static Shot Open(Photo p, string folder)
        {
            var s = new Shot { P = p };
            using (var b = new Bitmap(p.File))
            {
                if (b.Width != p.W || b.Height != p.H) throw new InvalidDataException("Фото має інший розмір: " + Path.GetFileName(p.File));
                var l = b.LockBits(new Rectangle(0, 0, p.W, p.H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                s.Stride = l.Stride; s.Rgb = new byte[l.Stride * p.H];
                Marshal.Copy(l.Scan0, s.Rgb, 0, s.Rgb.Length);
                b.UnlockBits(l);
            }
            var file = Path.Combine(folder, "glybyna.bin");
            if (p.Depth >= 0 && File.Exists(file)) using (var f = File.OpenRead(file))
                {
                    var raw = new byte[p.Dw * p.Dh * 2]; int n = 0, k;
                    f.Position = p.Depth;
                    while (n < raw.Length && (k = f.Read(raw, n, raw.Length - n)) > 0) n += k;
                    if (n == raw.Length) { s.Depth = new ushort[p.Dw * p.Dh]; Buffer.BlockCopy(raw, 0, s.Depth, 0, raw.Length); }
                }
            return s;
        }

        static void Sample(Shot s, double u, double v, double[] c)
        {
            u -= 0.5; v -= 0.5; if (u < 0) u = 0; if (v < 0) v = 0;
            int x = (int)u, y = (int)v, i = y * s.Stride + x * 3; double a = u - x, b = v - y;
            for (int k = 0; k < 3; k++) c[k] = ((s.Rgb[i + k] * (1 - a) + s.Rgb[i + 3 + k] * a) * (1 - b) + (s.Rgb[i + s.Stride + k] * (1 - a) + s.Rgb[i + s.Stride + 3 + k] * a) * b) * s.Gain[k];
        }

        public static WallPhoto Render(Room r, Wall w, double px = Pixel)
        {
            const int tile = 32, keep = 5;
            int W = Math.Max(1, (int)(w.Scan / px)), H = Math.Max(1, (int)(w.Height / px));
            var u = (w.Sb - w.Sa).Unit; var n = r.Back(new P2(-u.Y, u.X)); double top = r.FloorY + w.Height;
            P2 a0 = r.Back(w.Sa), du = r.Back(u);
            int tx = (W + tile - 1) / tile, ty = (H + tile - 1) / tile;

            // Для кожного квадратика стіни – кілька найкращих фото.
            var pick = new int[tx * ty][];
            Parallel.For(0, tx * ty, t =>
            {
                double x = (t % tx + 0.5) * tile * px, y = top - (t / tx + 0.5) * tile * px, wx = a0.X + du.X * x, wz = a0.Y + du.Y * x;
                pick[t] = Enumerable.Range(0, r.Photos.Count).Select(i => new { i, k = Worth(r.Photos[i], wx, y, wz, n.X, n.Y, out _, out _, out _) })
                    .Where(q => q.k > 0).OrderByDescending(q => q.k).Take(keep * 2).Select(q => q.i).ToArray();
            });
            var shots = new Shot[r.Photos.Count];
            Parallel.ForEach(pick.SelectMany(p => p).Distinct().ToArray(), new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => { try { shots[i] = Open(r.Photos[i], r.Folder); } catch (Exception e) when (e is IOException || e is ArgumentException) { } });
            // Спершу ті, де місце нічим не закрите.
            Parallel.For(0, pick.Length, t =>
            {
                double x = (t % tx + 0.5) * tile * px, y = top - (t / tx + 0.5) * tile * px, wx = a0.X + du.X * x, wz = a0.Y + du.Y * x;
                pick[t] = pick[t].Where(i => shots[i] != null).OrderBy(i => { Worth(r.Photos[i], wx, y, wz, n.X, n.Y, out var pu, out var pv, out var pd); return Hidden(shots[i], pu, pv, pd) ? 1 : 0; }).Take(keep).ToArray();
            });
            Balance(shots, pick, tx, px * tile, top, a0, du, n);

            var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb);
            var lk = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var data = new byte[lk.Stride * H]; long seen = 0, clear = 0;
            Parallel.For(0, H, () => new long[2], (row, _, sum) =>
            {
                double y = top - (row + 0.5) * px; var c = new double[3]; var good = new double[3]; var back = new double[3];
                for (int col = 0; col < W; col++)
                {
                    double x = (col + 0.5) * px, wx = a0.X + du.X * x, wz = a0.Y + du.Y * x, gw = 0, bw = 0;
                    good[0] = good[1] = good[2] = 0;
                    foreach (var i in pick[row / tile * tx + col / tile])
                    {
                        var s = shots[i]; double k = Worth(s.P, wx, y, wz, n.X, n.Y, out var pu, out var pv, out var pd);
                        if (k <= 0) continue;
                        bool hid = Hidden(s, pu, pv, pd);
                        if (hid && k <= bw) continue;
                        Sample(s, pu, pv, c);
                        if (hid) { bw = k; back[0] = c[0]; back[1] = c[1]; back[2] = c[2]; }
                        else { k = k * k * k; gw += k; for (int q = 0; q < 3; q++) good[q] += c[q] * k; }
                    }
                    int o = row * lk.Stride + col * 3;
                    for (int q = 0; q < 3; q++)
                    {
                        double v = gw > 0 ? good[q] / gw : bw > 0 ? back[q] * 0.65 + 235 * 0.35 : (row + col) % 24 < 3 ? 176 : 214;
                        data[o + q] = (byte)Math.Max(0, Math.Min(255, v + 0.5));
                    }
                    if (gw > 0) sum[1]++;
                    if (gw > 0 || bw > 0) sum[0]++;
                }
                return sum;
            }, sum => { Interlocked.Add(ref seen, sum[0]); Interlocked.Add(ref clear, sum[1]); });
            Marshal.Copy(data, 0, lk.Scan0, data.Length);
            bmp.UnlockBits(lk);
            return new WallPhoto { Image = bmp, Seen = seen / (double)(W * (long)H), Clear = clear / (double)(W * (long)H) };
        }

        /// Вирівнює яскравість і відтінок: сусідні фото мають однаково показувати те саме місце.
        static void Balance(Shot[] shots, int[][] pick, int tx, double step, double top, P2 a0, P2 du, P2 n)
        {
            var same = new List<(int i, double[] c)[]>();
            for (int t = 0; t < pick.Length; t++)
            {
                double x = (t % tx + 0.5) * step, y = top - (t / tx + 0.5) * step, wx = a0.X + du.X * x, wz = a0.Y + du.Y * x;
                var one = new List<(int, double[])>();
                foreach (var i in pick[t])
                {
                    if (Worth(shots[i].P, wx, y, wz, n.X, n.Y, out var u, out var v, out var d) <= 0 || Hidden(shots[i], u, v, d)) continue;
                    var c = new double[3]; Sample(shots[i], u, v, c);
                    if (c.Min() > 8 && c.Max() < 248) one.Add((i, c));
                }
                if (one.Count > 1) same.Add(one.ToArray());
            }
            for (int pass = 0; pass < 20; pass++)
            {
                var num = new double[shots.Length, 3]; var den = new double[shots.Length, 3];
                foreach (var s in same) for (int k = 0; k < 3; k++)
                    {
                        double m = s.Average(q => q.c[k] * shots[q.i].Gain[k]);
                        foreach (var q in s) { num[q.i, k] += m; den[q.i, k] += q.c[k]; }
                    }
                for (int k = 0; k < 3; k++)
                {
                    var on = Enumerable.Range(0, shots.Length).Where(i => shots[i] != null && den[i, k] > 0).ToArray();
                    if (on.Length == 0) continue;
                    foreach (var i in on) shots[i].Gain[k] = num[i, k] / den[i, k];
                    double mean = on.Average(i => shots[i].Gain[k]);
                    foreach (var i in on) shots[i].Gain[k] = Math.Max(0.5, Math.Min(2, shots[i].Gain[k] / mean));
                }
            }
        }

        /// Вирізка з найкращого оригінального фото навколо місця на стіні, повернута вертикально.
        public static Bitmap Crop(Room r, Wall w, double x, double h, int size, out string file)
        {
            var u = (w.Sb - w.Sa).Unit; var n = r.Back(new P2(-u.Y, u.X)); var p = r.Back(w.Sa + u * x); double y = r.FloorY + h;
            file = null; Photo best = null; double top = 0, bu = 0, bv = 0;
            foreach (var q in r.Photos) { double k = Worth(q, p.X, y, p.Y, n.X, n.Y, out var pu, out var pv, out _); if (q.Note != "") k *= 2; if (k > top) { top = k; best = q; bu = pu; bv = pv; } }
            if (best == null) return null;
            file = best.File;
            // Скільки пікселів припадає на 60 см стіни.
            best.Project(p.X, y + 0.3, p.Y, out var u1, out var v1, out _); best.Project(p.X, y - 0.3, p.Y, out var u2, out var v2, out _);
            double side = Math.Max(200, Math.Min(best.H, Math.Sqrt((u1 - u2) * (u1 - u2) + (v1 - v2) * (v1 - v2))));
            if (double.IsNaN(side)) side = 400;
            var o = new Bitmap(size, size);
            using (var src = new Bitmap(best.File)) using (var g = Graphics.FromImage(o))
            {
                g.Clear(Color.Gainsboro); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                // Куди на фото дивиться «вгору»: повертаємо так, щоб верх був зверху.
                double upx = best.T[1], upy = -best.T[5]; int turn = Math.Abs(upx) > Math.Abs(upy) ? (upx < 0 ? 90 : 270) : (upy < 0 ? 0 : 180);
                g.TranslateTransform(size / 2f, size / 2f); g.RotateTransform(turn);
                g.DrawImage(src, new RectangleF(-size / 2f, -size / 2f, size, size), new RectangleF((float)(bu - side / 2), (float)(bv - side / 2), (float)side, (float)side), GraphicsUnit.Pixel);
                g.ResetTransform();
                using (var pen = new Pen(Color.FromArgb(240, 180, 41), 2)) g.DrawEllipse(pen, size / 2 - 9, size / 2 - 9, 18, 18);
            }
            return o;
        }
    }
}
