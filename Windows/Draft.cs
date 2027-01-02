using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Skan3D
{
    /// Двері чи вікно на кресленні. Edge – стіна, X – відступ від її лівого кута, якщо дивитися з кімнати. Slave – той самий отвір із боку сусідньої кімнати.
    class DraftHole { public int Id, Edge, Side; public double X, W, H, Bottom; public string Kind = "doors"; public bool Slave; public DraftHole Copy() => (DraftHole)MemberwiseClone(); }

    /// Меблі чи техніка, прийняті з тривимірної сцени: центр, розміри й напрям довшого боку.
    class DraftThing { public string Name = ""; public double X, Y, W, D, H, Low, Ux = 1, Uy; }

    /// Кімната чи двір, накреслені вручну. Pts – внутрішні кути за годинниковою стрілкою, пари x, y у метрах, спільні для всього проєкту.
    class DraftRoom
    {
        /// Товщина зовнішніх стін цього приміщення; 0 – як у проєкті.
        public double Outer; /// Source – номер кімнати в моделі Blender, з якої прийшла ця; 0 – накреслена тут. Pose – як її відтоді посунуто, повернуто чи віддзеркалено: x' = a·x + b·y + e, y' = c·x + d·y + f.
        public int Source; public double[] Pose; internal void Posed(double a, double b, double c, double d, double e, double f) { if (Source == 0) return; var p = Pose ?? new double[] { 1, 0, 0, 1, 0, 0 }; var q = new[] { a * p[0] + b * p[2], a * p[1] + b * p[3], c * p[0] + d * p[2], c * p[1] + d * p[3], a * p[4] + b * p[5] + e, c * p[4] + d * p[5] + f }; Pose = Math.Abs(q[0] - 1) + Math.Abs(q[1]) + Math.Abs(q[2]) + Math.Abs(q[3] - 1) < 1e-9 && Math.Abs(q[4]) < 1e-4 && Math.Abs(q[5]) < 1e-4 ? null : q; }
        internal P2 Posed(P2 p) => Pose == null ? p : new P2(Pose[0] * p.X + Pose[1] * p.Y + Pose[4], Pose[2] * p.X + Pose[3] * p.Y + Pose[5]);
        internal P2 Unposed(P2 p) { if (Pose == null) return p; double x = p.X - Pose[4], y = p.Y - Pose[5], d = Pose[0] * Pose[3] - Pose[1] * Pose[2]; return new P2((Pose[3] * x - Pose[1] * y) / d, (Pose[0] * y - Pose[2] * x) / d); }
        public int Id, Floor = 1, Split; public string Dir = "", At = "", Name = ""; public bool Yard; public double H = 2.7; public List<double> Pts = new List<double>(); public List<DraftHole> Holes = new List<DraftHole>(); public List<DraftThing> Things = new List<DraftThing>();
        internal int N => Pts.Count / 2; internal P2 P(int i) { i = (i % N + N) % N; return new P2(Pts[2 * i], Pts[2 * i + 1]); } internal void Put(int i, P2 p) { i = (i % N + N) % N; Pts[2 * i] = Math.Round(p.X, 4); Pts[2 * i + 1] = Math.Round(p.Y, 4); }
        internal int First => Room.First(Enumerable.Range(0, N).Select(i => (P(i), P(i + 1))).ToList()); internal int No(int e) => (e - First + N) % N + 1;
        internal double Len(int i) => (P(i + 1) - P(i)).Length; internal P2 U(int i) => (P(i + 1) - P(i)).Unit; internal double Signed { get { double s = 0; for (int i = 0; i < N; i++) s += P(i).Cross(P(i + 1)); return s / 2; } } internal double Area => Math.Abs(Signed);
        internal P2 Mid { get { double x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (int i = 0; i < N; i++) { var p = P(i); x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); y0 = Math.Min(y0, p.Y); y1 = Math.Max(y1, p.Y); } return new P2((x0 + x1) / 2, (y0 + y1) / 2); } }
        internal bool Inside(P2 q) { bool o = false; for (int i = 0, j = N - 1; i < N; j = i++) { P2 a = P(i), b = P(j); if (a.Y > q.Y != b.Y > q.Y && q.X < (b.X - a.X) * (q.Y - a.Y) / (b.Y - a.Y) + a.X) o = !o; } return o; }
        internal string Title => Name != "" ? Name : Yard ? "Двір" : "Кімната " + Id;
        internal void Move(P2 d) { for (int i = 0; i < N; i++) Put(i, P(i) + d); foreach (var t in Things) { t.X += d.X; t.Y += d.Y; } Posed(1, 0, 0, 1, d.X, d.Y); }
        /// Стіна зсувається вбік; якщо сусідня лежить на тій самій прямій, між ними з'являється уступ.
        internal int Push(int e, double d)
        {
            var u = U(e); var n = new P2(-u.Y, u.X) * d; bool Flat(int a, int b) => Math.Abs(U(a).Cross(U(b))) < 0.05; bool next = Flat(e, e + 1), prev = Flat(e, e - 1 + N); var a0 = P(e); var b0 = P(e + 1); int k = (e + 1) % N;
            if (next) { Insert(e, b0 + n); k = e + 1; } else Put(e + 1, b0 + n); if (prev) { if (e == 0) Insert(N - 1, a0, true); else { Insert(e - 1, a0, true); e++; } Put(e, a0 + n); } else Put(e, a0 + n); Trim(); return e;
        }
        /// Новий кут на стіні e; отвори лишаються на своїх місцях.
        internal void Insert(int e, P2 at, bool keep = false)
        {
            var a = P(e); double t = (at - a).Dot(U(e)); int i = e + 1; Pts.InsertRange(2 * i, new[] { Math.Round(at.X, 4), Math.Round(at.Y, 4) });
            foreach (var h in Holes) if (h.Edge > e) h.Edge++; else if (!keep && h.Edge == e && h.X > t - 0.001 && t > 0.01) { h.Edge++; h.X -= t; }
        }
        internal void Remove(int v) { if (N <= 3) return; v = (v % N + N) % N; int e = (v - 1 + N) % N; double add = Len(e); foreach (var h in Holes.Where(h => h.Edge == v)) { h.Edge = e; h.X += add; } Pts.RemoveRange(2 * v, 2); foreach (var h in Holes) if (h.Edge > v || h.Edge >= N) h.Edge = (h.Edge - 1 + N) % N; Trim(); }
        /// Довжина стіни: далі за годинниковою стрілкою зсуваються два кути, тож прямі кути лишаються прямими.
        internal void Resize(int e, double len) { var d = U(e) * (len - Len(e)); bool square = Math.Abs(U(e).Dot(U(e + 1))) < 0.05; Put(e + 1, P(e + 1) + d); if (square && N > 3) Put(e + 2, P(e + 2) + d); Trim(); }
        internal void Turn() { var c = Mid; for (int i = 0; i < N; i++) { var q = P(i) - c; Put(i, c + new P2(-q.Y, q.X)); } foreach (var t in Things) { var q = new P2(t.X, t.Y) - c; t.X = c.X - q.Y; t.Y = c.Y + q.X; double k = t.Ux; t.Ux = -t.Uy; t.Uy = k; } Posed(0, -1, 1, 0, c.X + c.Y, c.Y - c.X); }
        internal void Mirror()
        {
            var c = Mid; var p = Enumerable.Range(0, N).Select(i => new P2(2 * c.X - P(i).X, P(i).Y)).Reverse().ToList(); var len = Enumerable.Range(0, N).Select(Len).ToArray(); int n = N; for (int i = 0; i < n; i++) Put(i, p[i]);
            foreach (var h in Holes) { h.X = len[h.Edge] - h.X - h.W; h.Edge = (2 * n - 2 - h.Edge) % n; h.Side ^= 1; } foreach (var t in Things) { t.X = 2 * c.X - t.X; t.Ux = -t.Ux; } Posed(-1, 0, 0, 1, 2 * c.X, 0);
        }
        /// Отвори не вилазять за стіну.
        internal void Trim() { foreach (var h in Holes) { h.Edge = Math.Min(h.Edge, N - 1); double l = Len(h.Edge); h.W = Math.Max(0.3, Math.Min(h.W, Math.Max(0.3, l - 0.02))); h.X = Math.Round(Math.Max(0, Math.Min(l - h.W, h.X)), 4); } }
        internal void Order() { if (Signed >= 0) return; var p = Enumerable.Range(0, N).Select(P).Reverse().ToList(); for (int i = 0; i < p.Count; i++) Put(i, p[i]); }
    }

    /// Креслення проєкту: усі намальовані кімнати й підкладка. Лежить у розрахунку проєкту, тож кроки скасовуються разом з усім.
    class Draft
    {
        public List<DraftRoom> Rooms = new List<DraftRoom>(); public double Thick = 0.12, Outer, H = 2.7; public string Back = ""; public double BackX, BackY, BackW = 10; public int Last;
        static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = 200000000 }; public Draft Copy() => Js().Deserialize<Draft>(Js().Serialize(this)); public int Next() => ++Last;

        /// Товщина стіни там, де за нею немає сусідів.
        public double Shell(DraftRoom r) => r.Outer > 0 ? r.Outer : Light(r.Name) ? Math.Min(0.12, Outer > 0 ? Outer : Thick) : Outer > 0 ? Outer : Thick;
        /// Балкони й лоджії мають легкі зовнішні стінки, а не несучі.
        public static bool Light(string name) { name = (name ?? "").ToLower(); return name.Contains("балкон") || name.Contains("лоджі") || name.Contains("терас"); }
        /// Глибина стіни на відрізку: відстань до сусіднього приміщення або зовнішня товщина.
        public double Deep(DraftRoom r, int e, double x0, double x1)
        {
            var u = r.U(e); var n = new P2(u.Y, -u.X); var a = r.P(e); double best = 9; foreach (var q in Rooms.Where(q => q != r && q.Floor == r.Floor && !q.Yard)) for (int k = 0; k < q.N; k++) { if (q.U(k).Dot(u) > -0.98) continue; double s = (q.P(k) - a).Dot(u), t = (q.P(k + 1) - a).Dot(u), d = (q.P(k) - a).Dot(n); if (d < -0.02 || d > 0.66 || Math.Min(Math.Max(s, t), x1) - Math.Max(Math.Min(s, t), x0) < Math.Min(0.05, (x1 - x0) / 2)) continue; best = Math.Min(best, Math.Max(0.01, d)); } return best < 9 ? best : Shell(r);
        }
        /// Півширина смуги, якою малюємо стіни кімнати: сусідні смуги зливаються в одну суцільну стіну.
        public double Band(DraftRoom r) { double o = Shell(r); for (int e = 0; e < r.N; e++) { double len = r.Len(e), d = Deep(r, e, 0, len); if (d / 2 + 0.01 > o && d < 0.66) o = d / 2 + 0.01; } return o; }

        /// Ділить кімнату перегородкою від a на стіні ea до b на стіні eb. Більша частина лишається тією самою кімнатою. Повертає нову або null, коли там отвір.
        public DraftRoom Part(DraftRoom r, int ea, P2 a, int eb, P2 b)
        {
            r.Holes.RemoveAll(h => h.Slave); double xa = (a - r.P(ea)).Dot(r.U(ea)), xb = (b - r.P(eb)).Dot(r.U(eb)); var dir = (b - a).Unit; double sa = Thick / 2 / Math.Max(0.2, Math.Abs(r.U(ea).Cross(dir))), sb = Thick / 2 / Math.Max(0.2, Math.Abs(r.U(eb).Cross(dir))); if (xa - sa < 0.05 || xa + sa > r.Len(ea) - 0.05 || xb - sb < 0.05 || xb + sb > r.Len(eb) - 0.05 || r.Holes.Any(h => h.Edge == ea && h.X < xa + sa && h.X + h.W > xa - sa || h.Edge == eb && h.X < xb + sb && h.X + h.W > xb - sb)) return null;
            int n = r.N; DraftRoom Half(int from, double x0, int to, double x1)
            {
                var q = new DraftRoom { Id = r.Id, Floor = r.Floor, H = r.H, Name = r.Name, Dir = r.Dir, At = r.At, Split = r.Split + 1, Source = r.Source, Pose = (double[])r.Pose?.Clone() }; void Dot(P2 p) { q.Pts.Add(0); q.Pts.Add(0); q.Put(q.N - 1, p); } Dot(r.P(from) + r.U(from) * x0); var edge = new List<int> { from }; for (int i = (from + 1) % n; ; i = (i + 1) % n) { Dot(r.P(i)); edge.Add(i); if (i == to) break; } Dot(r.P(to) + r.U(to) * x1); foreach (var h in r.Holes) { int k = edge.IndexOf(h.Edge); if (k < 0 || h.Edge == from && h.X < x0 || h.Edge == to && h.X > x1) continue; var c = h.Copy(); c.Edge = k; if (h.Edge == from) c.X -= x0; q.Holes.Add(c); } q.Things = r.Things.Where(t => q.Inside(new P2(t.X, t.Y))).ToList(); return q;
            }
            var one = Half(ea, xa + sa, eb, xb - sb); var two = Half(eb, xb + sb, ea, xa - sa); if (one.Area < 0.4 || two.Area < 0.4) return null; if (two.Area > one.Area) { var t = one; one = two; two = t; } two.Id = Next(); two.Split = 0; int no = 1; while (Rooms.Any(z => z.Title == "Кімната " + no)) no++; two.Name = "Кімната " + no; Rooms[Rooms.IndexOf(r)] = one; Rooms.Insert(Rooms.IndexOf(one) + 1, two); return two;
        }

        /// Двері й вікна між сусідніми кімнатами видно з обох боків.
        public void Pair()
        {
            foreach (var r in Rooms) r.Holes.RemoveAll(h => h.Slave);
            foreach (var r in Rooms) foreach (var h in r.Holes.Where(h => !h.Slave).ToList())
                {
                    var u = r.U(h.Edge); var mid = r.P(h.Edge) + u * (h.X + h.W / 2); DraftRoom best = null; int at = 0; double near = 0.65;
                    foreach (var q in Rooms.Where(q => q != r && q.Floor == r.Floor)) for (int e = 0; e < q.N; e++) { if (q.U(e).Dot(u) > -0.98) continue; var v = mid - q.P(e); double x = v.Dot(q.U(e)), d = Math.Abs(v.Cross(q.U(e))); if (x - h.W / 2 < -0.01 || x + h.W / 2 > q.Len(e) + 0.01 || d >= near) continue; near = d; best = q; at = e; }
                    if (best != null && !best.Holes.Any(z => z.Edge == at && Math.Abs(z.X + z.W / 2 - (mid - best.P(at)).Dot(best.U(at))) < (z.W + h.W) / 2 - 0.05)) best.Holes.Add(new DraftHole { Id = h.Id, Edge = at, X = Math.Round((mid - best.P(at)).Dot(best.U(at)) - h.W / 2, 4), W = h.W, H = h.H, Bottom = h.Bottom, Kind = h.Kind, Side = h.Side ^ 1, Slave = true });
                }
        }

        // MARK: теки кімнат

        static object Plane(P2 a, P2 b, double h, double bottom) { var u = (b - a).Unit; var m = (a + b) * 0.5; double R(double v) => Math.Round(v, 5); return new Dictionary<string, object> { ["w"] = R((b - a).Length), ["h"] = R(h), ["t"] = new[] { R(u.X), 0, R(u.Y), 0, 0, 1, 0, 0, R(-u.Y), 0, R(u.X), 0, R(m.X), R(bottom + h / 2), R(m.Y), 1 } }; }
        static string Text(DraftRoom d, string project)
        {
            object[] Holes(string kind) => d.Holes.Where(h => h.Kind == kind).Select(h => { var a = d.P(h.Edge) + d.U(h.Edge) * h.X; return Plane(a, a + d.U(h.Edge) * h.W, h.H, h.Bottom); }).ToArray();
            return Js().Serialize(new Dictionary<string, object> { ["format"] = "skan3d-room", ["version"] = 1, ["drawn"] = true, ["yard"] = d.Yard, ["created"] = d.At, ["object"] = project, ["name"] = d.Title, ["floorY"] = 0, ["split"] = d.Split, ["photos"] = new object[0], ["walls"] = Enumerable.Range(0, d.N).Select(i => Plane(d.P(i), d.P(i + 1), d.H, 0)).ToArray(), ["doors"] = Holes("doors"), ["windows"] = Holes("windows"), ["openings"] = Holes("openings"), ["things"] = d.Things.Select(t => new Dictionary<string, object> { ["name"] = t.Name, ["center"] = new[] { t.X, t.Low + t.H / 2, t.Y }, ["axis"] = new[] { t.Ux, 0, t.Uy }, ["size"] = new[] { t.W, t.H, t.D } }).ToArray() });
        }
        static int SplitOf(string dir) { var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(dir, "kimnata.json"), Encoding.UTF8), "\"split\":(\\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }
        static string Bin(string root) => Path.Combine(root, "Прибрані кімнати");
        /// Записує креслення теками кімнат – такими самими, як надсилає телефон. Розетки й світло лишаються на своїх стінах. Повертає, чи щось змінилося.
        public static bool Sync(string root, string project, Draft plan, IEnumerable<string> gone)
        {
            bool any = false; var carried = new Dictionary<string, List<(Mark m, P2 at, double h)>>(); void Carry(DraftRoom to, Room from, Mark m) { if (!carried.TryGetValue(to.Dir, out var l)) carried[to.Dir] = l = new List<(Mark, P2, double)>(); l.Add((m.Copy(), from.Back(from.Spot(m)), m.Wall < 0 ? 0 : from.HeightOf(m))); }
            // Перегородка відрізала частину кімнати разом з розетками: вони переходять у нову кімнату, а коли перегородку скасовано, повертаються.
            P2 In(Room r, Mark m) { var p = r.Spot(m); if (m.Wall >= 0) { var w = r.Walls[m.Wall]; var u = (w.B - w.A).Unit; var n = new P2(-u.Y, u.X); p = r.Inside(p + n * 0.06) ? p + n * 0.06 : p - n * 0.06; } return r.Back(p); }
            if (plan != null) foreach (var dir in plan.Rooms.Select(d => d.Dir).Concat(gone).Distinct().Where(d => d != "" && File.Exists(Path.Combine(root, d, "kimnata.json"))).ToList())
                {
                    var now = plan.Rooms.FirstOrDefault(d => d.Dir == dir); if (now != null && now.Split == SplitOf(Path.Combine(root, dir))) continue; var old = Room.Load(Path.Combine(root, dir)); if (!old.Drawn) continue; var off = new List<Mark>(); foreach (var m in old.Marks) { var p = In(old, m); if (now != null && now.Inside(p)) continue; var to = plan.Rooms.FirstOrDefault(d => d.Dir != dir && d.Floor == old.Floor && !d.Yard && d.Inside(p) && (now == null ? File.Exists(Path.Combine(root, d.Dir, "kimnata.json")) && d.Split != SplitOf(Path.Combine(root, d.Dir)) : true)); if (to != null) { Carry(to, old, m); off.Add(m); } } if (off.Count > 0) { old.Marks.RemoveAll(off.Contains); old.Save(); any = true; }
                }
            foreach (var d in gone.Where(d => d != "" && Directory.Exists(Path.Combine(root, d)))) { Directory.CreateDirectory(Bin(root)); var to = Path.Combine(Bin(root), d); if (Directory.Exists(to)) Directory.Delete(to, true); Directory.Move(Path.Combine(root, d), to); any = true; }
            if (plan == null) return any;
            foreach (var d in plan.Rooms)
            {
                var dir = Path.Combine(root, d.Dir); var file = Path.Combine(dir, "kimnata.json"); var back = Path.Combine(Bin(root), d.Dir); if (!Directory.Exists(dir) && Directory.Exists(back)) { Directory.Move(back, dir); any = true; }
                var text = Text(d, project); var was = File.Exists(file) ? File.ReadAllText(file, Encoding.UTF8) : null; Room old = null; if (was != null) old = Room.Load(dir); bool named = old != null && (old.Name ?? "") == d.Title && old.Floor == d.Floor && old.Object == project; if (!carried.ContainsKey(d.Dir) && (was == text || was != null && d.Split == 0 && was == text.Replace("\"split\":0,", "")) && named && !old.Walls.Any(w => w.Tape.HasValue)) continue; any = true; bool moved = was != null && d.Split != SplitOf(dir);
                Directory.CreateDirectory(dir); File.WriteAllText(file + ".part", text, new UTF8Encoding(false)); if (File.Exists(file)) File.Delete(file); File.Move(file + ".part", file); var r = Room.Load(dir); var marks = new List<Mark>();
                if (old != null) foreach (var m0 in old.Marks)
                    {
                        var m = m0.Copy(); if (m.Wall >= 0)
                        {
                            var w = old.Walls[m.Wall];
                            // Кутів стільки ж – точка лишається на своїй стіні з тим самим відступом; інакше – там, де була на місці.
                            if (!moved && old.Loop == r.Loop && m.Wall < r.Walls.Count) m.X = Math.Min(r.Walls[m.Wall].Scan, m.X * w.K); else { var p = old.Back(w.A + (w.B - w.A).Unit * (m.X * w.K)); var q = r.Walls.Where(x => x.Real).OrderBy(x => Far(r, x, p)).First(); m.Wall = q.Id; m.X = Math.Max(0, Math.Min(q.Scan, (p - r.Back(q.Sa)).Dot((r.Back(q.Sb) - r.Back(q.Sa)).Unit))); }
                        }
                        marks.Add(m);
                    }
                if (moved) for (int i = 0; i < marks.Count; i++) if (marks[i].Wall < 0) { var p = old.Back(old.Spot(old.Marks[i])); Hang(r, marks[i], p); }
                if (carried.TryGetValue(d.Dir, out var more)) foreach (var (m, p, h) in more) { if (m.Wall < 0) Hang(r, m, p); else { var q = r.Walls.Where(x => x.Real).OrderBy(x => Far(r, x, p)).First(); m.Wall = q.Id; m.X = Math.Max(0, Math.Min(q.Scan, (p - r.Back(q.Sa)).Dot((r.Back(q.Sb) - r.Back(q.Sa)).Unit))); m.Y = h; } while (marks.Any(x => x.Id == m.Id)) m.Id = marks.Max(x => x.Id) + 1; marks.Add(m); }
                r.Marks = marks; foreach (var w in r.Walls) w.Tape = null; if (old != null) { r.Feed = old.Feed; r.Wet = old.Wet; } r.TapeHeight = null; r.Name = d.Title; r.Object = project; r.Floor = d.Floor; r.Solve(); r.Save();
            }
            return any;
        }
        /// Світильник лишається над тим самим місцем підлоги.
        static void Hang(Room r, Mark m, P2 p) { var x = r.Back(new P2(1, 0)); var y = r.Back(new P2(0, 1)); var q = new P2(p.Dot(x), p.Dot(y)); var b = r.Box(); m.X = Math.Round(Math.Max(0.02, Math.Min(0.98, (q.X - b.lo.X) / b.size.X)), 3); m.Y = Math.Round(Math.Max(0.02, Math.Min(0.98, (q.Y - b.lo.Y) / b.size.Y)), 3); }
        static double Far(Room r, Wall w, P2 p) { var a = r.Back(w.Sa); var b = r.Back(w.Sb); var u = (b - a).Unit; double x = Math.Max(0, Math.Min((b - a).Length, (p - a).Dot(u))); return (a + u * x - p).Length; }
        /// Забирає в креслення те, що кімнаті змінили деінде: назву, поверх, розміри за рулеткою.
        public void Pull(IEnumerable<Room> have)
        {
            foreach (var r in have.Where(r => r.Drawn)) { var d = Rooms.FirstOrDefault(x => x.Dir == Path.GetFileName(r.Folder)); if (d == null) continue; d.Name = r.Name ?? ""; d.Floor = r.Floor; if (r.TapeHeight != null) d.H = r.TapeHeight.Value; if (r.Loop == d.N && r.Walls.Any(w => w.Tape.HasValue)) for (int i = 0; i < d.N; i++) d.Put(i, r.Back(r.Walls[i].A)); d.Trim(); }
        }
    }

    /// Аркуш креслення: кімнати тягнуться мишею, точні розміри вводяться з клавіатури.
    class DraftView : Sheet
    {
        public Draft D = new Draft(); Draft temp; Draft Now => temp ?? D; public int Floor = 1; public Action<Draft> Commit; public event Action Changed; public event Action<string> Say; public Func<Bitmap> Under; /// Вид згори на модель із Blender.
        public Func<int, (Bitmap b, RectangleF at)> Photo; public bool UsePhoto = true;
        /// room, yard, poly, cut, doors, windows, openings, scale; null – вибір.
        string tool; public string Tool { get => tool; set { tool = value; poly.Clear(); start = null; rule = null; Typed = ""; Invalidate(); } }
        public int SelRoom = -1, SelEdge = -1, SelHole = -1; P2? start; P2 here; double fixW, fixH; readonly List<P2> poly = new List<P2>(); (P2 a, P2 b)? rule; RectangleF world = new RectangleF(-1, -1, 14, 9); string grip; P2 from0; int vertex = -1;
        public DraftView() { Room = new Room(); FitHint = "Показати все креслення"; }
        public DraftRoom R0 => Now.Rooms.FirstOrDefault(r => r.Id == SelRoom); public DraftHole H0r => R0?.Holes.FirstOrDefault(h => h.Id == SelHole); IEnumerable<DraftRoom> Here => Now.Rooms.Where(r => r.Floor == Floor); public bool Busy => poly.Count > 0 || start != null;
        protected override RectangleF World => world;
        public void Whole() { var p = Here.SelectMany(r => Enumerable.Range(0, r.N).Select(r.P)).ToList(); if (Now.Back != "") { p.Add(new P2(Now.BackX, Now.BackY)); p.Add(new P2(Now.BackX + Now.BackW, Now.BackY + Now.BackW * 0.7)); } world = new RectangleF(-1, -1, 14, 9); if (p.Count > 0) { double x0 = p.Min(q => q.X) - 1.2, y0 = p.Min(q => q.Y) - 1.2, x1 = p.Max(q => q.X) + 1.2, y1 = p.Max(q => q.Y) + 1.2; world = new RectangleF((float)x0, (float)y0, (float)Math.Max(6, x1 - x0), (float)Math.Max(4, y1 - y0)); } Fit(); }
        public void Cancel() { if (poly.Count > 0) poly.Clear(); else if (start != null) start = null; else if (tool != null) { Tool = null; Changed?.Invoke(); } else { SelRoom = SelEdge = SelHole = -1; Changed?.Invoke(); } Typed = ""; Invalidate(); }
        public bool StepBack() { if (poly.Count == 0) return false; poly.RemoveAt(poly.Count - 1); Invalidate(); return true; }
        /// Правка креслення одним кроком.
        public void Edit(Action<Draft> a) { var n = D.Copy(); a(n); foreach (var r in n.Rooms) r.Trim(); n.Pair(); temp = null; Commit?.Invoke(n); Changed?.Invoke(); Invalidate(); }
        void EditRoom(Action<DraftRoom> a) { int id = SelRoom; if (D.Rooms.Any(r => r.Id == id)) Edit(n => a(n.Rooms.First(r => r.Id == id))); }

        // MARK: дії

        public void Turn() => EditRoom(r => r.Turn()); public void Mirror() => EditRoom(r => r.Mirror()); public void Shift0(double x, double y) => EditRoom(r => r.Move(new P2(x, y)));
        public void Twin() { var r = R0; if (r == null) return; int id = 0; Edit(n => { var q = new Draft { Rooms = { r } }.Copy().Rooms[0]; q.Id = id = n.Next(); Fresh(q); foreach (var h in q.Holes) h.Id = n.Next(); q.Holes.RemoveAll(h => h.Slave); q.Name = r.Title + " 2"; q.Move(new P2(Wide(r) + n.Thick, 0)); n.Rooms.Add(q); }); SelRoom = id; SelEdge = SelHole = -1; Changed?.Invoke(); }
        static double Wide(DraftRoom r) { var x = Enumerable.Range(0, r.N).Select(i => r.P(i).X).ToList(); return x.Max() - x.Min(); }
        public void Delete() { int id = SelRoom, hole = SelHole; if (R0 == null) return; if (hole >= 0) { Edit(n => { foreach (var r in n.Rooms) r.Holes.RemoveAll(h => h.Id == hole); }); SelHole = -1; } else { Edit(n => n.Rooms.RemoveAll(r => r.Id == id)); SelRoom = SelEdge = -1; } Changed?.Invoke(); }
        public void Corner() { int e = SelEdge; if (e < 0) return; EditRoom(r => r.Insert(e, r.P(e) + r.U(e) * (r.Len(e) / 2))); Say?.Invoke("Стіну поділено навпіл: тепер кожну половину можна відсунути окремо"); }
        public void Straight() { int e = SelEdge; if (e >= 0) { EditRoom(r => r.Remove(e + 1)); SelEdge = -1; Changed?.Invoke(); } }
        public void EditHole(Action<DraftHole> a) { int id = SelHole; Edit(n => { foreach (var r in n.Rooms) foreach (var h in r.Holes.Where(h => h.Id == id && !h.Slave)) a(h); }); }
        public void EditWall(double len) { int e = SelEdge; if (e >= 0) EditRoom(r => r.Resize(e, len)); }
        internal static void Fresh(DraftRoom r) { var t = DateTime.Now; r.At = t.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture); r.Dir = $"Креслення {t:yyyy-MM-dd HH-mm-ss} {r.Id}"; }
        void Add(List<P2> p, bool yard)
        {
            int id = 0; Edit(n => { var r = new DraftRoom { Id = id = n.Next(), Floor = Floor, Yard = yard, H = yard ? 2 : n.H }; foreach (var q in p) { r.Pts.Add(0); r.Pts.Add(0); r.Put(r.N - 1, q); } r.Order(); int no = 1; while (!yard && n.Rooms.Any(z => z.Title == "Кімната " + no)) no++; r.Name = yard ? "Двір" : "Кімната " + no; Fresh(r); n.Rooms.Add(r); }); SelRoom = id; SelEdge = SelHole = -1; if (Zoom <= 1.01f) Whole(); Changed?.Invoke(); Say?.Invoke("Готово. Клацни стіну й набери її довжину в сантиметрах, щоб уточнити");
        }

        // MARK: розміри з клавіатури

        public override string Ask => rule != null ? "Справжня довжина лінії" : start != null ? Second ? "Глибина" : "Ширина" : poly.Count > 0 ? "Довжина стіни" : tool == "cut" ? "Відступ від лівого кута" : tool != null ? null : H0r != null ? Second ? "Відступ від лівого кута" : "Ширина отвору" : SelEdge >= 0 ? "Довжина стіни" : null;
        protected override void Exact(double cm)
        {
            double m = cm / 100; if (rule is (P2, P2) l) { double k = m / Math.Max(0.01, (l.b - l.a).Length); rule = null; tool = null; Edit(n => { n.BackX = l.a.X - (l.a.X - n.BackX) * k; n.BackY = l.a.Y - (l.a.Y - n.BackY) * k; n.BackW *= k; }); Whole(); Say?.Invoke("Масштаб підкладки виставлено"); return; }
            if (m < 0.05) return; if (tool == "cut") { Cut(m + Now.Thick / 2); return; } if (start != null) { if (Second) fixH = m; else fixW = m; Second = !Second; if (fixW > 0 && fixH > 0) Finish(); return; }
            if (poly.Count > 0) { var a = poly.Last(); var b = Straight(here); var u = (b - a).Length < 1e-6 ? new P2(1, 0) : (b - a).Unit; AddPoint(a + u * m); return; }
            if (H0r != null) { if (Second) EditHole(h => h.X = m); else EditHole(h => h.W = m); } else if (SelEdge >= 0) EditWall(m);
        }
        P2 Corner0() { var a = start.Value; double x = here.X - a.X, y = here.Y - a.Y; if (fixW > 0) x = x < 0 ? -fixW : fixW; if (fixH > 0) y = y < 0 ? -fixH : fixH; return new P2(a.X + x, a.Y + y); }
        void Finish() { var a = start.Value; var b = Corner0(); bool yard = tool == "yard"; start = null; if (Math.Abs(a.X - b.X) < 0.4 || Math.Abs(a.Y - b.Y) < 0.4) { Say?.Invoke("Замала кімната. Протягни мишею від кута до кута"); return; } tool = null; Add(new List<P2> { a, new P2(b.X, a.Y), b, new P2(a.X, b.Y) }, yard); }
        void AddPoint(P2 p) { if (poly.Count > 2 && (p - poly[0]).Length < Math.Max(0.05, 10 * U / S)) { var q = poly.ToList(); poly.Clear(); tool = null; Add(Plain(q), false); return; } if (poly.Count == 0 || (p - poly.Last()).Length > 0.05) poly.Add(p); Invalidate(); }
        static List<P2> Plain(List<P2> p) { var o = new List<P2>(); for (int i = 0; i < p.Count; i++) { var a = p[(i - 1 + p.Count) % p.Count]; var b = p[i]; var c = p[(i + 1) % p.Count]; if (Math.Abs((b - a).Unit.Cross((c - b).Unit)) > 0.01) o.Add(b); } return o.Count > 2 ? o : p; }
        /// Стіна, що креслиться: рівно по горизонталі чи вертикалі, із Shift – як завгодно.
        P2 Straight(P2 p) { if (poly.Count == 0 || (ModifierKeys & Keys.Shift) != 0) return p; if (poly.Count > 2 && (p - poly[0]).Length < 10 * U / S) return poly[0]; var a = poly.Last(); return Math.Abs(p.X - a.X) > Math.Abs(p.Y - a.Y) ? new P2(p.X, a.Y) : new P2(a.X, p.Y); }

        /// Перегородка під мишею: від найближчої стіни рівно впоперек кімнати. off – точний відступ від лівого кута тієї стіни.
        (DraftRoom r, int ea, P2 a, int eb, P2 b)? Chord(P2 p, double? off = null)
        {
            var r = Here.LastOrDefault(z => !z.Yard && z.Inside(p)); int ea = -1; double near = 1e9, xa = 0; if (r == null) { var (q, e, x) = EdgeAt(p, 12 * U / S); if (q == null || q.Yard) return null; r = q; ea = e; xa = x; } else for (int e = 0; e < r.N; e++) { var v = p - r.P(e); double x = v.Dot(r.U(e)), d = Math.Abs(v.Cross(r.U(e))); if (x < 0 || x > r.Len(e) || d >= near) continue; near = d; ea = e; xa = x; } if (ea < 0) return null; var u = r.U(ea); var n = new P2(-u.Y, u.X);
            if (off != null) xa = off.Value; else { double best = 9 * U / S, to = Math.Round(xa / 0.05) * 0.05; foreach (var c in Here.SelectMany(q => Enumerable.Range(0, q.N).Select(q.P))) foreach (double t in new[] { 0, Now.Thick / 2, -Now.Thick / 2 }) { double x = (c - r.P(ea)).Dot(u) + t; if (x > 0.1 && x < r.Len(ea) - 0.1 && Math.Abs(x - xa) < best) { best = Math.Abs(x - xa); to = x; } } xa = to; }
            if (xa <= 0 || xa >= r.Len(ea)) return null; var a = r.P(ea) + u * xa; int eb = -1; double far = 1e9; for (int e = 0; e < r.N; e++) { if (e == ea) continue; var w = r.U(e); double c = n.Cross(w); if (Math.Abs(c) < 0.05) continue; var v = r.P(e) - a; double t = v.Cross(w) / c, s = v.Cross(n) / c; if (t < 0.05 || s < 0 || s > r.Len(e) || t >= far) continue; far = t; eb = e; } if (eb < 0) return null; return (r, ea, a, eb, a + n * far);
        }
        void Cut(double? off = null)
        {
            if (!(Chord(aim ?? here, off) is var (r, ea, a, eb, b))) { Say?.Invoke("Клацни біля стіни, від якої піде перегородка"); return; } int id = r.Id; bool done = false; var n0 = D.Copy(); var x = n0.Rooms.FirstOrDefault(q => q.Id == id); if (x == null) return; DraftRoom made = n0.Part(x, ea, a, eb, b); done = made != null; if (!done) { Say?.Invoke("Тут перегородка впирається в двері, вікно або кут"); return; } Fresh(made); int nid = made.Id; Edit(n => { n.Rooms = n0.Rooms; n.Last = n0.Last; }); SelRoom = SelEdge = SelHole = -1; Typed = ""; Changed?.Invoke(); Say?.Invoke($"Готово: {Ink.One(n0.Rooms.First(q => q.Id == id).Area)} і {Ink.One(made.Area)} м². Двері постав інструментом «Двері»");
        }
        P2? aim; public void Aim(P2 p) { aim = here = p; Invalidate(); }

        // MARK: миша

        static P2 V(PointF p) => new P2(p.X, p.Y);
        /// Прилипає до кутів інших кімнат і до місця впритул через перегородку, інакше – до сітки 5 см.
        P2 Snap(P2 p, int skip = -1) { double Z(double v, IEnumerable<double> all) { double best = 9 * U / S, o = Math.Round(v / 0.05) * 0.05; foreach (var c in all) if (Math.Abs(c - v) < best) { best = Math.Abs(c - v); o = c; } return o; } double t = Now.Thick; var pts = Here.Where(r => r.Id != skip).SelectMany(r => Enumerable.Range(0, r.N).Select(r.P)).Concat(poly).ToList(); return new P2(Z(p.X, pts.SelectMany(q => new[] { q.X, q.X - t, q.X + t })), Z(p.Y, pts.SelectMany(q => new[] { q.Y, q.Y - t, q.Y + t }))); }
        (DraftRoom r, int e, double x) EdgeAt(P2 p, double reach) { DraftRoom b = null; int be = -1; double bx = 0, best = reach; foreach (var r in Here) for (int e = 0; e < r.N; e++) { var u = r.U(e); var v = p - r.P(e); double x = v.Dot(u), d = Math.Abs(v.Cross(u)); if (x < 0 || x > r.Len(e)) continue; if (r.Inside(p)) d *= 0.7; if (d < best) { best = d; b = r; be = e; bx = x; } } return (b, be, bx); }
        (DraftRoom r, DraftHole h) HoleAt(P2 p) { double near = Math.Max(Now.Thick, 9 * U / S); foreach (var r in Here) foreach (var h in r.Holes) { var v = p - r.P(h.Edge); double x = v.Dot(r.U(h.Edge)), d = Math.Abs(v.Cross(r.U(h.Edge))); if (x >= h.X && x <= h.X + h.W && d < near) { if (!h.Slave) return (r, h); foreach (var q in Here) foreach (var z in q.Holes) if (z.Id == h.Id && !z.Slave) return (q, z); } } return (null, null); }
        int VertexAt(P2 p) { var r = R0; if (r != null) for (int i = 0; i < r.N; i++) if ((r.P(i) - p).Length < 9 * U / S) return i; return -1; }
        void Place(P2 p)
        {
            var (r, e, x) = EdgeAt(p, Math.Max(0.5, 30 * U / S)); if (r == null) { Say?.Invoke("Клацни біля стіни"); return; } var k = tool; int id = 0, room = r.Id; double w = k == "windows" ? 1.4 : k == "doors" ? 0.9 : 1.2, h = k == "windows" ? 1.4 : 2.05; w = Math.Min(w, r.Len(e) - 0.05); if (w < 0.3) { Say?.Invoke("Стіна закоротка"); return; }
            Edit(n => n.Rooms.First(q => q.Id == room).Holes.Add(new DraftHole { Id = id = n.Next(), Edge = e, X = x - w / 2, W = w, H = h, Bottom = k == "windows" ? 0.9 : 0, Kind = k })); SelRoom = room; SelEdge = e; SelHole = id; Changed?.Invoke(); Say?.Invoke("Набери ширину в сантиметрах. Tab – відступ від кута");
        }
        protected override bool Grab(PointF m)
        {
            var p = V(m); here = p; grip = null; if (tool == "room" || tool == "yard") { start = Snap(p); here = start.Value; fixW = fixH = 0; Second = false; Typed = ""; return true; } if (tool == "scale") { rule = (p, p); return true; } if (tool != null) return true;
            int v = VertexAt(p); if (v >= 0) { vertex = v; grip = "vertex"; } else { var (hr, h) = HoleAt(p); if (h != null) { SelRoom = hr.Id; SelHole = h.Id; SelEdge = h.Edge; grip = "hole"; from0 = p; return true; } var (r, e, _) = EdgeAt(p, 7 * U / S); if (r != null && r.Id == SelRoom) { SelEdge = e; SelHole = -1; grip = "wall"; } else { var q = Here.LastOrDefault(z => z.Inside(p)); if (q == null) return false; grip = q.Id == SelRoom || SelRoom < 0 ? "room" : null; if (grip == null) return true; SelRoom = q.Id; } }
            from0 = p; return true;
        }
        protected override void Drag(PointF m)
        {
            var p = V(m); if (start != null) { here = Snap(p); Invalidate(); return; } if (rule != null) { rule = (rule.Value.a, p); Invalidate(); return; } if (tool != null || grip == null) return; temp = D.Copy(); var r = temp.Rooms.FirstOrDefault(q => q.Id == SelRoom); if (r == null) return; var d = p - from0;
            if (grip == "room")
            {
                // Прилипає найближчий кут: кімната стає впритул до сусідньої через перегородку.
                P2 best = new P2(Math.Round(d.X / 0.05) * 0.05, Math.Round(d.Y / 0.05) * 0.05); double bx = 9 * U / S, by = bx; double? sx = null, sy = null; var others = Here.Where(q => q.Id != r.Id).SelectMany(q => Enumerable.Range(0, q.N).Select(q.P)).ToList(); foreach (int i in Enumerable.Range(0, r.N)) { var q = r.P(i) + d; foreach (var o in others) foreach (double t in new[] { 0, temp.Thick, -temp.Thick }) { double ex = o.X + t - q.X, ey = o.Y + t - q.Y; if (Math.Abs(ex) < bx) { bx = Math.Abs(ex); sx = d.X + ex; } if (Math.Abs(ey) < by) { by = Math.Abs(ey); sy = d.Y + ey; } } } r.Move(new P2(sx ?? best.X, sy ?? best.Y));
            }
            else if (grip == "vertex") { var q = Snap(p, r.Id); r.Put(vertex, q); }
            else if (grip == "wall") { var u = r.U(SelEdge); var nrm = new P2(-u.Y, u.X); double k = d.Dot(nrm); if (Math.Abs(u.X) < 0.01 || Math.Abs(u.Y) < 0.01) { var q = Snap(r.P(SelEdge) + nrm * k, r.Id); k = (q - r.P(SelEdge)).Dot(nrm); } else k = Math.Round(k / 0.05) * 0.05; if (Math.Abs(k) > 0.001) pushed = r.Push(SelEdge, k); else pushed = SelEdge; }
            else if (grip == "hole")
            {
                var h = r.Holes.First(z => z.Id == SelHole); var (q, e, x) = EdgeAt(p, 1); if (q != null && (q.Id != r.Id || e != h.Edge) && Math.Abs((p - r.P(h.Edge)).Cross(r.U(h.Edge))) > 0.35) { var to = temp.Rooms.First(z => z.Id == q.Id); r.Holes.Remove(h); to.Holes.Add(h); h.Edge = e; h.X = x - h.W / 2; to.Trim(); moved = to.Id; } else { h.X = Math.Round((h.X + d.Dot(r.U(h.Edge))) / 0.05) * 0.05; r.Trim(); moved = r.Id; }
            }
            temp.Pair(); Invalidate();
        }
        int pushed = -1, moved = -1;
        protected override void Drop(PointF m)
        {
            if (start != null) { here = Snap(V(m)); Finish(); Changed?.Invoke(); return; } if (rule != null) { Typed = ""; Invalidate(); Say?.Invoke("Набери справжню довжину цієї лінії в сантиметрах і натисни Enter"); return; } if (tool != null) { Pick(m); return; } if (temp == null) return;
            var t = temp; var g = grip; temp = null; grip = null; if (g == "wall" && pushed >= 0) SelEdge = pushed; if (g == "hole" && moved >= 0) { SelRoom = moved; SelEdge = t.Rooms.First(r => r.Id == moved).Holes.First(h => h.Id == SelHole).Edge; } if (t.Rooms.Any(r => r.Area < 0.1)) { Say?.Invoke("Так кімната зникне, тому нічого не змінено"); Invalidate(); return; } foreach (var r in t.Rooms) { r.Order(); r.Trim(); } t.Pair(); Commit?.Invoke(t); Changed?.Invoke(); Invalidate();
        }
        protected override void Pick(PointF m)
        {
            var p = V(m); grip = null; if (tool == "poly") { here = p; AddPoint(Straight(Snap(p))); return; } if (tool == "room" || tool == "yard") { Say?.Invoke("Протягни мишею від одного кута до протилежного"); start = null; return; } if (tool == "scale") { Say?.Invoke("Протягни лінію вздовж відомого розміру"); rule = null; return; } if (tool == "cut") { aim = p; Cut(); return; } if (tool != null) { Place(p); return; }
            Typed = ""; Second = false; var (hr, h) = HoleAt(p); var (r, e, _) = EdgeAt(p, 8 * U / S); if (h != null) { SelRoom = hr.Id; SelEdge = h.Edge; SelHole = h.Id; } else if (r != null) { SelRoom = r.Id; SelEdge = e; SelHole = -1; } else { SelRoom = Here.LastOrDefault(z => z.Inside(p))?.Id ?? -1; SelEdge = SelHole = -1; } Changed?.Invoke(); Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button != MouseButtons.None) return; here = Snap(V(At(e.Location))); aim = V(At(e.Location)); if (tool != null) { Cursor = Cursors.Cross; Invalidate(); } }
        protected override RectangleF? Chosen { get { var r = R0; if (r == null || tool != null || temp != null || r.Floor != Floor) return null; if (SelEdge >= 0) { var m = (r.P(SelEdge) + r.P(SelEdge + 1)) * 0.5; if (H0r != null) m = r.P(SelEdge) + r.U(SelEdge) * (H0r.X + H0r.W / 2); var q = Px(m.X, m.Y); return new RectangleF(q.X - 12 * U, q.Y - 12 * U, 24 * U, 24 * U); } var c = Px(r.Mid.X, r.Mid.Y); return new RectangleF(c.X - 30 * U, c.Y - 20 * U, 60 * U, 40 * U); } }

        // MARK: малювання

        Bitmap back; string backOf; public void Forget() { back?.Dispose(); back = null; backOf = null; }
        protected override void OnPaint(PaintEventArgs e) { using var g = Gpu.Begin(this, e); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Paper); Draw(g); Over(g); }
        public void Draw(Graphics g)
        {
            using var calm = Still(); float u = U; var all = Here.ToList(); if (Now.Back != "") { if (backOf != Now.Back) { Forget(); back = Under?.Invoke(); backOf = Now.Back; } if (back != null) { var a = Px(Now.BackX, Now.BackY); float w = (float)Now.BackW * S; g.Shade(back, new RectangleF(a.X, a.Y, w, w * back.Height / back.Width), new RectangleF(0, 0, back.Width, back.Height), 0.5f); } }
            if (Boost <= 1) { var a = At(new Point(0, 0)); var b = At(new Point(Width, Height)); double step = S > 70 ? 0.5 : 1; using (var pen = new Pen(Color.FromArgb(110, Ink.Line), u)) { for (double x = Math.Floor(a.X / step) * step; x < b.X; x += step) { float z = Px(x, 0).X; g.DrawLine(pen, z, 0, z, Height); } for (double y = Math.Floor(a.Y / step) * step; y < b.Y; y += step) { float z = Px(0, y).Y; g.DrawLine(pen, 0, z, Width, z); } } }
            PointF Q(P2 p) => Px(p.X, p.Y); float band = Math.Max(3 * u, (float)Now.Thick * S); var wide = all.ToDictionary(r => r, r => Math.Max(3 * u, (float)Now.Band(r) * S)); var wall = Ink.Dark ? Color.FromArgb(132, 148, 148) : Color.FromArgb(70, 84, 81);
            foreach (var r in all) using (var pen = new Pen(r.Yard ? Color.FromArgb(120, 150, 96) : wall, r.Yard ? 2 * u : 2 * wide[r]) { LineJoin = LineJoin.Miter, MiterLimit = 4, DashStyle = r.Yard ? DashStyle.Dash : DashStyle.Solid }) g.DrawPolygon(pen, Enumerable.Range(0, r.N).Select(i => Q(r.P(i))).ToArray());
            foreach (var r in all) using (var b = new SolidBrush(r.Yard ? Ink.Dark ? Color.FromArgb(40, 54, 42) : Color.FromArgb(234, 241, 226) : Ink.Field)) g.FillPolygon(b, Enumerable.Range(0, r.N).Select(i => Q(r.P(i))).ToArray());
            if (Photo != null && UsePhoto && Photo(Floor) is var (top, where) && top != null)
            {
                // Кімнату, яку саме тягнуть, малюємо без моделі: вона стане на місце разом з нею.
                var calm0 = all.Where(r => !r.Yard && r.Source != 0 && (temp == null || D.Rooms.FirstOrDefault(q => q.Id == r.Id) is DraftRoom q0 && q0.Pts.SequenceEqual(r.Pts))).ToList(); if (calm0.Count > 0) { var st = g.Save(); using (var area = new GraphicsPath { FillMode = FillMode.Winding }) { foreach (var r in calm0) area.AddPolygon(Enumerable.Range(0, r.N).Select(i => Q(r.P(i))).ToArray()); g.SetClip(area, CombineMode.Intersect); var a = Px(where.X, where.Y); g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.Shade(top, new RectangleF(a.X, a.Y, where.Width * S, where.Height * S), new RectangleF(0, 0, top.Width, top.Height), 0.55f); } g.Restore(st); }
            }
            var s0 = R0; if (s0 != null && s0.Floor == Floor) using (var b = new SolidBrush(Color.FromArgb(26, Ink.Petrol))) using (var pen = new Pen(Ink.Petrol, 2 * u)) { var pts = Enumerable.Range(0, s0.N).Select(i => Q(s0.P(i))).ToArray(); g.FillPolygon(b, pts); g.DrawPolygon(pen, pts); if (SelEdge >= 0 && SelHole < 0 && SelEdge < s0.N) using (var hot = new Pen(Ink.Tape, 5 * u)) g.DrawLine(hot, pts[SelEdge], pts[(SelEdge + 1) % s0.N]); }
            foreach (var r in all) foreach (var h in r.Holes)
                {
                    var n = r.U(h.Edge); var o = new P2(n.Y, -n.X); var a = r.P(h.Edge) + n * h.X; var b = a + n * h.W; double t = Math.Max(3 * u / S, Now.Deep(r, h.Edge, h.X, h.X + h.W)); bool on = h.Id == SelHole; if (h.Slave) { using (var pen = new Pen(on ? Ink.Tape : h.Kind == "windows" ? Ink.Petrol : Ink.Field, 1.6f * u)) g.DrawLine(pen, Q(a), Q(b)); continue; } using (var p = new GraphicsPath()) using (var bg = new SolidBrush(on ? Ink.Tape : Ink.Field)) { p.AddPolygon(new[] { Q(a), Q(b), Q(b + o * t), Q(a + o * t) }); g.FillPath(bg, p); }
                    using (var pen = new Pen(on ? Ink.Tape : Ink.Petrol, 1.6f * u)) { if (h.Kind == "windows") { g.DrawLine(pen, Q(a), Q(b)); g.DrawLine(pen, Q(a + o * (t / 2)), Q(b + o * (t / 2))); g.DrawLine(pen, Q(a + o * t), Q(b + o * t)); } else if (h.Kind == "doors" && !h.Slave) { var hinge = (h.Side & 1) == 0 ? a : b; var free = (h.Side & 1) == 0 ? b : a; var into = (h.Side & 2) == 0 ? o * -1 : o; if ((h.Side & 2) != 0) { hinge += o * t; free += o * t; } var tip = hinge + into * h.W; g.DrawLine(pen, Q(hinge), Q(tip)); var c = Q(hinge); float rr = (float)h.W * S; float a0 = (float)(Math.Atan2((free - hinge).Y, (free - hinge).X) * 180 / Math.PI), a1 = (float)(Math.Atan2(into.Y, into.X) * 180 / Math.PI), sw = a1 - a0; while (sw > 180) sw -= 360; while (sw < -180) sw += 360; using (var thin = new Pen(pen.Color, u)) g.DrawArc(thin, c.X - rr, c.Y - rr, 2 * rr, 2 * rr, a0, sw); } }
                }
            using (var f = new Font("Segoe UI", 9.5f * Ink.Scale * Boost)) using (var big = new Font("Segoe UI Semibold", 10.5f * Ink.Scale * Boost)) using (var c = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) using (var text = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft))
            {
                var busy = new List<RectangleF>(); void Dim(P2 a, P2 b, P2 o, bool hot) { var m = Q((a + b) * 0.5); var w = Ink.M((b - a).Length); var z = g.MeasureString(w, f); if ((b - a).Length * S < z.Width + 4 * u && !hot) return; var q = new PointF(m.X + (float)o.X * (z.Height * 0.5f + 5 * u), m.Y + (float)o.Y * (z.Height * 0.5f + 5 * u)); if (Math.Abs(o.X) > 0.7) q.X += (float)Math.Sign(o.X) * (z.Width / 2 - z.Height / 2); var box = new RectangleF(q.X - z.Width / 2 - 2 * u, q.Y - z.Height / 2, z.Width + 4 * u, z.Height); if (!hot) { var s0u = (b - a).Unit; float room0 = (float)(b - a).Length * S / 2 - z.Width / 2 - 6 * u; var tries = new[] { 0f, 0.5f, -0.5f, 0.95f, -0.95f }.Select(k => new PointF((float)s0u.X * k * room0, (float)s0u.Y * k * room0)).ToList(); int ok = tries.FindIndex(d => !busy.Any(r => r.IntersectsWith(new RectangleF(box.X + d.X, box.Y + d.Y, box.Width, box.Height)))); if (ok < 0) return; box.Offset(tries[ok]); q.X += tries[ok].X; q.Y += tries[ok].Y; } busy.Add(box); using (var p = Ink.Round(box, 5 * u)) using (var bg = new SolidBrush(hot ? Ink.Tape : Color.FromArgb(225, Ink.Field))) g.FillPath(bg, p); g.DrawString(w, f, hot ? Brushes.Black : text, q.X, q.Y, c); }
                foreach (var r in all)
                {
                    // Назва вписується в кімнату: дрібніша, у два рядки, а в зовсім малій – лише назва.
                    var m = Q(Center(r)); float w0 = (float)(r.Pts.Where((_, i) => i % 2 == 0).Max() - r.Pts.Where((_, i) => i % 2 == 0).Min()) * S - 8 * u, h0 = (float)(r.Pts.Where((_, i) => i % 2 == 1).Max() - r.Pts.Where((_, i) => i % 2 == 1).Min()) * S - 6 * u; string size = Ink.One(r.Area) + " м²"; float em = big.Size; var z = g.MeasureString(r.Title, big); string title = r.Title; if (z.Width > w0 && title.Contains(" ")) { int cut = title.LastIndexOf(' '); title = title.Substring(0, cut) + "\n" + title.Substring(cut + 1); z = g.MeasureString(title, big); } if (z.Width > w0) em *= Math.Max(0.7f, w0 / z.Width); using (var nf = new Font(big.FontFamily, em)) { z = g.MeasureString(title, nf); float all0 = z.Height + f.Height; bool area = all0 < h0; float y0 = m.Y - (area ? all0 : z.Height) / 2; g.DrawString(title, nf, text, m.X, y0 + z.Height / 2, c); if (area) g.DrawString(size, f, soft, m.X, y0 + z.Height + f.Height * 0.45f, c); float bw = Math.Max(z.Width, area ? g.MeasureString(size, f).Width : 0); busy.Add(new RectangleF(m.X - bw / 2, y0, bw, area ? all0 : z.Height)); }
                }
                foreach (var r in all) { bool four = r.N == 4 && r.Id != SelRoom && Math.Abs(r.Len(0) - r.Len(2)) < 0.005 && Math.Abs(r.Len(1) - r.Len(3)) < 0.005; for (int i = 0; i < r.N; i++) { if (four && i != 0 && i != 3) continue; var n = r.U(i); Dim(r.P(i), r.P(i + 1), new P2(-n.Y, n.X), r.Id == SelRoom && i == SelEdge && SelHole < 0); if (r.Id == SelRoom && tool == null) { var z = Q((r.P(i) + r.P(i + 1)) * 0.5 + new P2(n.Y, -n.X) * (Math.Min(wide[r], 14 * u) / S / 2)); Number(g, r.No(i), new PointF(z.X, z.Y), i == SelEdge); } } }
                if (H0r is DraftHole hh && s0 != null) { var n = s0.U(hh.Edge); var inside = new P2(-n.Y, n.X); var a = s0.P(hh.Edge); Dim(a + n * hh.X, a + n * (hh.X + hh.W), inside, true); }
                if (s0 != null && tool == null && Boost <= 1 && s0.Floor == Floor) using (var b = new SolidBrush(Ink.Field)) using (var pen = new Pen(Ink.Petrol, 2 * u)) for (int i = 0; i < s0.N; i++) { var q = Q(s0.P(i)); g.FillEllipse(b, q.X - 4.5f * u, q.Y - 4.5f * u, 9 * u, 9 * u); g.DrawEllipse(pen, q.X - 4.5f * u, q.Y - 4.5f * u, 9 * u, 9 * u); }
                using (var pen = new Pen(Ink.Tape, 2.5f * u))
                {
                    if (start != null) { var a = start.Value; var b = Corner0(); double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y); var o = Px(x0, y0); g.DrawRectangle(pen, o.X, o.Y, (float)(x1 - x0) * S, (float)(y1 - y0) * S); Dim(new P2(x0, y0), new P2(x1, y0), new P2(0, -1), true); Dim(new P2(x0, y0), new P2(x0, y1), new P2(-1, 0), true); }
                    if (poly.Count > 0) { var b = Straight(here); var q = poly.Concat(new[] { b }).Select(Q).ToArray(); if (q.Length > 1) g.DrawLines(pen, q); var a = poly.Last(); if ((b - a).Length > 0.05) { var n = (b - a).Unit; Dim(a, b, new P2(n.Y, -n.X), true); } var z = Q(poly[0]); g.FillEllipse(Brushes.Orange, z.X - 5 * u, z.Y - 5 * u, 10 * u, 10 * u); } else if (tool != null && start == null && Boost <= 1) { var q = Q(here); g.DrawLine(pen, q.X - 7 * u, q.Y, q.X + 7 * u, q.Y); g.DrawLine(pen, q.X, q.Y - 7 * u, q.X, q.Y + 7 * u); }
                    if (tool == "cut" && Boost <= 1 && Chord(aim ?? here) is var (cr, ce, ca, _, cb)) { using (var thick = new Pen(Color.FromArgb(150, Ink.Tape), Math.Max(3 * u, band)) { }) g.DrawLine(thick, Q(ca), Q(cb)); var cu = cr.U(ce); var side = new P2(-cu.Y, cu.X); double lx = (ca - cr.P(ce)).Dot(cu) - Now.Thick / 2, rx = cr.Len(ce) - lx - Now.Thick; if (lx > 0.1) Dim(cr.P(ce), cr.P(ce) + cu * lx, side, true); if (rx > 0.1) Dim(cr.P(ce + 1) - cu * rx, cr.P(ce + 1), side, true); }
                    if (rule is (P2, P2) l) g.DrawLine(pen, Q(l.a), Q(l.b));
                }
                if (all.Count == 0 && start == null && poly.Count == 0) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(tool == null ? "Вибери внизу «Кімната» і протягни мишею від кута до кута.\nТочний розмір набери цифрами: ширина, Enter, глибина, Enter." : "Протягни мишею від кута до кута", big, soft, new RectangleF(0, 0, Width, H0), mid);
            }
        }
        /// Місце для підпису: усередині кімнати навіть літерою Г.
        static P2 Center(DraftRoom r) { var m = r.Mid; if (r.Inside(m)) return m; P2 best = m; double far = -1; for (int i = 1; i < 12; i++) for (int j = 1; j < 12; j++) { double x0 = r.Pts.Where((_, k) => k % 2 == 0).Min(), x1 = r.Pts.Where((_, k) => k % 2 == 0).Max(), y0 = r.Pts.Where((_, k) => k % 2 == 1).Min(), y1 = r.Pts.Where((_, k) => k % 2 == 1).Max(); var q = new P2(x0 + (x1 - x0) * i / 12, y0 + (y1 - y0) * j / 12); if (!r.Inside(q)) continue; double d = Enumerable.Range(0, r.N).Min(e => { var v = q - r.P(e); double x = Math.Max(0, Math.Min(r.Len(e), v.Dot(r.U(e)))); return (v - r.U(e) * x).Length; }); if (d > far) { far = d; best = q; } } return best; }
    }
}
