using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Що можна поставити на стіну чи стелю.
    class Kind
    {
        public string Name, Short, Cable, Icon = "misc"; public double H, W = 0.08, T = 0.08; public bool Power, Low;
        public static readonly Kind[] All = {
            new Kind { Name = "Розетка", Icon = "sock", H = 0.3, Power = true }, new Kind { Name = "Вимикач", Icon = "sw", H = 0.9 }, new Kind { Name = "Світильник", Icon = "light", H = 9, Power = true }, new Kind { Name = "Вивід світла", Icon = "light", H = 2.1, Power = true },
            new Kind { Name = "Щит", Icon = "panel", H = 1.6 }, new Kind { Name = "Лічильник", W = 0.2, T = 0.3, Icon = "meter", H = 1.6 },
            new Kind { Name = "Інтернет", Icon = "eth", H = 0.3, Low = true, Cable = "Cat 6", Short = "І" }, new Kind { Name = "ТВ", Icon = "a-tvs", H = 0.3, Low = true, Cable = "RG-6", Short = "ТВ" }, new Kind { Name = "Точка Wi-Fi", W = 0.2, T = 0.2, Icon = "wifi", H = 2.4, Low = true, Cable = "Cat 6", Short = "Wi" },
            new Kind { Name = "Камера", W = 0.11, T = 0.11, Icon = "cam", H = 2.3, Low = true, Cable = "Cat 6", Short = "К" }, new Kind { Name = "Домофон", W = 0.13, T = 0.2, Icon = "door", H = 1.4, Low = true, Cable = "Cat 6", Short = "Д" }, new Kind { Name = "Датчик руху", Icon = "move", H = 2.2, Low = true, Cable = "4×0,22", Short = "Р" },
            new Kind { Name = "Датчик протікання", Icon = "leak", H = 0.1, Low = true, Cable = "4×0,22", Short = "В" }, new Kind { Name = "Термостат", Icon = "temp", H = 1.4, Low = true, Cable = "4×0,22", Short = "t°" }, new Kind { Name = "Слабкострумова шафа", W = 0.35, T = 0.45, Icon = "panel", H = 1.6 },
            new Kind { Name = "Стояк", Icon = "pipe", H = 1 }, new Kind { Name = "Труби", Icon = "pipe", H = 1 }, new Kind { Name = "Батарея", W = 1.0, T = 0.55, Icon = "a-heater", H = 0.4 }, new Kind { Name = "Пошкодження", Icon = "alert", H = 1.3 }, new Kind { Name = "Інше", H = 1 } };
        public static Kind Of(string n) => All.FirstOrDefault(k => k.Name == n) ?? (n == "Інтернет чи ТВ" ? All.First(k => k.Name == "Інтернет") : n.StartsWith("Розетка") ? All[0] : All.Last());
    }

    class Appliance
    {
        public string Id, Name; public double W; public bool Own, Wet;
        static Appliance N(string id, string n, double w, bool own = false, bool wet = false) => new Appliance { Id = id, Name = n, W = w, Own = own, Wet = wet };
        public static readonly Appliance[] All = {
            N("gen", "Звичайна розетка", 300), N("fridge", "Холодильник", 200), N("kettle", "Чайник", 2200), N("micro", "Мікрохвильовка", 1200), N("dish", "Посудомийка", 2100, true, true), N("oven", "Духовка", 3500, true), N("hob", "Варильна поверхня", 7200, true), N("hood", "Витяжка", 150),
            N("wash", "Пральна машина", 2200, true, true), N("boiler", "Бойлер", 2000, true, true), N("ac", "Кондиціонер", 1200, true), N("floor", "Тепла підлога", 900, true, true), N("tvs", "Телевізор", 150), N("pc", "Комп'ютер", 500), N("gas", "Газовий котел", 150), N("router", "Роутер", 20),
            N("iron", "Праска", 2400), N("hair", "Фен", 2000), N("heater", "Обігрівач", 2000), N("printer", "3D-принтер", 350), N("pump", "Насос", 800, true, true), N("ev", "Зарядка авто", 7400, true) };
        public static Appliance Of(string id) => All.FirstOrDefault(a => a.Id == id) ?? All[0];
    }

    /// Чим світить: потужність однієї лампи або метра стрічки.
    class Lamp
    {
        public string Id, Name; public double W;
        static Lamp N(string id, string n, double w) => new Lamp { Id = id, Name = n, W = w };
        public static readonly Lamp[] All = { N("pan", "LED-світильник", 24), N("led", "LED-лампа", 9), N("strip", "LED-стрічка 24 В", 10), N("track", "Трек", 30), N("hal", "Галогенна лампа", 42), N("inc", "Лампа розжарювання", 60), N("flu", "Люмінесцентна лампа", 18) };
        public static Lamp Of(string id) => All.FirstOrDefault(l => l.Id == id) ?? All[0];
    }

    /// Як стоїть розетка чи вимикач.
    static class Mounts
    {
        public static readonly (string id, string name)[] All = { ("con", "Прихована, бетон чи цегла"), ("gyp", "Прихована, гіпсокартон"), ("out", "Накладна"), ("chan", "На кабель-каналі"), ("furn", "У меблях"), ("floor", "У підлозі") };
        public static readonly (string id, string name)[] Switches = { ("1", "1 клавіша"), ("2", "2 клавіші"), ("p", "Прохідний"), ("d", "Димер") };
        public static string Of(string id) => All.FirstOrDefault(a => a.id == id).name ?? All[0].name;
        public static string Switch(string id) => Switches.FirstOrDefault(a => a.id == id).name ?? Switches[0].name;
    }

    /// Умови мережі для всього об'єкта.
    class NetSettings
    {
        public string Way = "ceil", Topo = "auto"; public int Phases = 1; public double Limit = 10, Together = 50, Hours = 6;
        /// Власні групи й нові назви автоматичних ліній.
        public List<GroupDef> Groups = new List<GroupDef>(); public Dictionary<string, string> Names = new Dictionary<string, string>(); public bool Named; public BoardSpec Board = new BoardSpec();
    }
    /// Група, яку людина назвала сама. Light – кабель до світла, коли розетки й світло разом: 0 – підібрати.
    class GroupDef { public int Id, Color = -1, Breaker; public string Name = "", Join = "box"; public double Light; }

    class Dot
    {
        public Room R; public Mark M; public P2 At; public double H;
        /// Обхід вікна чи дверей: на скільки метрів кабель відходить убік на висоті приладу, перш ніж піти до траси.
        public double Jog; public bool Stuck;
        public Kind K => Kind.Of(M.Kind);
        public bool Light => M.Kind == "Світильник" || M.Kind == "Вивід світла";
        public bool Socket => K.Name == "Розетка";
        public Appliance A => Appliance.Of(M.Load);
        public double W => Light ? (M.Watts ?? L.W) * M.Count : M.Watts ?? (Socket ? A.W : 0);
        public Lamp L => Lamp.Of(M.Lamp);
        public string Title => Socket ? A.Name : Light ? L.Name : M.Kind;
    }

    class Line
    {
        public int No, Phase, Boxes; public string Name, Topo; public List<Dot> Dots = new List<Dot>(); public bool Lit, Wet, Own, Over;
        /// Key не міняється від перейменування. Mix – розетки разом зі світлом, Thin – кабель до світла.
        public string Key, Join; public int Tint = -1; public bool Mix; public GroupDef Def; public double Thin, LenThin, DropThin;
        public double P, Pc, I, Length, Far, Section, Drop; public int Breaker;
        public List<(Room r, P2[] path, bool thin)> Path = new List<(Room, P2[], bool)>();
        public string Cable => "3×" + (Mix && Thin < Section ? Net.Mm(Section).Replace(" мм²", "") + " + 3×" + Net.Mm(Thin) : Net.Mm(Section));
        public string Curve => (Lit ? "B" : "C") + Breaker;
    }
    class LowLine { public Dot D; public double Length; public P2[] Path = new P2[0]; }

    /// Розрахунок електрики об'єкта: групи, переріз, автомати, траси, фази, щит.
    /// Спрощено: мідь, типовий опір, без поправок на нагрів і прокладання в пучку, без струмів короткого замикання.
    class Net
    {
        static readonly (double s, double iz, int b)[] Copper = Norm.Copper;
        const double Rho = 0.0225, U = 230, Spare = 1.1;

        public readonly List<Room> Rooms; public readonly NetSettings Set;
        public List<Line> Lines = new List<Line>(); public List<LowLine> Low = new List<LowLine>(); public BoardNet Board;
        public double Installed, Demand, Current, Backup; public double[] Phases = new double[3]; public int Main, Modules, Shell;
        public Dot Panel, Rack; public List<Dot> Dots;
        /// Кімнати, до яких відстань від щита прийнято, а не виміряно.
        public List<Room> Guessed = new List<Room>();
        public List<(string text, Dot dot, Line line)> Problems = new List<(string, Dot, Line)>();

        public static string Mm(double s) => s.ToString("0.#").Replace('.', ',') + " мм²";
        public static string Kw(double w) => w < 950 ? w.ToString("0") + " Вт" : (w / 1000).ToString("0.0").Replace('.', ',') + " кВт";
        public static string Am(double a) => a.ToString("0.0").Replace('.', ',') + " А";
        public static readonly Dictionary<string, string> Topos = new Dictionary<string, string> { ["one"] = "окрема лінія", ["loop"] = "шлейф", ["box"] = "коробки", ["star"] = "зірка" };

        /// Разом у групі працює не все, але найбільший прилад – точно.
        static double Together(IEnumerable<Dot> d) { var w = d.Select(x => x.W).ToArray(); return w.Length == 0 ? 0 : Math.Max(w.Max(), w.Sum() * 0.7); }

        public Net(List<Room> rooms, NetSettings set)
        {
            Rooms = rooms; Set = set;
            Dots = rooms.SelectMany(r => r.Marks.Select(m => new Dot { R = r, M = m, At = r.Spot(m), H = r.HeightOf(m) })).ToList();
            foreach (var d in Dots) Riser(d);
            Panel = Dots.FirstOrDefault(d => d.M.Kind == "Щит"); Rack = Dots.FirstOrDefault(d => d.M.Kind == "Слабкострумова шафа") ?? Panel;
            Named(); Group(); foreach (var l in Lines) { Route(l); Size(l); }
            Balance(true); Board = new BoardNet(this); Board.Trace();
            if (Set.Board.Manual) { foreach (var l in Lines) if (Board.Feeds[l.Key].Phase >= 0) l.Phase = Math.Min(Set.Phases - 1, Board.Feeds[l.Key].Phase); Balance(false); var m = Board.Spec.Mods.FirstOrDefault(x => x.Kind.StartsWith("main")); if (m != null) Main = m.A; }
            Modules = Board.Spec.Mods.Sum(m => m.K.W); Shell = Lines.Count == 0 && !Set.Board.Manual ? 0 : Board.Spec.Rails * Board.Spec.Per; foreach (var r in rooms) r.PanelSize = (Board.Spec.Width, Board.Spec.High);
            Signals(); Board.Check(); Check();
        }

        // MARK: групи

        /// Старі «Своя 1…9» стають звичайними групами з назвами.
        void Named()
        {
            if (Set.Named) return; Set.Named = true;
            foreach (var g in Dots.Select(d => d.M.Group).Where(g => g > 0).Distinct().OrderBy(g => g)) if (!Set.Groups.Any(x => x.Id == g)) Set.Groups.Add(new GroupDef { Id = g, Name = "Своя " + g });
        }
        GroupDef Def(Mark m) => m.Group == 0 ? null : Set.Groups.FirstOrDefault(g => g.Id == m.Group);

        void Group()
        {
            var power = Dots.Where(d => d.Socket || d.Light || d.M.Kind == "Вимикач").ToList();
            var free = power.Where(d => Def(d.M) == null).ToList(); var sockets = free.Where(d => d.Socket).ToList();
            if (free.Any(d => d.Light || !d.Socket)) Lines.Add(new Line { Name = "Світло", Lit = true, Dots = free.Where(d => !d.Socket).ToList() });
            bool Alone(Dot d) => d.A.Own || d.W > 3600;
            foreach (var d in sockets.Where(Alone)) Lines.Add(new Line { Name = d.Title + (Rooms.Count > 1 && sockets.Count(q => q.M.Load == d.M.Load) > 1 ? ", " + d.R.Title : ""), Own = true, Wet = d.A.Wet || d.R.IsWet, Dots = { d } });
            foreach (var g in sockets.Where(d => !Alone(d)).GroupBy(d => d.R))
            {
                var bins = new List<Line>();
                foreach (var d in g.OrderByDescending(d => d.W))
                {
                    // Не більше 8 розеток і 3,5 кВт на лінію: із запасом до автомата 16 А.
                    var l = bins.FirstOrDefault(b => b.Dots.Count < 8 && Together(b.Dots.Concat(new[] { d })) <= 3500);
                    if (l == null) { l = new Line { Name = Rooms.Count > 1 ? "Розетки, " + g.Key.Title : "Розетки", Wet = g.Key.IsWet }; bins.Add(l); }
                    l.Dots.Add(d);
                }
                if (bins.Count > 1) for (int i = 0; i < bins.Count; i++) bins[i].Name += " " + (i + 1);
                Lines.AddRange(bins);
            }
            // Однакові назви (дві духовки в кімнаті) розрізняємо номером, щоб ключ був один на лінію.
            foreach (var g in Lines.GroupBy(l => l.Name).Where(g => g.Count() > 1).ToList()) { int k = 1; foreach (var l in g) l.Name += " " + k++; }
            foreach (var l in Lines) { l.Key = l.Name; if (Set.Names.TryGetValue(l.Key, out var t) && t != "") l.Name = t; }
            foreach (var def in Set.Groups)
            {
                var g = power.Where(d => d.M.Group == def.Id).ToList(); if (g.Count == 0) continue;
                Lines.Add(new Line { Key = "g" + def.Id, Def = def, Tint = def.Color, Name = def.Name, Join = def.Join, Dots = g, Lit = g.All(d => !d.Socket), Mix = g.Any(d => d.Socket) && g.Any(d => !d.Socket), Wet = g.Any(d => d.R.IsWet || d.Socket && d.A.Wet) });
            }
            for (int i = 0; i < Lines.Count; i++) { var l = Lines[i]; l.No = i + 1; l.P = l.Dots.Sum(d => d.W); l.Pc = l.Lit ? l.P : Together(l.Dots); l.I = l.Pc / U; }
        }

        // MARK: траси

        public double Level(Room r) => Set.Way == "floor" ? 0.05 : Math.Max(1, r.Height - Norm.FromCeiling);
        /// Стіна буває нижча за найвищу точку кімнати, тож траса йде під її верхом.
        public double Level(Room r, Wall w) => Set.Way == "floor" ? 0.05 : Math.Max(0.5, Math.Min(r.Height, w.Height * r.Hk) - Norm.FromCeiling);
        /// Прямовисна ділянка не може йти крізь отвір: шукаємо найближче місце поруч із ним.
        void Riser(Dot d)
        {
            if (d.M.Wall < 0) return; var w = d.R.Walls[d.M.Wall]; double x = d.M.X * w.K, level = Level(d.R, w), lo = Math.Min(level, d.H), hi = Math.Max(level, d.H), edge = 0.1;
            var holes = w.Holes.Select(h => (a: h.X * w.K, b: (h.X + h.W) * w.K, y0: h.Bottom * d.R.Hk, y1: (h.Bottom + h.H) * d.R.Hk)).ToList(); if (holes.Any(h => x > h.a && x < h.b && d.H > h.y0 && d.H < h.y1)) return;
            bool Clear(double t) => t > 0.04 && t < w.Length - 0.04 && !holes.Any(h => t > h.a - edge + 0.001 && t < h.b + edge - 0.001 && h.y1 > lo && h.y0 < hi) && !holes.Any(h => Math.Max(t, x) > h.a && Math.Min(t, x) < h.b && d.H > h.y0 && d.H < h.y1);
            if (!holes.Any(h => x > h.a && x < h.b && h.y1 > lo && h.y0 < hi)) return;
            var at = holes.SelectMany(h => new[] { h.a - edge, h.b + edge }).Where(Clear).OrderBy(t => Math.Abs(t - x)).Cast<double?>().FirstOrDefault(); if (at == null) { d.Stuck = true; return; }
            d.Jog = Math.Abs(at.Value - x); d.At = w.A + (w.B - w.A).Unit * at.Value;
        }
        double Down(Dot d) => d.Jog + Math.Abs((d.M.Wall < 0 ? Level(d.R) : Level(d.R, d.R.Walls[d.M.Wall])) - Math.Min(d.H, d.R.Height));

        /// Відстань і ламана: навпростець під прямими кутами або вздовж стін.
        (double d, P2[] path) Go(Room r, P2 a, P2 b)
        {
            if (Set.Way == "wall" && r.Loop > 2) return r.Along(a, b);
            P2 p = new P2(b.X, a.Y), q = new P2(a.X, b.Y);
            var c = r.Inside(p) || !r.Inside(q) ? p : q;
            return (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y), new[] { a, c, b });
        }

        /// Звідки кабель заходить у кімнату і скільки метрів уже позаду.
        (P2 at, double far) Origin(Room r)
        {
            if (Panel != null && Panel.R == r) return (Panel.At, Down(Panel));
            if (!Guessed.Contains(r)) Guessed.Add(r);
            return (r.Door(), r.Feed + 1.2);                                  // 1,2 м – спуск у щиті
        }

        void Route(Line l)
        {
            l.Topo = Set.Topo != "auto" ? Set.Topo : l.Own || l.Dots.Count < 2 ? "one" : l.Lit || l.Pc > 2300 ? "box" : "loop";
            double sum = 0, thin = 0, light = l.Dots.Where(d => d.Light).Sum(d => d.W) / U;
            foreach (var g in l.Dots.GroupBy(d => d.R))
            {
                var (o, start) = Origin(g.Key);
                if (l.Topo == "star" && !l.Mix)
                {
                    foreach (var d in g) { var s = Go(g.Key, o, d.At); double len = start + s.d + Down(d); sum += len; l.Far = Math.Max(l.Far, len); l.Path.Add((g.Key, s.path, false)); }
                    continue;
                }
                sum += start; var nodes = new List<(P2 at, double far, double down, double knot)> { (o, start, 0, start) };
                // Кожну наступну точку приєднуємо до найближчої вже підключеної.
                double Tree(List<Dot> rest, bool loop, bool slim)
                {
                    double all = 0;
                    while (rest.Count > 0)
                    {
                        double best = 1e9; Dot pick = null; int from = 0; P2[] path = null;
                        foreach (var d in rest) for (int i = 0; i < nodes.Count; i++) { var s = Go(g.Key, nodes[i].at, d.At); if (s.d < best) { best = s.d; pick = d; from = i; path = s.path; } }
                        rest.Remove(pick); l.Path.Add((g.Key, path, slim)); var n = nodes[from];
                        // Шлейф піднімається від попередньої точки назад до траси; з коробки – ні.
                        double back = loop ? n.down : 0, root = n.far - (loop ? 0 : n.down), far = root + back + best + Down(pick), knot = slim && !(n.knot < 0) ? root : slim ? -n.knot : far;
                        all += back + best + Down(pick); l.Far = Math.Max(l.Far, far); nodes.Add((pick.At, far, Down(pick), slim ? -knot : far));
                        if (slim) l.DropThin = Math.Max(l.DropThin, 2 * Rho / U * 100 * (l.I * knot / 2.5 + light * (far - knot) / 1.5));
                    }
                    return all;
                }
                if (!l.Mix) { sum += Tree(g.ToList(), l.Topo == "loop", false); if (l.Topo == "box") l.Boxes++; continue; }
                // Спільний автомат: спершу розетки, далі світло – з коробки або окремим кабелем від автомата.
                sum += Tree(g.Where(d => d.Socket).ToList(), l.Topo == "loop", false); var lamps = g.Where(d => !d.Socket).ToList(); if (lamps.Count == 0) continue;
                if (l.Join == "term") { nodes.Clear(); nodes.Add((o, start, 0, start)); thin += start; } l.Boxes++; thin += Tree(lamps, false, true);
            }
            l.Length = (sum + thin) * Spare; l.LenThin = thin * Spare;
        }

        static double DropOf(Line l, double s) => 2 * Rho * l.Far * l.I / s / U * 100;
        public static double MaxDrop(Line l) => l.Lit ? 3 : 5;

        void Size(Line l)
        {
            int need = Array.FindIndex(Copper, c => c.b >= l.I - 0.01); if (need < 0) { need = Copper.Length - 1; l.Over = true; }
            int i = need; if (!l.Lit && i < 1) i = 1;                         // розетки – не тонше 2,5 мм²
            l.Breaker = Copper[i].b;
            if (l.Mix)
            {
                // Найтонший кабель має витримати автомат: або 10 А, або товстіший кабель до світла.
                bool small = l.I <= 10 && l.Def.Light < 2; l.Thin = l.Def.Light > 0 ? l.Def.Light : small && l.Def.Breaker != 16 ? 1.5 : 2.5;
                l.Breaker = l.Def.Breaker > 0 ? l.Def.Breaker : small ? 10 : l.Breaker;
            }
            // У щиті, зібраному вручну, номінал задає сам автомат.
            var set = Set.Board.Manual ? Set.Board.Mods.FirstOrDefault(m => m.Line == l.Key && m.K.Breaks) : null; if (set != null) { l.Breaker = set.A; int k = Array.FindIndex(Copper, c => c.iz >= set.A); i = Math.Max(i, k < 0 ? Copper.Length - 1 : k); }
            while (i < Copper.Length - 1 && DropOf(l, Copper[i].s) > MaxDrop(l)) i++;
            l.Section = Copper[i].s; l.Drop = DropOf(l, l.Section); if (l.Mix) l.Thin = Math.Min(l.Thin, l.Section); else l.DropThin = 0;
        }

        // MARK: щит

        double Share(Line l) => l.Pc * (l.Lit ? 1 : Set.Together / 100);

        void Balance(bool spread)
        {
            var sum = new double[3];
            if (spread) foreach (var l in Lines.OrderByDescending(l => l.Pc)) { l.Phase = Set.Phases == 3 ? Array.IndexOf(sum, sum.Min()) : 0; sum[l.Phase] += l.Pc; }
            // Струм фази не менший за найбільшу лінію на ній; увід старший за будь-який автомат нижче.
            for (int f = 0; f < 3; f++) { var q = Lines.Where(l => l.Phase == f).ToList(); Phases[f] = q.Count == 0 ? 0 : Math.Max(q.Max(l => l.Pc), q.Sum(Share)); }
            Installed = Lines.Sum(l => l.P); Demand = Set.Phases == 3 ? Lines.Sum(Share) : Phases[0]; Current = Phases.Max() / U;
            int top = Lines.Count == 0 ? 0 : Lines.Max(l => l.Breaker);
            Main = new[] { 16, 20, 25, 32, 40, 50, 63 }.FirstOrDefault(b => b >= Current && b > top); if (Main == 0) Main = 80;
            Backup = Dots.Where(d => d.M.Backup).Sum(d => d.W);
        }

        void Signals()
        {
            foreach (var d in Dots.Where(d => d.K.Low))
            {
                P2 o; double start;
                if (Rack != null && Rack.R == d.R) { o = Rack.At; start = Down(Rack); } else { o = d.R.Door(); start = d.R.Feed + 1.2; }
                var s = Go(d.R, o, d.At); Low.Add(new LowLine { D = d, Path = s.path, Length = (start + s.d + Down(d)) * Spare });
            }
        }

        void Check()
        {
            void P(string t, Dot d = null, Line l = null) => Problems.Add((t, d, l));
            if (Lines.Count > 0 && Panel == null) P("Щит не поставлено. Довжини від нього взято приблизно.");
            else if (Guessed.Count > 0) P("Відстань від щита прийнято приблизно: " + string.Join(", ", Guessed.Select(r => $"{r.Title} {Ink.One(r.Feed)} м")) + ". Уточни у властивостях кімнати.");
            if (Demand > Set.Limit * 1000) P($"Розрахункова потужність {Kw(Demand)} більша за дозволені {Set.Limit:0.#} кВт.");
            double allowed = Set.Limit * 1000 / U / Set.Phases; if (Lines.Count > 0 && Main > allowed * 1.15 && Demand <= Set.Limit * 1000) P($"Увід C{Main} більший, ніж дають {Set.Limit:0.#} кВт ({Am(allowed)} на фазу). Номінал треба узгодити з обленерго.");
            if (Set.Phases == 3 && Phases.Max() - Phases.Min() > 3000) P("Фази навантажені нерівно: різниця понад 3 кВт.");
            foreach (var (t, what) in Board.Problems) P(t, null, what != null && what.StartsWith("k:") ? Lines.FirstOrDefault(l => "k:" + l.Key == what) : null);
            foreach (var l in Lines)
            {
                if (l.Mix && l.Thin < 2 && l.Breaker > 15) P($"{l.Name}: автомат {l.Breaker} А завеликий для 1,5 мм² до світла, за ПУЕ такий кабель тримає 15 А. Постав автомат 10 А або веди до світла 2,5 мм².", null, l);
                if (l.Mix && l.DropThin > 3) P($"{l.Name}: до світла втрачається {Ink.One(l.DropThin)}% напруги, лінія задовга.", null, l);
                if (l.Over) P($"{l.Name}: {Am(l.I)} забагато для однієї лінії. Розділи групу.", l.Dots[0], l);
                else if (l.Breaker > 16 && l.Dots.Any(d => d.Socket && d.W <= 3680)) P($"{l.Name}: автомат {l.Breaker} А більший за звичайну розетку 16 А. Розділи групу.", l.Dots.First(d => d.Socket), l);
                if (l.Drop > MaxDrop(l)) P($"{l.Name}: втрата напруги {Ink.One(l.Drop)}%, лінія задовга.", l.Dots[0], l);
            }
            foreach (var d in Dots)
            {
                if (d.Socket && d.W > 3680) P($"{d.Title}: {Kw(d.W)} забагато для розетки 16 А. Потрібна силова розетка або вивід.", d);
                if (d.M.Wall < 0) continue;
                var w = d.R.Walls[d.M.Wall]; double x = d.M.X, y = d.M.Y;
                if (w.Holes.Any(h => x > h.X - 0.05 && x < h.X + h.W + 0.05 && y > h.Bottom - 0.03 && y < h.Bottom + h.H) && (d.K.Power || d.K.Low || d.M.Kind == "Вимикач" || d.M.Kind == "Щит")) P($"{d.Title} потрапляє на двері чи вікно.", d);
                if (d.Stuck) P($"{d.Title}: кабель нікуди провести повз вікно чи двері. Пересунь точку.", d);
                if (d.Socket) foreach (var t in d.R.Things.Where(t => t.Name == "Ванна")) { double far = d.R.Placed(t).Near(d.R.Spot(d.M)); if (far < Norm.BathGap) P($"{d.Title}: розетка за {far * 100:0} см від ванни. Потрібно щонайменше 60 см.", d); }
                string N(string p) => $" ({Norm.Dbn}, п. {p})"; double y1 = d.H;
                if (d.M.Kind == "Вимикач" && (y1 < Norm.SwitchLow - 0.005 || y1 > Norm.SwitchTop + 0.005)) P($"{d.Title} на висоті {Ink.M(y1)} м. Треба 0,8–1,7 м{N("4.68")}.", d);
                if (d.Socket && d.A.Id == "gen" && !d.R.IsWet && !Kitchen(d.R) && y1 > Norm.SocketTop + 0.005) P($"{d.Title} на висоті {Ink.M(y1)} м. У житловій кімнаті не вище 1 м{N("4.66")}.", d);
            }
            // Кількість розеток перевіряємо, лише коли їх уже почали ставити.
            foreach (var r in Rooms.Where(r => !r.IsWet && r.Area > 1))
            {
                int have = Dots.Where(d => d.R == r && d.Socket).Sum(d => d.M.Places), need = Kitchen(r) ? (int)Norm.KitchenSockets : (int)Math.Ceiling(r.Area / Norm.PerSocket);
                if (have > 0 && have < need) P($"{r.Title}: розеток {have}, а треба щонайменше {need} ({Norm.Dbn}, п. 4.58).");
            }
        }
        public static bool Kitchen(Room r) => (r.Name ?? "").ToLower().Contains("кухн");

        // MARK: документи

        /// Специфікація: назва, кількість, одиниця.
        public List<(string name, string count, string unit)> Bill()
        {
            var o = new List<(string, string, string)>(); void N(string n, int c, string u = "шт.") { if (c > 0) o.Add((n, c.ToString(), u)); }
            foreach (var g in Lines.SelectMany(l => l.Mix ? new[] { (s: l.Section, m: l.Length - l.LenThin), (s: l.Thin, m: l.LenThin) } : new[] { (s: l.Section, m: l.Length) }).GroupBy(x => x.s).OrderBy(g => g.Key)) N("Кабель мідний 3×" + Mm(g.Key), (int)Math.Ceiling(g.Sum(x => x.m)), "м");
            foreach (var g in Low.GroupBy(l => l.D.K.Cable).OrderBy(g => g.Key)) N("Кабель " + g.Key, (int)Math.Ceiling(g.Sum(l => l.Length)), "м");
            string Ip(Dot d) => d.M.Ip > 20 ? ", IP" + d.M.Ip : "";
            foreach (var g in Dots.Where(d => d.Socket).GroupBy(d => $"Розетка {(d.W > 3680 ? "силова, " : "")}{Mounts.Of(d.M.Mount).ToLower()}{Ip(d)}")) N(g.Key, g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => d.M.Kind == "Вимикач").GroupBy(d => $"Вимикач {Mounts.Switch(d.M.Switch).ToLower()}, {Mounts.Of(d.M.Mount).ToLower().Replace("прихована", "прихований").Replace("накладна", "накладний")}{Ip(d)}")) N(g.Key, g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => (d.Socket || d.M.Kind == "Вимикач") && d.M.Places > 1).GroupBy(d => d.M.Places).OrderBy(g => g.Key)) N($"Рамка на {g.Key} місця".Replace("5 місця", "5 місць"), g.Count());
            foreach (var g in Dots.Where(d => (d.Socket || d.M.Kind == "Вимикач") && (d.M.Mount == "con" || d.M.Mount == "gyp")).GroupBy(d => d.M.Mount)) N("Підрозетник для " + (g.Key == "con" ? "бетону" : "гіпсокартону"), g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => d.Light).GroupBy(d => d.L)) N(g.Key.Name, g.Sum(d => d.M.Count), g.Key.Id == "strip" ? "м" : "шт.");
            double strip = Dots.Where(d => d.Light && d.L.Id == "strip").Sum(d => d.W); if (strip > 0) N($"Блок живлення 24 В, від {Math.Ceiling(strip * 1.25 / 10) * 10:0} Вт", 1);
            foreach (var k in Kind.All.Where(k => k.Low || k.Name == "Слабкострумова шафа")) N(k.Name, Dots.Count(d => d.K == k));
            N("Розподільча коробка", Lines.Sum(l => l.Boxes)); N("Модуль розумного дому", Dots.Count(d => d.M.Smart));
            var b = Board.Spec; foreach (var g in b.Mods.GroupBy(m => m.K.Name + (m.K.Breaks ? $" {(Lines.FirstOrDefault(l => l.Key == m.Line)?.Lit == true ? "B" : "C")}{m.A}" : m.A > 0 ? $" {m.A} А" : ""))) N(g.Key, g.Count());
            if (Shell > 0)
            {
                N($"Щит {(b.Mount == "in" ? "вбудований" : "накладний")}, {(b.Mat == "metal" ? "метал" : "пластик")}, {b.Rails} × {b.Per} модулів, глибина {b.Depth} мм", 1); N("Шина нульова", Board.Buses); N("Шина заземлення", 1);
                foreach (var c in b.Combs().Select(c => (two: c.Any(w => w.Pole == "N"), n: c.SelectMany(w => new[] { BoardNet.ModOf(w.A), BoardNet.ModOf(w.B) }).Distinct().Count())).GroupBy(c => c)) N(c.Key.two ? $"Гребінка 1P+N, 63 А, {c.Key.n * 2} модулів" : $"Гребінка 1P, 63 А, {c.Key.n} модулів", c.Count());
                foreach (var g in b.Wires.Where(w => w.Flex && !w.Comb).GroupBy(w => w.S).OrderBy(g => g.Key)) N("Провід ПВ-3 " + Mm(g.Key) + " у щит", (int)Math.Ceiling(g.Count() * 0.35), "м");
                // Гнучкий провід – лише з наконечником; два проводи в одній клемі – зі спільним.
                var ends = b.Wires.Where(w => !w.Comb).SelectMany(w => new[] { (n: w.A, w), (n: w.B, w) }).Where(x => x.n.StartsWith("m")).GroupBy(x => x.n).ToList(); foreach (var g in ends.Where(g => g.Count() > 1).GroupBy(g => g.Max(x => x.w.S)).OrderBy(g => g.Key)) N("Наконечник НШВІ подвійний " + Mm(g.Key), g.Count());
                foreach (var g in b.Wires.Where(w => w.Flex && !w.Comb).SelectMany(w => new[] { (n: w.A, w.S), (n: w.B, w.S) }).Where(x => !x.n.StartsWith("m") || ends.First(e => e.Key == x.n).Count() == 1).GroupBy(x => x.S).OrderBy(g => g.Key)) N("Наконечник НШВІ " + Mm(g.Key), g.Count());
            }
            if (Backup > 0) { N($"Інвертор від {Math.Ceiling(Backup * 1.3 / 100) * 100:0} Вт", 1); N($"Акумулятор від {Ink.One(Battery)} кВт·год", 1); }
            return o;
        }
        /// Середнє навантаження 40%, втрати інвертора 15%.
        public double Battery => Math.Ceiling(Backup * 0.4 * Set.Hours / 0.85 / 100) / 10;

        public string Csv()
        {
            var o = new StringBuilder(); string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
            o.AppendLine("Специфікація;Кількість;Одиниця"); foreach (var b in Bill()) o.AppendLine($"{Q(b.name)};{b.count};{b.unit}");
            o.AppendLine().AppendLine("№;Група;Вт;А;Автомат;Кабель;Довжина, м;Втрата, %;З'єднання;Фаза");
            foreach (var l in Lines) o.AppendLine($"{l.No};{Q(l.Name)};{l.P:0};{Ink.One(l.I)};{l.Curve};{Q(l.Cable)};{Ink.One(l.Length)};{Ink.One(l.Drop)};{Topos[l.Topo]};L{l.Phase + 1}");
            return o.ToString();
        }

        // MARK: умови на диску

        static string FileOf(string root, Room r) => string.IsNullOrEmpty(r.Object) ? Path.Combine(r.Folder, "elektryka.json") : Path.Combine(root, "elektryka " + Client.Safe(r.Object) + ".json");
        public static string Text(NetSettings s) => new JavaScriptSerializer().Serialize(s);
        public static NetSettings Parse(string t) { var s = new JavaScriptSerializer().Deserialize<NetSettings>(t) ?? new NetSettings(); s.Groups = s.Groups ?? new List<GroupDef>(); s.Names = s.Names ?? new Dictionary<string, string>(); s.Board = s.Board ?? new BoardSpec(); return s; }
        public static NetSettings Load(string root, Room r)
        {
            try { var f = FileOf(root, r); if (File.Exists(f)) return Parse(File.ReadAllText(f, Encoding.UTF8)); }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException) { }
            return new NetSettings();
        }
        public static void Save(string root, Room r, NetSettings s) => File.WriteAllText(FileOf(root, r), new JavaScriptSerializer().Serialize(s), Encoding.UTF8);
    }
}
