using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;

namespace Skan3D
{
    /// Світильник як виріб: як монтується, скільки бере й скільки світить.
    class Fixture
    {
        public string Id, Name, Lamp; public double W; /// Лінійні міряються метрами. Врізні потребують місця над стелею. Dark – не світить.
        public bool Long, Deep, Dark; public double Size = 0.12;
        static Fixture N(string id, string n, string lamp, double w, double size, bool lng = false, bool deep = false, bool dark = false) => new Fixture { Id = id, Name = n, Lamp = lamp, W = w, Size = size, Long = lng, Deep = deep, Dark = dark };
        public static readonly Fixture[] All = {
            N("chand", "Люстра", "led", 40, 0.6), N("pend", "Підвісний світильник", "led", 9, 0.25), N("surf", "Накладний світильник", "pan", 24, 0.35), N("spot", "Врізний спот", "led", 7, 0.09, false, true), N("down", "Накладний спот", "led", 9, 0.09), N("panel", "Вбудована панель", "pan", 18, 0.3, false, true),
            N("track", "Трек 230 В зі світильниками", "track", 15, 0.05, true), N("mag", "Магнітний трек 48 В", "track", 15, 0.04, true, true), N("strip", "LED-стрічка 24 В", "strip", 10, 0.02, true), N("prof", "Лінійний профіль", "pan", 20, 0.05, true, true),
            N("bra", "Бра", "led", 7, 0.15), N("mirror", "Підсвітка дзеркала", "led", 12, 0.5), N("emerg", "Аварійний світильник", "led", 3, 0.25), N("street", "Вуличний світильник", "led", 20, 0.2),
            N("fan", "Витяжний вентилятор", "", 20, 0.2, false, false, true), N("curt", "Привід штор", "", 50, 0.3, false, false, true), N("proj", "Проєктор", "", 300, 0.35, false, false, true), N("conv", "Вивід живлення", "", 50, 0.1, false, false, true) };
        public static Fixture Of(Mark m) => All.FirstOrDefault(f => f.Id == m.Fit) ?? Default(m);
        static Fixture Default(Mark m) => All.First(f => f.Id == (m.Lamp == "strip" ? "strip" : m.Lamp == "track" ? "track" : m.Kind == "Вивід світла" ? "bra" : m.Lamp == "pan" ? "surf" : "spot"));
        /// Скільки люменів дає ват; приблизно, якщо виробник не вказав.
        public static double Glow(string lamp) => lamp == "hal" ? 15 : lamp == "inc" ? 10 : lamp == "flu" ? 65 : 90;
    }

    /// Ділянка стелі чи підлоги. Координати в метрах від кута кімнати.
    class Piece
    {
        public int Id; public string Kind = "", Way = "", Name = ""; public double X, Y, W = 1, D = 1, H, Power, Step; public int Stat;
        public Piece Copy() => (Piece)MemberwiseClone(); public double Area => W * D;
        public static readonly (string id, string name, string icon)[] Ups = { ("level", "Другий рівень, короб", "room"), ("niche", "Ніша під штори", "gap"), ("rail", "Карниз", "ruler"), ("beam", "Балка", "cut"), ("joint", "Стик плит", "cut"), ("hatch", "Люк доступу", "under") };
        public static readonly (string id, string name, string icon)[] Downs = { ("heat", "Тепла підлога", "a-floor"), ("off", "Без підігріву", "under"), ("tile", "Плитка", "room"), ("hatch", "Люк у підлозі", "room") };
        public static string Title(string k) => Ups.Concat(Downs).Where(q => q.id == k).Select(q => q.name).FirstOrDefault() ?? k;
        public Dictionary<string, object> Json() => new Dictionary<string, object> { ["id"] = Id, ["kind"] = Kind, ["way"] = Way, ["name"] = Name, ["x"] = X, ["y"] = Y, ["w"] = W, ["d"] = D, ["h"] = H, ["power"] = Power, ["step"] = Step, ["stat"] = Stat };
        public static List<Piece> List(Dictionary<string, object> j, string key)
        {
            var o = new List<Piece>(); if (!j.TryGetValue(key, out var v) || !(v is System.Collections.IEnumerable l)) return o; foreach (var q in l.OfType<Dictionary<string, object>>()) { string T(string k) => q.TryGetValue(k, out var s) && s is string t ? t : ""; double N(string k) => q.TryGetValue(k, out var s) && s != null ? Convert.ToDouble(s) : 0; o.Add(new Piece { Id = (int)N("id"), Kind = T("kind"), Way = T("way"), Name = T("name"), X = N("x"), Y = N("y"), W = Math.Max(0.02, N("w")), D = Math.Max(0.02, N("d")), H = N("h"), Power = N("power"), Step = N("step"), Stat = (int)N("stat") }); } return o;
        }
    }

    /// Стеля кімнати: з чого зроблена й чи є місце над нею.
    static class Ceiling
    {
        public static readonly (string id, string name, double drop)[] Kinds = { ("conc", "Бетон або штукатурка", 0), ("gyp", "Гіпсокартон", 5), ("stretch", "Натяжна", 4), ("slat", "Рейкова або касетна", 10), ("wood", "Дерев'яна, по балках", 3), ("slope", "Скошена, мансарда", 5) };
        public static string Name(string id) => Kinds.Where(k => k.id == id).Select(k => k.name).FirstOrDefault() ?? Kinds[0].name;
        /// Рекомендована освітленість, лк, і звідки вона.
        public static double Need(Room r) { var n = (r.Name ?? "").ToLower(); bool Has(params string[] w) => w.Any(n.Contains); return Has("балкон", "лоджі") ? 50 : Has("кабінет", "офіс") ? 300 : Has("дитяч") ? 200 : Has("кухн", "вітальн", "спальн", "кімнат", "студі") ? 150 : Has("комор", "кладов", "гардероб") ? 50 : Has("корид", "хол", "передпок", "балкон", "лоджі", "ванн", "туалет", "санвуз") || r.IsWet ? 50 : 150; }
        /// Світловий потік світильників, лм.
        public static double Lumen(Mark m) { var f = Fixture.Of(m); return f.Dark ? 0 : m.Lumen > 0 ? m.Lumen * m.Units : Dot.Watts(m) * Fixture.Glow(m.Fit == "" ? m.Lamp : m.Lamp != "" ? m.Lamp : f.Lamp); }
        /// Середня освітленість: половина потоку доходить до робочої площини, запас 1,2 на старіння й пил.
        public const double Use = 0.5, Reserve = 1.2;
        public static double Lux(Room r) => r.Area < 0.5 ? 0 : r.Marks.Where(IsLight).Sum(Lumen) * Use / Reserve / r.Area;
        public static bool IsLight(Mark m) => m.Kind == "Світильник" || m.Kind == "Вивід світла";
        /// Сітка однакових світильників: рядів і в ряду, щоб вистачило світла й крок був не більший за висоту.
        public static List<P2> Grid(Room r, double lm)
        {
            var b = r.Box(); double need = Need(r) * r.Area * Reserve / Use; int n = Math.Max(1, (int)Math.Ceiling(need / Math.Max(50, lm))); double w = b.size.X, d = b.size.Y, max = Math.Min(1.8, Math.Max(1.2, r.Height * 0.65)); int nx = Math.Max(1, (int)Math.Round(Math.Sqrt(n * w / d))), ny = Math.Max(1, (int)Math.Ceiling(n / (double)nx)); nx = Math.Max(nx, (int)Math.Ceiling(w / max)); ny = Math.Max(ny, (int)Math.Ceiling(d / max)); var o = new List<P2>(); for (int go = 0; go < 12; go++) { o.Clear();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { var p = b.lo + new P2(w * (i + 0.5) / nx, d * (j + 0.5) / ny); if (r.Loop < 3 || r.Inside(p) && r.Walls.Where(q => q.Real).All(q => Far(q, p) > 0.2)) o.Add(p); } if (o.Count >= n) break; if (w / nx > d / ny) nx++; else ny++; } return o;
        }
        public static double Far(Wall w, P2 p) { var u = (w.B - w.A).Unit; double t = Math.Max(0, Math.Min(w.Length, (p - w.A).Dot(u))); return (w.A + u * t - p).Length; }
        /// Блок живлення стрічки й кабель до неї за 24 В: потужність, струм, найменший переріз для втрати 3%.
        public static (double psu, double amp, double mm) Strip(double watts, double metres) { double psu = new[] { 30.0, 60, 100, 150, 200, 320, 480 }.FirstOrDefault(p => p >= watts * 1.25), i = watts / 24, s = 2 * i * metres / (56 * 24 * 0.03); return (psu, i, new[] { 0.5, 0.75, 1, 1.5, 2.5, 4, 6, 10 }.FirstOrDefault(q => q >= s && q * 8 >= i)); }
    }

    /// Хто чим керує: контур світла має назву на кшталт «1а» – вимикач 1, клавіша а.
    static class Control0
    {
        /// Клавіш у рамці: два подвійні вимикачі поруч – чотири.
        public static int Keys(Mark m) => (m.Switch == "2" || m.Switch == "p2" ? 2 : m.Switch == "3" ? 3 : 1) * Math.Max(1, m.Places);
        public static string[] Of(Mark m) { var a = (m.Ctl ?? "").Split(';').Select(s => s.Trim()).ToArray(); if (m.Kind != "Вимикач") return a.Where(s => s != "").ToArray(); Array.Resize(ref a, Keys(m)); return a.Select(s => s ?? "").ToArray(); }
        public static List<string> All(IEnumerable<Room> rooms) => rooms.SelectMany(r => r.Marks).SelectMany(Of).Where(s => s != "").Distinct().OrderBy(s => s.Length).ThenBy(s => s).ToList();
        static string Letter(int i) => "абвгдежиклмн"[Math.Min(11, i)].ToString();
        static int Number(string s) { int n = 0; foreach (char c in s) { if (!char.IsDigit(c)) break; n = n * 10 + c - '0'; } return n; }
        public static string Fresh(IEnumerable<Room> rooms) { var all = All(rooms); int n = all.Select(Number).DefaultIfEmpty(0).Max() + 1; return n + "а"; }
        /// Роздає клавіші світлу в одній кімнаті: однакові світильники – одна клавіша. Призначене раніше не чіпає.
        public static int Auto(Room r, IEnumerable<Room> rooms)
        {
            var every = rooms.ToList(); var lights = r.Marks.Where(m => Ceiling.IsLight(m) && Of(m).Length == 0).GroupBy(m => (Fixture.Of(m).Id, m.Wall < 0)).ToList(); int done = 0; if (lights.Count == 0) return 0;
            var free = r.Marks.Where(m => m.Kind == "Вимикач").SelectMany(m => Enumerable.Range(0, Keys(m)).Where(i => Of(m)[i] == "").Select(i => (m, i))).ToList(); int g = 0; string last = r.Marks.Where(m => m.Kind == "Вимикач").SelectMany(Of).FirstOrDefault(s => s != "");
            foreach (var l in lights) { string name; if (g < free.Count) { var (m, i) = free[g++]; var k = Of(m); int n = k.Where(s => s != "").Select(Number).DefaultIfEmpty(0).Max(); if (n == 0) n = Number(Fresh(every)); name = n + Letter(i); while (All(every).Contains(name)) name = n + Letter(++i); k[free[g - 1].i] = name; m.Ctl = string.Join(";", k); last = name; } else name = last; if (name == null) continue; foreach (var m in l) { m.Ctl = name; done++; } } return done;
        }
    }

    /// Розрахунок теплої підлоги. Ділянки однієї кімнати зі спільним термостатом рахуються разом.
    class Heat
    {
        public static readonly (string id, string name, double w)[] Ways = { ("water", "Водяна, труба в стяжці", 70), ("mat", "Електричний мат під плитку", 150), ("cable", "Кабель у стяжці", 130), ("film", "Плівка під ламінат", 150) };
        public static string Name(string id) => Ways.Where(w => w.id == id).Select(w => w.name).FirstOrDefault() ?? Ways[0].name;
        public Room R; public Piece P; public List<Piece> Ps; public bool Water; public double Area, W, Amp, Ohm, Len, Step, Lead, Flow; public int Loops = 1;
        static bool Legs(string n) => n == "Стіл" || n == "Стілець" || n == "Крісло";
        public Heat(Room r, Piece p, IEnumerable<Room> rooms = null)
        {
            R = r; P = p; Water = Wet(p); Ps = p.Stat == 0 ? new List<Piece> { p } : r.Down.Where(q => q.Kind == "heat" && q.Stat == p.Stat && Wet(q) == Water).ToList(); Area = Ps.Sum(q => AreaOf(r, q)); double power = p.Power > 0 ? p.Power : Ways.First(w => w.id == (Water ? "water" : p.Way)).w; W = Math.Round(Area * power / 10) * 10; Finish(rooms);
        }
        static bool Wet(Piece p) => p.Way == "water" || p.Way == "";
        /// Площа ділянки без меблів, без країв біля стін і без того, що вже накрила попередня.
        public static double AreaOf(Room r, Piece p)
        {
            const double c = 0.05; var lo = r.Box().lo; var things = r.Things.Where(t => !Legs(t.Name) && t.Low < 0.3).Select(r.Placed).ToList(); var off = r.Down.Where(q => q != p && q.Kind != "tile" && (q.Kind != "heat" || q.Id < p.Id)).ToList(); int n = 0;
            for (double x = p.X + c / 2; x < p.X + p.W; x += c) for (double y = p.Y + c / 2; y < p.Y + p.D; y += c) { if (off.Any(q => x > q.X && x < q.X + q.W && y > q.Y && y < q.Y + q.D)) continue; var q0 = lo + new P2(x, y); if (r.Loop > 2 && !r.Inside(q0) || things.Any(t => t.Near(q0) < 0.03) || r.Walls.Any(w => w.Real && Ceiling.Far(w, q0) < 0.05)) continue; n++; }
            return n * c * c;
        }
        void Finish(IEnumerable<Room> rooms)
        {
            var r = R; var p = P; if (Water)
            {
                Step = p.Step > 0 ? p.Step : 0.15; var at = Centre; var home = (rooms ?? new[] { r }).SelectMany(q => q.Marks.Where(m => m.Kind == "Колектор").Select(m => (q, m))).OrderBy(x => x.q == r ? 0 : 1).FirstOrDefault(); if (home.m == null) Lead = 5; else { P2 a = home.q.Back(home.q.Spot(home.m)), b = r.Back(at); Lead = home.q == r || home.q.Drawn && r.Drawn ? Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) : 8; }
                Len = Area / Step; Loops = Math.Max(1, (int)Math.Ceiling(Len / Math.Max(20, 90 - 2 * Lead))); Len += 2 * Lead * Loops; Flow = W / 1.163 / 10 / 60;
            }
            else { Amp = W / 230; Ohm = W > 0 ? 230 * 230 / W : 0; double line = p.Way == "cable" ? 18 : 0; if (line > 0) { Len = W / line; Step = Len > 0 ? Area / Len : 0; } else Len = Area / 0.5; }
        }
        public P2 Centre { get { var q = Ps.OrderByDescending(z => z.Area).First(); return R.Box().lo + new P2(q.X + q.W / 2, q.Y + q.D / 2); } }
        public string Title => P.Name != "" ? P.Name : (Water ? "Водяна" : P.Way == "film" ? "Плівка" : P.Way == "cable" ? "Кабель" : "Мат");
        public static IEnumerable<Heat> All(IEnumerable<Room> rooms) { var l = rooms.ToList(); return l.SelectMany(r => r.Down.Where(p => p.Kind == "heat").GroupBy(p => (p.Stat != 0 ? p.Stat : -p.Id, Wet(p))).Select(g => new Heat(r, g.First(), l))); }
        /// Колектор і його розетка-вивід поруч. Без спільної стіни стають на найближчу вільну.
        public static Mark PutHome(Room r, P2 near, int group = 0)
        {
            int top = r.Marks.Select(q => q.Id).DefaultIfEmpty(0).Max(); var m = new Mark { Kind = "Колектор", Y = 0.5, Id = top + 1 }; foreach (var w in r.Walls.Where(w => w.Real && w.Length > 1.1).OrderBy(w => Ceiling.Far(w, near))) { double at = Math.Max(0, Math.Min(w.Length, (near - w.A).Dot((w.B - w.A).Unit))) / w.K; bool Free(double x) => x > 0.35 && x < w.Scan - 0.55 && !w.Holes.Any(h => h.Bottom < 0.9 && x > h.X - 0.35 && x < h.X + h.W + 0.35) && !r.Marks.Any(q => q.Wall == w.Id && Math.Abs(q.X - x) < 0.4 && q.Load != "gas"); var x0 = Enumerable.Range(0, 200).SelectMany(k => new[] { at + k * 0.05, at - k * 0.05 }).Where(Free).Cast<double?>().FirstOrDefault(); if (x0 == null) continue; m.Wall = w.Id; m.X = Math.Round(x0.Value, 3); break; }
            if (m.Wall < 0 || m.X == 0) r.Put(m, near); r.Marks.Add(m); r.Marks.Add(new Mark { Kind = "Розетка", Load = "mani", Sort = "lead", Y = 0.9, Id = top + 2, Group = group }); Follow(r); return m;
        }
        /// Живлення йде за колектором, куди б його не перетягнули.
        public static void Follow(Room r)
        {
            var m = r.Marks.FirstOrDefault(q => q.Kind == "Колектор"); var s = r.Marks.FirstOrDefault(q => q.Load == "mani"); if (m == null || s == null || m.Wall < 0) return; var w = r.Walls[m.Wall]; s.Wall = m.Wall; s.X = Math.Round(m.X + 0.42 < w.Scan ? m.X + 0.42 : Math.Max(0.05, m.X - 0.42), 3);
        }
        /// Електрична зона має терморегулятор із живленням, водяна – термостат до приводів колектора. Потужність іде в розрахунок сама.
        public static void Sync(Room r)
        {
            var heats = r.Down.Where(p => p.Kind == "heat").ToList(); foreach (var p in heats) { var first = heats.First(q => q.Stat == p.Stat); if (p.Stat != 0 && Wet(first) != Wet(p)) p.Stat = 0; }
            foreach (var p in heats)
            {
                if (p.Stat == 0) p.Stat = heats.Where(q => q != p && q.Stat > 0 && Wet(q) == Wet(p)).Select(q => q.Stat).FirstOrDefault(); if (p.Stat < 0) p.Stat = 0; var h = new Heat(r, p); var m = r.Marks.FirstOrDefault(q => q.Id == p.Stat && p.Stat != 0 && (q.Kind == "Термостат" || q.Load == "floor")); if (m == null) { m = new Mark { Kind = "Термостат", Y = 1.4, Id = r.Marks.Select(q => q.Id).DefaultIfEmpty(0).Max() + 1, Ry = "F" }; var d = r.Door(); var c = h.Centre; r.Put(m, d); foreach (var w in r.Walls.Where(w => w.Real && w.Length > 0.3).OrderBy(w => Ceiling.Far(w, d))) { double near = Math.Max(0, Math.Min(w.Length, (d - w.A).Dot((w.B - w.A).Unit))) / w.K; bool Free(double x) => x > 0.1 && x < w.Scan - 0.1 && !w.Holes.Any(q => x > q.X - 0.1 && x < q.X + q.W + 0.1) && !r.Marks.Any(q => q.Wall == w.Id && Math.Abs(q.X - x) < 0.1 && Math.Abs(q.Y - m.Y) < 0.15); var x0 = Enumerable.Range(0, 80).SelectMany(k => new[] { near + k * 0.05, near - k * 0.05 }).Where(Free).Cast<double?>().FirstOrDefault(); if (x0 == null) continue; m.Wall = w.Id; m.X = Math.Round(x0.Value, 3); break; } r.Marks.Add(m); p.Stat = m.Id; }
                if (h.Water) { if (m.Kind != "Термостат") { m.Kind = "Термостат"; m.Load = "gen"; m.Sort = ""; m.Watts = null; } } else { m.Kind = "Розетка"; m.Load = "floor"; m.Sort = "lead"; m.Watts = h.W; }
            }
        }
    }

    partial class Net
    {
        /// Помилки на стелі й у теплій підлозі.
        void CheckLayers(Action<string, Dot, Line> say)
        {
            Dot D(Mark m) => Dots.FirstOrDefault(d => d.M == m); var lit = Rooms.SelectMany(r => r.Marks.Where(Ceiling.IsLight)).SelectMany(Control0.Of).ToList(); var keys = Rooms.SelectMany(r => r.Marks.Where(m => m.Kind == "Вимикач")).SelectMany(Control0.Of).Where(s => s != "").ToList();
            if (keys.Count > 0) { var lost = Rooms.SelectMany(r => r.Marks.Where(m => Ceiling.IsLight(m) && !Fixture.Of(m).Dark && !Control0.Of(m).Any(keys.Contains)).Select(m => (r, m))).ToList(); if (lost.Count > 0) say($"Світильників без вимикача: {lost.Count} ({string.Join(", ", lost.GroupBy(q => q.r.Title).Select(q => q.Key + " – " + q.Count()))}). Вибери їм клавішу у вигляді «Стеля».", D(lost[0].m), null); }
            foreach (var r in Rooms)
            {
                
                foreach (var m in r.Marks.Where(m => m.Kind == "Вимикач" && Control0.Of(m).Any(k => k != "" && !lit.Contains(k)))) say($"{r.Title}: клавіша {Control0.Of(m).First(k => k != "" && !lit.Contains(k))} нічого не вмикає.", D(m), null);
                var lo = r.Box().lo; foreach (var m in r.Marks.Where(m => m.Wall < 0 && Ceiling.IsLight(m)))
                {
                    var p = r.Spot(m) - lo; var f = Fixture.Of(m); var on = r.Up.FirstOrDefault(q => p.X > q.X - 0.03 && p.X < q.X + q.W + 0.03 && p.Y > q.Y - 0.03 && p.Y < q.Y + q.D + 0.03 && (q.Kind == "beam" || q.Kind == "joint" || q.Kind == "rail" || q.Kind == "hatch")); if (on != null) say($"{r.Title}: {f.Name.ToLower()} потрапляє на «{Piece.Title(on.Kind).ToLower()}». Посунь його.", D(m), null);
                    else if (f.Deep && m.Fit != "") { double deep = Math.Max(r.Drop, r.Up.Where(q => q.Kind == "level" && p.X > q.X && p.X < q.X + q.W && p.Y > q.Y && p.Y < q.Y + q.D).Select(q => q.H).DefaultIfEmpty(0).Max()); if (r.Ceil == "conc" && deep < 1) say($"{r.Title}: {f.Name.ToLower()} не стане в бетонну стелю. Вибери накладний або познач гіпсокартон чи короб.", D(m), null); else if (r.Ceil != "conc" && deep > 0 && deep < 4) say($"{r.Title}: над стелею {deep:0.#} см, для врізного світильника зазвичай треба від 4–6 см.", D(m), null); }
                }
                foreach (var p in r.Down.Where(p => p.Kind == "heat"))
                {
                    var h = new Heat(r, p, Rooms); string at = $"{r.Title}, тепла підлога «{h.Title}»: "; var d = Dots.FirstOrDefault(q => q.R == r && q.M.Id == p.Stat); if (h.Area < 0.3) { say(at + "вільної площі майже немає, її закривають меблі.", d, null); continue; } if (!h.Water && h.Amp > 16) say(at + $"{Am(h.Amp)} – більше, ніж витримує терморегулятор на 16 А. Поділи зону або став контактор.", d, null); if (!h.Water && d != null && r.IsWet && Zone(r, d.At, d.H) < 3) say(at + "терморегулятор стоїть надто близько до ванни чи душу. Винеси його за двері.", d, null);
                }
                if (Set.Way == "wall" && r.Walls.Any(w => w.Bearing && w.Stuff == "conc" && r.Marks.Any(m => m.Wall == w.Id))) say($"{r.Title}: траса йде вздовж несучої бетонної стіни. Горизонтальні штроби в ній не роблять: вибери трасу під стелею.", null, null);
                foreach (var m in r.Marks.Where(m => m.Kind == "Колектор")) if (!r.Marks.Any(q => q != m && q.Load == "mani")) say($"{r.Title}: біля колектора немає живлення для насоса й приводів.", null, null);
            }
            if (Rooms.Any(r => r.Down.Any(p => p.Kind == "heat" && (p.Way == "water" || p.Way == ""))) && !Rooms.Any(r => r.Marks.Any(m => m.Kind == "Колектор"))) say("Тепла підлога водяна, а колектор на план не поставлено: довжини труб пораховано приблизно.", null, null);
        }
    }

    partial class PlanView
    {
        /// Що показуємо: "" – звичайний план, top – стелю, floor – підлогу.
        public string Layer = ""; public Piece SelPiece; Piece grip; string side0 = ""; PointF grab0; Piece was0; public bool PieceTool => Tool != null && Tool.StartsWith("p:");
        List<Piece> Pieces => Layer == "top" ? Room.Up : Layer == "floor" ? Room.Down : new List<Piece>();
        static readonly string[] TopKinds = { "Датчик диму", "Датчик газу", "Датчик руху", "Точка Wi-Fi", "Камера", "Динамік" }, FloorKinds = { "Термостат", "Колектор", "Датчик протікання", "Батарея", "Стояк", "Труби", "Розетка" };
        bool OnLayer(Mark m) => Layer == "top" ? Ceiling.IsLight(m) || m.Kind == "Вимикач" || m.Wall < 0 || TopKinds.Contains(m.Kind) : m.Kind != "Розетка" && FloorKinds.Contains(m.Kind) || m.Load == "floor" || m.Load == "mani";
        RectangleF Area0(Piece p) { var lo = Room.Box().lo; var a = Px(lo.X + p.X, lo.Y + p.Y); return new RectangleF(a.X, a.Y, (float)p.W * S, (float)p.D * S); }
        /// За що взялися: «m» – усередині, інакше сторони: l r t b.
        string Side(Piece p, PointF at) { var r = Area0(p); var q = Px(at.X, at.Y); float e = 7 * U; if (q.X < r.X - e || q.X > r.Right + e || q.Y < r.Y - e || q.Y > r.Bottom + e) return null; string s = (q.X < r.X + e ? "l" : q.X > r.Right - e ? "r" : "") + (q.Y < r.Y + e ? "t" : q.Y > r.Bottom - e ? "b" : ""); return p == SelPiece && s != "" ? s : "m"; }
        Piece PieceAt(PointF m) { if (SelPiece != null && Pieces.Contains(SelPiece) && Side(SelPiece, m) != null) return SelPiece; return Pieces.Where(p => Side(p, m) != null).OrderBy(p => p.Area).FirstOrDefault(); }
        bool GrabPiece(PointF m)
        {
            if (Layer == "" || Room == null) return false; grab0 = m; if (PieceTool) { var lo = Room.Box().lo; grip = new Piece { Kind = Tool.Substring(2), X = m.X - lo.X, Y = m.Y - lo.Y, W = 0.02, D = 0.02 }; was0 = null; side0 = "rb"; return true; }
            if (Tool != null) return false; var p = PieceAt(m); if (p == null) return false; grip = p; was0 = p.Copy(); side0 = Side(p, m); return true;
        }
        /// Тягнемо сторону чи всю ділянку; біля стін і сусідніх ділянок прилипає.
        void DragPiece(PointF m)
        {
            var b = Room.Box(); double dx = m.X - grab0.X, dy = m.Y - grab0.Y, near = Math.Max(0.04, 8 * U / S); var xs = Room.Walls.Where(w => w.Real).SelectMany(w => new[] { w.A.X - b.lo.X, w.B.X - b.lo.X }).Concat(Pieces.Where(p => p != grip).SelectMany(p => new[] { p.X, p.X + p.W })).ToList(); var ys = Room.Walls.Where(w => w.Real).SelectMany(w => new[] { w.A.Y - b.lo.Y, w.B.Y - b.lo.Y }).Concat(Pieces.Where(p => p != grip).SelectMany(p => new[] { p.Y, p.Y + p.D })).ToList();
            double Stick(double v, List<double> l, double max) { v = Math.Max(0, Math.Min(max, v)); var q = l.Where(x => Math.Abs(x - v) < near).OrderBy(x => Math.Abs(x - v)).Cast<double?>().FirstOrDefault(); return Math.Round(q ?? v, 2); }
            if (was0 == null) { double x = Stick(m.X - b.lo.X, xs, b.size.X), y = Stick(m.Y - b.lo.Y, ys, b.size.Y), x0 = Stick(grab0.X - b.lo.X, xs, b.size.X), y0 = Stick(grab0.Y - b.lo.Y, ys, b.size.Y); grip.X = Math.Min(x, x0); grip.Y = Math.Min(y, y0); grip.W = Math.Max(0.02, Math.Abs(x - x0)); grip.D = Math.Max(0.02, Math.Abs(y - y0)); }
            else if (side0 == "m") { double x = Stick(was0.X + dx, xs, b.size.X), y = Stick(was0.Y + dy, ys, b.size.Y), x1 = Stick(was0.X + dx + was0.W, xs, b.size.X), y1 = Stick(was0.Y + dy + was0.D, ys, b.size.Y); grip.X = Math.Abs(x1 - was0.W - was0.X - dx) < Math.Abs(x - was0.X - dx) ? x1 - was0.W : x; grip.Y = Math.Abs(y1 - was0.D - was0.Y - dy) < Math.Abs(y - was0.Y - dy) ? y1 - was0.D : y; grip.X = Math.Round(Math.Max(0, Math.Min(b.size.X - grip.W, grip.X)), 2); grip.Y = Math.Round(Math.Max(0, Math.Min(b.size.Y - grip.D, grip.Y)), 2); }
            else { double l = was0.X, r = was0.X + was0.W, t = was0.Y, d = was0.Y + was0.D; if (side0.Contains("l")) l = Math.Min(r - 0.05, Stick(l + dx, xs, b.size.X)); if (side0.Contains("r")) r = Math.Max(l + 0.05, Stick(r + dx, xs, b.size.X)); if (side0.Contains("t")) t = Math.Min(d - 0.05, Stick(t + dy, ys, b.size.Y)); if (side0.Contains("b")) d = Math.Max(t + 0.05, Stick(d + dy, ys, b.size.Y)); grip.X = l; grip.Y = t; grip.W = Math.Round(r - l, 2); grip.D = Math.Round(d - t, 2); }
            Invalidate();
        }
        /// Створює нову ділянку. Клацання без розтягування дає звичний розмір, а тепла підлога займає всю кімнату.
        void DropPiece(bool moved)
        {
            var p = grip; grip = null; if (p == null) return; bool top = Layer == "top"; if (was0 != null) { if (!moved) { Select(p); return; } var now = p.Copy(); int i = Pieces.IndexOf(p); p.X = was0.X; p.Y = was0.Y; p.W = was0.W; p.D = was0.D; if (i < 0) return; Room.Edit(() => { var q = (top ? Room.Up : Room.Down)[i]; q.X = now.X; q.Y = now.Y; q.W = now.W; q.D = now.D; if (!top) Heat.Sync(Room); }); Select((top ? Room.Up : Room.Down)[i]); return; }
            var b = Room.Box(); if (!moved || p.W < 0.05 || p.D < 0.05) { bool wide = b.size.X >= b.size.Y; (double w, double d) z = p.Kind == "heat" || p.Kind == "tile" ? (b.size.X, b.size.Y) : p.Kind == "level" ? (Math.Min(1.5, b.size.X), Math.Min(1.0, b.size.Y)) : p.Kind == "hatch" ? (0.4, 0.4) : p.Kind == "off" ? (1.2, 0.6) : p.Kind == "beam" ? (wide ? 0.2 : b.size.X, wide ? b.size.Y : 0.2) : p.Kind == "joint" ? (wide ? 0.04 : b.size.X, wide ? b.size.Y : 0.04) : p.Kind == "rail" ? (Math.Min(2, b.size.X), 0.06) : (Math.Min(2, b.size.X), 0.2); double cx = grab0.X - b.lo.X, cy = grab0.Y - b.lo.Y; p.W = z.w; p.D = z.d; p.X = Math.Max(0, Math.Min(b.size.X - p.W, cx - p.W / 2)); p.Y = Math.Max(0, Math.Min(b.size.Y - p.D, cy - p.D / 2)); if (p.Kind == "rail" || p.Kind == "niche") p.Y = cy < b.size.Y / 2 ? 0 : b.size.Y - p.D; }
            p.Id = (top ? Room.Up : Room.Down).Select(q => q.Id).DefaultIfEmpty(0).Max() + 1; p.H = p.Kind == "level" ? 10 : p.Kind == "beam" ? 20 : 0; if (p.Kind == "heat") { var r0 = Room.Down.LastOrDefault(q => q.Kind == "heat"); p.Way = r0?.Way ?? HeatWay; } Room.Edit(() => { if (top) Room.Up.Add(p); else { Room.Down.Add(p); Heat.Sync(Room); } }); Tool = null; Select((top ? Room.Up : Room.Down).Last());
        }
        /// Вид теплої підлоги, яку ставили останньою в проєкті.
        public string HeatWay = "water";
        void Select(Piece p) { SelPiece = p; SelMark = null; Sel = null; SelLine = null; Many.Clear(); Invalidate(); Changed?.Invoke(); }

        static readonly Color Warm = Color.FromArgb(214, 84, 46), Aqua = Color.FromArgb(24, 120, 176);
        /// Ділянки стелі чи підлоги: короби, ніші, балки, контури труб і матів.
        void Zones(Graphics g, bool active)
        {
            var l = Pieces.Concat(active && grip != null && was0 == null ? new[] { grip } : new Piece[0]).ToList(); if (l.Count == 0) return; var loop = Room.Walls.Take(Room.Loop).Select(w => Px(w.A.X, w.A.Y)).ToArray(); var st = g.Save(); if (loop.Length > 2) using (var path = new GraphicsPath()) { path.AddPolygon(loop); g.SetClip(path, CombineMode.Intersect); }
            foreach (var p in l)
            {
                var r = Area0(p); bool on = p == SelPiece && active; switch (p.Kind)
                {
                    case "level": using (var b = new SolidBrush(Color.FromArgb(Ink.Dark ? 60 : 34, Ink.Petrol))) g.FillRectangle(b, r); using (var n = new Pen(Ink.Petrol, 1.4f * U)) { g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); var q = RectangleF.Inflate(r, -4 * U, -4 * U); if (q.Width > 4 && q.Height > 4) g.DrawRectangle(n, q.X, q.Y, q.Width, q.Height); } break;
                    case "niche": using (var b = new HatchBrush(HatchStyle.LightUpwardDiagonal, Ink.Soft, Color.FromArgb(40, Ink.Soft))) g.FillRectangle(b, r); using (var n = new Pen(Ink.Soft, 1.2f * U)) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); break;
                    case "rail": using (var n = new Pen(Ink.Text, 2 * U)) { bool h = r.Width >= r.Height; float c = h ? r.Y + r.Height / 2 : r.X + r.Width / 2; if (h) g.DrawLine(n, r.X, c, r.Right, c); else g.DrawLine(n, c, r.Y, c, r.Bottom); } break;
                    case "beam": using (var b = new SolidBrush(Color.FromArgb(150, Ink.Wood2))) g.FillRectangle(b, r); using (var n = new Pen(Ink.Edge, 1.2f * U)) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); break;
                    case "joint": using (var n = new Pen(Ink.Soft, 1.4f * U) { DashStyle = DashStyle.DashDot }) { if (r.Width >= r.Height) g.DrawLine(n, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2); else g.DrawLine(n, r.X + r.Width / 2, r.Y, r.X + r.Width / 2, r.Bottom); } break;
                    case "hatch": using (var n = new Pen(Ink.Text, 1.3f * U)) { g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); g.DrawLine(n, r.X, r.Y, r.Right, r.Bottom); g.DrawLine(n, r.X, r.Bottom, r.Right, r.Y); } break;
                    case "off": using (var b = new HatchBrush(HatchStyle.BackwardDiagonal, Ink.Soft, Color.FromArgb(50, Ink.Field))) g.FillRectangle(b, r); using (var n = new Pen(Ink.Soft, 1.2f * U) { DashStyle = DashStyle.Dash }) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); break;
                    case "tile": if (active) using (var n = new Pen(Color.FromArgb(150, Ink.Soft), U)) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); break;
                    case "heat": Coil(g, p, r); break;
                }
                if (on || p == grip) using (var n = new Pen(Ink.Tape, 2 * U)) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height);
            }
            g.Restore(st); if (!active || SelPiece == null || !l.Contains(SelPiece) || Boost > 1) return; var s = Area0(SelPiece); using (var b = new SolidBrush(Ink.Field)) using (var n = new Pen(Ink.Tape, 1.6f * U)) foreach (var (x, y) in new[] { (0f, 0f), (0.5f, 0f), (1f, 0f), (0f, 0.5f), (1f, 0.5f), (0f, 1f), (0.5f, 1f), (1f, 1f) }) { var c = new RectangleF(s.X + s.Width * x - 4 * U, s.Y + s.Height * y - 4 * U, 8 * U, 8 * U); g.FillRectangle(b, c); g.DrawRectangle(n, c.X, c.Y, c.Width, c.Height); }
            using (var f = F(8.5f, true)) { Label(g, Ink.M(SelPiece.W), f, Ink.Text, new PointF(s.X + s.Width / 2, s.Y - 9 * U), 0, true); Label(g, Ink.M(SelPiece.D), f, Ink.Text, new PointF(s.X - 9 * U, s.Y + s.Height / 2), -90, true); }
        }
        /// Змійка труби чи кабелю з кроком; під меблями її немає.
        void Coil(Graphics g, Piece p, RectangleF r)
        {
            bool water = p.Way == "water" || p.Way == ""; var c = water ? Aqua : Warm; using (var b = new SolidBrush(Color.FromArgb(Ink.Dark ? 50 : 30, c))) g.FillRectangle(b, r); var st = g.Save(); var lo = Room.Box().lo; g.SetClip(r, CombineMode.Intersect); foreach (var t in Room.Things.Where(t => t.Low < 0.3 && t.Name != "Стіл" && t.Name != "Стілець" && t.Name != "Крісло").Select(Room.Placed)) using (var path = new GraphicsPath()) { path.AddPolygon(t.Corners.Select(q => Px(q.X, q.Y)).ToArray()); g.SetClip(path, CombineMode.Exclude); } foreach (var q in Room.Down.Where(q => q.Kind != "heat" && q.Kind != "tile")) g.SetClip(Area0(q), CombineMode.Exclude);
            float step = Math.Max(5 * U, (float)(water ? p.Step > 0 ? p.Step : 0.15 : p.Way == "film" ? 0.5 : 0.1) * S), e = Math.Max(3 * U, 0.13f * S); var box = RectangleF.Inflate(r, -e, -e); if (box.Width > step && box.Height > step) { var q = new List<PointF>(); bool across = box.Width >= box.Height; int i = 0; for (float v = 0; v <= (across ? box.Height : box.Width); v += step, i++) { var a = across ? new PointF(box.X, box.Y + v) : new PointF(box.X + v, box.Y); var d = across ? new PointF(box.Right, box.Y + v) : new PointF(box.X + v, box.Bottom); if (i % 2 == 0) { q.Add(a); q.Add(d); } else { q.Add(d); q.Add(a); } } if (q.Count > 1) using (var n = new Pen(Color.FromArgb(210, c), (p.Way == "film" ? 5 : 1.6f) * U) { LineJoin = LineJoin.Round }) { if (p.Way == "film") for (int k = 0; k + 1 < q.Count; k += 2) g.DrawLine(n, q[k], q[k + 1]); else g.DrawLines(n, q.ToArray()); } } g.Restore(st); using (var n = new Pen(c, 1.3f * U) { DashStyle = DashStyle.Dash }) g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height);
        }
        /// Світильник у справжньому розмірі, біля нього – його клавіша.
        void Fixtures(Graphics g, Line hot, bool active)
        {
            var sel = SelMark != null && SelMark.Kind == "Вимикач" ? Control0.Of(SelMark).Where(k => k != "").ToList() : SelMark != null && Ceiling.IsLight(SelMark) ? Control0.Of(SelMark).ToList() : new List<string>();
            using (var f = F(8.5f * Fine, true)) foreach (var m in Room.Marks.Where(Shown))
                {
                    var c = Icon(m); bool on = m == SelMark || Many.Contains(m), mine = sel.Count > 0 && Control0.Of(m).Any(sel.Contains); if (!Ceiling.IsLight(m)) { var line = Net?.LineOf(m); Ink.Badge(g, m, c.X, c.Y, R * 0.9f, on, m.Kind == "Вимикач" ? Ink.Light : line != null ? Ink.Of(line) : Ink.Low); if (m.Kind == "Вимикач") { var t = string.Join(" ", Control0.Of(m).Where(k => k != "")); if (t != "") { var w = m.Wall < 0 ? new P2(1, 0) : (Room.Walls[m.Wall].B - Room.Walls[m.Wall].A).Unit; Label(g, t, f, mine ? Ink.Tape : Ink.Text, new PointF(c.X - (float)w.Y * (R + 9 * U * Fine), c.Y + (float)w.X * (R + 9 * U * Fine)), 0, true); } } continue; }
                    var x0 = Fixture.Of(m); float room0 = 1e6f; if (x0.Long && m.Wall < 0) { c = Fits(m, c); room0 = (float)Gaps(Room, m, true).Where(q => m.Turn ? Math.Abs(q.d.Y) > 1e-6 : Math.Abs(q.d.X) > 1e-6).Sum(q => q.d.Length) * S / 2; } float z = Math.Max(7 * U * Fine, (float)x0.Size * S / 2); var col = x0.Dark ? Ink.Petrol : Color.FromArgb(178, 124, 0); using (var fill = new SolidBrush(Ink.Dark ? Color.FromArgb(70, 60, 30) : Color.FromArgb(255, 244, 205))) using (var n = new Pen(col, 1.7f * U)) using (var halo = new Pen(on ? Ink.Tape : Color.FromArgb(150, Ink.Tape), 3.5f * U))
                    {
                        if (x0.Long)
                        {
                            float half = Math.Max(10 * U, Math.Min(room0, (float)m.Metres * S / 2)), t = Math.Max(3 * U, (float)x0.Size * S / 2); var r = m.Turn ? new RectangleF(c.X - t, c.Y - half, 2 * t, 2 * half) : new RectangleF(c.X - half, c.Y - t, 2 * half, 2 * t); if (on || mine) g.DrawRectangle(halo, r.X, r.Y, r.Width, r.Height); g.FillRectangle(fill, r); if (x0.Id == "strip") using (var s = new Pen(col, 2.2f * U) { DashStyle = DashStyle.Dash }) { if (m.Turn) g.DrawLine(s, c.X, r.Y, c.X, r.Bottom); else g.DrawLine(s, r.X, c.Y, r.Right, c.Y); }
                            else { g.DrawRectangle(n, r.X, r.Y, r.Width, r.Height); if (x0.Id == "track" || x0.Id == "mag") { int k = Math.Max(1, (int)Math.Round(m.Metres * 2)); for (int i = 0; i < k; i++) { float v = -half + 2 * half * (i + 0.5f) / k; var q = m.Turn ? new PointF(c.X, c.Y + v) : new PointF(c.X + v, c.Y); g.FillEllipse(fill, q.X - 4 * U, q.Y - 4 * U, 8 * U, 8 * U); g.DrawEllipse(n, q.X - 4 * U, q.Y - 4 * U, 8 * U, 8 * U); } } } z = m.Turn ? half : t + 2 * U;
                        }
                        else if (x0.Id == "panel" || x0.Id == "emerg" || x0.Id == "mirror") { if (on || mine) g.DrawRectangle(halo, c.X - z, c.Y - z, 2 * z, 2 * z); g.FillRectangle(fill, c.X - z, c.Y - z, 2 * z, 2 * z); g.DrawRectangle(n, c.X - z, c.Y - z, 2 * z, 2 * z); if (x0.Id == "emerg") { g.DrawLine(n, c.X - z, c.Y - z, c.X + z, c.Y + z); g.DrawLine(n, c.X - z, c.Y + z, c.X + z, c.Y - z); } }
                        else if (x0.Dark) { Ink.Badge(g, m, c.X, c.Y, R * 0.9f, on || mine, col); z = R; }
                        else
                        {
                            if (on || mine) g.DrawEllipse(halo, c.X - z, c.Y - z, 2 * z, 2 * z); g.FillEllipse(fill, c.X - z, c.Y - z, 2 * z, 2 * z); g.DrawEllipse(n, c.X - z, c.Y - z, 2 * z, 2 * z); float i = z * 0.5f; if (x0.Id == "chand") for (int k = 0; k < 6; k++) { double a = Math.PI * k / 3; g.DrawLine(n, c.X, c.Y, c.X + (float)Math.Cos(a) * z * 0.8f, c.Y + (float)Math.Sin(a) * z * 0.8f); } else if (x0.Id == "spot" || x0.Id == "down") { using (var b = new SolidBrush(col)) if (x0.Id == "spot") g.FillEllipse(b, c.X - i, c.Y - i, 2 * i, 2 * i); else g.DrawEllipse(n, c.X - i, c.Y - i, 2 * i, 2 * i); } else { float k = z * 0.7f; g.DrawLine(n, c.X - k, c.Y - k, c.X + k, c.Y + k); g.DrawLine(n, c.X - k, c.Y + k, c.X + k, c.Y - k); }
                        }
                    }
                    var ctl = string.Join(",", Control0.Of(m)); if (ctl != "" && !Small) Label(g, ctl, f, mine ? Ink.Tape : Ink.Text, new PointF(c.X, c.Y + z + 8 * U * Fine), 0, true);
                }
            if (!active) return;
            // Від вимикача до його світильників – дуги.
            if (sel.Count > 0) using (var n = new Pen(Ink.Tape, 1.6f * U) { DashStyle = DashStyle.Dash }) foreach (var s in Room.Marks.Where(m => m.Kind == "Вимикач" && Control0.Of(m).Any(sel.Contains))) foreach (var m in Room.Marks.Where(m => Ceiling.IsLight(m) && Control0.Of(m).Any(k => sel.Contains(k) && Control0.Of(s).Contains(k)))) { PointF a = Icon(s), b = Icon(m); float dx = b.X - a.X, dy = b.Y - a.Y; g.DrawBezier(n, a, new PointF(a.X + dx * 0.3f - dy * 0.15f, a.Y + dy * 0.3f + dx * 0.15f), new PointF(a.X + dx * 0.7f - dy * 0.15f, a.Y + dy * 0.7f + dx * 0.15f), b); }
            if (SelMark != null && SelMark.Wall < 0 && Room.Marks.Contains(SelMark)) Reach(g, SelMark);
        }
        /// Лінійний світильник не вилазить за стіни: довгий зсуваємо всередину.
        PointF Fits(Mark m, PointF c)
        {
            var p = Room.Spot(m); double a = 99, b = 99, h = m.Metres / 2; foreach (var (d, _) in Gaps(Room, m, true)) { if (m.Turn ? Math.Abs(d.Y) > 1e-6 : Math.Abs(d.X) > 1e-6) { if ((m.Turn ? d.Y : d.X) < 0) a = d.Length; else b = d.Length; } } double s = a + b < 2 * h ? (b - a) / 2 : a < h ? h - a : b < h ? b - h : 0; return m.Turn ? new PointF(c.X, c.Y + (float)s * S) : new PointF(c.X + (float)s * S, c.Y);
        }
        /// Ланцюжки розмірів: ряди світильників від стін, зверху й ліворуч від кімнати.
        void Chain(Graphics g)
        {
            var b = Room.Box(); List<double> Cut(IEnumerable<double> v, double lo, double hi) { var o = new List<double> { lo }; foreach (var x in v.OrderBy(x => x)) if (x - o.Last() > 0.05 && hi - x > 0.05) o.Add(x); o.Add(hi); return o; }
            var xs = Cut(Room.Marks.Where(m => m.Wall < 0 && Ceiling.IsLight(m) && (!Fixture.Of(m).Long || m.Turn)).Select(m => Room.Spot(m).X), b.lo.X, b.lo.X + b.size.X); var ys = Cut(Room.Marks.Where(m => m.Wall < 0 && Ceiling.IsLight(m) && (!Fixture.Of(m).Long || !m.Turn)).Select(m => Room.Spot(m).Y), b.lo.Y, b.lo.Y + b.size.Y); float th = Math.Max(5 * U, 0.13f * S), off = th / 2 + 18 * U; using (var f = F(9.5f, true)) using (var n = new Pen(Ink.Text, U)) using (var thin = new Pen(Color.FromArgb(70, Ink.Soft), U) { DashStyle = DashStyle.Dash })
            {
                float y = Px(0, b.lo.Y).Y - off, x = Px(b.lo.X, 0).X - off, y1 = Px(0, b.lo.Y + b.size.Y).Y, x1 = Px(b.lo.X + b.size.X, 0).X; for (int i = 0; i < xs.Count; i++) { float q = Px(xs[i], 0).X; g.DrawLine(n, q - 4 * U, y + 4 * U, q + 4 * U, y - 4 * U); if (i > 0 && i + 1 < xs.Count) g.DrawLine(thin, q, y, q, y1); if (i == 0) continue; float p = Px(xs[i - 1], 0).X; g.DrawLine(n, p, y, q, y); if (q - p > 20 * U) Label(g, Ink.M(xs[i] - xs[i - 1]), f, Ink.Text, new PointF((p + q) / 2, y - 9 * U), 0, false); }
                for (int i = 0; i < ys.Count; i++) { float q = Px(0, ys[i]).Y; g.DrawLine(n, x - 4 * U, q + 4 * U, x + 4 * U, q - 4 * U); if (i > 0 && i + 1 < ys.Count) g.DrawLine(thin, x, q, x1, q); if (i == 0) continue; float p = Px(0, ys[i - 1]).Y; g.DrawLine(n, x, p, x, q); if (q - p > 20 * U) Label(g, Ink.M(ys[i] - ys[i - 1]), f, Ink.Text, new PointF(x - 9 * U, (p + q) / 2), -90, false); }
            }
        }
        /// Відстані від світильника до стін або сусідніх світильників у його ряду.
        void Reach(Graphics g, Mark m)
        {
            var p = Room.Spot(m); using (var f = F(9, true)) using (var n = new Pen(Ink.Tape, 1.3f * U)) foreach (var (d, _) in Gaps(Room, m)) { var q = p + d; PointF a = Px(p.X, p.Y), b = Px(q.X, q.Y); g.DrawLine(n, a, b); var u = d.Unit; g.DrawLine(n, b.X - (float)u.Y * 5 * U, b.Y + (float)u.X * 5 * U, b.X + (float)u.Y * 5 * U, b.Y - (float)u.X * 5 * U); if (d.Length * S > 34 * U) Label(g, Ink.M(d.Length), f, Ink.Text, new PointF((a.X + b.X) / 2, (a.Y + b.Y) / 2), Math.Abs(u.X) > 0.5 ? 0 : -90, true); }
        }
        /// Вектори вліво, вправо, вгору, вниз: до сусіда в ряду, інакше до стіни.
        public static List<(P2 d, bool wall)> Gaps(Room r, Mark m, bool walls = false)
        {
            var p = r.Spot(m); var o = new List<(P2, bool)>(); foreach (var u in new[] { new P2(-1, 0), new P2(1, 0), new P2(0, -1), new P2(0, 1) })
            {
                double best = 99; foreach (var w in r.Walls.Where(w => w.Real)) { var e = w.B - w.A; double k = u.Cross(e); if (Math.Abs(k) < 1e-9) continue; double t = (w.A - p).Cross(e) / k, s = (w.A - p).Cross(u) / k; if (t > 0.001 && s >= -1e-6 && s <= 1 + 1e-6) best = Math.Min(best, t); } bool wall = true; if (!walls) foreach (var q in r.Marks.Where(q => q != m && q.Wall < 0 && Ceiling.IsLight(q))) { var v = r.Spot(q) - p; double t = v.Dot(u); if (t > 0.05 && t < best && Math.Abs(v.Cross(u)) < 0.03) { best = t; wall = false; } } if (best < 90) o.Add((u * best, wall));
            } return o;
        }
        /// Світильник, який тягнуть, стає в один ряд із сусідами та по центру кімнати.
        P2 Row(Mark m, P2 p)
        {
            if (Layer != "top" || !Ceiling.IsLight(m)) return p; double e = Math.Max(0.03, 7 * U / S); var b = Room.Box(); var xs = Room.Marks.Where(q => q != m && q.Wall < 0).Select(q => Room.Spot(q)).ToList(); xs.Add(b.lo + b.size * 0.5); double Fix(double v, Func<P2, double> k) { var q = xs.Select(k).Where(x => Math.Abs(x - v) < e).OrderBy(x => Math.Abs(x - v)).Cast<double?>().FirstOrDefault(); return q ?? Math.Round(v, 2); } return new P2(Fix(p.X, q => q.X), Fix(p.Y, q => q.Y));
        }
    }
}
