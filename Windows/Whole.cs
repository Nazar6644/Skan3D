using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Skan3D
{
    /// Сцена з Blender цілою: усі предмети зі своїми формами й кольорами. Координати ті самі, що в кресленні, висота – від підлоги поверху.
    class Whole
    {
        public List<Solid> S = new List<Solid>();
        /// Файл, з якого прийшла сцена, і як його метри стали кресленням: x = X + K·x₀, y = Z + K·z₀, висота = K·y₀ − Y[поверх].
        public string From = ""; public double K = 1, X, Z; public Dictionary<int, double> Y = new Dictionary<int, double>();
        /// Обриси кімнат на мить імпорту: за ними видно, що в кресленні відтоді змінили.
        public List<(int id, int floor, P2[] p)> Rooms = new List<(int, int, P2[])>();
        public static string FileOf(string root, string project) => Path.Combine(root, "model " + Client.Safe(project) + ".vsm");
        /// Файл моделі поруч із файлом електрики.
        public static string Of(string electric) => Path.Combine(Path.GetDirectoryName(electric), Path.GetFileNameWithoutExtension(electric).Replace("elektryka ", "model ") + ".vsm");
        public void Save(string file)
        {
            var t = file + ".part"; using (var f = File.Create(t)) using (var z = new GZipStream(f, CompressionLevel.Optimal)) using (var w = new BinaryWriter(z, Encoding.UTF8))
            {
                w.Write("VSM1"); var tons = S.SelectMany(s => s.Tons ?? new Ton[0]).Distinct().ToList(); var no = tons.Select((x, i) => (x, i)).ToDictionary(q => q.x, q => q.i); w.Write(tons.Count); foreach (var x in tons) { var a = x.All; w.Write(a.Length); foreach (var v in a) w.Write(v); }
                w.Write(S.Count); foreach (var s in S) { w.Write(s.Name); w.Write(s.Group); w.Write(s.Note); w.Write((byte)s.Role); w.Write(s.Floor); foreach (var c in s.Color) w.Write(c); w.Write(s.Tons.Length); foreach (var x in s.Tons) w.Write(no[x]); w.Write(s.Count); var b = s.Box; foreach (var v in b) w.Write(v); w.Write(s.Skin); var q = new byte[s.V.Length * 2]; for (int i = 0; i < s.V.Length; i++) { int k = i % 3; float d = b[k + 3] - b[k]; int u = d < 1e-9f ? 0 : (int)Math.Round((s.V[i] - b[k]) / d * 65535); q[2 * i] = (byte)u; q[2 * i + 1] = (byte)(u >> 8); } w.Write(q); }
                w.Write(From ?? ""); w.Write(K); w.Write(X); w.Write(Z); w.Write(Y.Count); foreach (var y in Y) { w.Write(y.Key); w.Write(y.Value); } w.Write(Rooms.Count); foreach (var (id, fl, p) in Rooms) { w.Write(id); w.Write(fl); w.Write(p.Length); foreach (var c in p) { w.Write(c.X); w.Write(c.Y); } }
            }
            if (File.Exists(file)) File.Delete(file); File.Move(t, file);
        }
        public static Whole Load(string file)
        {
            using (var f = File.OpenRead(file)) using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var r = new BinaryReader(new BufferedStream(z, 1 << 16), Encoding.UTF8))
            {
                var mark = r.ReadString(); if (mark != "VSM1") throw new InvalidDataException("Модель новішого зразка: онови програму"); var tons = new Ton[r.ReadInt32()]; for (int i = 0; i < tons.Length; i++) { var a = new float[r.ReadInt32()]; for (int k = 0; k < a.Length; k++) a[k] = r.ReadSingle(); tons[i] = Ton.Of(a); }
                var o = new Whole(); int n = r.ReadInt32(); for (int i = 0; i < n; i++) { var s = new Solid { Name = r.ReadString(), Group = r.ReadString(), Note = r.ReadString(), Role = r.ReadByte(), Floor = r.ReadInt32(), Model = true, Color = new[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle() } }; s.Tons = new Ton[r.ReadInt32()]; for (int k = 0; k < s.Tons.Length; k++) s.Tons[k] = tons[r.ReadInt32()]; int c = r.ReadInt32(); var b = new float[6]; for (int k = 0; k < 6; k++) b[k] = r.ReadSingle(); s.Skin = r.ReadBytes(c); var q = r.ReadBytes(c * 18); var v = new float[c * 9]; for (int k = 0; k < v.Length; k++) { int m = k % 3; v[k] = b[m] + (b[m + 3] - b[m]) * (q[2 * k] | q[2 * k + 1] << 8) / 65535f; } s.V = v; o.S.Add(s); }
                o.From = r.ReadString(); o.K = r.ReadDouble(); o.X = r.ReadDouble(); o.Z = r.ReadDouble(); for (int k = r.ReadInt32(); k > 0; k--) { int key = r.ReadInt32(); o.Y[key] = r.ReadDouble(); } for (int k = r.ReadInt32(); k > 0; k--) { int id = r.ReadInt32(), fl = r.ReadInt32(); var p = new P2[r.ReadInt32()]; for (int i = 0; i < p.Length; i++) { double x = r.ReadDouble(); p[i] = new P2(x, r.ReadDouble()); } o.Rooms.Add((id, fl, p)); } return o;
            }
        }
        /// Запам'ятовує обриси кімнат, як вони є зараз: далі зміни рахуються від них.
        public void Sign(Draft plan) { Rooms = plan.Rooms.Where(r => r.Source != 0).Select(r => { r.Pose = null; return (r.Source, r.Floor, Enumerable.Range(0, r.N).Select(r.P).ToArray()); }).ToList(); }
        static bool Within(P2[] l, P2 q) { bool o = false; for (int i = 0, j = l.Length - 1; i < l.Length; j = i++) if (l[i].Y > q.Y != l[j].Y > q.Y && q.X < (l[j].X - l[i].X) * (q.Y - l[i].Y) / (l[j].Y - l[i].Y) + l[i].X) o = !o; return o; }
        static double Off(P2[] l, P2 q) { double best = 1e9; for (int i = 0; i < l.Length; i++) { P2 a = l[i], e = l[(i + 1) % l.Length] - a; double t = Math.Max(0, Math.Min(1, (q - a).Dot(e) / Math.Max(1e-9, e.Dot(e)))); best = Math.Min(best, (a + e * t - q).Length); } return best; }
        static P2 Mid(Solid s) { var b = s.Box; return new P2((b[0] + b[3]) / 2, (b[2] + b[5]) / 2); }
        Dictionary<Solid, int> home; int Home(Solid s)
        {
            if (home == null) { home = new Dictionary<Solid, int>(); foreach (var x in S) { var c = Mid(x); var at = Rooms.Where(r => r.floor == x.Floor).ToList(); int id = at.Where(r => Within(r.p, c)).Select(r => r.id).FirstOrDefault(); if (id == 0) { var n = at.OrderBy(r => Off(r.p, c)).FirstOrDefault(); if (n.p != null && Off(n.p, c) < 0.6) id = n.id; } home[x] = id; } } return home[s];
        }
        static double area0(P2[] p) { double a = 0; for (int i = 0; i < p.Length; i++) a += p[i].Cross(p[(i + 1) % p.Length]); return a; }
        static bool Flat(Solid s) { var b = s.Box; return s.Role == 0 && b[4] - b[1] < 0.2 && b[4] < 0.12 && (b[3] - b[0]) * (b[5] - b[2]) > 1.5; }
        /// Вирізає з плоского предмета те, що лежить над трикутниками плану.
        static Solid Clip(Solid s, List<P2[]> area)
        {
            var v = new List<float>(); var skin = new List<byte>(); for (int i = 0; i < s.Count; i++) foreach (var t in area)
                {
                    var p = new List<(double x, double y, double z)>(); for (int k = 0; k < 3; k++) { int a = i * 9 + k * 3; p.Add((s.V[a], s.V[a + 1], s.V[a + 2])); } for (int e = 0; e < 3 && p.Count > 2; e++) { P2 a = t[e], u = t[(e + 1) % 3] - a; double Side((double x, double y, double z) q) => u.Cross(new P2(q.x, q.z) - a); var o = new List<(double, double, double)>(); for (int k = 0; k < p.Count; k++) { var q = p[k]; var w = p[(k + 1) % p.Count]; double f = Side(q), g = Side(w); if (f >= 0) o.Add(q); if (f >= 0 != g >= 0) { double h = f / (f - g); o.Add((q.x + (w.x - q.x) * h, q.y + (w.y - q.y) * h, q.z + (w.z - q.z) * h)); } } p = o; }
                    for (int k = 1; k + 1 < p.Count; k++) { foreach (var q in new[] { p[0], p[k], p[k + 1] }) { v.Add((float)q.x); v.Add((float)q.y); v.Add((float)q.z); } skin.Add(s.Skin[i]); }
                }
            return new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = v.ToArray(), Color = s.Color, Tons = s.Tons, Skin = skin.ToArray(), Role = s.Role, Floor = s.Floor, Model = true };
        }
        /// Сцена такою, як тепер креслення. Shell – поверхи, де стіни, двері й вікна лишаються з файлу. Extra – теки кімнат, стіни яких треба добудувати з креслення.
        public class Now { public List<Solid> S = new List<Solid>(); public HashSet<int> Shell = new HashSet<int>(); public HashSet<string> Extra = new HashSet<string>(); public HashSet<string> Seen = new HashSet<string>(); /// Нічого не змінено: сцену можна брати з файлу як є.
            public bool Pure; }
        public static string Key(Draft plan) => plan == null ? "" : string.Join(";", plan.Rooms.Where(r => !r.Yard).Select(r => r.Source + "," + r.Floor + "," + r.Dir + "," + (r.Pose == null ? "" : string.Join(" ", r.Pose.Select(x => x.ToString("0.####")))) + "," + string.Join(" ", r.Pts.Select(x => x.ToString("0.###")))));
        public Now Of(Draft plan)
        {
            var o = new Now(); if (plan == null) return o; var rooms = plan.Rooms.Where(r => !r.Yard).ToList(); foreach (var r in rooms) if (r.Source != 0 && Rooms.Any(q => q.id == r.Source)) o.Seen.Add(r.Dir); bool pure = true;
            bool Same(DraftRoom r, P2[] p) { if (r.N != p.Length) return false; for (int i = 0; i < p.Length; i++) { var q = r.Posed(p[i]); if (!Enumerable.Range(0, r.N).Any(k => (r.P(k) - q).Length < 0.004)) return false; } return true; }
            // Поверх не чіпали: кожна кімната з файлу є рівно одна, на своєму місці й тієї самої форми. Нові кімнати поруч цьому не заважають.
            foreach (int f in Rooms.Select(r => r.floor).Concat(S.Select(s => s.Floor)).Distinct()) { var mine = Rooms.Where(r => r.floor == f).ToList(); if (mine.Count > 0 && mine.All(q => { var l = rooms.Where(r => r.Source == q.id).ToList(); return l.Count == 1 && l[0].Floor == f && l[0].Pose == null && Same(l[0], q.p); }) || mine.Count == 0 && !rooms.Any(r => r.Floor == f)) { o.Shell.Add(f); o.S.AddRange(S.Where(s => s.Floor == f)); } else pure = false; }
            foreach (var r in rooms)
            {
                var src = Rooms.FirstOrDefault(q => q.id == r.Source); if (r.Source == 0 || src.p == null) { o.Extra.Add(r.Dir); pure = false; continue; } if (o.Shell.Contains(src.floor)) continue; o.Extra.Add(r.Dir); bool same = Same(r, src.p); var now = Enumerable.Range(0, r.N).Select(r.P).ToArray(); var m = r.Pose;
                // Одна підлога часто лежить під кількома кімнатами: кожна забирає свій шматок.
                var back = now.Select(r.Unposed).ToArray(); if (area0(back) < 0) Array.Reverse(back); var cut = Model3.Fan(back).Select(t => new[] { back[t.Item1], back[t.Item2], back[t.Item3] }).ToList(); double x0 = back.Min(p => p.X), x1 = back.Max(p => p.X), z0 = back.Min(p => p.Y), z1 = back.Max(p => p.Y);
                foreach (var s0 in S.Where(s => s.Floor == src.floor && s.Role != 1 && (Flat(s) ? s.Box[0] < x1 && s.Box[3] > x0 && s.Box[2] < z1 && s.Box[5] > z0 : Home(s) == src.id)))
                {
                    var s = s0; if (Flat(s)) { s = Clip(s, cut); if (s.Count == 0) continue; } else if (!same) { var c = r.Posed(Mid(s)); if (!Within(now, c) && !(s.Role != 0 && Off(now, c) < 0.25)) continue; } var v = s.V; if (m != null) { v = (float[])v.Clone(); for (int i = 0; i < v.Length; i += 3) { double x = v[i], z = v[i + 2]; v[i] = (float)(m[0] * x + m[1] * z + m[4]); v[i + 2] = (float)(m[2] * x + m[3] * z + m[5]); } }
                    o.S.Add(m == null && r.Floor == s.Floor && s == s0 ? s : new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = v, Color = s.Color, Tons = s.Tons, Skin = s.Skin, Role = s.Role, Floor = r.Floor, Model = true });
                }
            }
            o.Pure = pure; return o;
        }
        /// Вид згори на один поверх: без стелі й того, що під нею. cut – стіни зрізано на цій висоті; 0 – стін і дверей немає.
        public (Bitmap b, RectangleF at) Top(int floor, double cut, float per, float max = 9) => Top(S, floor, cut, per, max);
        public static (Bitmap b, RectangleF at) Top(List<Solid> all, int floor, double cut, float per, float max = 9)
        {
            var l = all.Where(s => s.Floor == floor && s.Role != 2 && (s.Role == 0 ? s.Box[1] < 1.45f : s.Role == 3 ? s.Box[1] < 1 : cut > 0)).ToList(); if (l.Count == 0) return (null, RectangleF.Empty); float x0 = l.Min(s => s.Box[0]), z0 = l.Min(s => s.Box[2]), x1 = l.Max(s => s.Box[3]), z1 = l.Max(s => s.Box[5]); while ((x1 - x0) * per * (z1 - z0) * per > max * 1e6f) per *= 0.9f; int w = Math.Max(1, (int)((x1 - x0) * per)), h = Math.Max(1, (int)((z1 - z0) * per)); var p = new Painter(); p.Set(l, cut > 0 ? cut : 1.25); return (p.Top(w, h, x0, z0, per), new RectangleF(x0, z0, x1 - x0, z1 - z0));
        }
    }

    /// Малює сотні тисяч трикутників на процесорі: спершу всі ядра рахують проєкцію, потім кожне зафарбовує свої смуги.
    class Painter
    {
        float[] v = new float[0], nor = new float[0]; int[] own = new int[0]; Ton[] ton = new Ton[0]; byte[] kind = new byte[0]; int n; List<Solid> all = new List<Solid>(); int[] from = new int[0];
        public List<Solid> All => all; public Func<Solid, int> Look; /// 0 – сховати, 1 – блідий, 2 – звичайний.
        public void Set(List<Solid> l, double cut)
        {
            if (cut > 0) l = l.Where(s => s.Role == 0 || s.Box[1] - s.Lift < cut).ToList(); all = l; var parts = new (float[] v, Ton[] t, byte[] k)[l.Count]; Parallel.For(0, l.Count, i => parts[i] = Ready(l[i], (float)cut)); from = new int[l.Count + 1]; for (int i = 0; i < l.Count; i++) from[i + 1] = from[i] + parts[i].v.Length / 9; n = from[l.Count]; v = new float[n * 9]; nor = new float[n * 3]; own = new int[n]; ton = new Ton[n]; kind = new byte[n];
            Parallel.For(0, l.Count, i => { var p = parts[i]; int a = from[i]; Array.Copy(p.v, 0, v, a * 9, p.v.Length); for (int k = 0; k < p.v.Length / 9; k++) { int j = (a + k) * 9; double ax = v[j + 3] - v[j], ay = v[j + 4] - v[j + 1], az = v[j + 5] - v[j + 2], bx = v[j + 6] - v[j], by = v[j + 7] - v[j + 1], bz = v[j + 8] - v[j + 2], nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx, q = Math.Sqrt(nx * nx + ny * ny + nz * nz); if (q > 1e-14) { nor[(a + k) * 3] = (float)(nx / q); nor[(a + k) * 3 + 1] = (float)(ny / q); nor[(a + k) * 3 + 2] = (float)(nz / q); } own[a + k] = i; ton[a + k] = p.t[k]; kind[a + k] = p.k[k]; } });
        }
        /// Зрізає стіни на висоті cut; kind 1 – трикутник зрізаної стіни: її нутро видно як заштрихований переріз.
        static (float[], Ton[], byte[]) Ready(Solid s, float cut)
        {
            var one = s.Tons == null || s.Tons.Length == 0 ? new Ton { R = s.Color[0], G = s.Color[1], B = s.Color[2], A = s.Color.Length > 3 ? s.Color[3] : 1 } : null; int c = s.Count; Ton At(int i) => one ?? s.Tons[Math.Min(s.Skin[i], s.Tons.Length - 1)]; cut += s.Lift; bool slice = (s.Role == 1 || s.Role == 3) && cut > s.Lift && s.Box[4] > cut; byte k0 = (byte)(slice ? 1 : 0);
            if (!slice) { var t = new Ton[c]; for (int i = 0; i < c; i++) t[i] = At(i); return (s.V, t, new byte[c]); } var o = new List<float>(); var tt = new List<Ton>(); for (int i = 0; i < c; i++) { var p = new List<float[]>(); for (int k = 0; k < 3; k++) { int a = i * 9 + k * 3, b = i * 9 + (k + 1) % 3 * 3; float ya = s.V[a + 1], yb = s.V[b + 1]; if (ya <= cut) p.Add(new[] { s.V[a], ya, s.V[a + 2] }); if (ya <= cut != yb <= cut) { float q = (cut - ya) / (yb - ya); p.Add(new[] { s.V[a] + (s.V[b] - s.V[a]) * q, cut, s.V[a + 2] + (s.V[b + 2] - s.V[a + 2]) * q }); } } for (int k = 1; k + 1 < p.Count; k++) { o.AddRange(p[0]); o.AddRange(p[k]); o.AddRange(p[k + 1]); tt.Add(At(i)); } } if (Cap(s, cut) is List<float> lid && lid.Count > 0) { o.AddRange(lid); for (int i = 0; i < lid.Count / 9; i++) tt.Add(cap); } return (o.ToArray(), tt.ToArray(), Enumerable.Repeat(k0, tt.Count).ToArray());
        }

        static readonly Ton cap = new Ton { R = 0.036f, G = 0.058f, B = 0.062f };
        /// Кришка зрізаної стіни: переріз ділимо на смуги між сусідніми кутами й зафарбовуємо те, що всередині.
        static List<float> Cap(Solid s, float cut)
        {
            var seg = new List<(double ax, double az, double bx, double bz)>(); float y = cut + 0.00013f; for (int i = 0; i < s.V.Length; i += 9) { var p = new List<(double, double)>(); for (int k = 0; k < 3; k++) { int a = i + k * 3, b = i + (k + 1) % 3 * 3; double ya = s.V[a + 1] - y, yb = s.V[b + 1] - y; if (ya <= 0 == yb <= 0) continue; double t = ya / (ya - yb); p.Add((s.V[a] + (s.V[b] - s.V[a]) * t, s.V[a + 2] + (s.V[b + 2] - s.V[a + 2]) * t)); } if (p.Count == 2) seg.Add((p[0].Item1, p[0].Item2, p[1].Item1, p[1].Item2)); } if (seg.Count < 2 || seg.Count > 6000) return null;
            // Стіни з нашого експорту стикуються без торців, тож смуги рахуємо в обох напрямках і беремо ті, що накрили більше.
            List<float> Lay(List<(double ax, double az, double bx, double bz)> seg0, bool turn, out double area)
            {
                var zs = seg0.SelectMany(q => new[] { q.az, q.bz }).Select(z => Math.Round(z, 4)).Distinct().OrderBy(z => z).ToList(); var o = new List<float>(); float top = cut - 0.0002f; double sum = 0; void V(double x, double z) { o.Add((float)(turn ? z : x)); o.Add(top); o.Add((float)(turn ? x : z)); } for (int i = 0; i + 1 < zs.Count; i++) { double z0 = zs[i], z1 = zs[i + 1], m = (z0 + z1) / 2; if (z1 - z0 < 0.0005) continue; z0 -= 0.0004; z1 += 0.0004; double X((double ax, double az, double bx, double bz) q, double z) => q.ax + (q.bx - q.ax) * (z - q.az) / (q.bz - q.az); var on = seg0.Where(q => q.az <= m != q.bz <= m).OrderBy(q => X(q, m)).ToList(); for (int k = 0; k + 1 < on.Count; k += 2) { double a0 = X(on[k], z0), a1 = X(on[k], z1), b0 = X(on[k + 1], z0), b1 = X(on[k + 1], z1); sum += (z1 - z0) * (Math.Abs(b0 - a0) + Math.Abs(b1 - a1)) / 2; V(a0, z0); V(a1, z1); V(b1, z1); V(a0, z0); V(b1, z1); V(b0, z0); } } area = sum; return o;
            }
            var one = Lay(seg, false, out double s1); var two = Lay(seg.Select(q => (q.az, q.ax, q.bz, q.bx)).ToList(), true, out double s2); return s2 > s1 * 1.05 ? two : one;
        }

        /// Камера: око, праворуч, угору, уперед, фокус. flat – вид згори без перспективи: px = (x − X0)·K.
        struct Eye { public double ox, oy, oz, rx, rz, ux, uy, uz, dx, dy, dz, f; public bool flat; public double X0, Z0, K; }
        class Bag { public List<float> p = new List<float>(); public List<int> t = new List<int>(); public List<int>[] band; }
        const int High = 24;
        void Run(int w, int h, Eye e, int[] c, float[] z, int[] id)
        {
            int cores = Math.Max(1, Environment.ProcessorCount), bands = (h + High - 1) / High, jobs = Math.Min(64, Math.Max(1, cores * 4)); var look = all.Select(s => Look?.Invoke(s) ?? 2).ToArray(); double cx = w / 2.0, cy = h / 2.0;
            // Предмет, що на екрані менший за піксель або стоїть поза кадром, пропускаємо цілим.
            Parallel.For(0, all.Count, i => { if (look[i] == 0 || e.flat) return; var b = all[i].Box; double mx = (b[0] + b[3]) / 2, my = (b[1] + b[4]) / 2, mz = (b[2] + b[5]) / 2, r = Math.Sqrt((b[3] - b[0]) * (b[3] - b[0]) + (b[4] - b[1]) * (b[4] - b[1]) + (b[5] - b[2]) * (b[5] - b[2])) / 2, far = (mx - e.ox) * e.dx + (my - e.oy) * e.dy + (mz - e.oz) * e.dz; if (far < -r) { look[i] = 0; return; } if (far > r + 0.2) { double k = e.f / (far - r); if (r * k < 0.7) { look[i] = 0; return; } double sx = ((mx - e.ox) * e.rx + (mz - e.oz) * e.rz) * e.f / far, sy = ((mx - e.ox) * e.ux + (my - e.oy) * e.uy + (mz - e.oz) * e.uz) * e.f / far; if (Math.Abs(sx) - r * k * 1.5 > cx || Math.Abs(sy) - r * k * 1.5 > cy) look[i] = 0; } });
            foreach (bool glass in new[] { false, true })
            {
                var bags = new Bag[jobs]; Parallel.For(0, jobs, j =>
                {
                    var g = new Bag { band = new List<int>[bands] }; bags[j] = g; int a = (int)((long)n * j / jobs), b = (int)((long)n * (j + 1) / jobs); for (int t = a; t < b; t++)
                    {
                        if (look[own[t]] == 0) { int next = from[own[t] + 1]; if (next > t + 1) t = Math.Min(b, next) - 1; continue; } if (ton[t].A < 0.95f != glass) continue; int q = t * 9; float x0, y0, z0, x1, y1, z1, x2, y2, z2;
                        if (e.flat) { x0 = (float)((v[q] - e.X0) * e.K); y0 = (float)((v[q + 2] - e.Z0) * e.K); z0 = -v[q + 1]; x1 = (float)((v[q + 3] - e.X0) * e.K); y1 = (float)((v[q + 5] - e.Z0) * e.K); z1 = -v[q + 4]; x2 = (float)((v[q + 6] - e.X0) * e.K); y2 = (float)((v[q + 8] - e.Z0) * e.K); z2 = -v[q + 7]; }
                        else
                        {
                            double ax = v[q] - e.ox, ay = v[q + 1] - e.oy, az = v[q + 2] - e.oz, fa = ax * e.dx + ay * e.dy + az * e.dz; if (fa < 0.12) continue; double bx = v[q + 3] - e.ox, by = v[q + 4] - e.oy, bz = v[q + 5] - e.oz, fb = bx * e.dx + by * e.dy + bz * e.dz; if (fb < 0.12) continue; double dx = v[q + 6] - e.ox, dy = v[q + 7] - e.oy, dz = v[q + 8] - e.oz, fd = dx * e.dx + dy * e.dy + dz * e.dz; if (fd < 0.12) continue;
                            x0 = (float)(cx + (ax * e.rx + az * e.rz) * e.f / fa); y0 = (float)(cy - (ax * e.ux + ay * e.uy + az * e.uz) * e.f / fa); z0 = (float)(-1 / fa); x1 = (float)(cx + (bx * e.rx + bz * e.rz) * e.f / fb); y1 = (float)(cy - (bx * e.ux + by * e.uy + bz * e.uz) * e.f / fb); z1 = (float)(-1 / fb); x2 = (float)(cx + (dx * e.rx + dz * e.rz) * e.f / fd); y2 = (float)(cy - (dx * e.ux + dy * e.uy + dz * e.uz) * e.f / fd); z2 = (float)(-1 / fd);
                        }
                        float lx = Math.Min(x0, Math.Min(x1, x2)), hx = Math.Max(x0, Math.Max(x1, x2)), ly = Math.Min(y0, Math.Min(y1, y2)), hy = Math.Max(y0, Math.Max(y1, y2)); if (hx < 0 || hy < 0 || lx >= w || ly >= h || Math.Ceiling(lx - 0.5f) > Math.Floor(hx - 0.5f) || Math.Ceiling(ly - 0.5f) > Math.Floor(hy - 0.5f)) continue; int at = g.t.Count; g.t.Add(t); g.p.Add(x0); g.p.Add(y0); g.p.Add(z0); g.p.Add(x1); g.p.Add(y1); g.p.Add(z1); g.p.Add(x2); g.p.Add(y2); g.p.Add(z2);
                        int b0 = Math.Max(0, (int)ly / High), b1 = Math.Min(bands - 1, (int)Math.Min(hy, h) / High); for (int k = b0; k <= b1; k++) (g.band[k] ?? (g.band[k] = new List<int>())).Add(at);
                    }
                });
                Parallel.For(0, bands, k => { foreach (var g in bags) { var l = g.band[k]; if (l != null) foreach (int i in l) Fill(g, i, k * High, Math.Min(h, (k + 1) * High) - 1, w, h, e, c, z, id, look, glass); } });
            }
        }
        static readonly byte[] gamma = Enumerable.Range(0, 1025).Select(i => (byte)Math.Round(255 * Math.Pow(i / 1024.0, 1 / 2.2))).ToArray(); static int G(double x) => gamma[(int)(Math.Max(0, Math.Min(1, x)) * 1024)];
        void Fill(Bag g, int i, int Y0, int Y1, int w, int h, Eye e, int[] c, float[] z, int[] id, int[] look, bool glass)
        {
            int q = i * 9, t = g.t[i]; var p = g.p; float x0 = p[q], y0 = p[q + 1], z0 = p[q + 2], x1 = p[q + 3], y1 = p[q + 4], z1 = p[q + 5], x2 = p[q + 6], y2 = p[q + 7], z2 = p[q + 8], area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0); if (Math.Abs(area) < 1e-5f) return; int ax = Math.Max(0, (int)Math.Ceiling(Math.Min(x0, Math.Min(x1, x2)) - 0.5f)), bx = Math.Min(w - 1, (int)Math.Floor(Math.Max(x0, Math.Max(x1, x2)) - 0.5f)), ay = Math.Max(Y0, (int)Math.Ceiling(Math.Min(y0, Math.Min(y1, y2)) - 0.5f)), by = Math.Min(Y1, (int)Math.Floor(Math.Max(y0, Math.Max(y1, y2)) - 0.5f)); if (ax > bx || ay > by) return;
            double nx = nor[t * 3], ny = nor[t * 3 + 1], nz = nor[t * 3 + 2]; int a = t * 9; bool back = e.flat ? ny < 0 : nx * (v[a] - e.ox) + ny * (v[a + 1] - e.oy) + nz * (v[a + 2] - e.oz) > 0; var m = ton[t]; bool pale = look[own[t]] == 1; if (back) { nx = -nx; ny = -ny; nz = -nz; } double li = 0.50 + 0.36 * Math.Max(0, ny) + 0.20 * Math.Max(0, nx * 0.55 + nz * 0.83) + 0.10 * Math.Max(0, -nx); li *= li * 1.25; int Tint(double r0, double g0, double b0) { double k = 1.15 * li, lift = 0.012 * li; int R = G(r0 * k + lift), Gr = G(g0 * k + lift), B = G(b0 * k + lift); if (pale) { R = R / 4 + 160; Gr = Gr / 4 + 162; B = B / 4 + 160; } return unchecked((int)0xff000000) | R << 16 | Gr << 8 | B; }
            int col = Tint(m.R, m.G, m.B), idn = own[t] + 1; bool pat = !pale && m.W > 0.01f && m.H > 0.01f; double nd = nx * v[a] + ny * v[a + 1] + nz * v[a + 2]; int seam = 0, other = 0; if (pat) { seam = Tint(m.Rs, m.Gs, m.Bs); other = Tint(m.R2, m.G2, m.B2); } double inv = 1 / (double)area; bool lie = Math.Abs(ny) > 0.7;
            for (int y = ay; y <= by; y++)
            {
                double fy = y + 0.5; double e0 = ((x1 - (ax + 0.5)) * (y2 - fy) - (x2 - (ax + 0.5)) * (y1 - fy)) * inv, e1 = ((x2 - (ax + 0.5)) * (y0 - fy) - (x0 - (ax + 0.5)) * (y2 - fy)) * inv, s0 = (y1 - (double)y2) * inv, s1 = (y2 - (double)y0) * inv; int row = y * w;
                for (int x = ax; x <= bx; x++, e0 += s0, e1 += s1)
                {
                    double e2 = 1 - e0 - e1; if (e0 < -1e-7 || e1 < -1e-7 || e2 < -1e-7) continue; float d = (float)(e0 * z0 + e1 * z1 + e2 * z2); int k = row + x; if (d >= z[k]) continue; if (glass) { int o = c[k]; if (o == 0) continue; int al = (int)(m.A * 256), ia = 256 - al; c[k] = unchecked((int)0xff000000) | ((o >> 16 & 255) * ia + (col >> 16 & 255) * al) / 256 << 16 | ((o >> 8 & 255) * ia + (col >> 8 & 255) * al) / 256 << 8 | ((o & 255) * ia + (col & 255) * al) / 256; continue; }
                    z[k] = d; id[k] = idn; if (!pat) { c[k] = col; continue; }
                    // Плитка й дошки: місце точки в кімнаті, далі – який ряд, яка плитка й чи не шов.
                    double X, Y, Z, pix; if (e.flat) { X = e.X0 + (x + 0.5) / e.K; Z = e.Z0 + fy / e.K; Y = 0; pix = 1 / e.K; } else { double rx = e.dx * e.f + e.rx * (x + 0.5 - w / 2.0) - e.ux * (fy - h / 2.0), ry = e.dy * e.f - e.uy * (fy - h / 2.0), rz = e.dz * e.f + e.rz * (x + 0.5 - w / 2.0) - e.uz * (fy - h / 2.0), den = nx * rx + ny * ry + nz * rz; if (Math.Abs(den) < 1e-9) { c[k] = col; continue; } double s = (nd - nx * e.ox - ny * e.oy - nz * e.oz) / den; X = e.ox + rx * s; Y = e.oy + ry * s; Z = e.oz + rz * s; pix = s * 1.3; }
                    double U = lie ? X : Math.Abs(nx) > Math.Abs(nz) ? Z : X, V = lie ? -Z : Y; double rw = Math.Floor(V / m.H), off = ((long)rw & 1) == 0 ? m.Off * m.W : 0, br = Math.Floor((U + off) / m.W); double du = (U + off) - br * m.W, dv = V - rw * m.H; double edge = Math.Min(Math.Min(du, m.W - du), Math.Min(dv, m.H - dv)), wide = Math.Max(m.Seam, pix * 0.55); uint hs = unchecked((uint)((int)br * 73856093 ^ (int)rw * 19349663)); hs ^= hs >> 13; double mix = (hs % 97) / 96.0; int c0 = Blend(col, other, mix); if (edge < wide && pix < m.H * 0.4) c0 = Blend(c0, seam, Math.Min(1, 0.35 + m.Seam / pix)); c[k] = c0;
                }
            }
        }
        static int Blend(int a, int b, double t) { int k = (int)(t * 256), i = 256 - k; return unchecked((int)0xff000000) | ((a >> 16 & 255) * i + (b >> 16 & 255) * k) / 256 << 16 | ((a >> 8 & 255) * i + (b >> 8 & 255) * k) / 256 << 8 | ((a & 255) * i + (b & 255) * k) / 256; }
        static Bitmap Pic(int[] c, int w, int h, PixelFormat f) { var b = new Bitmap(w, h, f); var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, f); for (int y = 0; y < h; y++) Marshal.Copy(c, y * w, d.Scan0 + y * d.Stride, w); b.UnlockBits(d); return b; }

        /// Перспектива. ids – який предмет у кожній точці.
        public Bitmap View(int w, int h, double yaw, double pitch, double dist, (double x, double y, double z) aim, Color back, out int[] ids)
        {
            var c = new int[w * h]; var z = new float[w * h]; var id = new int[w * h]; int bg = back.ToArgb(); for (int i = 0; i < c.Length; i++) { c[i] = bg; z[i] = float.MaxValue; } double cy = Math.Cos(yaw), sy = Math.Sin(yaw), cp = Math.Cos(pitch), sp = Math.Sin(pitch); var e = new Eye { rx = cy, rz = -sy, dx = -sy * cp, dy = -sp, dz = -cy * cp, ux = -sy * sp, uy = cp, uz = -cy * sp, f = Math.Min(w, h * 1.5) * 1.15 }; e.ox = aim.x - e.dx * dist; e.oy = aim.y - e.dy * dist; e.oz = aim.z - e.dz * dist; Run(w, h, e, c, z, id); Crease(c, z, w, h); ids = id; return Pic(c, w, h, PixelFormat.Format32bppRgb);
        }
        /// М'яка темна межа там, де один предмет стоїть перед іншим: без неї білі речі зливаються.
        static void Crease(int[] c, float[] z, int w, int h)
        {
            var o = (int[])c.Clone(); Parallel.For(2, Math.Max(2, h - 2), y => { for (int x = 2; x < w - 2; x++) { int k = y * w + x; float d = z[k]; if (d > 1e9f) continue; float a = Math.Min(Math.Min(z[k - 2], z[k + 2]), Math.Min(z[k - 2 * w], z[k + 2 * w])); if (a > 1e9f) continue; /* d = −1/відстань: різниця в частках відстані. */ float gap = (d - a) / -a; if (gap < 0.012f) continue; int s = (int)(256 - 90 * Math.Min(1, gap / 0.06f)); int q = o[k]; c[k] = unchecked((int)0xff000000) | (q >> 16 & 255) * s / 256 << 16 | (q >> 8 & 255) * s / 256 << 8 | (q & 255) * s / 256; } });
        }
        /// Вид згори з тінями; де нічого немає – прозоро.
        public Bitmap Top(int w, int h, double x0, double z0, double per)
        {
            var c = new int[w * h]; var z = new float[w * h]; var id = new int[w * h]; for (int i = 0; i < z.Length; i++) z[i] = float.MaxValue; Run(w, h, new Eye { flat = true, X0 = x0, Z0 = z0, K = per }, c, z, id); var o = new int[w * h]; int far = (int)Math.Min(per * 0.45, 90); Parallel.For(0, h, y => { for (int x = 0; x < w; x++) { int k = y * w + x; if (c[k] == 0) continue; float me = -z[k]; double dark = 0; for (int s = 2; s < far; s += 2) { int a = x - s * 7 / 10, b = y - s * 7 / 10; if (a < 0 || b < 0) break; float up = z[b * w + a]; if (up > 1e9f) continue; if (-up - me > s / per * 1.5) { dark = 0.34 * (1 - (double)s / far * 0.55); break; } } int q = c[k], i = (int)(256 * (1 - dark)); o[k] = unchecked((int)0xff000000) | (q >> 16 & 255) * i / 256 << 16 | (q >> 8 & 255) * i / 256 << 8 | (q & 255) * i / 256; } }); return Pic(o, w, h, PixelFormat.Format32bppArgb);
        }
    }
}
