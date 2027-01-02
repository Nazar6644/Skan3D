using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    // Назви полів нижче – формат обміну з телефоном: Voltum/Work.swift читає ті самі.
    class WorkValue { public string v = ""; public long t; }
    class WorkNote { public string id = "", room = "", text = "", voice = ""; public long t; public double x, y; public bool client; public List<string> photos = new List<string>(); }
    class WorkPhoto { public string id = "", file = "", room = "", text = ""; public long t; public int wall = -1, stage; public double x, h; public bool hidden; public List<string> groups = new List<string>(); }
    /// Точку посунули на об'єкті: куди (h – висота, x – від лівого кута) і звідки її рухали.
    class WorkMove { public double h, x, bh, bx; public long t; }

    /// Журнал робіт одного об'єкта. Лежить і на комп'ютері, і на телефоні; злиття не залежить від порядку, тому жодна позначка не губиться.
    class Work
    {
        public int v = 1; public string uid = "";
        /// Позначка – час у мілісекундах: додатний – зроблено, від'ємний – позначку зняли. Перемагає пізніша.
        public Dictionary<string, long[]> done = new Dictionary<string, long[]>(); public Dictionary<string, long> bought = new Dictionary<string, long>(), closed = new Dictionary<string, long>();
        /// Виміри: «ключ лінії|поле».
        public Dictionary<string, WorkValue> meas = new Dictionary<string, WorkValue>(); public List<WorkNote> notes = new List<WorkNote>(); public List<WorkPhoto> photos = new List<WorkPhoto>();
        /// Посунуті точки; stop – до якої миті рух уже розглянуто. gone – видалені нотатки й фото.
        public Dictionary<string, WorkMove> moves = new Dictionary<string, WorkMove>(); public Dictionary<string, long> stop = new Dictionary<string, long>(), gone = new Dictionary<string, long>();

        public static readonly string[] Stages = { "Розмітка", "Штроби", "Кабель", "Прилади", "Перевірка" };
        public static readonly (string id, string name, string unit, bool low, string limit)[] Fields = { ("ln", "Ізоляція L–N", "МОм", true, "0,5"), ("lpe", "Ізоляція L–PE", "МОм", true, "0,5"), ("npe", "Ізоляція N–PE", "МОм", true, "0,5"), ("loop", "Петля «фаза – нуль»", "Ом", false, ""), ("rcdt", "ПЗВ, час вимикання", "мс", false, "300"), ("rcdi", "ПЗВ, струм вимикання", "мА", false, "30") };
        public static long Now => (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
        static long Later(long a, long b) => Math.Abs(b) > Math.Abs(a) || Math.Abs(a) == Math.Abs(b) && b > a ? b : a;
        static void Join(Dictionary<string, long> to, Dictionary<string, long> from) { foreach (var x in from) to[x.Key] = to.TryGetValue(x.Key, out var w) ? Later(w, x.Value) : x.Value; }

        /// Додає все новіше з іншої копії.
        public void Merge(Work o)
        {
            foreach (var x in o.done) { var a = new long[Stages.Length]; for (int i = 0; i < a.Length; i++) a[i] = Later(done.TryGetValue(x.Key, out var w) && i < w.Length ? w[i] : 0, i < x.Value.Length ? x.Value[i] : 0); done[x.Key] = a; }
            Join(bought, o.bought); Join(closed, o.closed); Join(stop, o.stop); Join(gone, o.gone);
            // Дві зміни в ту саму мить: обидва боки мають вибрати одне й те саме.
            foreach (var x in o.meas) if (!meas.TryGetValue(x.Key, out var w) || w.t < x.Value.t || w.t == x.Value.t && string.CompareOrdinal(w.v, x.Value.v) < 0) meas[x.Key] = x.Value;
            foreach (var x in o.moves) if (!moves.TryGetValue(x.Key, out var w) || w.t < x.Value.t) moves[x.Key] = x.Value;
            foreach (var x in o.notes) { int i = notes.FindIndex(q => q.id == x.id); if (i < 0) notes.Add(x); else if (notes[i].t < x.t) notes[i] = x; }
            foreach (var x in o.photos) { int i = photos.FindIndex(q => q.id == x.id); if (i < 0) photos.Add(x); else if (photos[i].t < x.t) photos[i] = x; }
            Tidy();
        }
        void Tidy() { foreach (var k in done.Keys.Where(k => done[k] == null || done[k].Length != Stages.Length).ToList()) { var b = new long[Stages.Length]; Array.Copy(done[k] ?? b, b, Math.Min(done[k]?.Length ?? 0, b.Length)); done[k] = b; } notes.RemoveAll(q => gone.TryGetValue(q.id, out var t) && t >= q.t); photos.RemoveAll(q => gone.TryGetValue(q.id, out var t) && t >= q.t); notes = notes.OrderBy(q => q.t).ThenBy(q => q.id, StringComparer.Ordinal).ToList(); photos = photos.OrderBy(q => q.t).ThenBy(q => q.id, StringComparer.Ordinal).ToList(); }

        public bool Is(string point, int stage) => done.TryGetValue(point, out var a) && stage < a.Length && a[stage] > 0;
        public void Set(string point, int stage, bool on) { if (!done.TryGetValue(point, out var a) || a.Length < Stages.Length) { var b = new long[Stages.Length]; a?.CopyTo(b, 0); done[point] = a = b; } if (a[stage] > 0 != on) a[stage] = on ? Now : -Now; }
        public bool Shut(string note) => closed.TryGetValue(note, out var t) && t > 0;
        public void Drop(string id) { gone[id] = Now; Tidy(); }
        public string Value(string line, string field) => meas.TryGetValue(line + "|" + field, out var q) ? q.v : "";
        /// null – не виміряно, інакше чи в межах.
        public static bool? Verdict(string value, bool low, double limit) { if (string.IsNullOrWhiteSpace(value)) return null; bool over = value.StartsWith(">"); var n = Ink.Number(value.TrimStart('>', ' ')); if (n == null) return null; return low ? n >= limit || over && n >= limit * 0.999 : !over && n <= limit; }
        /// Рухи, про які програма ще не вирішила.
        public IEnumerable<KeyValuePair<string, WorkMove>> Waiting => moves.Where(m => !stop.TryGetValue(m.Key, out var t) || t < m.Value.t).ToList();

        static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        public string Text() => Js().Serialize(this);
        public static Work Parse(string t) { var w = Js().Deserialize<Work>(t) ?? new Work(); w.done = w.done ?? new Dictionary<string, long[]>(); w.bought = w.bought ?? new Dictionary<string, long>(); w.closed = w.closed ?? new Dictionary<string, long>(); w.meas = w.meas ?? new Dictionary<string, WorkValue>(); w.notes = w.notes ?? new List<WorkNote>(); w.photos = w.photos ?? new List<WorkPhoto>(); w.moves = w.moves ?? new Dictionary<string, WorkMove>(); w.stop = w.stop ?? new Dictionary<string, long>(); w.gone = w.gone ?? new Dictionary<string, long>(); w.Tidy(); return w; }
        /// Однаковий зміст – однаковий підпис, хоч би в якому порядку він записаний.
        public string Sign()
        {
            var o = new StringBuilder(uid); string N(double d) => Math.Round(d, 3).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); void M(string n, IEnumerable<string> l) { o.Append("\n" + n + ":"); foreach (var x in l.OrderBy(x => x, StringComparer.Ordinal)) o.Append(x).Append(';'); }
            M("done", done.Where(x => x.Value.Any(t => t != 0)).Select(x => x.Key + "=" + string.Join(",", x.Value))); M("bought", bought.Select(x => x.Key + "=" + x.Value)); M("closed", closed.Select(x => x.Key + "=" + x.Value)); M("stop", stop.Select(x => x.Key + "=" + x.Value)); M("gone", gone.Select(x => x.Key + "=" + x.Value)); M("meas", meas.Select(x => x.Key + "=" + x.Value.v + "@" + x.Value.t)); M("moves", moves.Select(x => x.Key + "=" + N(x.Value.h) + "," + N(x.Value.x) + "@" + x.Value.t));
            M("notes", notes.Select(x => x.id + "@" + x.t)); M("photos", photos.Select(x => x.id + "@" + x.t)); return Pocket.Hash(Encoding.UTF8.GetBytes(o.ToString()));
        }

        // MARK: на диску

        /// Журнал лежить поруч із розрахунком проєкту, фото й голос – в окремій теці.
        public static string FileOf(string root, Project p) => p.Name != "" ? FileOf(root, p.Name) : Path.Combine(p.Rooms[0].Folder, "robota.json"); public static string FileOf(string root, string name) => Path.Combine(root, "robota " + Client.Safe(name) + ".json");
        public static string DirOf(string root, Project p) => p.Name != "" ? DirOf(root, p.Name) : Path.Combine(p.Rooms[0].Folder, "З об'єкта"); public static string DirOf(string root, string name) => Path.Combine(root, Client.Safe(name) + ", з об'єкта");
        /// Журнал поруч із файлом електрики.
        public static string Of(string file) => Path.Combine(Path.GetDirectoryName(file), "robota " + Path.GetFileName(file).Substring("elektryka ".Length));
        public static void Rename(string root, string was, string now) { string a = FileOf(root, was), b = FileOf(root, now); if (File.Exists(a) && !File.Exists(b)) File.Move(a, b); a = DirOf(root, was); b = DirOf(root, now); if (Directory.Exists(a) && !Directory.Exists(b)) Directory.Move(a, b); }
        /// Кімната переходить в інший проєкт: її позначки, нотатки, фото й виміри – разом із нею. key – як змінилися ключі ліній.
        public static void Carry(string root, Project from, Project to, string dir, Func<string, string> key)
        {
            var a = Load(FileOf(root, from)); if (a == null) return; var b = Load(FileOf(root, to)) ?? new Work { uid = NewId() }; bool Mine(string id) => id.StartsWith(dir + "|"); foreach (var x in a.done.Where(x => Mine(x.Key)).ToList()) { b.done[x.Key] = x.Value; a.done.Remove(x.Key); } foreach (var x in a.moves.Where(x => Mine(x.Key)).ToList()) { b.moves[x.Key] = x.Value; a.moves.Remove(x.Key); } foreach (var x in a.stop.Where(x => Mine(x.Key)).ToList()) { b.stop[x.Key] = x.Value; a.stop.Remove(x.Key); }
            foreach (var x in a.meas.ToList()) { int i = x.Key.LastIndexOf('|'); string k = x.Key.Substring(0, i), n = key(k); if (n != k || k.Contains("|" + dir + "|")) b.meas[n + x.Key.Substring(i)] = x.Value; } var notes = a.notes.Where(n => n.room == dir).ToList(); var photos = a.photos.Where(p => p.room == dir).ToList(); b.notes.AddRange(notes); b.photos.AddRange(photos); string da = DirOf(root, from), db = DirOf(root, to);
            foreach (var n in notes) { if (a.closed.TryGetValue(n.id, out var t)) b.closed[n.id] = t; a.gone[n.id] = Now; } foreach (var p in photos) a.gone[p.id] = Now; foreach (var f in photos.Select(p => p.file).Concat(notes.SelectMany(n => n.photos)).Concat(notes.Select(n => n.voice)).Where(f => f != "").Distinct()) { string x = Path.Combine(da, Client.Safe(f)), y = Path.Combine(db, Client.Safe(f)); if (File.Exists(x) && !File.Exists(y)) { Directory.CreateDirectory(db); File.Copy(x, y); } } a.Tidy(); b.Tidy(); a.Save(FileOf(root, from)); b.Save(FileOf(root, to));
        }
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 16);
        /// null – журналу ще немає. Пошкоджений файл відкладаємо вбік, а не затираємо.
        public static Work Load(string f) { if (!File.Exists(f)) return null; try { return Parse(File.ReadAllText(f, Encoding.UTF8)); } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { File.Copy(f, f + ".bad", true); return null; } }
        public void Save(string f) { var t = f + ".part"; File.WriteAllText(t, Text(), Encoding.UTF8); if (File.Exists(f)) File.Delete(f); File.Move(t, f); }
    }

    /// Проєкт для телефона: усе пораховано тут, телефон лише показує. Координати плану – метри, спільні для всіх кімнат поверху.
    static class Pocket
    {
        public const int Version = 1;
        public static string Hash(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b), 0, 8).Replace("-", "").ToLowerInvariant(); }
        static double R(double v) => Math.Round(v, 3); static double[] R(P2 p) => new[] { R(p.X), R(p.Y) }; static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
        /// Чого монтажник не ставить: стояки, батареї, пошкодження.
        public static bool Counts(Dot d) => d.K.Power || d.K.Low || d.M.Kind == "Вимикач" || d.M.Kind == "Щит" || d.M.Kind == Net.BoxKind || d.M.Kind == "Лічильник" || d.M.Kind == "Слабкострумова шафа";
        public static string Sort(Dot d) => d.Socket ? "sock" : d.Light ? "light" : d.M.Kind == "Вимикач" ? "sw" : d.M.Kind == "Щит" ? "panel" : d.M.Kind == Net.BoxKind ? "box" : d.K.Low || d.M.Kind == "Слабкострумова шафа" ? "low" : "other";
        public static string NameOf(Dot d) => d.Socket ? "Розетка" + (d.A.Id == "gen" ? "" : ", " + Small(d.A.Name)) : d.Light && d.M.Fit != "" ? Fixture.Of(d.M).Name : d.M.Kind == "Щит" && d.M.Panel > 0 ? "Щит" : d.M.Kind;
        static string Small(string s) => s.Length > 1 && char.IsUpper(s[0]) && !char.IsUpper(s[1]) ? char.ToLower(s[0]) + s.Substring(1) : s;
        /// Найбільший опір петлі, за якого автомат вимкне замикання миттєво.
        public static double LoopLimit(Line l) { var m = BreakerOf(l); string c = m?.Curve ?? (l.Lit ? "B" : "C"); double k = c == "B" ? 5 : c == "D" ? 20 : 10; return 230 / (k * (m?.A ?? l.Breaker)); }
        public static Mod BreakerOf(Line l) => l.Home?.Board?.Spec.Mods.FirstOrDefault(x => x.Line == l.Key && x.K.Breaks);
        /// ПЗВ, за яким стоїть лінія; null – захисту немає.
        public static Mod RcdOf(Line l) { var m = BreakerOf(l); if (m?.K.Rcd == true) return m; return l.Home?.Board != null && l.Home.Board.Feeds.TryGetValue(l.Key, out var f) && f.Rcd != 0 ? l.Home.Board.Spec.Mods.FirstOrDefault(x => x.Id == f.Rcd) : null; }

        public static string Make(List<Room> rooms, NetSettings set, Net net, string title, string uid, IDictionary<int, (string file, RectangleF at)> tops, IEnumerable<Doc> docs)
        {
            var at = new Dictionary<Room, P2>(); foreach (var g in rooms.GroupBy(r => r.Floor)) foreach (var x in RoomPage.Spread(g)) at[x.Key] = x.Value;
            P2 W(Room r, P2 p) => PlanView.Out(r, p, at.TryGetValue(r, out var q) ? q : new P2()); string Dir(Room r) => Net.DirOf(r); object D(params (string k, object v)[] l) => l.Where(x => x.v != null).ToDictionary(x => x.k, x => x.v);
            var list = rooms.Where(r => r.Walls.Any(w => w.Real)).OrderBy(r => r.Floor).ThenBy(r => r.Title).ToList(); var dots = net.Dots.Where(Counts).ToList(); var lines = net.Lines.Where(l => l.Dots.Count > 0 || l.Feeder).ToList(); string Flow(Line l) => "3×" + Net.Mm(l.Section);
            string CableOf(Dot d, Line l) { if (l != null) return (l.Cord.Id == "cu" ? "" : l.Cord.Name + " ") + (l.Mix && !d.Socket ? "3×" + Net.Mm(l.Thin) : Flow(l)); return net.Low.FirstOrDefault(q => q.D.M == d.M)?.Cord.Name ?? ""; }
            var o = new Dictionary<string, object> { ["format"] = "voltum-phone", ["v"] = Version, ["uid"] = uid, ["title"] = title, ["kind"] = set.Type,
                ["client"] = D(("name", set.Client), ("phone", set.Deal?.Phone ?? ""), ("address", set.Address), ("contract", set.Deal?.No ?? ""), ("start", set.Deal?.Start ?? ""), ("end", set.Deal?.End ?? "")),
                ["floors"] = list.Select(r => r.Floor).Distinct().OrderBy(f => f).Select(f => { var has = tops != null && tops.TryGetValue(f, out var t) && t.file != null ? t : (null, RectangleF.Empty); var g = list.Where(r => r.Floor == f && r.Fixed).OrderBy(r => r.Group == " " ? 0 : 1).ThenBy(r => r.Folder, StringComparer.Ordinal).FirstOrDefault(); return D(("no", f), ("name", Room.FloorName(f)), ("walk", g?.Group), ("image", has.Item1), ("at", has.Item1 == null ? null : new[] { R(has.Item2.X), R(has.Item2.Y), R(has.Item2.Width), R(has.Item2.Height) })); }).ToList(),
                ["rooms"] = list.Select(r => D(("id", Dir(r)), ("name", r.Title), ("floor", r.Floor), ("area", Math.Round(r.Area, 2)), ("h", R(r.Height)), ("yard", r.Yard), ("poly", r.Loop > 2 ? r.Walls.Take(r.Loop).SelectMany(w => R(W(r, w.A))).ToArray() : new double[0]),
                    ("walls", r.Walls.Where(w => w.Real).Select(w => D(("id", w.Id), ("no", r.No(w)), ("a", R(W(r, w.A))), ("b", R(W(r, w.B))), ("h", R(Math.Min(r.Height, w.Height * r.Hk))), ("stuff", w.Stuff == "" ? "" : Wall.Stuffs.First(x => x.id == w.Stuff).name), ("holes", w.Holes.Select(h => D(("k", h.Kind), ("x", R(h.X * w.K)), ("w", R(h.W * w.K)), ("b", R(h.Bottom * r.Hk)), ("h", R(h.H * r.Hk)))).ToList()))).ToList()),
                    ("things", r.Things.Select(r.Placed).Select(t => D(("n", t.Name), ("c", t.Corners.SelectMany(c => R(W(r, c))).ToArray()), ("h", R(t.Height)), ("low", R(t.Low)))).ToList()))).ToList(),
                ["points"] = dots.Select(d =>
                {
                    var l = net.LineOf(d.M) ?? (d.M.Kind == "Щит" ? net.Lines.FirstOrDefault(q => q.Feeds?.Dot?.M == d.M) : null); var w = d.M.Wall < 0 ? null : d.R.Walls[d.M.Wall]; var z = d.R.SizeOf(d.M); bool sock = d.Socket || d.M.Kind == "Вимикач"; var low = d.K.Low || d.M.Kind == "Слабкострумова шафа";
                    return D(("id", Net.WayKey(d)), ("room", Dir(d.R)), ("wall", d.M.Wall), ("x", w == null ? 0 : R(d.M.X * w.K)), ("h", R(Math.Min(d.H, d.R.Height))), ("at", R(W(d.R, d.R.Spot(d.M)))), ("n", NameOf(d)), ("k", Sort(d)), ("g", l?.No ?? 0), ("key", l?.Key ?? ""), ("c", Hex(l != null ? Ink.Of(l) : low ? Ink.Low : Ink.Petrol)), ("cab", CableOf(d, l)), ("places", d.M.Places), ("w", R(sock ? 0.071 * d.M.Places + 0.012 : Math.Max(0.08, z.w))), ("t", R(sock ? 0.083 : Math.Max(0.08, z.h))), ("note", d.M.Note ?? ""), ("ip", d.M.Ip));
                }).ToList(),
                ["lines"] = lines.Select(l =>
                {
                    var m = BreakerOf(l); var rcd = RcdOf(l); return D(("no", l.No), ("key", l.Key), ("n", l.Name), ("c", Hex(Ink.Of(l))), ("curve", m != null ? (m.Curve ?? (l.Lit ? "B" : "C")) + m.A : l.Curve), ("dev", m?.K.Name ?? "Автомат"), ("cab", l.Full), ("len", Math.Round(l.Length, 1)), ("board", l.Home.Id), ("dark", l.Dots.Select(d => d.R.Title).Distinct().OrderBy(x => x).ToArray()), ("count", l.Dots.Count), ("loop", Math.Round(LoopLimit(l), 2)), ("calc", Math.Round(Faults.Z(net, l), 2)), ("rcd", rcd != null), ("leak", rcd == null ? 0 : rcd.Leak > 0 ? rcd.Leak : 30), ("lay", l.LayText));
                }).ToList(),
                ["cables"] = Cables(list, net, W, Dir), ["boards"] = net.Nodes.Where(n => n.Board.Spec.Mods.Count > 0).Select(n => D(("id", n.Id), ("n", n.Name), ("rails", n.Board.Spec.Rails), ("per", n.Board.Spec.Per), ("where", n.Dot?.R.Title ?? ""), ("mods", n.Board.Spec.Mods.OrderBy(m => m.Rail).ThenBy(m => m.Pos).Select(m => Module(m, n, net)).ToList()))).ToList(),
                ["bill"] = net.Bill().Select(b => D(("n", b.name), ("q", b.count), ("u", b.unit))).ToList(), ["docs"] = (docs ?? new Doc[0]).Select(d => D(("id", d.Id), ("g", d.Group), ("n", d.Name), ("w", d.What))).ToList() };
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o);
        }

        static object Module(Mod m, PanelNode n, Net net)
        {
            var l = m.Line == "" ? null : net.Lines.FirstOrDefault(q => q.Key == m.Line); int leak = m.K.Rcd ? m.Leak > 0 ? m.Leak : 30 : 0; string amp = m.A <= 0 ? "" : m.K.Breaks && l != null ? (m.Curve ?? (l.Lit ? "B" : "C")) + m.A : m.A + " " + m.K.Unit;
            string what = m.K.What != "" ? m.K.What : m.Kind.StartsWith("main") ? "Вимикає все, що живиться від цього щита" : m.Kind.StartsWith("volt") ? "Вимикає живлення, коли напруга небезпечна" : m.Kind.StartsWith("spd") ? "Гасить імпульси від грози" : m.K.Rcd ? "Вимикає, коли струм витікає на землю" : m.K.Bar ? "З'єднує жили" : ""; if (leak > 0) what += (what == "" ? "" : ". ") + $"Струм витоку {leak} мА";
            return new Dictionary<string, object> { ["id"] = m.Id, ["r"] = m.Rail, ["p"] = m.Pos, ["w"] = m.K.W, ["s"] = m.K.Short, ["a"] = amp, ["n"] = m.K.Name, ["d"] = string.IsNullOrEmpty(m.Note) ? what : m.Note, ["no"] = l?.No ?? 0, ["key"] = m.Line ?? "", ["c"] = Hex(l != null ? Ink.Of(l) : Ink.Soft), ["off"] = m.K.Breaks || m.K.Rcd };
        }

        /// Траси в об'ємі: ламані x, y плану та висота. Кабель уздовж стіни йде на висоті, заданій для цієї стіни.
        static List<object> Cables(List<Room> rooms, Net net, Func<Room, P2, P2> W, Func<Room, string> Dir)
        {
            var o = new List<object>(); foreach (var r in rooms)
            {
                double Level(P2 a, P2 b) { foreach (var w in r.Walls.Where(w => w.Real)) { var u = (w.B - w.A).Unit; bool On(P2 p) { double x = (p - w.A).Dot(u); return Math.Abs((p - w.A).Cross(u)) < 0.06 && x > -0.06 && x < w.Length + 0.06; } if (On(a) && On(b) && (b - a).Length > 0.02) return net.Level(r, w); } return net.Level(r); }
                void Add(int no, string key, Color c, IEnumerable<(P2 p, double h)> line) { var q = new List<double[]>(); foreach (var (p, h) in line) { var s = R(W(r, p)); var z = new[] { s[0], s[1], R(h) }; if (q.Count == 0 || q[q.Count - 1].Zip(z, (a, b) => Math.Abs(a - b)).Max() > 0.004) q.Add(z); } if (q.Count > 1) o.Add(new Dictionary<string, object> { ["g"] = no, ["key"] = key, ["r"] = Dir(r), ["c"] = Hex(c), ["p"] = q.SelectMany(x => x).ToArray() }); }
                void Run(int no, string key, Color c, IEnumerable<P2[]> paths, IEnumerable<Dot> ends, double shift)
                {
                    foreach (var p in paths) { var q = new List<(P2, double)>(); for (int i = 1; i < p.Length; i++) { double h = Level(p[i - 1], p[i]) - shift; q.Add((p[i - 1], h)); q.Add((p[i], h)); } Add(no, key, c, q); }
                    foreach (var d in ends) { double top = (d.M.Wall < 0 ? net.Level(r) : net.Level(r, r.Walls[d.M.Wall])) - shift, h = Math.Min(d.H, r.Height); var q = new List<(P2, double)> { (d.At, top), (d.At, h) }; if (d.Jog > 0.01) q.Add((r.Spot(d.M), h)); Add(no, key, c, q); }
                }
                foreach (var l in net.Lines) { var q = l.Path.Where(s => s.r == r).ToList(); if (q.Count > 0) Run(l.No, l.Key, Ink.Of(l), q.Select(s => s.path), l.Dots.Where(d => d.R == r).Concat(q.Where(s => s.to?.M.Kind == Net.BoxKind).Select(s => s.to)).Distinct(), 0); }
                foreach (var l in net.Low.Where(l => l.D.R == r && l.Path.Length > 1)) Run(0, l.Key, Ink.Low, new[] { l.Path }, new[] { l.D }, 0.03);
            }
            return o;
        }
    }
}
