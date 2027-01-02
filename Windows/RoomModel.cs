using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    struct P2
    {
        public double X, Y;
        public P2(double x, double y) { X = x; Y = y; }
        public static P2 operator +(P2 a, P2 b) => new P2(a.X + b.X, a.Y + b.Y);
        public static P2 operator -(P2 a, P2 b) => new P2(a.X - b.X, a.Y - b.Y);
        public static P2 operator *(P2 a, double k) => new P2(a.X * k, a.Y * k);
        public double Dot(P2 b) => X * b.X + Y * b.Y;
        public double Cross(P2 b) => X * b.Y - Y * b.X;
        public double Length => Math.Sqrt(X * X + Y * Y);
        public P2 Unit { get { var l = Length; return l > 0 ? this * (1 / l) : new P2(1, 0); } }
    }

    class Hole { public string Kind; public double X, Bottom, W, H; }       // X – початок від лівого краю стіни, м
    /// Точка на стіні: X від лівого кута, Y від підлоги. На стелі Wall = -1, а X, Y – частка габариту кімнати.
    class Mark
    {
        public int Wall; public double X, Y; public string Kind = "", Note = "";
        public string Load = "gen"; public double? Watts; public int Group; public bool Smart, Backup;
        /// Номер не міняється: на нього посилаються розміри інших точок.
        public int Id; public string Rx = "L", Ry = "F", Mount = "con", Switch = "1", Lamp = "pan", Sort = "", Tap = ""; public int Places = 1, Ip = 20, Count = 1;
        /// Куди людина відтягнула розмірні лінії, м від точки; null – програма вибирає сама. Розмір предмета, якщо його змінили.
        public double? Ox, Oy, Wide, Tall, Day;
        /// Який щит проєкту тут стоїть: 0 – головний, -1 – ще не вирішено. Розмір корпусу рахується, на диск не йде.
        public int Panel = -1; public double BoxW, BoxH;
        /// Світло: виріб, контур керування («1а», у вимикача – через крапку з комою), колір світла, люмени від виробника, довжина й напрям лінійних.
        public string Fit = "", Ctl = ""; public int Temp; public double Lumen, Len; public bool Turn;
        public double Metres => Len > 0 ? Len : Math.Max(1, Count); public double Units => Fixture.Of(this).Long ? Metres : Count;
        public Mark Copy() => (Mark)MemberwiseClone();
    }
    class Thing
    {
        public string Name; public P2[] Corners; public double Height; /// Від підлоги до низу: верхні шафи, телевізор, котел.
        public double Low;
        /// Відстань від точки до речі на плані, 0 – усередині.
        public double Near(P2 p)
        {
            double best = 1e9; bool all = true, none = true;
            for (int i = 0; i < Corners.Length; i++)
            {
                P2 a = Corners[i], e = Corners[(i + 1) % Corners.Length] - a; double t = Math.Max(0, Math.Min(1, (p - a).Dot(e) / Math.Max(1e-9, e.Dot(e))));
                best = Math.Min(best, (a + e * t - p).Length); if (e.Cross(p - a) > 0) none = false; else all = false;
            }
            return all || none ? 0 : best;
        }
    }

    /// Стіна у плані. A→B іде зліва направо, якщо дивитися на неї з кімнати.
    class Wall
    {
        public int Id; public P2 A, B; public double Height;
        public P2 Sa, Sb;                                                    // як у скані, до правок
        public bool Real = true;                                             // false – розрив контуру без стіни
        public double? Tape; /// З чого стіна, чи несуча, чи з плиткою: від цього залежать підрозетники, штроби й ціна роботи.
        public string Stuff = ""; public bool Bearing, Tile; public static readonly (string id, string name)[] Stuffs = { ("", "Не вказано"), ("conc", "Бетон"), ("brick", "Цегла"), ("block", "Газоблок, піноблок"), ("gyp", "Гіпсокартон"), ("wood", "Дерево") };
        public List<Hole> Holes = new List<Hole>();
        public double Scan => (Sb - Sa).Length;
        public double Length => (B - A).Length;
        /// Перехід від довжини у скані до виправленої.
        public double K => Scan > 0 ? Length / Scan : 1;
    }

    class Photo
    {
        public string File, Note; public double[] T, K; public int W, H, Dw, Dh; public long Depth = -1; public double Blur; public double[] At;
        public double[] Eye => new[] { T[12], T[13], T[14] };
        /// Піксель і відстань уздовж осі камери; камера дивиться вздовж -z.
        public bool Project(double x, double y, double z, out double u, out double v, out double d)
        {
            x -= T[12]; y -= T[13]; z -= T[14];
            double cx = T[0] * x + T[1] * y + T[2] * z, cy = T[4] * x + T[5] * y + T[6] * z, cz = T[8] * x + T[9] * y + T[10] * z;
            d = -cz; u = v = 0;
            if (d < 0.1) return false;
            u = K[0] * cx / d + K[2]; v = -K[1] * cy / d + K[3];
            return u >= 1 && v >= 1 && u < W - 2 && v < H - 2;
        }
    }

    class Room
    {
        public string Folder, Object, Name, Error; public DateTime Created;
        public double FloorY;
        public List<Wall> Walls = new List<Wall>();
        /// Перші Loop стін утворюють замкнений контур.
        public int Loop;
        public bool Square;
        /// Старий вимір: без фото, висоту вікон від підлоги не записано.
        public bool Simple;
        /// Метрів кабелю від щита до дверей кімнати, коли щит в іншому місці.
        public double Feed = 6;
        /// Поверх: 1, 2…; підвал -1. Нульового немає.
        public int Floor = 1; public int Storey => Floor < 0 ? Floor : Floor - 1;
        public static string FloorName(int f) => f < 0 ? f == -1 ? "Підвал" : $"Підвал, рівень {-f}" : f + " поверх";
        public bool? Wet; /// Drawn – накреслена в програмі, а не знята телефоном; Yard – двір.
        /// Стеля: вид, відступ від плити в сантиметрах, ділянки. Підлога: покриття, зони підігріву.
        /// Підлога з плитки по всій кімнаті: так вказано або так заведено для кухні й мокрих кімнат.
        public bool Tiled => Cover == "tile" || Cover == "" && (IsWet || Net.Kitchen(this));
        public string Ceil = "conc", Cover = ""; public double Drop; public List<Piece> Up = new List<Piece>(), Down = new List<Piece>();
        public bool Drawn, Yard; /// Обхід, у якому кімнату зняли разом з іншими: їхні координати спільні. Site – номер об'єкта в телефоні.
        public string Walk = "", Site = "";
        /// Кімната знає своє місце серед інших.
        /// Спільне місце: пробіл – креслення, інакше обхід. Кімнату, дозняту з прив'язкою до креслення, телефон позначає пробілом.
        public string Group => Drawn ? " " : Walk; public bool Fixed => Group != ""; public bool With(Room r) => Fixed && Group == r.Group;
        public bool IsWet => Wet ?? (Yard || new[] { "ванн", "санв", "душ", "туал", "пральн" }.Any(w => (Name ?? "").ToLower().Contains(w)) || Things.Any(t => t.Name == "Ванна" || t.Name == "Унітаз"));
        public double? TapeHeight;
        public List<Thing> Things = new List<Thing>();
        public List<Photo> Photos = new List<Photo>();
        public List<Mark> Marks = new List<Mark>();
        readonly Stack<string> undo = new Stack<string>(), redo = new Stack<string>();
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public string Title => string.IsNullOrEmpty(Name) ? "Кімната " + Created.ToString("dd.MM HH:mm") : Name;
        public double Height => TapeHeight ?? (Walls.Count == 0 ? 0 : Walls.Max(w => w.Height));
        /// Висота стіни після правки рулеткою.
        public double Hk => TapeHeight.HasValue && Walls.Count > 0 ? TapeHeight.Value / Walls.Max(w => w.Height) : 1;
        /// Номер стіни для людини: перша – верхня на плані, далі за годинниковою стрілкою. Окремі стіни – після контуру.
        public static int First(IList<(P2 a, P2 b)> e) { int best = 0; double top = 1e9; for (int i = 0; i < e.Count; i++) { if ((e[i].b - e[i].a).Unit.X < 0.7) continue; double y = (e[i].a.Y + e[i].b.Y) / 2; if (y < top - 0.02) { top = y; best = i; } } return best; }
        public int No(Wall w)
        {
            if (w == null) return 0; if (w.Id >= Loop) return Walls.Take(Loop).Count(x => x.Real) + Walls.Skip(Loop).Where(x => x.Real).TakeWhile(x => x != w).Count() + 1; int s = First(Walls.Take(Loop).Select(x => (x.A, x.B)).ToList()), n = 0;
            for (int k = 0; k < Loop; k++) { var x = Walls[(s + k) % Loop]; if (x.Real) n++; if (x == w) return n; } return n;
        }
        public double Area => Loop < 3 ? 0 : Math.Abs(Shoelace(Walls.Take(Loop).Select(w => w.A).ToArray()));

        static double Shoelace(P2[] p) { double s = 0; for (int i = 0; i < p.Length; i++) s += p[i].Cross(p[(i + 1) % p.Length]); return s / 2; }

        // MARK: читання

        static double[] Nums(object o) => ((System.Collections.IEnumerable)o).Cast<object>().Select(Convert.ToDouble).ToArray();
        static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = 200000000 };

        class Raw { public P2 A, B; public double H, Bottom; public bool Used; }

        public static Room Load(string folder)
        {
            if (!File.Exists(Path.Combine(folder, "kimnata.json"))) return FromDxf(folder);
            var j = Json().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(folder, "kimnata.json"), Encoding.UTF8));
            if ((string)j["format"] != "skan3d-room") throw new InvalidDataException("Це не файл кімнати");
            if (Convert.ToInt32(j["version"]) > 1) throw new InvalidDataException("Файл із новішої версії додатка: онови програму");
            var r = new Room { Folder = folder, Object = (string)j["object"], Name = (string)j["name"], FloorY = Convert.ToDouble(j["floorY"]) };
            r.Drawn = j.TryGetValue("drawn", out var dr) && dr is bool b1 && b1; r.Yard = j.TryGetValue("yard", out var yr) && yr is bool b2 && b2; if (!r.Drawn) { r.Walk = T(j, "walk", ""); } r.Site = T(j, "site", ""); if (I(j, "floor", 1) != 0) r.Floor = I(j, "floor", 1);
            r.Created = DateTime.TryParse(j["created"] as string, CultureInfo.InvariantCulture, DateTimeStyles.None, out var c) ? c : Directory.GetCreationTime(folder);
            IEnumerable<Dictionary<string, object>> L(string n) => ((System.Collections.IEnumerable)j[n]).Cast<Dictionary<string, object>>();
            foreach (var p in L("photos"))
            {
                var q = new Photo { File = Path.Combine(folder, Path.GetFileName((string)p["file"])), T = Nums(p["t"]), K = Nums(p["k"]), W = Convert.ToInt32(p["w"]), H = Convert.ToInt32(p["h"]), Blur = Convert.ToDouble(p["blur"]), Note = (string)p["note"] };
                if (p.TryGetValue("at", out var at) && at != null) q.At = Nums(at);
                if (p.TryGetValue("depth", out var d) && d != null) { q.Depth = Convert.ToInt64(d); q.Dw = Convert.ToInt32(p["dw"]); q.Dh = Convert.ToInt32(p["dh"]); }
                if (File.Exists(q.File)) r.Photos.Add(q);
            }
            Raw S(Dictionary<string, object> s)
            {
                var t = Nums(s["t"]); double w = Convert.ToDouble(s["w"]), h = Convert.ToDouble(s["h"]);
                var mid = new P2(t[12], t[14]); var u = new P2(t[0], t[2]).Unit;
                return new Raw { A = mid - u * (w / 2), B = mid + u * (w / 2), H = h, Bottom = t[13] - h / 2 };
            }
            r.Build(L("walls").Select(S).Where(w => (w.B - w.A).Length > 0.05).ToList());
            foreach (var kind in new[] { "doors", "windows", "openings" })
                foreach (var h in L(kind).Select(S)) r.Attach(h, kind);
            foreach (var t in L("things"))
            {
                double[] m = Nums(t["center"]), a = Nums(t["axis"]), s = Nums(t["size"]);
                var u = new P2(a[0], a[2]).Unit; var v = new P2(-u.Y, u.X); var o = new P2(m[0], m[2]);
                double low = m[1] - s[1] / 2 - r.FloorY; r.Things.Add(new Thing { Name = (string)t["name"], Height = s[1], Low = low > 0.3 ? Math.Round(low, 3) : 0, Corners = new[] { o - u * (s[0] / 2) - v * (s[2] / 2), o + u * (s[0] / 2) - v * (s[2] / 2), o + u * (s[0] / 2) + v * (s[2] / 2), o - u * (s[0] / 2) + v * (s[2] / 2) } });
            }
            return r.Finish();
        }

        Room Finish()
        {
            var r = this;
            r.Level();
            var edits = Path.Combine(Folder, "pravky.json");
            if (File.Exists(edits)) try { r.Restore(File.ReadAllText(edits, Encoding.UTF8)); } catch (Exception) { r.Error = "Файл правок пошкоджено, показую скан без них"; }
            else foreach (var p in r.Photos.Where(p => p.Note != "" && p.At != null)) r.MarkFrom(p);
            r.Solve();
            return r;
        }

        /// Старі «Виміри кімнати» не мають файлу кімнати, але план і розміри в них є.
        static Room FromDxf(string folder)
        {
            var r = new Room { Folder = folder, Object = "", Name = "", Simple = true, Created = Library.When(folder) };
            var t = File.ReadAllLines(Path.Combine(folder, "plan.dxf")); var lines = new Dictionary<string, List<(P2 a, P2 b)>>();
            double N(string s) => double.Parse(s, CultureInfo.InvariantCulture) / 1000;
            int i = 0;
            while (i + 1 < t.Length)
            {
                if (t[i].Trim() != "0" || t[i + 1].Trim() != "LINE") { i += 2; continue; }
                var v = new Dictionary<string, string>();
                for (i += 2; i + 1 < t.Length && t[i].Trim() != "0"; i += 2) v[t[i].Trim()] = t[i + 1].Trim();
                if (!lines.TryGetValue(v["8"], out var l)) lines[v["8"]] = l = new List<(P2, P2)>();
                l.Add((new P2(N(v["10"]), -N(v["20"])), new P2(N(v["11"]), -N(v["21"]))));
            }
            // Висоти записано поруч текстом, у тому ж порядку.
            var high = new Dictionary<string, List<double>>(); string part = ""; double all = 2.7; var names = new List<string>(); var txt = Path.Combine(folder, "rozmiry.txt");
            if (File.Exists(txt)) foreach (var s in File.ReadAllLines(txt, Encoding.UTF8))
                {
                    var h = System.Text.RegularExpressions.Regex.Match(s, @"висота:? (\d+[.,]\d+) м", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    var thing = System.Text.RegularExpressions.Regex.Match(s, @"^(.+): \d+[.,]\d+ м × \d+[.,]\d+ м × ");
                    if (thing.Success) { names.Add(thing.Groups[1].Value); continue; }
                    if (s.StartsWith("Висота") && h.Success) all = double.Parse(h.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                    else if (h.Success && s.Length > 0 && char.IsDigit(s[0])) { if (!high.ContainsKey(part)) high[part] = new List<double>(); high[part].Add(double.Parse(h.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture)); }
                    else if (s.Trim() != "") part = s.Trim();
                }
            double High(string p, int k, double other) => high.TryGetValue(p, out var l) && k < l.Count ? l[k] : other;
            if (!lines.TryGetValue("STINY", out var walls)) throw new InvalidDataException("У плані немає стін");
            r.Build(walls.Select((w, k) => new Raw { A = w.a, B = w.b, H = High("Стіни", k, all) }).Where(w => (w.B - w.A).Length > 0.05).ToList());
            foreach (var q in new[] { ("DVERI", "doors", "Двері", 2.05), ("VIKNA", "windows", "Вікна", 1.4), ("PROREZY", "openings", "Прорізи", 2.05) })
                if (lines.TryGetValue(q.Item1, out var l)) for (int k = 0; k + 3 < l.Count; k += 4)
                    {
                        double h = High(q.Item3, k / 4, q.Item4);
                        r.Attach(new Raw { A = (l[k].a + l[k + 1].a) * 0.5, B = (l[k].b + l[k + 1].b) * 0.5, H = h, Bottom = q.Item2 == "windows" ? Math.Max(0, Math.Min(0.9, all - h)) : 0 }, q.Item2);
                    }
            if (lines.TryGetValue("MEBLI", out var m)) for (int k = 0; k + 3 < m.Count; k += 4) r.Things.Add(new Thing { Name = k / 4 < names.Count ? names[k / 4] : "", Corners = new[] { m[k].a, m[k + 1].a, m[k + 2].a, m[k + 3].a } });
            return r.Finish();
        }

        /// Ставить позначку там, куди наводили «Фото місця».
        void MarkFrom(Photo p)
        {
            var q = Turn(new P2(p.At[0], p.At[2]));
            var w = Walls.Where(x => x.Real).OrderBy(x => Off(x, q)).FirstOrDefault();
            if (w == null || Off(w, q) > 0.5) return;
            Marks.Add(new Mark { Wall = w.Id, X = Math.Max(0, Math.Min(w.Scan, (q - w.Sa).Dot((w.Sb - w.Sa).Unit))), Y = Math.Max(0, p.At[1] - FloorY), Kind = p.Note, Note = "Фото місця" });
        }
        static double Off(Wall w, P2 q)
        {
            var u = (w.Sb - w.Sa).Unit; double x = (q - w.Sa).Dot(u), over = Math.Max(0, Math.Max(-x, x - w.Scan));
            return Math.Abs((q - w.Sa).Cross(u)) + over;
        }

        // MARK: контур

        void Build(List<Raw> raw)
        {
            List<(Raw w, bool flip, bool gap)> best = null; double bestScore = 0;
            foreach (var reach in new[] { 0.6, 2.5 })
            {
                foreach (var start in raw)
                {
                    foreach (var w in raw) w.Used = false;
                    var chain = new List<(Raw w, bool flip, bool gap)> { (start, false, false) };
                    start.Used = true;
                    var end = start.B; double gaps = 0; bool closed = false;
                    while (true)
                    {
                        Raw next = null; bool flip = false; double d = reach;
                        foreach (var w in raw.Where(w => !w.Used))
                        {
                            if ((w.A - end).Length < d) { d = (w.A - end).Length; next = w; flip = false; }
                            if ((w.B - end).Length < d) { d = (w.B - end).Length; next = w; flip = true; }
                        }
                        double home = (start.A - end).Length;
                        if (chain.Count > 2 && home <= d && home < reach) { closed = true; gaps += home; break; }
                        if (next == null) break;
                        next.Used = true; gaps += d;
                        chain.Add((next, flip, false));
                        end = flip ? next.A : next.B;
                    }
                    double score = closed ? chain.Sum(x => (x.w.B - x.w.A).Length) - gaps * 3 : 0;
                    if (score > bestScore + 1e-6) { bestScore = score; best = chain; }
                }
                if (best != null) break;
            }
            var used = new HashSet<Raw>();
            if (best != null)
            {
                var e = best.Select(x => { used.Add(x.w); return new Wall { A = x.flip ? x.w.B : x.w.A, B = x.flip ? x.w.A : x.w.B, Height = x.w.H }; }).ToList();
                var loop = new List<Wall>();
                for (int i = 0; i < e.Count; i++)
                {
                    Wall a = e[i], b = e[(i + 1) % e.Count];
                    loop.Add(a);
                    P2 u = (a.B - a.A).Unit, v = (b.B - b.A).Unit; double gap = (b.A - a.B).Length, cr = u.Cross(v);
                    if (Math.Abs(cr) > 0.25)
                    {
                        var x = a.A + u * ((b.A - a.A).Cross(v) / cr);
                        if ((x - a.B).Length < 0.6 && (x - b.A).Length < 0.6) { a.B = x; b.A = x; continue; }
                    }
                    if (gap < 0.05) { var m = (a.B + b.A) * 0.5; a.B = m; b.A = m; }
                    else loop.Add(new Wall { A = a.B, B = b.A, Height = a.Height, Real = false });
                }
                // За годинниковою стрілкою на екрані (x праворуч, z донизу): тоді A→B це зліва направо зсередини.
                if (Shoelace(loop.Select(w => w.A).ToArray()) < 0)
                {
                    loop.Reverse();
                    foreach (var w in loop) { var t = w.A; w.A = w.B; w.B = t; }
                }
                Walls = loop; Loop = loop.Count;
            }
            foreach (var w in raw.Where(w => !used.Contains(w)))
            {
                var x = new Wall { A = w.A, B = w.B, Height = w.H };
                // Окрема стіна: лицем туди, звідки її знімали.
                if (Photos.Sum(p => Math.Sign((x.B - x.A).Cross(new P2(p.T[12], p.T[14]) - x.A))) < 0) { var t = x.A; x.A = x.B; x.B = t; }
                Walls.Add(x);
            }
            for (int i = 0; i < Walls.Count; i++) { Walls[i].Id = i; Walls[i].Sa = Walls[i].A; Walls[i].Sb = Walls[i].B; }
        }

        void Attach(Raw h, string kind)
        {
            var m = (h.A + h.B) * 0.5;
            var w = Walls.OrderBy(x => Off(x, m)).FirstOrDefault();
            if (w == null || Off(w, m) > 0.5) return;
            var u = (w.Sb - w.Sa).Unit; double a = (h.A - w.Sa).Dot(u), b = (h.B - w.Sa).Dot(u), l = Math.Max(0, Math.Min(a, b)), r = Math.Min(w.Scan, Math.Max(a, b));
            if (r - l > 0.1) w.Holes.Add(new Hole { Kind = kind, X = l, W = r - l, H = h.H, Bottom = Math.Max(0, h.Bottom - FloorY) });
        }

        double cos = 1, sin;
        P2 Turn(P2 p) => new P2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
        /// Точка плану (до правок) назад у координати скану.
        public P2 Back(P2 p) => new P2(p.X * cos + p.Y * sin, -p.X * sin + p.Y * cos);

        /// Повертає план так, щоб найдовша стіна лежала рівно.
        void Level()
        {
            var w = Walls.Where(x => x.Real).OrderByDescending(x => x.Scan).FirstOrDefault();
            if (w == null) return;
            var d = (w.Sb - w.Sa).Unit; double a = Math.Atan2(d.Y, d.X); a -= Math.Round(a / (Math.PI / 2)) * Math.PI / 2;
            cos = Math.Cos(-a); sin = Math.Sin(-a);
            foreach (var x in Walls) { x.Sa = Turn(x.Sa); x.Sb = Turn(x.Sb); x.A = x.Sa; x.B = x.Sb; }
            foreach (var t in Things) t.Corners = t.Corners.Select(Turn).ToArray();
        }

        // MARK: правки

        /// Перераховує кути кімнати: виміряні стіни стають точними, решта змінюється якнайменше.
        public void Solve()
        {
            foreach (var w in Walls.Skip(Loop))
            {
                w.A = w.Sa; w.B = w.Sb;
                if (w.Tape.HasValue) { var m = (w.Sa + w.Sb) * 0.5; var u = (w.Sb - w.Sa).Unit; w.A = m - u * (w.Tape.Value / 2); w.B = m + u * (w.Tape.Value / 2); }
            }
            int n = Loop;
            if (n < 3) return;
            var dir = Walls.Take(n).Select(w => (w.Sb - w.Sa).Unit).ToArray();
            if (Square) for (int i = 0; i < n; i++)
                {
                    double a = Math.Atan2(dir[i].Y, dir[i].X), s = Math.Round(a / (Math.PI / 2)) * Math.PI / 2;
                    if (Math.Abs(a - s) < 8 * Math.PI / 180) dir[i] = new P2(Math.Cos(s), Math.Sin(s));
                }
            // Найменші квадрати: невідомі – зсуви кутів, перший кут стоїть на місці.
            int m2 = 2 * (n - 1); var M = new double[m2, m2 + 1];
            void Row(int i, int k, P2 c, double target, double weight)
            {
                // c · (V[k] − V[i]) = target
                var idx = new[] { k == 0 ? -1 : 2 * (k - 1), k == 0 ? -1 : 2 * (k - 1) + 1, i == 0 ? -1 : 2 * (i - 1), i == 0 ? -1 : 2 * (i - 1) + 1 };
                var val = new[] { c.X, c.Y, -c.X, -c.Y };
                for (int a = 0; a < 4; a++) if (idx[a] >= 0)
                    {
                        for (int b = 0; b < 4; b++) if (idx[b] >= 0) M[idx[a], idx[b]] += weight * val[a] * val[b];
                        M[idx[a], m2] += weight * val[a] * target;
                    }
            }
            for (int i = 0; i < n; i++)
            {
                var w = Walls[i]; int k = (i + 1) % n;
                Row(i, k, dir[i], w.Tape ?? w.Scan, w.Tape.HasValue ? 1e6 : 1);
                Row(i, k, new P2(-dir[i].Y, dir[i].X), 0, 1e3);
            }
            for (int c = 0; c < m2; c++)
            {
                int p = c; for (int r = c + 1; r < m2; r++) if (Math.Abs(M[r, c]) > Math.Abs(M[p, c])) p = r;
                if (Math.Abs(M[p, c]) < 1e-12) return;
                if (p != c) for (int q = 0; q <= m2; q++) { var t = M[p, q]; M[p, q] = M[c, q]; M[c, q] = t; }
                for (int r = 0; r < m2; r++) if (r != c) { double f = M[r, c] / M[c, c]; if (f != 0) for (int q = c; q <= m2; q++) M[r, q] -= f * M[c, q]; }
            }
            var V = new P2[n]; V[0] = Walls[0].Sa;
            // Рівняння записані для різниць, тому розв'язок відлічується від першого кута.
            for (int i = 1; i < n; i++) V[i] = V[0] + new P2(M[2 * (i - 1), m2] / M[2 * (i - 1), 2 * (i - 1)], M[2 * (i - 1) + 1, m2] / M[2 * (i - 1) + 1, 2 * (i - 1) + 1]);
            for (int i = 0; i < n; i++) { Walls[i].A = V[i]; Walls[i].B = V[(i + 1) % n]; }
        }

        /// Наскільки заміри суперечать один одному: похибка довжини або перекіс кутів, м.
        public double Conflict
        {
            get
            {
                double worst = Walls.Where(w => w.Tape.HasValue).Select(w => Math.Abs(w.Length - w.Tape.Value)).DefaultIfEmpty(0).Max();
                if (!Square && Walls.Any(w => w.Tape.HasValue)) foreach (var w in Walls.Take(Loop)) worst = Math.Max(worst, Math.Abs((w.B - w.A).Cross((w.Sb - w.Sa).Unit)));
                return worst;
            }
        }

        public string State() => Json().Serialize(new Dictionary<string, object> {
            ["name"] = Name, ["object"] = Object, ["square"] = Square, ["height"] = TapeHeight, ["feed"] = Feed, ["wet"] = Wet, ["floor"] = Floor,
            ["tape"] = Walls.Where(w => w.Tape.HasValue).Select(w => new[] { w.Id, w.Tape.Value }).ToArray(),
            ["walls"] = Walls.Where(w => w.Stuff != "" || w.Bearing || w.Tile).Select(w => new Dictionary<string, object> { ["id"] = w.Id, ["stuff"] = w.Stuff, ["bear"] = w.Bearing, ["tile"] = w.Tile }).ToArray(),
            ["marks"] = Marks.Select(m => new Dictionary<string, object> { ["wall"] = m.Wall, ["x"] = m.X, ["y"] = m.Y, ["kind"] = m.Kind, ["note"] = m.Note, ["load"] = m.Load, ["watts"] = m.Watts, ["group"] = m.Group, ["smart"] = m.Smart, ["backup"] = m.Backup, ["id"] = m.Id, ["rx"] = m.Rx, ["ry"] = m.Ry, ["mount"] = m.Mount, ["sw"] = m.Switch, ["sort"] = m.Sort, ["lamp"] = m.Lamp, ["places"] = m.Places, ["ip"] = m.Ip, ["count"] = m.Count, ["ox"] = m.Ox, ["oy"] = m.Oy, ["wide"] = m.Wide, ["tall"] = m.Tall, ["panel"] = m.Panel, ["tap"] = m.Tap, ["day"] = m.Day, ["fit"] = m.Fit, ["ctl"] = m.Ctl, ["temp"] = m.Temp, ["lm"] = m.Lumen, ["len"] = m.Len, ["turn"] = m.Turn }).ToArray(),
            ["ceil"] = Ceil, ["drop"] = Drop, ["cover"] = Cover, ["up"] = Up.Select(p => p.Json()).ToArray(), ["down"] = Down.Select(p => p.Json()).ToArray() });

        static int I(Dictionary<string, object> j, string k, int def) => j.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v) : def;
        static double? D(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) && v != null ? Convert.ToDouble(v) : (double?)null;
        /// Розмір щита приходить із його корпусу.
        public (double w, double h) PanelSize = (0.32, 0.38);
        public (double w, double h) SizeOf(Mark m) { var k = Kind.Of(m.Kind); var s = m.Kind == "Щит" ? m.BoxW > 0 ? (m.BoxW, m.BoxH) : PanelSize : (k.W, k.T); return (m.Wide ?? s.Item1, m.Tall ?? s.Item2); }
        /// Великі речі міряємо від краю, дрібні – від центра.
        double Half(Mark m, bool x) { var s = SizeOf(m); double v = x ? s.w : s.h; return v >= 0.15 ? v / 2 : 0; }
        public double Gap(Mark m, bool x) { var w = Walls[m.Wall]; double d = Math.Abs((x ? m.X * w.K : m.Y * Hk) - Ref(m, x).v); return Math.Max(0, d - Half(m, x)); }
        static string T(Dictionary<string, object> j, string k, string def) => j.TryGetValue(k, out var v) && v is string s ? s : def;
        /// Кожна позначка має свій номер; копія дістає новий.
        void Number() { var used = new HashSet<int>(); int top = Marks.Select(m => m.Id).DefaultIfEmpty(0).Max(); foreach (var m in Marks) if (m.Id == 0 || !used.Add(m.Id)) { m.Id = ++top; used.Add(m.Id); } }

        /// Звідки можна міряти: кути, підлога, стеля, краї дверей і вікон, інші точки. Метри вже з правками.
        public List<(string id, double v, string name)> Refs(Mark m, bool x)
        {
            var w = Walls[m.Wall]; var o = x ? new List<(string, double, string)> { ("L", 0, "лівий кут"), ("R", w.Length, "правий кут") } : new List<(string, double, string)> { ("F", 0, "підлога"), ("C", w.Height * Hk, "стеля") };
            for (int i = 0; i < w.Holes.Count; i++)
            {
                var h = w.Holes[i]; string n = h.Kind == "windows" ? "вікно" : h.Kind == "doors" ? "двері" : "проріз";
                if (x) { o.Add(("a" + i, h.X * w.K, n + ", лівий край")); o.Add(("b" + i, (h.X + h.W) * w.K, n + ", правий край")); } else { if (h.Bottom > 0.05) o.Add(("a" + i, h.Bottom * Hk, n + ", низ")); o.Add(("b" + i, (h.Bottom + h.H) * Hk, n + ", верх")); }
            }
            foreach (var q in Marks.Where(q => q != m && q.Wall == m.Wall && q.Id != 0)) o.Add(("m" + q.Id, x ? q.X * w.K : q.Y * Hk, (Kind.Of(q.Kind).Name == "Розетка" ? Appliance.Of(q.Load).Name : q.Kind).ToLower()));
            return o;
        }
        public (string id, double v, string name) Ref(Mark m, bool x) { var o = Refs(m, x); int i = o.FindIndex(r => r.id == (x ? m.Rx : m.Ry)); return o[Math.Max(0, i)]; }
        /// Ставить точку на відстані від вибраного місця, з того самого боку.
        public void Away(Mark m, bool x, double d)
        {
            var w = Walls[m.Wall]; double r = Ref(m, x).v, now = x ? m.X * w.K : m.Y * Hk; d += Half(m, x); double top = x ? w.Length : w.Height * Hk, v = now < r - 1e-6 || r >= top - 1e-6 ? r - d : r + d;
            if (v < 0 || v > top) v = 2 * r - v; v = Math.Max(0, Math.Min(top, v)); if (x) m.X = Math.Round(v / w.K, 4); else m.Y = Math.Round(v / Hk, 4);
        }

        void Restore(string text)
        {
            var j = Json().Deserialize<Dictionary<string, object>>(text);
            var marks = ((System.Collections.IEnumerable)j["marks"]).Cast<Dictionary<string, object>>().Select(m => new Mark { Wall = Convert.ToInt32(m["wall"]), X = Convert.ToDouble(m["x"]), Y = Convert.ToDouble(m["y"]), Kind = (string)m["kind"], Note = (string)m["note"],
                Load = m.TryGetValue("load", out var l) && l != null ? (string)l : "gen", Watts = m.TryGetValue("watts", out var v) && v != null ? Convert.ToDouble(v) : (double?)null, Group = m.TryGetValue("group", out var g) ? Convert.ToInt32(g) : 0,
                Smart = m.TryGetValue("smart", out var sm) && (bool)sm, Backup = m.TryGetValue("backup", out var bk) && (bool)bk,
                Id = I(m, "id", 0), Rx = T(m, "rx", "L"), Ry = T(m, "ry", "F"), Mount = T(m, "mount", "con"), Switch = T(m, "sw", "1"), Sort = T(m, "sort", ""), Lamp = T(m, "lamp", "pan"), Places = Math.Max(1, I(m, "places", 1)), Ip = I(m, "ip", 20), Count = Math.Max(1, I(m, "count", 1)), Ox = D(m, "ox"), Oy = D(m, "oy"), Wide = D(m, "wide"), Tall = D(m, "tall"), Panel = I(m, "panel", -1), Tap = T(m, "tap", ""), Day = D(m, "day"), Fit = T(m, "fit", ""), Ctl = T(m, "ctl", ""), Temp = I(m, "temp", 0), Lumen = D(m, "lm") ?? 0, Len = D(m, "len") ?? 0, Turn = m.TryGetValue("turn", out var tn) && tn is bool tb && tb }).Where(m => m.Wall >= -1 && m.Wall < Walls.Count).ToList();
            var tape = ((System.Collections.IEnumerable)j["tape"]).Cast<object>().Select(Nums).ToList();
            Name = (string)j["name"]; Object = (string)j["object"]; Square = (bool)j["square"]; TapeHeight = j["height"] == null ? (double?)null : Convert.ToDouble(j["height"]);
            Feed = j.TryGetValue("feed", out var fd) ? Convert.ToDouble(fd) : 6; Wet = j.TryGetValue("wet", out var we) ? (bool?)we : null; Floor = I(j, "floor", 1); if (Floor == 0) Floor = 1;
            Ceil = T(j, "ceil", "conc"); Drop = D(j, "drop") ?? 0; Cover = T(j, "cover", ""); Up = Piece.List(j, "up"); Down = Piece.List(j, "down"); foreach (var w in Walls) { w.Tape = null; w.Stuff = ""; w.Bearing = w.Tile = false; } if (j.TryGetValue("walls", out var wl) && wl is System.Collections.IEnumerable wi) foreach (var q in wi.OfType<Dictionary<string, object>>()) { var w = Walls.FirstOrDefault(x => x.Id == I(q, "id", -1)); if (w == null) continue; w.Stuff = T(q, "stuff", ""); w.Bearing = q.TryGetValue("bear", out var b1) && b1 is bool b2 && b2; w.Tile = q.TryGetValue("tile", out var t1) && t1 is bool t2 && t2; }
            foreach (var t in tape) if (t[0] >= 0 && t[0] < Walls.Count) Walls[(int)t[0]].Tape = t[1];
            Marks = marks; Number();
        }

        /// Скан лишається недоторканим: усі правки лежать окремим файлом.
        public void Edit(Action change)
        {
            var was = State(); undo.Push(was); redo.Clear();
            change(); Number(); Solve(); Save(); Edited?.Invoke(this, was, State());
        }
        /// Кожна правка будь-якої кімнати: кімната, стан до і після.
        public static event Action<Room, string, string> Edited;
        /// Повертає кімнату до збереженого стану. Проєкт, якому вона належить, не міняється.
        public void Reset(string state) { var o = Object; Restore(state); Object = o; Solve(); Save(); }
        /// Знімок для фонової роботи: на диск не пише нічого.
        public bool Still; public static Room Twin(string folder, string state) { var r = Load(folder); r.Still = true; var o = r.Object; r.Restore(state); r.Solve(); return r; }
        public void Save()
        {
            if (Still) return;
            string p = Path.Combine(Folder, "pravky.json"), t = p + ".part";
            File.WriteAllText(t, State(), Encoding.UTF8);
            if (File.Exists(p)) File.Delete(p);
            File.Move(t, p);
        }
        public void Undo() { if (CanUndo) { redo.Push(State()); Restore(undo.Pop()); Solve(); Save(); } }
        public void Redo() { if (CanRedo) { undo.Push(State()); Restore(redo.Pop()); Solve(); Save(); } }

        // MARK: DXF

        /// План у DXF R12, міліметри, з виправленими розмірами.
        public string Dxf()
        {
            var o = new StringBuilder("0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1009\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n");
            var layers = new[] { ("STINY", 7), ("DVERI", 30), ("VIKNA", 4), ("PROREZY", 8), ("MEBLI", 3), ("TOCHKY", 1), ("ROZMIRY", 2) };
            o.Append($"0\nSECTION\n2\nTABLES\n0\nTABLE\n2\nLAYER\n70\n{layers.Length}\n");
            foreach (var l in layers) o.Append($"0\nLAYER\n2\n{l.Item1}\n70\n0\n62\n{l.Item2}\n6\nCONTINUOUS\n");
            o.Append("0\nENDTAB\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n");
            string F(double v) => (v * 1000).ToString("0.0", CultureInfo.InvariantCulture);
            void Line(P2 a, P2 b, string l) => o.Append($"0\nLINE\n8\n{l}\n10\n{F(a.X)}\n20\n{F(-a.Y)}\n30\n0.0\n11\n{F(b.X)}\n21\n{F(-b.Y)}\n31\n0.0\n");
            void Text(string s, P2 p, double h, double deg, string l) => o.Append($"0\nTEXT\n8\n{l}\n10\n{F(p.X)}\n20\n{F(-p.Y)}\n30\n0.0\n40\n{F(h)}\n1\n{Latin(s)}\n50\n{deg.ToString("0.0", CultureInfo.InvariantCulture)}\n72\n1\n11\n{F(p.X)}\n21\n{F(-p.Y)}\n31\n0.0\n");
            foreach (var w in Walls.Where(w => w.Real))
            {
                Line(w.A, w.B, "STINY");
                var u = (w.B - w.A).Unit; var n = new P2(u.Y, -u.X);         // назовні
                if (w.Length > 0.3)
                {
                    P2 a = w.A + n * 0.35, b = w.B + n * 0.35;
                    Line(a, b, "ROZMIRY");
                    foreach (var p in new[] { (a, w.A), (b, w.B) }) { Line(p.Item2 + n * 0.05, p.Item1 + n * 0.08, "ROZMIRY"); var t = (u + n) * 0.05; Line(p.Item1 - t, p.Item1 + t, "ROZMIRY"); }
                    double deg = -Math.Atan2(u.Y, u.X) * 180 / Math.PI; if (deg > 90.5) deg -= 180; else if (deg < -89.5) deg += 180;
                    Text(Math.Round(w.Length * 1000).ToString("0"), (a + b) * 0.5 + n * 0.06, 0.12, deg, "ROZMIRY");
                }
                foreach (var h in w.Holes)
                {
                    var l = h.Kind == "doors" ? "DVERI" : h.Kind == "windows" ? "VIKNA" : "PROREZY"; P2 a = w.A + u * (h.X * w.K), b = w.A + u * ((h.X + h.W) * w.K), t = n * 0.05;
                    Line(a - t, b - t, l); Line(a + t, b + t, l); Line(a - t, a + t, l); Line(b - t, b + t, l);
                }
            }
            foreach (var t in Things.Select(Placed)) { for (int i = 0; i < 4; i++) Line(t.Corners[i], t.Corners[(i + 1) % 4], "MEBLI"); Text(t.Name, (t.Corners[0] + t.Corners[2]) * 0.5, 0.09, 0, "MEBLI"); }
            foreach (var m in Marks)
            {
                var p = Place(m); o.Append($"0\nCIRCLE\n8\nTOCHKY\n10\n{F(p.X)}\n20\n{F(-p.Y)}\n30\n{F(HeightOf(m))}\n40\n40.0\n");
                Text(m.Kind + " h=" + Math.Round(HeightOf(m) * 1000), p + new P2(0, 0.15), 0.07, 0, "TOCHKY");
            }
            return o.Append("0\nENDSEC\n0\nEOF\n").ToString();
        }

        public (P2 lo, P2 size) Box()
        {
            var p = Walls.Where(w => w.Real).SelectMany(w => new[] { w.A, w.B }).ToArray(); if (p.Length == 0) return (new P2(0, 0), new P2(1, 1));
            var lo = new P2(p.Min(q => q.X), p.Min(q => q.Y)); return (lo, new P2(p.Max(q => q.X), p.Max(q => q.Y)) - lo);
        }
        /// Точна точка на плані: на лінії стіни або на стелі.
        public P2 Spot(Mark m) { if (m.Wall < 0) { var b = Box(); return b.lo + new P2(b.size.X * m.X, b.size.Y * m.Y); } var w = Walls[m.Wall]; return w.A + (w.B - w.A).Unit * (m.X * w.K); }
        public double HeightOf(Mark m) => m.Wall < 0 ? Height : m.Y * Hk;
        /// Ставить позначку на найближчу стіну або на стелю.
        public void Put(Mark m, P2 p)
        {
            if (m.Kind == "Світильник" || (m.Kind == Net.BoxKind || Kind.Of(m.Kind).Top) && Loop > 2 && Inside(p) && Closest(p) is Wall near && Away(near, p) > 0.45) { var b = Box(); m.Wall = -1; m.X = Math.Round(Math.Max(0.02, Math.Min(0.98, (p.X - b.lo.X) / b.size.X)), 3); m.Y = Math.Round(Math.Max(0.02, Math.Min(0.98, (p.Y - b.lo.Y) / b.size.Y)), 3); return; }
            var w = Closest(p); if (w == null) return;
            if (m.Kind == Net.BoxKind && (m.Y <= 0.01 || m.Wall < 0 || m.Y * Hk > Math.Min(Height, w.Height * Hk) - 0.1)) { m.Y = Math.Round((Math.Min(Height, w.Height * Hk) - 0.25) / Hk, 3); m.Ry = "C"; }
            if (m.Mount == "con" && (w.Stuff == "gyp" || w.Stuff == "wood")) m.Mount = "gyp"; else if (m.Mount == "gyp" && w.Stuff != "" && w.Stuff != "gyp" && w.Stuff != "wood") m.Mount = "con"; m.Wall = w.Id; m.X = Math.Round(Math.Max(0, Math.Min(w.Length, (p - w.A).Dot((w.B - w.A).Unit))) / w.K, 3);
        }
        static double Away(Wall w, P2 p) { var u = (w.B - w.A).Unit; double t = Math.Max(0, Math.Min(w.Length, (p - w.A).Dot(u))); return (w.A + u * t - p).Length; }
        public Wall Closest(P2 p) => Walls.Where(w => w.Real).OrderBy(w => Away(w, p)).FirstOrDefault();

        public bool Inside(P2 p)
        {
            bool o = false;
            for (int i = 0; i < Loop; i++) { P2 a = Walls[i].A, b = Walls[i].B; if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) o = !o; }
            return o || Walls.Take(Loop).Any(w => Away(w, p) < 0.02);
        }

        /// Двері – звідси в кімнату заходить кабель.
        public P2 Door()
        {
            foreach (var w in Walls) foreach (var h in w.Holes) if (h.Kind == "doors") return w.A + (w.B - w.A).Unit * ((h.X + h.W / 2) * w.K);
            return Walls.Count > 0 ? Walls[0].A : new P2(0, 0);
        }

        /// Найкоротший шлях уздовж контуру; точка на стелі спершу йде до найближчої стіни.
        public (double d, P2[] path) Along(P2 a, P2 b)
        {
            var at = new double[Loop + 1]; for (int i = 0; i < Loop; i++) at[i + 1] = at[i] + Walls[i].Length;
            double all = at[Loop];
            (double s, P2 p) On(P2 q) { var w = Walls.Take(Loop).OrderBy(x => Away(x, q)).First(); var u = (w.B - w.A).Unit; double t = Math.Max(0, Math.Min(w.Length, (q - w.A).Dot(u))); return (at[w.Id] + t, w.A + u * t); }
            var A = On(a); var B = On(b); double fwd = ((B.s - A.s) % all + all) % all; bool forward = fwd <= all - fwd;
            var path = new List<P2> { a, A.p }; double from = forward ? A.s : B.s, len = forward ? fwd : all - fwd; var mid = new List<P2>();
            for (int k = 0; k < 2 * Loop; k++) { double s = at[k % Loop] + (k >= Loop ? all : 0); if (s > from + 1e-6 && s < from + len - 1e-6) mid.Add(Walls[k % Loop].A); }
            if (!forward) mid.Reverse();
            path.AddRange(mid); path.Add(B.p); path.Add(b);
            return (len + (A.p - a).Length + (B.p - b).Length, path.ToArray());
        }

        /// Річ разом зі своєю стіною: коли стіну виправлено, меблі рухаються за нею.
        public Thing Placed(Thing t)
        {
            var c = (t.Corners[0] + t.Corners[2]) * 0.5; var w = Walls.Where(x => x.Real).OrderBy(x => Off(x, c)).FirstOrDefault(); if (w == null) return t;
            P2 u = (w.Sb - w.Sa).Unit, v = new P2(-u.Y, u.X), x1 = (w.B - w.A).Unit, y1 = new P2(-x1.Y, x1.X); double shift = (c - w.Sa).Dot(u) * (w.K - 1);
            return new Thing { Name = t.Name, Height = t.Height, Low = t.Low, Corners = t.Corners.Select(p => w.A + x1 * ((p - w.Sa).Dot(u) + shift) + y1 * (p - w.Sa).Dot(v)).ToArray() };
        }

        /// Місце позначки на плані, трохи всередину кімнати.
        public P2 Place(Mark m) { if (m.Wall < 0) return Spot(m); var w = Walls[m.Wall]; var u = (w.B - w.A).Unit; return w.A + u * (m.X * w.K) + new P2(-u.Y, u.X) * 0.08; }

        static string Latin(string s)
        {
            const string from = "абвгґдеєжзиіїйклмнопрстуфхцчшщюяь'’"; var to = "a b v h g d e ie zh z y i i i k l m n o p r s t u f kh ts ch sh shch iu ia   ".Split(' ');
            var t = string.Concat(s.ToLower().Select(c => { int i = from.IndexOf(c); return i >= 0 ? (i < to.Length ? to[i] : "") : c < 128 && c >= 32 ? c.ToString() : ""; }));
            return t.Length == 0 ? "" : char.ToUpper(t[0]) + t.Substring(1);
        }
    }
}
