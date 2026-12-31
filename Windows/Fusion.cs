using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Skan3D
{
    /// Складає модель із запису телефона: усереднює глибину всіх кадрів в об'ємі (TSDF) і будує поверхню.
    class Fusion
    {
        class Frame
        {
            public float[] P;                    // поза камери 4×4 за стовпцями
            public float Fx, Fy, Cx, Cy;         // для глибини
            public int W, H, Dw, Dh;
            public long Jpeg; public int JpegSize;
        }
        struct Voxel { public float D, W; public byte R, G, B; }
        const int N = 8;
        readonly struct Id : IEquatable<Id>
        {
            public readonly int X, Y, Z;
            public Id(int x, int y, int z) { X = x; Y = y; Z = z; }
            public bool Equals(Id o) => X == o.X && Y == o.Y && Z == o.Z;
            public override bool Equals(object o) => o is Id i && Equals(i);
            public override int GetHashCode() => unchecked((X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791));
        }

        public float VoxelSize { get; private set; }
        public readonly List<float> Pos = new List<float>();
        public readonly List<byte> Col = new List<byte>();
        public List<int> Tri = new List<int>();
        readonly Dictionary<Id, Voxel[]> blocks = new Dictionary<Id, Voxel[]>();

        static List<Frame> ReadIndex(BinaryReader r)
        {
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "S3D1") throw new InvalidDataException("Це не запис зі «Скан 3D»");
            var list = new List<Frame>();
            var s = r.BaseStream;
            while (s.Position + 100 <= s.Length)
            {
                var f = new Frame { P = Enumerable.Range(0, 16).Select(_ => r.ReadSingle()).ToArray(),
                                    Fx = r.ReadSingle(), Fy = r.ReadSingle(), Cx = r.ReadSingle(), Cy = r.ReadSingle() };
                f.W = r.ReadInt32(); f.H = r.ReadInt32(); f.Dw = r.ReadInt32(); f.Dh = r.ReadInt32(); f.JpegSize = r.ReadInt32();
                f.Jpeg = s.Position;
                if (f.W <= 0 || f.H <= 0 || f.Dw <= 2 || f.Dh <= 2 || f.Dw > 4096 || f.Dh > 4096 || f.JpegSize <= 0) break;
                long next = f.Jpeg + f.JpegSize + 3L * f.Dw * f.Dh;
                if (next > s.Length) break;
                f.Fx *= (float)f.Dw / f.W; f.Cx *= (float)f.Dw / f.W;
                f.Fy *= (float)f.Dh / f.H; f.Cy *= (float)f.Dh / f.H;
                s.Position = next;
                list.Add(f);
            }
            return list;
        }

        /// Глибина в метрах; ненадійні точки й краї предметів відкидаємо.
        static float[] ReadDepth(BinaryReader r, Frame f)
        {
            r.BaseStream.Position = f.Jpeg + f.JpegSize;
            int n = f.Dw * f.Dh;
            var raw = r.ReadBytes(n * 2); var conf = r.ReadBytes(n);
            var z = new float[n]; var d = new float[n];
            for (int i = 0; i < n; i++) z[i] = conf[i] == 0 ? 0 : BitConverter.ToUInt16(raw, i * 2) / 1000f;
            for (int y = 1; y < f.Dh - 1; y++)
                for (int x = 1; x < f.Dw - 1; x++)
                {
                    int i = y * f.Dw + x;
                    float c = z[i], lim = 0.05f * c + 0.01f;
                    if (c > 0.1f && c < 6f && Math.Abs(z[i - 1] - c) < lim && Math.Abs(z[i + 1] - c) < lim
                        && Math.Abs(z[i - f.Dw] - c) < lim && Math.Abs(z[i + f.Dw] - c) < lim) d[i] = c;
                }
            return d;
        }

        static byte[] ReadColor(BinaryReader r, Frame f, out int stride)
        {
            r.BaseStream.Position = f.Jpeg;
            using (var m = new MemoryStream(r.ReadBytes(f.JpegSize)))
            using (var b = new Bitmap(m))
            {
                f.W = b.Width; f.H = b.Height;
                var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                stride = l.Stride;
                var a = new byte[l.Stride * b.Height];
                Marshal.Copy(l.Scan0, a, 0, a.Length);
                b.UnlockBits(l);
                return a;
            }
        }

        public void Run(string file, Action<int> progress)
        {
            using (var r = new BinaryReader(File.OpenRead(file)))
            {
                var frames = ReadIndex(r);
                if (frames.Count == 0) throw new InvalidDataException("У записі немає кадрів");

                // Розмір комірки: дрібніший для близьких предметів, більший для кімнат.
                var sample = new List<float>();
                foreach (var f in frames.Where((_, i) => i % Math.Max(1, frames.Count / 20) == 0))
                {
                    var d = ReadDepth(r, f);
                    for (int i = 0; i < d.Length; i += 37) if (d[i] > 0) sample.Add(d[i]);
                }
                if (sample.Count == 0) throw new InvalidDataException("LiDAR нічого не побачив");
                sample.Sort();
                VoxelSize = Math.Min(0.012f, Math.Max(0.004f, sample[sample.Count / 2] * 0.006f));

                for (int i = 0; i < frames.Count; i++)
                {
                    var depth = ReadDepth(r, frames[i]);
                    var color = ReadColor(r, frames[i], out int stride);
                    Integrate(frames[i], depth, color, stride);
                    progress(i * 85 / frames.Count);
                }
            }
            Extract();
            progress(95);
            Clean();
            if (Tri.Count == 0) throw new InvalidDataException("Поверхня не склалася: замало кадрів");
        }

        void Integrate(Frame f, float[] depth, byte[] color, int stride)
        {
            float vs = VoxelSize, trunc = Math.Max(0.02f, 4 * vs), bs = vs * N;
            var P = f.P;
            var ids = new HashSet<Id>();
            for (int y = 1; y < f.Dh - 1; y += 2)
                for (int x = 1; x < f.Dw - 1; x += 2)
                {
                    float z = depth[y * f.Dw + x];
                    if (z <= 0) continue;
                    for (float t = z - trunc; t <= z + trunc; t += Math.Min(trunc, bs * 0.5f))
                    {
                        // ARKit: вісь y вгору, камера дивиться вздовж −z.
                        float a = (x + 0.5f - f.Cx) / f.Fx * t, b = -(y + 0.5f - f.Cy) / f.Fy * t, c = -t;
                        ids.Add(new Id((int)Math.Floor((P[0] * a + P[4] * b + P[8] * c + P[12]) / bs),
                                       (int)Math.Floor((P[1] * a + P[5] * b + P[9] * c + P[13]) / bs),
                                       (int)Math.Floor((P[2] * a + P[6] * b + P[10] * c + P[14]) / bs)));
                    }
                }
            var work = new List<KeyValuePair<Id, Voxel[]>>(ids.Count);
            foreach (var id in ids)
            {
                if (!blocks.TryGetValue(id, out var v)) blocks[id] = v = new Voxel[N * N * N];
                work.Add(new KeyValuePair<Id, Voxel[]>(id, v));
            }
            float sx = (float)f.W / f.Dw, sy = (float)f.H / f.Dh;
            Parallel.ForEach(work, w =>
            {
                var v = w.Value;
                for (int k = 0, n = 0; k < N; k++)
                    for (int j = 0; j < N; j++)
                        for (int i = 0; i < N; i++, n++)
                        {
                            float x = (w.Key.X * N + i) * vs - P[12], y = (w.Key.Y * N + j) * vs - P[13], z = (w.Key.Z * N + k) * vs - P[14];
                            float zc = -(P[8] * x + P[9] * y + P[10] * z);
                            if (zc < 0.05f) continue;
                            float u = (P[0] * x + P[1] * y + P[2] * z) / zc * f.Fx + f.Cx;
                            float t = -(P[4] * x + P[5] * y + P[6] * z) / zc * f.Fy + f.Cy;
                            // Глибина між чотирма сусідніми точками, якщо всі надійні.
                            float gu = u - 0.5f, gt = t - 0.5f;
                            int u0 = (int)Math.Floor(gu), t0 = (int)Math.Floor(gt);
                            if (u0 < 0 || t0 < 0 || u0 >= f.Dw - 1 || t0 >= f.Dh - 1) continue;
                            int q = t0 * f.Dw + u0;
                            float d00 = depth[q], d10 = depth[q + 1], d01 = depth[q + f.Dw], d11 = depth[q + f.Dw + 1];
                            if (d00 <= 0 || d10 <= 0 || d01 <= 0 || d11 <= 0) continue;
                            float fu = gu - u0, ft = gt - t0;
                            float d = (d00 * (1 - fu) + d10 * fu) * (1 - ft) + (d01 * (1 - fu) + d11 * fu) * ft;
                            float sdf = d - zc;
                            if (sdf < -trunc) continue;
                            float val = Math.Min(1f, sdf / trunc), wt = 1f / Math.Max(0.25f, d * d);
                            ref Voxel o = ref v[n];
                            float sum = o.W + wt;
                            o.D = (o.D * o.W + val * wt) / sum;
                            if (Math.Abs(sdf) < trunc * 0.6f)
                            {
                                int cx = Math.Min(f.W - 1, Math.Max(0, (int)(u * sx))), cy = Math.Min(f.H - 1, Math.Max(0, (int)(t * sy)));
                                int c = cy * stride + cx * 3;
                                float m = o.R == 0 && o.G == 0 && o.B == 0 ? 1f : Math.Max(0.05f, wt / sum);
                                o.B = (byte)(o.B + (color[c] - o.B) * m + 0.5f);
                                o.G = (byte)(o.G + (color[c + 1] - o.G) * m + 0.5f);
                                o.R = (byte)(o.R + (color[c + 2] - o.R) * m + 0.5f);
                            }
                            o.W = Math.Min(sum, 200f);
                        }
            });
        }

        /// Surface nets: одна вершина на комірку, через яку проходить поверхня.
        void Extract()
        {
            float vs = VoxelSize, minW = 1.2f;
            var index = new Dictionary<Id, int[]>(blocks.Count);
            int[] ox = { 0, 1, 0, 1, 0, 1, 0, 1 }, oy = { 0, 0, 1, 1, 0, 0, 1, 1 }, oz = { 0, 0, 0, 0, 1, 1, 1, 1 };
            int[] ea = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 }, eb = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };
            var near = new Voxel[8][];
            var c = new Voxel[8];
            foreach (var b in blocks)
            {
                for (int m = 0; m < 8; m++) blocks.TryGetValue(new Id(b.Key.X + ox[m], b.Key.Y + oy[m], b.Key.Z + oz[m]), out near[m]);
                int[] ids = null;
                for (int k = 0, n = 0; k < N; k++)
                    for (int j = 0; j < N; j++)
                        for (int i = 0; i < N; i++, n++)
                        {
                            int neg = 0; bool ok = true;
                            for (int m = 0; m < 8 && ok; m++)
                            {
                                int x = i + ox[m], y = j + oy[m], z = k + oz[m];
                                var src = near[(x == N ? 1 : 0) | (y == N ? 2 : 0) | (z == N ? 4 : 0)];
                                if (src == null) { ok = false; break; }
                                c[m] = src[(z % N) * N * N + (y % N) * N + x % N];
                                if (c[m].W < minW) ok = false; else if (c[m].D < 0) neg++;
                            }
                            if (!ok || neg == 0 || neg == 8) continue;
                            float px = 0, py = 0, pz = 0, cr = 0, cg = 0, cb = 0; int cross = 0;
                            for (int e = 0; e < 12; e++)
                            {
                                var p = c[ea[e]]; var q = c[eb[e]];
                                if ((p.D < 0) == (q.D < 0)) continue;
                                float t = p.D / (p.D - q.D);
                                px += ox[ea[e]] + t * (ox[eb[e]] - ox[ea[e]]);
                                py += oy[ea[e]] + t * (oy[eb[e]] - oy[ea[e]]);
                                pz += oz[ea[e]] + t * (oz[eb[e]] - oz[ea[e]]);
                                cr += p.R + t * (q.R - p.R); cg += p.G + t * (q.G - p.G); cb += p.B + t * (q.B - p.B);
                                cross++;
                            }
                            if (ids == null) index[b.Key] = ids = new int[N * N * N];
                            ids[n] = Pos.Count / 3 + 1;
                            Pos.Add((b.Key.X * N + i + px / cross) * vs);
                            Pos.Add((b.Key.Y * N + j + py / cross) * vs);
                            Pos.Add((b.Key.Z * N + k + pz / cross) * vs);
                            Col.Add((byte)(cr / cross)); Col.Add((byte)(cg / cross)); Col.Add((byte)(cb / cross));
                        }
            }
            int Floor(int a) => a >= 0 ? a / N : (a - N + 1) / N;
            int Vertex(int x, int y, int z)
            {
                var id = new Id(Floor(x), Floor(y), Floor(z));
                if (!index.TryGetValue(id, out var ids)) return 0;
                return ids[(z - id.Z * N) * N * N + (y - id.Y * N) * N + x - id.X * N];
            }
            Voxel At(int x, int y, int z)
            {
                var id = new Id(Floor(x), Floor(y), Floor(z));
                return blocks.TryGetValue(id, out var v) ? v[(z - id.Z * N) * N * N + (y - id.Y * N) * N + x - id.X * N] : default;
            }
            foreach (var b in index)
                for (int k = 0, n = 0; k < N; k++)
                    for (int j = 0; j < N; j++)
                        for (int i = 0; i < N; i++, n++)
                        {
                            int d = b.Value[n];
                            if (d == 0) continue;
                            int x = b.Key.X * N + i, y = b.Key.Y * N + j, z = b.Key.Z * N + k;
                            bool s0 = At(x, y, z).D < 0;
                            void Quad(bool s1, int v1, int v2, int v3)
                            {
                                if (s0 == s1 || v1 == 0 || v2 == 0 || v3 == 0) return;
                                int a = d - 1, p = v1 - 1, q = v2 - 1, r = v3 - 1;
                                Tri.AddRange(s0 ? new[] { a, p, q, a, q, r } : new[] { a, q, p, a, r, q });
                            }
                            Quad(At(x + 1, y, z).D < 0, Vertex(x, y - 1, z), Vertex(x, y - 1, z - 1), Vertex(x, y, z - 1));
                            Quad(At(x, y + 1, z).D < 0, Vertex(x, y, z - 1), Vertex(x - 1, y, z - 1), Vertex(x - 1, y, z));
                            Quad(At(x, y, z + 1).D < 0, Vertex(x - 1, y, z), Vertex(x - 1, y - 1, z), Vertex(x, y - 1, z));
                        }
            blocks.Clear();
        }

        /// Прибирає дрібні клаптики, що висять у повітрі, і вершини без граней.
        void Clean()
        {
            int n = Pos.Count / 3;
            var root = Enumerable.Range(0, n).ToArray();
            int Find(int a) { while (root[a] != a) a = root[a] = root[root[a]]; return a; }
            for (int i = 0; i < Tri.Count; i += 3) { root[Find(Tri[i])] = Find(Tri[i + 1]); root[Find(Tri[i + 1])] = Find(Tri[i + 2]); }
            var size = new int[n];
            for (int i = 0; i < Tri.Count; i += 3) size[Find(Tri[i])]++;
            int min = Math.Max(150, n == 0 ? 0 : size.Max() / 500);
            var map = new int[n];
            var tri = new List<int>(Tri.Count); var pos = new List<float>(Pos.Count); var col = new List<byte>(Col.Count);
            for (int i = 0; i < Tri.Count; i += 3)
            {
                if (size[Find(Tri[i])] < min) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = Tri[i + k];
                    if (map[v] == 0)
                    {
                        for (int c = 0; c < 3; c++) { pos.Add(Pos[v * 3 + c]); col.Add(Col[v * 3 + c]); }
                        map[v] = pos.Count / 3;
                    }
                    tri.Add(map[v] - 1);
                }
            }
            Tri = tri;
            Pos.Clear(); Pos.AddRange(pos); Col.Clear(); Col.AddRange(col);
        }

        /// PLY з кольором для Blender: метри, вісь Z вгору.
        public void WritePly(string path)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(Encoding.ASCII.GetBytes($"ply\nformat binary_little_endian 1.0\nelement vertex {Pos.Count / 3}\n"
                    + "property float x\nproperty float y\nproperty float z\nproperty uchar red\nproperty uchar green\nproperty uchar blue\n"
                    + $"element face {Tri.Count / 3}\nproperty list uchar int vertex_indices\nend_header\n"));
                for (int i = 0; i < Pos.Count; i += 3)
                {
                    w.Write(Pos[i]); w.Write(-Pos[i + 2]); w.Write(Pos[i + 1]);
                    w.Write(Col[i]); w.Write(Col[i + 1]); w.Write(Col[i + 2]);
                }
                for (int i = 0; i < Tri.Count; i += 3) { w.Write((byte)3); w.Write(Tri[i]); w.Write(Tri[i + 1]); w.Write(Tri[i + 2]); }
            }
        }

        /// STL у міліметрах для друку.
        public void WriteStl(string path)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(new byte[80]); w.Write(Tri.Count / 3);
                for (int i = 0; i < Tri.Count; i += 3)
                {
                    w.Write(0f); w.Write(0f); w.Write(0f);
                    for (int k = 0; k < 3; k++)
                    {
                        int v = Tri[i + k] * 3;
                        w.Write(Pos[v] * 1000); w.Write(-Pos[v + 2] * 1000); w.Write(Pos[v + 1] * 1000);
                    }
                    w.Write((short)0);
                }
            }
        }

        /// Обробляє запис і кладе моделі поруч. Файл .ply з'являється останнім.
        public static void Process(string file, Action<int> progress)
        {
            var f = new Fusion();
            f.Run(file, progress);
            var dir = Path.GetDirectoryName(file);
            f.WriteStl(Path.Combine(dir, "model.stl"));
            var tmp = Path.Combine(dir, "model.ply.part");
            f.WritePly(tmp);
            var ply = Path.Combine(dir, "model.ply");
            if (File.Exists(ply)) File.Delete(ply);
            File.Move(tmp, ply);
            progress(100);
        }

        // MARK: перевірка на уявній кулі над підлогою

        static bool Cast(double[] o, double[] d, out double t, out bool ball)
        {
            const double R = 0.25; ball = false; t = double.MaxValue;
            double b = o[0] * d[0] + (o[1] - 0.35) * d[1] + o[2] * d[2], a = d[0] * d[0] + d[1] * d[1] + d[2] * d[2];
            double c = o[0] * o[0] + (o[1] - 0.35) * (o[1] - 0.35) + o[2] * o[2] - R * R, q = b * b - a * c;
            if (q > 0 && (-b - Math.Sqrt(q)) / a > 0) { t = (-b - Math.Sqrt(q)) / a; ball = true; }
            if (d[1] < 0 && -o[1] / d[1] < t) { t = -o[1] / d[1]; ball = false; }
            return t < 5;
        }

        public static string SelfTest(string dir)
        {
            var file = Path.Combine(dir, "test.s3d");
            var rnd = new Random(3);
            using (var w = new BinaryWriter(File.Create(file)))
            {
                w.Write(Encoding.ASCII.GetBytes("S3D1"));
                for (int s = 0; s < 60; s++)
                {
                    double a = s * Math.PI * 2 / 30, h = s < 30 ? 0.6 : 1.1;
                    double[] e = { Math.Cos(a), h, Math.Sin(a) };
                    double[] z = { e[0], e[1] - 0.3, e[2] };
                    double l = Math.Sqrt(z.Sum(q => q * q)); z = z.Select(q => q / l).ToArray();
                    double[] x = { z[2], 0, -z[0] };
                    l = Math.Sqrt(x.Sum(q => q * q)); x = x.Select(q => q / l).ToArray();
                    double[] y = { z[1] * x[2] - z[2] * x[1], z[2] * x[0] - z[0] * x[2], z[0] * x[1] - z[1] * x[0] };
                    foreach (var c in new[] { x, y, z }) { foreach (var v in c) w.Write((float)v); w.Write(0f); }
                    foreach (var v in e) w.Write((float)v); w.Write(1f);
                    const int W = 480, H = 360, D = 192, E = 144; const double F = 350;
                    w.Write((float)F); w.Write((float)F); w.Write(W / 2f); w.Write(H / 2f);
                    bool Ray(double u, double v, out double t, out bool ball)
                    {
                        double p = (u - W / 2.0) / F, q = -(v - H / 2.0) / F;
                        return Cast(e, new[] { x[0] * p + y[0] * q - z[0], x[1] * p + y[1] * q - z[1], x[2] * p + y[2] * q - z[2] }, out t, out ball);
                    }
                    byte[] jpeg;
                    using (var b = new Bitmap(W, H, PixelFormat.Format24bppRgb))
                    using (var m = new MemoryStream())
                    {
                        for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
                            b.SetPixel(i, j, Ray(i + .5, j + .5, out _, out bool ball) && ball ? Color.FromArgb(200, 40, 40) : Color.FromArgb(40, 60, 200));
                        b.Save(m, ImageFormat.Jpeg);
                        jpeg = m.ToArray();
                    }
                    w.Write(W); w.Write(H); w.Write(D); w.Write(E); w.Write(jpeg.Length); w.Write(jpeg);
                    for (int j = 0; j < E; j++) for (int i = 0; i < D; i++)
                        w.Write((ushort)(Ray((i + .5) * W / D, (j + .5) * H / E, out double t, out _) ? t * 1000 + rnd.NextDouble() * 8 - 4 : 0));
                    w.Write(Enumerable.Repeat((byte)2, D * E).ToArray());
                }
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Process(file, _ => { });
            var f = new Fusion(); f.Run(file, _ => { });
            double sum = 0, worst = 0; int n = 0, red = 0; long outward = 0, faces = 0;
            double[] V(int i) => new double[] { f.Pos[i * 3], f.Pos[i * 3 + 1] - 0.35, f.Pos[i * 3 + 2] };
            for (int i = 0; i < f.Pos.Count / 3; i++)
            {
                var p = V(i);
                double r = Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]);
                if (r > 0.3 || p[1] < -0.1) continue;
                double d = Math.Abs(r - 0.25); sum += d; worst = Math.Max(worst, d); n++;
                if (f.Col[i * 3] > 140 && f.Col[i * 3 + 2] < 110) red++;
            }
            for (int i = 0; i < f.Tri.Count; i += 3)
            {
                double[] a = V(f.Tri[i]), b = V(f.Tri[i + 1]), c = V(f.Tri[i + 2]);
                if (a[1] < -0.1 || Math.Sqrt(a.Sum(q => q * q)) > 0.3) continue;
                double ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
                faces++;
                if ((uy * vz - uz * vy) * a[0] + (uz * vx - ux * vz) * a[1] + (ux * vy - uy * vx) * a[2] > 0) outward++;
            }
            bool ok = n > 1000 && sum / n < 0.003 && red > n * 0.9 && outward > faces * 0.95 && File.Exists(Path.Combine(dir, "model.stl"));
            return $"{(ok ? "ok" : "FAIL")} куля: похибка {sum / Math.Max(1, n) * 1000:0.0} мм, найбільша {worst * 1000:0.0} мм, вершин {n}, колір {100 * red / Math.Max(1, n)}%, назовні {100 * outward / Math.Max(1, faces)}%, комірка {f.VoxelSize * 1000:0.0} мм, час {clock.Elapsed.TotalSeconds:0.0} с";
        }
    }
}
