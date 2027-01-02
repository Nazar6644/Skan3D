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
        public string Name, Short, Cable, Icon = "misc"; public double H, W = 0.08, T = 0.08; public bool Power, Low, /// Може висіти на стелі.
            Top;
        public static readonly Kind[] All = {
            new Kind { Name = "Розетка", Icon = "sock", H = 0.3, Power = true }, new Kind { Name = "Вимикач", Icon = "sw", H = 0.9 }, new Kind { Name = "Світильник", Icon = "light", H = 9, Power = true }, new Kind { Name = "Вивід світла", Icon = "light", H = 2.1, Power = true },
            new Kind { Name = "Розподільча коробка", W = 0.1, T = 0.1, Icon = "jbox", H = 2.45 }, new Kind { Name = "Щит", Icon = "panel", H = 1.6 }, new Kind { Name = "Лічильник", W = 0.2, T = 0.3, Icon = "meter", H = 1.6 },
            new Kind { Name = "Інтернет", Icon = "eth", H = 0.3, Low = true, Cable = "Cat 6", Short = "І" }, new Kind { Name = "ТВ", Icon = "a-tvs", H = 0.3, Low = true, Cable = "RG-6", Short = "ТВ" }, new Kind { Name = "Точка Wi-Fi", Top = true, W = 0.2, T = 0.2, Icon = "wifi", H = 2.4, Low = true, Cable = "Cat 6", Short = "Wi" },
            new Kind { Name = "Камера", Top = true, W = 0.11, T = 0.11, Icon = "cam", H = 2.3, Low = true, Cable = "Cat 6", Short = "К" }, new Kind { Name = "Домофон", W = 0.13, T = 0.2, Icon = "door", H = 1.4, Low = true, Cable = "Cat 6", Short = "Д" }, new Kind { Name = "Датчик руху", Top = true, Icon = "move", H = 2.2, Low = true, Cable = "4×0,22", Short = "Р" },
            new Kind { Name = "Датчик диму", W = 0.11, T = 0.11, Icon = "smoke", H = 2.6, Low = true, Top = true, Cable = "4×0,22", Short = "Дм" }, new Kind { Name = "Датчик газу", W = 0.1, T = 0.1, Icon = "gas", H = 2.4, Low = true, Top = true, Cable = "4×0,22", Short = "Г" }, new Kind { Name = "Динамік", W = 0.2, T = 0.2, Icon = "sound", H = 2.3, Low = true, Top = true, Cable = "2×1,5 акустичний", Short = "Зв" },
            new Kind { Name = "Колектор", W = 0.6, T = 0.6, Icon = "mani", H = 0.5 }, new Kind { Name = "Датчик протікання", Icon = "leak", H = 0.1, Low = true, Cable = "4×0,22", Short = "В" }, new Kind { Name = "Термостат", Icon = "temp", H = 1.4, Low = true, Cable = "4×0,22", Short = "t°" }, new Kind { Name = "Слабкострумова шафа", W = 0.35, T = 0.45, Icon = "panel", H = 1.6 },
            new Kind { Name = "Стояк", Icon = "pipe", H = 1 }, new Kind { Name = "Труби", Icon = "pipe", H = 1 }, new Kind { Name = "Батарея", W = 1.0, T = 0.55, Icon = "a-heater", H = 0.4 }, new Kind { Name = "Пошкодження", Icon = "alert", H = 1.3 }, new Kind { Name = "Інше", H = 1 } };
        /// Розділи меню «Інше».
        public static readonly (string title, string[] names)[] Parts = { ("Електрика", new[] { "Вивід світла", "Розподільча коробка", "Щит", "Лічильник" }), ("Слабкострумові системи", new[] { "Інтернет", "ТВ", "Точка Wi-Fi", "Домофон", "Термостат", "Динамік", "Слабкострумова шафа" }), ("Безпека", new[] { "Камера", "Датчик руху", "Датчик диму", "Датчик газу", "Датчик протікання" }), ("Сантехніка й опалення", new[] { "Колектор", "Стояк", "Труби", "Батарея" }), ("Позначки", new[] { "Пошкодження", "Інше" }) };
        public static Kind Of(string n) => All.FirstOrDefault(k => k.Name == n) ?? (n == "Інтернет чи ТВ" ? All.First(k => k.Name == "Інтернет") : n.StartsWith("Розетка") ? All[0] : All.Last());
    }

    class Appliance
    {
        public string Id, Name; public double W; public bool Own, Wet, Mine;
        /// cos φ, пуск у разах від звичайного струму, годин повної роботи за добу.
        public double Cos = 1, Kick = 1, Day = 1;
        static readonly Dictionary<string, (double cos, double kick, double day)> Usual = new Dictionary<string, (double, double, double)> { ["fridge"] = (0.85, 5, 8), ["kettle"] = (1, 1, 0.5), ["micro"] = (0.9, 1, 0.3), ["dish"] = (0.95, 2, 0.8), ["oven"] = (1, 1, 0.5), ["hob"] = (1, 1, 0.8), ["hood"] = (0.85, 3, 1), ["wash"] = (0.95, 3, 0.5), ["boiler"] = (1, 1, 3), ["ac"] = (0.9, 4, 5), ["floor"] = (1, 1, 5), ["tvs"] = (0.95, 1, 5), ["pc"] = (0.95, 1, 5), ["gas"] = (0.85, 2, 12), ["router"] = (0.9, 1, 24), ["iron"] = (1, 1, 0.2), ["hair"] = (1, 1, 0.1), ["heater"] = (1, 1, 4), ["printer"] = (0.95, 1, 3), ["pump"] = (0.8, 5, 1), ["ev"] = (0.98, 1, 2) };
        /// Свої прилади: з каталогу фірми та з відкритого проєкту.
        public static readonly Dictionary<string, Appliance> Own0 = new Dictionary<string, Appliance>(); public static IEnumerable<Appliance> Every => All.Concat(Own0.Values.OrderBy(a => a.Name));
        static Appliance N(string id, string n, double w, bool own = false, bool wet = false) => Usual.TryGetValue(id, out var u) ? new Appliance { Id = id, Name = n, W = w, Own = own, Wet = wet, Cos = u.cos, Kick = u.kick, Day = u.day } : new Appliance { Id = id, Name = n, W = w, Own = own, Wet = wet };
        public static readonly Appliance[] All = {
            N("gen", "Звичайна розетка", 300), N("fridge", "Холодильник", 200), N("kettle", "Чайник", 2200), N("micro", "Мікрохвильовка", 1200), N("dish", "Посудомийка", 2100, true, true), N("oven", "Духовка", 3500, true), N("hob", "Варильна поверхня", 7200, true), N("hood", "Витяжка", 150),
            N("wash", "Пральна машина", 2200, true, true), N("boiler", "Бойлер", 2000, true, true), N("ac", "Кондиціонер", 1200, true), N("floor", "Тепла підлога", 900, true, true), N("tvs", "Телевізор", 150), N("pc", "Комп'ютер", 500), N("gas", "Газовий котел", 150), N("router", "Роутер", 20),
            N("iron", "Праска", 2400), N("hair", "Фен", 2000), N("heater", "Обігрівач", 2000), N("printer", "3D-принтер", 350), N("mani", "Колектор: насос і приводи", 100), N("pump", "Насос", 800, true, true), N("ev", "Зарядка авто", 7400, true) };
        public static Appliance Of(string id) => All.FirstOrDefault(a => a.Id == id) ?? (id != null && Own0.TryGetValue(id, out var o) ? o : All[0]);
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
        public static readonly (string id, string name)[] Switches = { ("1", "1 клавіша"), ("2", "2 клавіші"), ("3", "3 клавіші"), ("p", "Прохідний"), ("p2", "Прохідний, 2 клавіші"), ("x", "Перехресний"), ("b", "Кнопка"), ("d", "Димер"), ("m", "З датчиком руху"), ("w", "Wi-Fi, сенсорний"), ("bl", "Для жалюзі"), ("t", "Регулятор теплої підлоги"), ("k", "Картковий") };
        public static readonly (string id, string name, string bill)[] Sockets = { ("", "Із заземленням", "Розетка"), ("cover", "З кришкою", "Розетка з кришкою"), ("kids", "Зі шторками", "Розетка зі шторками"), ("usb", "З USB", "Розетка з USB-зарядкою"), ("wifi", "Розумна, Wi-Fi", "Розетка розумна Wi-Fi"), ("pop", "Висувна", "Розетка висувна"), ("32", "Силова 32 А", "Розетка силова 32 А"), ("lead", "Вивід кабелю", "Вивід кабелю з клемною колодкою") };
        public static string Socket(string id) => Sockets.Where(a => a.id == (id ?? "")).Select(a => a.bill).FirstOrDefault() ?? "Розетка"; public static bool Strong(string id) => id == "32" || id == "lead";
        public static string Of(string id) => All.FirstOrDefault(a => a.id == id).name ?? All[0].name;
        public static string Switch(string id) => Switches.FirstOrDefault(a => a.id == id).name ?? Switches[0].name;
    }

    /// Умови мережі для всього об'єкта.
    class NetSettings
    {
        public string Way = "ceil", Topo = "auto"; public int Phases = 1; public double Limit = 10, Together = 50, Hours = 6;
        /// Власні групи й нові назви автоматичних ліній.
        public List<GroupDef> Groups = new List<GroupDef>(); public Dictionary<string, string> Names = new Dictionary<string, string>(); public bool Named; public BoardSpec Board = new BoardSpec();
        /// Проєкт: назва, вид житла, клієнт, адреса.
        /// Чим з'єднують жили в коробках: Catalog.Joints.
        /// Опір петлі на вводі, Ом; 0 – ще не виміряно.
        public double Loop; /// Години без світла: 24 знаки, 1 – немає. Ціна кВт·год, грн.
        public string Outage; public double Tariff = 4.32; public List<Appliance> Tools = new List<Appliance>(); public string Brand = "", Joint = "lever"; /// Умови з клієнтом, власні рядки кошторису й вибрані документи.
        public Deal Deal; public List<Extra> Extras; public List<string> Docs, Skip; /// Креслення з нуля; null – усі кімнати прийшли з телефона.
        public Draft Plan; public string Title = "", Type = "flat", Client = "", Address = "";
        /// Резерв: none, inv, gen, both. Нулі – рахує програма. Chem: lfp чи agm.
        public string Reserve = "none", Chem = "lfp", LowBoard = "auto"; public bool AutoSwitch; public double InvW, BatKwh, BatV = 48, ChargeA, DcLen = 1.5, GenW;
        /// Щити, крім головного, і лінії, які людина сама віддала певному щиту.
        public Dictionary<string, LineCord> Cables = new Dictionary<string, LineCord>(); public string LayAll = ""; public List<PanelDef> Panels = new List<PanelDef>(); public Dictionary<string, int> Where = new Dictionary<string, int>(); public string Main = "Головний щит";
        /// Ручні траси: «тека кімнати|номер точки». Heights – висота траси на стіні в метрах: «тека|номер стіни».
        public Dictionary<string, Way> Ways = new Dictionary<string, Way>(); public Dictionary<string, double> Heights = new Dictionary<string, double>();
        /// Ключі ліній уже нового зразка (з версії 2.4).
        public bool Keyed;
        internal IEnumerable<BoardSpec> Boards => new[] { Board }.Concat(Panels.Select(p => p.Board));
        public static bool Rekey(BoardSpec b, Func<string, string> f)
        {
            bool any = false; string One(string k) { if (string.IsNullOrEmpty(k)) return k; var v = f(k); any |= v != k; return v; }
            string Node(string n) { if (!n.StartsWith("c:") && !n.StartsWith("d:")) return n; int i = n.LastIndexOf(':'); return n.Substring(0, 2) + One(n.Substring(2, i - 2)) + n.Substring(i); }
            if (b.Exits != null) foreach (var k in b.Exits.Keys.Where(k => k.Length > 2 && k[1] == ':').ToList()) { var v = k.Substring(0, 2) + One(k.Substring(2)); if (v != k) { b.Exits[v] = b.Exits[k]; b.Exits.Remove(k); } }
            foreach (var m in b.Mods) m.Line = One(m.Line); foreach (var w in b.Wires) { w.A = Node(w.A); w.B = Node(w.B); } return any;
        }
        public bool Rekey(Func<string, string> f)
        {
            bool any = false; foreach (var b in Boards) any |= Rekey(b, f);
            foreach (var k in Names.Keys.ToList()) if (f(k) is string v && v != k) { var t = Names[k]; Names.Remove(k); Names[v] = t; any = true; } foreach (var k in Where.Keys.ToList()) if (f(k) is string v && v != k) { var t = Where[k]; Where.Remove(k); Where[v] = t; any = true; } return any;
        }
    }
    /// Траса кабелю, прокладена рукою. From – звідки йде: 0 – від щита чи дверей, інакше номер попередньої точки. Via – повороти на плані, пари x, y у метрах.
    /// Jog – на скільки метрів уздовж стіни прямовисний спуск відходить від приладу.
    class Way { public int From; public List<double> Via; public double? Jog; }
    /// Щит, що живиться від іншого. Far – довжина кабелю живлення, поки щит не поставлено на план.
    class PanelDef { public int Id, Parent; /// З'явився сам, коли щит поставили на план.
        public bool Plan; /// res – щит резерву, low – слабкострумовий, порожньо – звичайний.
        public string Kind = ""; public string Name = ""; public double Far = 10; public BoardSpec Board = new BoardSpec(); }

    /// Щит у розрахунку: свої лінії, свій ввід, свій корпус.
    class PanelNode
    {
        public bool Low => Def?.Kind == "low"; public bool Res => Def?.Kind == "res"; /// Чого немає серед ліній: заряд батареї, прилади слабкострумового щита, Вт.
        public double Extra; public List<Port> Ports = new List<Port>(); public int Id, Phased = 1, Main, Modules, Shell; public string Name; public PanelDef Def; public BoardSpec Source; public PanelNode Parent; public List<PanelNode> Kids = new List<PanelNode>(); public Dot Dot;
        public List<Line> Lines = new List<Line>(); public Line Feeder; public BoardNet Board; public double Installed, Demand, Current; public double[] Phases = new double[3];
        /// Втрата напруги в кабелях до цього щита, %.
        public double Up; public int Depth => Parent == null ? 0 : Parent.Depth + 1;
        public bool Under(PanelNode p) { for (var x = this; x != null; x = x.Parent) if (x == p) return true; return false; }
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
        public double W => Light ? Watts(M) : M.Watts ?? (Socket ? A.W : 0);
        /// Вт світильника разом: на штуку або на метр.
        public static double Watts(Mark m) => (m.Watts ?? (m.Fit != "" ? Fixture.Of(m).W : Lamp.Of(m.Lamp).W)) * m.Units;
        public Lamp L => Lamp.Of(M.Lamp); /// Повна потужність, ВА: за нею рахують струм.
        public double Va => Socket ? W / Math.Max(0.3, A.Cos) : W;
        public string Title => Socket ? A.Name : Light ? M.Fit != "" ? Fixture.Of(M).Name : L.Name : M.Kind;
    }

    class Line
    {
        public int No, Phase, Boxes; public string Name, Topo; public List<Dot> Dots = new List<Dot>(); public bool Lit, Wet, Own, Over;
        /// Key не міняється від перейменування. Mix – розетки разом зі світлом, Thin – кабель до світла.
        public string Key, Join; public int Tint = -1; public bool Mix; public GroupDef Def; public double Thin, LenThin, DropThin;
        public double Need, Cos = 1; public double P, Pc, I, Length, Far, Section, Drop; public int Breaker;
        /// Щит, від якого йде лінія; Feeds – щит, який вона живить.
        public PanelNode Home, Feeds; public string Auto; public bool Feeder => Feeds != null;
        /// Справжня фаза: лінії другого щита сидять на фазі його живлення. Fall – втрата напруги від вводу.
        public int Ph => Home?.Feeder != null ? Home.Feeder.Ph : Phase; public double Fall => Math.Max(Drop, DropThin) + (Home?.Up ?? 0);
        /// to – куди веде відрізок, from – звідки: номер точки або 0.
        public List<(Room r, P2[] path, bool thin, Dot to, int from)> Path = new List<(Room, P2[], bool, Dot, int)>();
        /// Марка кабелю та спосіб прокладання: свої або спільні для проєкту.
        public Cord Cord = Cords.All[0]; public string Lay = ""; public bool Fixed; public string Full => (Cord.Id == "cu" ? "" : Cord.Name + " ") + Cable; public int Hose => Cords.Lay(Lay).pipe ? Cords.Pipe(Cord.Outer(Section)) : 0; public string LayText => Cords.Lay(Lay).brief + (Hose > 0 ? " " + Hose : "");
        public string Cable => "3×" + (Mix && Thin < Section ? Net.Mm(Section).Replace(" мм²", "") + " + 3×" + Net.Mm(Thin) : Net.Mm(Section));
        public string Curve => (Lit ? "B" : "C") + Breaker;
    }
    class LowLine { public Cord Cord = Cords.All[0]; public string Lay = ""; public string Key => "s:" + Net.WayKey(D); public string Tag = ""; public bool Hand; public Dot D; public double Length; public P2[] Path = new P2[0]; }

    /// Розрахунок електрики об'єкта: групи, переріз, автомати, траси, фази, щит.
    /// Спрощено: мідь, типовий опір, без поправок на нагрів і прокладання в пучку, без струмів короткого замикання.
    partial class Net
    {
        static readonly (double s, double iz, int b)[] Copper = Norm.Copper;
        const double Rho = 0.0225, U = 230, Spare = 1.1;

        public readonly List<Room> Rooms; public readonly NetSettings Set;
        public List<Line> Lines = new List<Line>(); public List<LowLine> Low = new List<LowLine>();
        /// Усі щити, головний перший. Cur – той, що відкритий на сторінці «Щит».
        public List<PanelNode> Nodes = new List<PanelNode>(); public PanelNode Root => Nodes[0]; public PanelNode Cur; public double Backup; /// Розрахунок резерву; null – резерву немає.
        public Reserve Backed;
        public BoardNet Board => Cur.Board; public int Modules => Cur.Modules; public int Shell => Cur.Shell;
        public double Installed => Root.Installed; public double Demand => Root.Demand; public double Current => Root.Current; public double[] Phases => Root.Phases; public int Main => Root.Main;
        public Dot Panel => Root.Dot; public Dot Rack; public List<Dot> Dots;
        /// Кімнати, до яких відстань від щита прийнято, а не виміряно.
        public List<Room> Guessed = new List<Room>();
        public List<(string text, Dot dot, Line line)> Problems = new List<(string, Dot, Line)>();

        public static string Mm(double s) => s.ToString("0.##").Replace('.', ',') + " мм²";
        public static string Kw(double w) => w < 950 ? w.ToString("0") + " Вт" : (w / 1000).ToString("0.0").Replace('.', ',') + " кВт";
        public static string Am(double a) => a.ToString("0.0").Replace('.', ',') + " А";
        public static readonly Dictionary<string, string> Topos = new Dictionary<string, string> { ["one"] = "окрема лінія", ["loop"] = "шлейф", ["box"] = "коробки", ["deep"] = "глибокі підрозетники", ["star"] = "зірка" };

        /// Разом у групі працює не все, але найбільший прилад – точно.
        static double Together(IEnumerable<Dot> d) { var w = d.Select(x => x.W).ToArray(); return w.Length == 0 ? 0 : Math.Max(w.Max(), w.Sum() * 0.7); }

        public Net(List<Room> rooms, NetSettings set)
        {
            Rooms = rooms; Set = set; foreach (var a in Firm.Me.Tools ?? new List<Appliance>()) Appliance.Own0[a.Id] = a; foreach (var a in set.Tools ?? new List<Appliance>()) Appliance.Own0[a.Id] = a;
            Dots = rooms.SelectMany(r => r.Marks.Select(m => new Dot { R = r, M = m, At = r.Spot(m), H = r.HeightOf(m) })).ToList();
            foreach (var d in Dots) Riser(d);
            Named(); Panelize(); Rack = Dots.FirstOrDefault(d => d.M.Kind == "Слабкострумова шафа") ?? Root.Dot; Group(); Signals();
            foreach (var n in Nodes.Where(n => n.Res)) { Backed = new Reserve(Set, n.Lines.Where(l => !l.Feeder).SelectMany(l => l.Dots).Where(d => d.W > 0).ToList()); n.Ports = Backed.Ports().ToList(); if (n.Lines.Count > 0) n.Extra = Backed.ChargeW; } foreach (var n in Nodes.Where(n => n.Low)) { n.Ports = BoardNet.LowPorts(this).ToList(); n.Extra = BoardNet.Watts(n.Source.Manual ? n.Source : new BoardNet(n, this).Spec) / 0.85; }
            Calc(Root); Falls(Root); Joining();
            foreach (var r in rooms) r.PanelSize = (Root.Board.Spec.Width, Root.Board.Spec.High); foreach (var n in Nodes) if (n.Dot != null) { n.Dot.M.BoxW = n.Board.Spec.Width; n.Dot.M.BoxH = n.Board.Spec.High; }
            foreach (var n in Nodes) n.Board.Check(); Check();
        }

        // MARK: дерево щитів

        /// Кожен поставлений щит дістає свій запис; перший – головний. Порядок не залежить від того, яка кімната відкрита.
        Dictionary<Mark, Line> byMark; /// Група, від якої живиться прилад; null – жодної.
        public Line LineOf(Mark m) { if (byMark == null) { var o = new Dictionary<Mark, Line>(); foreach (var l in Lines) foreach (var d in l.Dots) if (!o.ContainsKey(d.M)) o[d.M] = l; byMark = o; } return m != null && byMark.TryGetValue(m, out var x) ? x : null; }
        public bool Renewed; public readonly List<Room> Touched = new List<Room>();
        void Panelize()
        {
            var marks = Dots.Where(d => d.M.Kind == "Щит").OrderBy(d => d.M.Panel < 0 ? int.MaxValue : d.M.Panel).ThenBy(d => Math.Abs(d.R.Storey)).ThenBy(d => d.R.Folder).ThenBy(d => d.M.Id).ToList(); var used = new HashSet<int>();
            // Щит резерву й слабкострумовий з'являються самі, коли в них є потреба.
            bool rack = Dots.Any(d => d.M.Kind == "Слабкострумова шафа"); void Ensure(string kind, string name) { if (Set.Panels.Any(p => p.Kind == kind)) return; Set.Panels.Add(new PanelDef { Id = Math.Max(0, Set.Panels.Select(p => p.Id).Concat(marks.Select(m => m.M.Panel)).DefaultIfEmpty(0).Max()) + 1, Kind = kind, Name = name, Far = kind == "res" ? 3 : 10, Board = new BoardSpec { Per = kind == "low" ? 24 : 12 } }); Renewed = true; }
            bool res = Set.Reserve != "none", low = Set.LowBoard == "on" || Set.LowBoard == "auto" && rack && (!Set.Board.Manual || Set.Panels.Any(p => p.Kind == "low")); if (res) Ensure("res", "Щит резерву"); if (low) Ensure("low", "Слабкострумовий щит"); bool Live(PanelDef p) => p.Kind == "" || Set.Panels.First(q => q.Kind == p.Kind) == p && (p.Kind == "res" ? res : low);
            foreach (var d in marks)
            {
                int id = d.M.Panel; if (id >= 0 && used.Add(id)) { if (id > 0 && !Set.Panels.Any(p => p.Id == id)) { Set.Panels.Add(new PanelDef { Id = id, Name = "Щит, " + d.R.Title, Plan = true }); Renewed = true; } continue; }
                // Новий щит: головний, якщо його ще немає, далі – описаний, але не поставлений, далі – новий.
                var wait = Set.Panels.FirstOrDefault(p => p.Kind == "" && !marks.Any(m => m.M.Panel == p.Id) && (!p.Plan || p.Board.Manual));
                id = !marks.Any(m => m.M.Panel == 0) && !used.Contains(0) ? 0 : wait?.Id ?? Set.Panels.Select(p => p.Id).Concat(marks.Select(m => m.M.Panel)).DefaultIfEmpty(0).Max() + 1;
                if (id > 0 && wait == null) Set.Panels.Add(new PanelDef { Id = id, Name = "Щит, " + d.R.Title, Plan = true }); d.M.Panel = id; used.Add(id); Renewed = true; if (!Touched.Contains(d.R)) Touched.Add(d.R);
            }
            Nodes.Add(new PanelNode { Name = Set.Main, Source = Set.Board, Phased = Set.Phases, Dot = marks.FirstOrDefault(d => d.M.Panel == 0) });
            // Щит, прибраний із плану, зникає з розрахунку, але скасування поверне його з усіма налаштуваннями.
            foreach (var p in Set.Panels.Where(p => Live(p) && (!p.Plan || p.Board.Manual || used.Contains(p.Id)))) Nodes.Add(new PanelNode { Id = p.Id, Name = p.Name, Def = p, Source = p.Board, Dot = p.Kind == "low" ? Dots.FirstOrDefault(d => d.M.Kind == "Слабкострумова шафа") : marks.FirstOrDefault(d => d.M.Panel == p.Id) });
            foreach (var n in Nodes.Skip(1))
            {
                // Живлення по колу неможливе: такий щит повертаємо до головного.
                int at = n.Def.Parent, hops = 0; while (at != 0 && at != n.Id && hops++ < Nodes.Count) at = Set.Panels.FirstOrDefault(p => p.Id == at)?.Parent ?? 0; if (at != 0) n.Def.Parent = 0;
                n.Parent = Nodes.FirstOrDefault(x => x.Id == n.Def.Parent) ?? Root;
            }
            foreach (var n in Nodes.Skip(1)) n.Parent.Kids.Add(n); Cur = Root;
        }
        /// Звичайно лінію бере щит своєї кімнати, далі – свого поверху, далі головний.
        PanelNode HomeOf(Dot d) => (d.M.Backup ? Nodes.FirstOrDefault(n => n.Res) : null) ?? Nodes.FirstOrDefault(n => n.Dot != null && n.Dot.R == d.R && !n.Low && !n.Res) ?? Nodes.FirstOrDefault(n => n.Dot != null && n.Dot.R.Floor == d.R.Floor && !n.Low && !n.Res) ?? Root;

        /// Вимикач іде туди ж, куди світильники його кімнати.
        PanelNode Lamps(Dot d) { if (d.Light || d.Socket || d.M.Backup) return HomeOf(d); var mates = Dots.Where(x => x.Light && x.R == d.R).ToList(); return mates.Count > 0 && mates.All(x => x.M.Backup) ? HomeOf(mates[0]) : HomeOf(d); }

        void Calc(PanelNode n)
        {
            foreach (var k in n.Kids) Calc(k);
            foreach (var l in n.Lines) { if (l.Feeder) { l.P = l.Feeds.Installed + l.Feeds.Extra; l.Pc = l.Feeds.Demand; l.I = l.Feeds.Current; } Route(l); Size(l); }
            Balance(n, true); n.Board = new BoardNet(n, this); n.Board.Trace();
            if (n.Source.Manual) { foreach (var l in n.Lines) if (n.Board.Feeds[l.Key].Phase >= 0) l.Phase = Math.Min(n.Phased - 1, n.Board.Feeds[l.Key].Phase); Balance(n, false); var m = n.Board.Spec.Mods.FirstOrDefault(x => x.Kind.StartsWith("main")); if (m != null) n.Main = m.A; }
            n.Modules = n.Board.Spec.Mods.Sum(m => m.K.W); n.Shell = n.Lines.Count == 0 && !n.Low && !n.Source.Manual ? 0 : n.Board.Spec.Rails * n.Board.Spec.Per;
        }
        void Falls(PanelNode n) { foreach (var k in n.Kids) { k.Up = n.Up + k.Feeder.Drop; Falls(k); } }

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
            foreach (var n in Nodes) { var lamps = free.Where(d => !d.Socket && Lamps(d) == n).ToList(); if (lamps.Count > 0) Lines.Add(new Line { Key = "light|" + n.Id, Name = n == Root ? "Світло" : n.Res ? "Резерв, світло" : "Світло, " + (lamps.Select(d => d.R).Distinct().Count() == 1 ? lamps[0].R.Title : n.Name), Lit = true, Dots = lamps }); }
            bool Alone(Dot d) => d.A.Own || d.W > 3600;
            string Dir(Room r) => System.IO.Path.GetFileName(r.Folder ?? ""); foreach (var d in sockets.Where(Alone)) Lines.Add(new Line { Key = $"own|{Dir(d.R)}|{d.M.Id}", Name = d.Title + (Rooms.Count > 1 && sockets.Count(q => q.M.Load == d.M.Load) > 1 ? ", " + d.R.Title : ""), Own = true, Wet = d.A.Wet || d.R.IsWet, Dots = { d } });
            foreach (var g in sockets.Where(d => !Alone(d)).GroupBy(d => (r: d.R, res: d.M.Backup && Nodes.Any(n => n.Res))).Select(q => (Key: q.Key.r, q.Key.res, dots: q.ToList())))
            {
                var bins = new List<Line>();
                foreach (var d in g.dots.OrderByDescending(d => d.W))
                {
                    // Не більше 8 розеток і 3,5 кВт на лінію: із запасом до автомата 16 А.
                    var l = bins.FirstOrDefault(b => b.Dots.Count < 8 && Together(b.Dots.Concat(new[] { d })) <= 3500);
                    if (l == null) { l = new Line { Name = (g.res ? "Резерв, розетки" : "Розетки") + (Rooms.Count > 1 ? ", " + g.Key.Title : ""), Wet = g.Key.IsWet }; bins.Add(l); }
                    l.Dots.Add(d);
                }
                for (int i = 0; i < bins.Count; i++) bins[i].Key = $"{(g.res ? "sockr" : "sock")}|{Dir(g.Key)}|{i + 1}";
                if (bins.Count > 1) for (int i = 0; i < bins.Count; i++) bins[i].Name += " " + (i + 1);
                Lines.AddRange(bins);
            }
            // Ключ не залежить від назв: кімнату можна перейменувати чи додати нову, а щит і назви лишаться на місці.
            foreach (var g in Lines.GroupBy(l => l.Key).Where(g => g.Count() > 1).ToList()) { int k = 1; foreach (var l in g.Skip(1)) l.Key += "#" + ++k; }
            foreach (var g in Lines.GroupBy(l => l.Name).Where(g => g.Count() > 1).ToList()) { int k = 1; foreach (var l in g) l.Name += " " + k++; }
            if (!Set.Keyed) { var map = Lines.ToDictionary(l => l.Name, l => l.Key); if (Set.Rekey(k => map.TryGetValue(k, out var v) ? v : k)) Renewed = true; Set.Keyed = true; }
            foreach (var l in Lines) { l.Auto = l.Name; if (Set.Names.TryGetValue(l.Key, out var t) && t != "") l.Name = t; }
            foreach (var def in Set.Groups)
            {
                var g = power.Where(d => d.M.Group == def.Id).ToList(); if (g.Count == 0) continue;
                Lines.Add(new Line { Key = "g" + def.Id, Def = def, Tint = def.Color, Name = def.Name, Join = def.Join, Dots = g, Lit = g.All(d => !d.Socket), Mix = g.Any(d => d.Socket) && g.Any(d => !d.Socket), Wet = g.Any(d => d.R.IsWet || d.Socket && d.A.Wet) });
            }
            foreach (var l in Lines)
            {
                Dress(l); l.P = l.Dots.Sum(d => d.W); l.Pc = l.Lit ? l.P : Together(l.Dots); l.Cos = l.P > 0 ? l.P / l.Dots.Sum(d => d.Va) : 1; l.I = l.Pc / U / l.Cos; var homes = l.Dots.Select(Lamps).Distinct().ToList();
                l.Home = (Set.Where.TryGetValue(l.Key, out var w) ? Nodes.FirstOrDefault(n => n.Id == w) : null) ?? (homes.Count == 1 ? homes[0] : Root); l.Home.Lines.Add(l);
            }
            // Живлення іншого щита – теж лінія, окремим кабелем зі своїм автоматом.
            foreach (var n in Nodes.Skip(1)) { var l = new Line { Key = "p" + n.Id, Name = n.Name, Own = true, Home = n.Parent, Feeds = n }; if (n.Dot != null) l.Dots.Add(n.Dot); n.Feeder = l; Dress(l); n.Parent.Lines.Add(l); }
            Lines = Nodes.SelectMany(n => n.Lines).ToList(); for (int i = 0; i < Lines.Count; i++) Lines[i].No = i + 1;
        }

        LineCord Pick0(string key) => Set.Cables != null && Set.Cables.TryGetValue(key, out var c) ? c : null;
        void Dress(Line l) { var c = Pick0(l.Key); l.Cord = Cords.Of(!string.IsNullOrEmpty(c?.Id) ? c.Id : Set.Brand); l.Lay = !string.IsNullOrEmpty(c?.Lay) ? c.Lay == "wall" ? "" : c.Lay : Set.LayAll == "" && Set.Way == "floor" ? "floor" : Set.LayAll ?? ""; }

        // MARK: траси

        public double Level(Room r) => Set.Way == "floor" ? 0.05 : Math.Max(1, r.Height - Norm.FromCeiling);
        /// Стіна буває нижча за найвищу точку кімнати, тож траса йде під її верхом.
        public double Level(Room r, Wall w) => Set.Heights.Count > 0 && Set.Heights.TryGetValue(DirOf(r) + "|" + w.Id, out var hand) ? Math.Max(0.02, Math.Min(Math.Min(r.Height, w.Height * r.Hk) - 0.02, hand)) : Set.Way == "floor" ? 0.05 : Math.Max(0.5, Math.Min(r.Height, w.Height * r.Hk) - Norm.FromCeiling);
        /// Прямовисна ділянка не може йти крізь отвір: шукаємо найближче місце поруч із ним.
        public static string DirOf(Room r) => System.IO.Path.GetFileName(r.Folder ?? ""); public static string WayKey(Dot d) => DirOf(d.R) + "|" + d.M.Id;
        Way Hand(Dot d) => Set.Ways.Count > 0 && Set.Ways.TryGetValue(WayKey(d), out var w) ? w : null;
        /// Ламана під прямими кутами через задані повороти.
        public static P2[] Square(P2 a, List<double> via, P2 b)
        {
            var o = new List<P2> { a }; void To(P2 q) { var c = o[o.Count - 1]; if (Math.Abs(c.X - q.X) > 0.005 && Math.Abs(c.Y - q.Y) > 0.005) { bool flat = o.Count > 1 && Math.Abs(o[o.Count - 2].X - c.X) < 0.005; o.Add(flat ? new P2(q.X, c.Y) : o.Count > 1 ? new P2(c.X, q.Y) : new P2(q.X, c.Y)); } if ((o[o.Count - 1] - q).Length > 0.005) o.Add(q); }
            for (int i = 0; i + 1 < via.Count; i += 2) To(new P2(via[i], via[i + 1])); To(b); return Plain(o);
        }
        /// Без зайвих точок на прямій і без ходу туди й назад.
        public static P2[] Plain(List<P2> p)
        {
            for (int i = 1; i + 1 < p.Count; ) { bool v = Math.Abs(p[i - 1].X - p[i].X) < 0.006 && Math.Abs(p[i].X - p[i + 1].X) < 0.006, h = Math.Abs(p[i - 1].Y - p[i].Y) < 0.006 && Math.Abs(p[i].Y - p[i + 1].Y) < 0.006; if (v || h) { p.RemoveAt(i); i = Math.Max(1, i - 1); } else i++; } return p.ToArray();
        }
        static double Long(P2[] p) { double d = 0; for (int i = 1; i < p.Length; i++) d += (p[i] - p[i - 1]).Length; return d; }
        (double d, P2[] path) Go(Dot d, P2 a) { var w = Hand(d); if (w?.Via == null) return Go(d.R, a, d.At); var p = Square(a, w.Via, d.At); return (Long(p), p); }
        void Riser(Dot d)
        {
            if (Hand(d)?.Jog is double jog && d.M.Wall >= 0) { var w0 = d.R.Walls[d.M.Wall]; double t = Math.Max(0, Math.Min(w0.Length, d.M.X * w0.K + jog)); d.Jog = Math.Abs(t - d.M.X * w0.K); d.At = w0.A + (w0.B - w0.A).Unit * t; return; }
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
        (P2 at, double far) Origin(Room r, PanelNode n)
        {
            if (n.Dot != null && n.Dot.R == r) return (n.Dot.At, Down(n.Dot));
            // Накреслені кімнати стоять на своїх місцях, тож відстань між ними відома.
            if (n.Dot != null && r.Drawn && n.Dot.R.Drawn) { var a = n.Dot.R.Back(n.Dot.At); var b = r.Back(r.Door()); return (r.Door(), Down(n.Dot) + Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Climb(r, n)); }
            if (!Guessed.Contains(r)) Guessed.Add(r);
            return (r.Door(), r.Feed + Climb(r, n) + 1.2);                                  // 1,2 м – спуск у щиті
        }

        /// Підйом стояком між поверхами: висота кімнати й перекриття.
        public static double Climb(Room r, PanelNode n) => n.Dot == null ? 0 : Math.Abs(r.Storey - n.Dot.R.Storey) * (r.Height + 0.3);

        void Route(Line l)
        {
            if (l.Feeder && l.Dots.Count == 0) { l.Topo = "one"; l.Far = l.Feeds.Def.Far; l.Length = l.Far * Spare; return; }
            l.Topo = Set.Topo != "auto" ? Set.Topo : l.Own || l.Dots.Count < 2 ? "one" : l.Lit || l.Pc > 2300 ? "box" : "loop";
            double sum = 0, thin = 0, light = l.Dots.Where(d => d.Light).Sum(d => d.W) / U;
            foreach (var g in l.Dots.GroupBy(d => d.R))
            {
                var (o, start) = Origin(g.Key, l.Home);
                if (l.Topo == "star" && !l.Mix)
                {
                    foreach (var d in g) { var s = Go(d, o); double len = start + s.d + Down(d); sum += len; l.Far = Math.Max(l.Far, len); l.Path.Add((g.Key, s.path, false, d, 0)); }
                    continue;
                }
                sum += start; var nodes = new List<(P2 at, double far, double down, double knot, int id)> { (o, start, 0, start, 0) };
                // Коробки на плані: кабель спершу йде до них, а вже звідти – до своїх точок.
                var boxes = Tapped(l) ? BoxesFor(l, g.Key) : new List<Dot>(); var hub = new HashSet<int>(); var seat = new Dictionary<int, int>();
                void Hubs(List<Dot> served, bool slim)
                {
                    if (boxes.Count == 0 || served.Count == 0) return; var need = new List<Dot>(); foreach (var d in served) { var b = boxes.OrderBy(x => Go(g.Key, x.At, d.At).d).First(); seat[d.M.Id] = b.M.Id; if (!need.Contains(b) && !nodes.Any(n => n.id == b.M.Id)) need.Add(b); }
                    foreach (var b in need) hub.Add(b.M.Id); if (slim) thin += Tree(need, false, true); else sum += Tree(need, false, false);
                }
                bool Fits(Dot d, int i, bool loop) { int id = nodes[i].id; if (hub.Count == 0) return true; if (hub.Contains(d.M.Id)) return id == 0 || hub.Contains(id); return loop ? id != 0 : seat.TryGetValue(d.M.Id, out var s) && s == id; }
                // Кожну наступну точку приєднуємо до найближчої вже підключеної.
                double Tree(List<Dot> rest, bool loop, bool slim)
                {
                    double all = 0; var ids = new HashSet<int>(rest.Select(d => d.M.Id).Concat(nodes.Select(n => n.id))); bool free = false;
                    while (rest.Count > 0)
                    {
                        double best = 1e9; Dot pick = null; int from = 0; P2[] path = null;
                        foreach (var d in rest) for (int i = 0; i < nodes.Count; i++) { var hw = Hand(d); bool tied = !free && hw?.Via != null && ids.Contains(hw.From); if (tied ? hw.From != nodes[i].id : !Fits(d, i, loop)) continue; var s = tied ? Go(d, nodes[i].at) : Go(g.Key, nodes[i].at, d.At); if (s.d < best) { best = s.d; pick = d; from = i; path = s.path; } }
                        // Ручні траси замкнулися по колу: далі веде програма.
                        if (pick == null) { free = true; continue; }
                        rest.Remove(pick); var n = nodes[from]; l.Path.Add((g.Key, path, slim, pick, n.id));
                        // Шлейф піднімається від попередньої точки назад до траси; з коробки – ні.
                        bool up = loop || hub.Contains(n.id); double back = up ? n.down : 0, root = n.far - (up ? 0 : n.down), far = root + back + best + Down(pick), knot = slim && !(n.knot < 0) ? root : slim ? -n.knot : far;
                        all += back + best + Down(pick); l.Far = Math.Max(l.Far, far); nodes.Add((pick.At, far, Down(pick), slim ? -knot : far, pick.M.Id));
                        if (slim) l.DropThin = Math.Max(l.DropThin, 2 * Rho / U * 100 * (l.I * knot / 2.5 + light * (far - knot) / 1.5));
                    }
                    return all;
                }
                if (!l.Mix) { Hubs(g.ToList(), false); sum += Tree(g.ToList(), Chained(l), false); if (l.Topo == "box" && boxes.Count == 0) l.Boxes++; continue; }
                // Спільний автомат: спершу розетки, далі світло – з коробки або окремим кабелем від автомата.
                bool own = l.Join == "term"; if (!own) Hubs(g.ToList(), false); sum += Tree(g.Where(d => d.Socket).ToList(), Chained(l), false); var lamps = g.Where(d => !d.Socket).ToList(); if (lamps.Count == 0) continue;
                if (l.Join == "term") { nodes.Clear(); nodes.Add((o, start, 0, start, 0)); thin += start; hub.Clear(); seat.Clear(); Hubs(lamps, true); } if (boxes.Count == 0 && l.Topo != "deep") l.Boxes++; thin += Tree(lamps, false, true);
            }
            l.Length = (sum + thin) * Spare; l.LenThin = thin * Spare;
        }

        static double DropOf(Line l, double s) => 2 * Cords.Rho(l.Cord) * l.Far * l.I / s / U * 100;
        public static double MaxDrop(Line l) => l.Lit ? 3 : 5;

        void Size(Line l)
        {
            var Copper = Cords.Table(l.Cord); double hand = Pick0(l.Key)?.S ?? 0;
            int need = Array.FindIndex(Copper, c => c.b >= l.I - 0.01); if (need < 0) { need = Copper.Length - 1; l.Over = true; }
            int i = need; if (!l.Lit && !l.Cord.Al && i < 1) i = 1;                         // розетки – не тонше 2,5 мм²
            l.Breaker = Copper[i].b;
            if (l.Mix)
            {
                // Найтонший кабель має витримати автомат: або 10 А, або товстіший кабель до світла.
                bool small = l.I <= 10 && l.Def.Light < 2; l.Thin = l.Def.Light > 0 ? l.Def.Light : small && l.Def.Breaker != 16 ? 1.5 : 2.5;
                l.Breaker = l.Def.Breaker > 0 ? l.Def.Breaker : small ? 10 : l.Breaker;
            }
            // У щиті, зібраному вручну, номінал задає сам автомат.
            if (l.Feeder) { l.Breaker = Math.Max(l.Breaker, l.Feeds.Main); int k = Array.FindIndex(Copper, c => c.iz >= l.Breaker); i = Math.Max(i, k < 0 ? Copper.Length - 1 : k); l.Over = k < 0; }
            var own = l.Home.Source; var set = own.Manual ? own.Mods.FirstOrDefault(m => m.Line == l.Key && m.K.Breaks) : null; if (set != null) { l.Breaker = set.A; int k = Array.FindIndex(Copper, c => c.iz >= set.A); i = Math.Max(i, k < 0 ? Copper.Length - 1 : k); }
            while (i < Copper.Length - 1 && DropOf(l, Copper[i].s) > MaxDrop(l)) i++;
            l.Need = Copper[i].s; if (hand > 0) { int k = Array.FindIndex(Copper, c => Math.Abs(c.s - hand) < 0.01); if (k >= 0) { i = k; l.Fixed = true; } } l.Section = Copper[i].s; l.Drop = DropOf(l, l.Section); if (l.Mix) l.Thin = Math.Min(l.Thin, l.Section); else l.DropThin = 0;
        }

        // MARK: щит

        double Share(Line l) => l.Pc * (l.Lit || l.Feeder ? 1 : Set.Together / 100);

        void Balance(PanelNode n, bool spread)
        {
            var sum = new double[3];
            if (spread) foreach (var l in n.Lines.OrderByDescending(l => l.Pc)) { l.Phase = n.Phased == 3 ? Array.IndexOf(sum, sum.Min()) : 0; sum[l.Phase] += l.Pc; }
            // Струм фази не менший за найбільшу лінію на ній; увід старший за будь-який автомат нижче.
            for (int f = 0; f < 3; f++) { var q = n.Lines.Where(l => l.Phase == f).ToList(); n.Phases[f] = q.Count == 0 ? 0 : Math.Max(q.Max(l => l.Pc), q.Sum(Share)); }
            n.Phases[0] += n.Extra; n.Installed = n.Lines.Sum(l => l.P); n.Demand = n.Phased == 3 ? n.Lines.Sum(Share) : n.Phases[0]; n.Current = n.Phases.Max() / U;
            int top = n.Lines.Count == 0 ? 0 : n.Lines.Max(l => l.Breaker);
            n.Main = new[] { 16, 20, 25, 32, 40, 50, 63 }.FirstOrDefault(b => b >= n.Current && b > top); if (n.Main == 0) n.Main = 80; if (n.Low) n.Main = 10;
            if (n == Root) Backup = Dots.Where(d => d.M.Backup).Sum(d => d.W);
        }

        void Signals()
        {
            foreach (var d in Dots.Where(d => d.K.Low))
            {
                P2 o; double start;
                if (Rack != null && Rack.R == d.R) { o = Rack.At; start = Down(Rack); } else { o = d.R.Door(); start = d.R.Feed + Climb(d.R, Root) + 1.2; }
                var s = Go(d, o); Low.Add(new LowLine { D = d, Hand = Hand(d)?.Via != null, Path = s.path, Length = (start + s.d + Down(d)) * Spare, Cord = Cords.Of(Pick0("s:" + WayKey(d))?.Id is string cid && cid != "" ? cid : d.K.Cable == "RG-6" ? "rg6" : d.K.Cable == "Cat 6" ? d.R.Yard ? "catout" : "cat6u" : "sig4"), Lay = Pick0("s:" + WayKey(d))?.Lay ?? "" });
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
            foreach (var n in Nodes)
            {
                if (n.Parent != null && n.Dot == null) P($"{n.Name}: не поставлено на план. Довжину живлення взято {n.Def.Far:0.#} м.");
                foreach (var (t, what) in n.Board.Problems) P(Nodes.Count > 1 ? $"{n.Name}. {t}" : t, null, what != null && what.StartsWith("k:") ? Lines.FirstOrDefault(l => "k:" + l.Key == what) : null);
                // Під час аварії першим має вимкнутися ближчий автомат.
                if (n.Feeder != null) foreach (var l in n.Lines.Where(l => l.Breaker >= n.Feeder.Breaker)) P($"{l.Name}: автомат {l.Breaker} А не слабший за живлення щита «{n.Name}» {n.Feeder.Breaker} А. Під час аварії вимкнеться весь щит.", null, l);
                if (n.Feeder != null && n.Board.Spec.Mods.FirstOrDefault(m => m.Kind.StartsWith("main")) is Mod mm && mm.A > n.Feeder.Breaker) P($"{n.Name}: ввідний автомат {mm.A} А більший за автомат живлення {n.Feeder.Breaker} А.", null, n.Feeder);
            }
            CheckBoxes((t, d, l) => P(t, d, l)); CheckFaults((t, d, l) => P(t, d, l)); CheckLayers((t, d, l) => P(t, d, l));
            foreach (var l in Low) if (Cords.Fault(l.Cord, l.Lay, 1, true) is string wrong) P($"{l.D.M.Kind}, {l.D.R.Title}: {wrong}", l.D);
            foreach (var l in Lines)
            {
                if (Cords.Fault(l.Cord, l.Lay, l.Section, l.Feeder) is string bad) P($"{l.Name}: {bad}", l.Dots.FirstOrDefault(), l); if (l.Fixed && l.Section < l.Need - 0.01) P($"{l.Name}: вибрано {Mm(l.Section)}, а треба від {Mm(l.Need)}.", l.Dots.FirstOrDefault(), l);
                if (l.Mix && l.Thin < 2 && l.Breaker > 15) P($"{l.Name}: автомат {l.Breaker} А завеликий для 1,5 мм² до світла, за ПУЕ такий кабель тримає 15 А. Постав автомат 10 А або веди до світла 2,5 мм².", null, l);
                if (l.Mix && l.DropThin > 3) P($"{l.Name}: до світла втрачається {Ink.One(l.DropThin)}% напруги, лінія задовга.", null, l);
                if (l.Over && l.Feeder) P($"{l.Name}: живлення {l.Breaker} А понад межі розрахунку. Переріз має підібрати проєктувальник.", l.Dots.FirstOrDefault(), l); else if (l.Over) P($"{l.Name}: {Am(l.I)} забагато для однієї лінії. Розділи групу.", l.Dots[0], l);
                else if (l.Breaker > 16 && l.Dots.Any(d => d.Socket && d.W <= 3680 && !Mounts.Strong(d.M.Sort))) P($"{l.Name}: автомат {l.Breaker} А більший за звичайну розетку 16 А. Розділи групу.", l.Dots.First(d => d.Socket), l);
                if (l.Fall > MaxDrop(l)) P($"{l.Name}: втрата напруги {Ink.One(l.Fall)}%{(l.Home.Up > 0.05 ? $", з них {Ink.One(l.Home.Up)}% до щита" : "")}. Лінія задовга.", l.Dots.FirstOrDefault(), l);
            }
            foreach (var d in Dots)
            {
                if (d.Socket && d.W > 3680 && !Mounts.Strong(d.M.Sort)) P($"{d.Title}: {Kw(d.W)} забагато для розетки 16 А. Потрібна силова розетка або вивід.", d);
                if (d.R.Yard && d.M.Ip < 44 && (d.K.Power || d.M.Kind == "Вимикач")) P($"{d.Title}, {d.R.Title}: надворі потрібен захист щонайменше IP44.", d);
                if (d.M.Wall < 0) continue;
                var w = d.R.Walls[d.M.Wall]; double x = d.M.X, y = d.M.Y;
                if (w.Holes.Any(h => x > h.X - 0.05 && x < h.X + h.W + 0.05 && y > h.Bottom - 0.03 && y < h.Bottom + h.H) && (d.K.Power || d.K.Low || d.M.Kind == "Вимикач" || d.M.Kind == "Щит")) P($"{d.Title} потрапляє на двері чи вікно.", d);
                if (d.Stuck) P($"{d.Title}: кабель нікуди провести повз вікно чи двері. Пересунь точку.", d);
                if (d.Socket) foreach (var t in d.R.Things.Where(t => t.Name == "Ванна")) { double far = d.R.Placed(t).Near(d.R.Spot(d.M)); if (far < Norm.BathGap && d.H < 2.25) P($"{d.Title}: за {far * 100:0} см від ванни. До висоти 2,25 м потрібно щонайменше 60 см.", d); }
                string N(string p) => $" ({Norm.Dbn}, п. {p})"; double y1 = d.H;
                if (d.M.Kind == "Вимикач" && (y1 < Norm.SwitchLow - 0.005 || y1 > Norm.SwitchTop + 0.005)) P($"{d.Title} на висоті {Ink.M(y1)} м. Треба 0,8–1,7 м{N("7.72")}.", d);
                if (d.Socket && d.A.Id == "hob" && d.W > 3680 && d.M.Sort != "32" && d.M.Sort != "lead") P($"{d.Title}: для плити потрібна розетка 32 А або вивід{N("7.66")}.", d);
            }
            // Кількість розеток перевіряємо, лише коли їх уже почали ставити.
            foreach (var r in Rooms.Where(r => !r.IsWet && !r.Yard && r.Area > 1))
            {
                int have = Dots.Where(d => d.R == r && d.Socket).Sum(d => d.M.Places), need = Kitchen(r) ? (int)Norm.KitchenSockets : (int)Math.Ceiling(r.Area / (Hallway(r) ? Norm.PerHall : Norm.PerSocket));
                if (have > 0 && have < need) P($"{r.Title}: розеток {have}, а треба щонайменше {need} ({Norm.Dbn}, п. 7.66).");
            }
        }
        /// Розетки в приміщенні з ванною чи душем: там потрібен ще й захист від дугового пробою.
        public static bool Bath(Line l) => l.Dots.Any(d => d.Socket && Tub(d.R)); public static bool Tub(Room r) => new[] { "ванн", "душ", "санв" }.Any(w => (r.Name ?? "").ToLower().Contains(w)) || r.Things.Any(t => t.Name == "Ванна" || t.Name == "Душ");
        public static bool Hallway(Room r) => new[] { "корид", "хол", "перед", "прихож" }.Any(w => (r.Name ?? "").ToLower().Contains(w));
        public static bool Kitchen(Room r) => (r.Name ?? "").ToLower().Contains("кухн");

        // MARK: документи

        /// Специфікація: назва, кількість, одиниця.
        public List<(string name, string count, string unit)> Bill()
        {
            var o = new List<(string, string, string)>(); void N(string n, int c, string u = "шт.") { if (c > 0) o.Add((n, c.ToString(), u)); }
            foreach (var g in Lines.SelectMany(l => l.Mix ? new[] { (c: l.Cord, s: l.Section, m: l.Length - l.LenThin), (c: l.Cord, s: l.Thin, m: l.LenThin) } : new[] { (c: l.Cord, s: l.Section, m: l.Length) }).GroupBy(x => (x.c.Name, x.s)).OrderBy(g => g.Key.Name).ThenBy(g => g.Key.s)) N($"Кабель {(g.First().c.Id == "cu" ? "мідний" : g.Key.Name)} 3×" + Mm(g.Key.s), (int)Math.Ceiling(g.Sum(x => x.m)), "м");
            foreach (var g in Lines.Where(l => Cords.Lay(l.Lay).bill != null).Select(l => (n: Cords.Lay(l.Lay).bill + (l.Hose > 0 ? " " + l.Hose + " мм" : ""), m: l.Length)).Concat(Low.Where(l => Cords.Lay(l.Lay).bill != null).Select(l => (n: Cords.Lay(l.Lay).bill + (Cords.Lay(l.Lay).pipe ? " " + Cords.Pipe(l.Cord.Outer(0.5)) + " мм" : ""), m: l.Length))).GroupBy(x => x.n).OrderBy(g => g.Key)) N(g.Key, (int)Math.Ceiling(g.Sum(x => x.m)), "м");
            foreach (var g in Low.GroupBy(l => l.Cord.Name).OrderBy(g => g.Key)) N("Кабель " + g.Key, (int)Math.Ceiling(g.Sum(l => l.Length)), "м");
            string Ip(Dot d) => d.M.Ip > 20 ? ", IP" + d.M.Ip : "";
            foreach (var g in Dots.Where(d => d.Socket).GroupBy(d => $"{Mounts.Socket(d.M.Sort)} {(d.W > 3680 && !Mounts.Strong(d.M.Sort) ? "силова, " : "")}{Mounts.Of(d.M.Mount).ToLower()}{Ip(d)}")) N(g.Key, g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => d.M.Kind == "Вимикач").GroupBy(d => $"Вимикач {Mounts.Switch(d.M.Switch).ToLower()}, {Mounts.Of(d.M.Mount).ToLower().Replace("прихована", "прихований").Replace("накладна", "накладний")}{Ip(d)}")) N(g.Key, g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => (d.Socket || d.M.Kind == "Вимикач") && d.M.Places > 1).GroupBy(d => d.M.Places).OrderBy(g => g.Key)) N($"Рамка на {g.Key} місця".Replace("5 місця", "5 місць"), g.Count());
            foreach (var g in Dots.Where(d => (d.Socket || d.M.Kind == "Вимикач") && (d.M.Mount == "con" || d.M.Mount == "gyp")).GroupBy(d => d.M.Mount)) N("Підрозетник для " + (g.Key == "con" ? "бетону" : "гіпсокартону"), g.Sum(d => d.M.Places));
            foreach (var g in Dots.Where(d => d.Light).GroupBy(d => (d.Title, lng: Fixture.Of(d.M).Long, d.M.Temp, d.M.Ip))) N(g.Key.Title + (g.Key.Temp > 0 ? $", {g.Key.Temp} К" : "") + (g.Key.Ip > 20 ? ", IP" + g.Key.Ip : ""), (int)Math.Ceiling(g.Sum(d => d.M.Units)), g.Key.lng ? "м" : "шт.");
            double strip = Dots.Where(d => d.Light && Fixture.Of(d.M).Id == "strip").Sum(d => d.W); if (strip > 0) N($"Блок живлення 24 В, від {Math.Ceiling(strip * 1.25 / 10) * 10:0} Вт", 1);
            foreach (var k in Kind.All.Where(k => k.Low || k.Name == "Слабкострумова шафа")) N(k.Name, Dots.Count(d => d.K == k));
            int boxes = Lines.Sum(l => l.Boxes); foreach (var q in Boxes.Where(b => b.Cables.Count > 0).GroupBy(b => (b.Size, b.Dot.M.Ip)).OrderBy(q => q.Key.Size)) N($"Розподільча коробка {JointBox.NameOf(q.Key.Size)}, IP{q.Key.Ip}", q.Count()); N("Розподільча коробка", boxes); N("Підрозетник глибокий, 60 мм", Lines.Where(l => l.Topo == "deep").Sum(l => Math.Max(0, l.Dots.Count(d => d.M.Wall >= 0) - 1))); int clips = Boxes.Sum(b => b.Clips) + Lines.Where(l => l.Topo == "deep").Sum(l => 3 * Math.Max(0, l.Dots.Count - 1)); N(Catalog.Joints.Where(j => j.id == Set.Joint).Select(j => j.bill).FirstOrDefault() ?? Catalog.Joints[0].bill, boxes * 3 + clips); N("Модуль розумного дому", Dots.Count(d => d.M.Smart));
            var specs = Nodes.Select(n => n.Board.Spec).ToList(); foreach (var g in specs.SelectMany(b => b.Mods).GroupBy(m => m.K.Name + (m.K.Breaks && m.Kind != "fuse" ? $" {m.Curve ?? (Lines.FirstOrDefault(l => l.Key == m.Line)?.Lit == true ? "B" : "C")}{m.A}" : m.A > 0 && !m.K.Name.Contains(m.A + " " + m.K.Unit) ? $" {m.A} {m.K.Unit}" : "") + (m.K.Rcd && (m.Leak > 0 && m.Leak != 30 || m.Kind == "rcd4" || m.Kind == "rcbon" || m.Kind == "rcbo4") ? $", {(m.Leak > 0 ? m.Leak : 30)} мА" : "") + (m.K.Rcd && !string.IsNullOrEmpty(m.Type) ? ", тип " + m.Type : "") + (m.K.Psu ? $", {(m.Volt > 0 ? m.Volt : 12)} В" : ""))) N(g.Key, g.Count());
            foreach (var g in Nodes.Where(n => n.Shell > 0).GroupBy(n => { var b = n.Board.Spec; return $"Щит {(b.Mount == "in" ? "вбудований" : "накладний")}, {(b.Mat == "metal" ? "метал" : "пластик")}, {b.Rails} × {b.Per} модулів, глибина {b.Depth} мм"; })) N(g.Key, g.Count());
            if (Nodes.Any(n => n.Shell > 0))
            {
                var wires = specs.SelectMany(b => b.Wires).ToList(); var live = Nodes.Where(n => n.Shell > 0).ToList(); foreach (var q in live.SelectMany(n => Enumerable.Range(0, n.Board.Buses).Select(i => (z: "Шина нульова", h: n.Board.Spec.HolesOf("N" + i))).Concat(new[] { (z: "Шина заземлення", h: n.Board.Spec.HolesOf("PE")) })).GroupBy(q => q).OrderBy(q => q.Key.z == "Шина нульова" ? 0 : 1).ThenBy(q => q.Key.h)) N($"{q.Key.z}, {q.Key.h} отворів", q.Count());
                foreach (var c in specs.SelectMany(b => b.Combs()).Select(c => (two: c.Any(w => w.Pole == "N"), n: c.SelectMany(w => new[] { BoardNet.ModOf(w.A), BoardNet.ModOf(w.B) }).Distinct().Count())).GroupBy(c => c)) N(c.Key.two ? $"Гребінка 1P+N, 63 А, {c.Key.n * 2} модулів" : $"Гребінка 1P, 63 А, {c.Key.n} модулів", c.Count());
                foreach (var g in wires.Where(w => w.Flex && !w.Comb && (w.Pole == "L" || w.Pole == "N" || w.Pole == "PE" || w.Pole.StartsWith("V"))).GroupBy(w => w.S).OrderBy(g => g.Key)) N("Провід ПВ-3 " + Mm(g.Key) + " у щит", (int)Math.Ceiling(g.Count() * 0.35), "м");
                // Гнучкий провід – лише з наконечником; два проводи в одній клемі – зі спільним.
                var twin = new Dictionary<double, int>(); var single = new Dictionary<double, int>(); void Add(Dictionary<double, int> d, double v) { d.TryGetValue(v, out var q); d[v] = q + 1; }
                foreach (var b in specs)
                {
                    var ends = b.Wires.Where(w => !w.Comb).SelectMany(w => new[] { (n: w.A, w), (n: w.B, w) }).Where(x => x.n.StartsWith("m")).GroupBy(x => x.n).ToDictionary(g => g.Key, g => g.ToList());
                    foreach (var g in ends.Values.Where(g => g.Count > 1)) Add(twin, g.Max(x => x.w.S)); foreach (var w in b.Wires.Where(w => w.Flex && !w.Comb)) foreach (var n in new[] { w.A, w.B }) if (!n.StartsWith("m") || ends[n].Count == 1) Add(single, w.S);
                }
                foreach (var q in twin.OrderBy(q => q.Key)) N("Наконечник НШВІ подвійний " + Mm(q.Key), q.Value); foreach (var q in single.OrderBy(q => q.Key)) N("Наконечник НШВІ " + Mm(q.Key), q.Value);
            }
            if (Backed != null)
            {
                var r = Backed; if (r.Inv) { N($"Інвертор {Kw(r.InvW)}, {r.V:0} В, із зарядним від {r.ChargeA:0} А", 1); N($"Акумулятор {r.Chem}, {r.V:0} В, {Ink.One(r.Kwh)} кВт·год", 1); N($"Запобіжник постійного струму {r.Fuse} А з тримачем", 1); N($"Кабель гнучкий мідний {Mm(r.Section)} до батареї", (int)Math.Ceiling(2 * r.Len), "м"); N($"Наконечник мідний {Mm(r.Section)} під болт", 8); }
                if (r.Gen) { N(r.Station ? $"Зарядна станція від {Kw(r.GenW)}, {Ink.One(r.Kwh)} кВт·год" : $"Генератор від {Kw(r.GenW)}{(r.Auto ? ", з автозапуском" : "")}", 1); N("Вилка й розетка для генератора, IP44", 1); }
            }
            else if (Backup > 0) { N($"Інвертор від {Math.Ceiling(Backup * 1.3 / 100) * 100:0} Вт", 1); N($"Акумулятор від {Ink.One(Battery)} кВт·год", 1); }
            return o;
        }
        /// Середнє навантаження 40%, втрати інвертора 15%.
        public double Battery => Math.Ceiling(Backup * 0.4 * Set.Hours / 0.85 / 100) / 10;

        public string Csv()
        {
            var o = new StringBuilder(); string Q(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
            o.AppendLine("Специфікація;Кількість;Одиниця"); foreach (var b in Bill()) o.AppendLine($"{Q(b.name)};{b.count};{b.unit}");
            o.AppendLine().AppendLine("№;Щит;Група;Вт;А;Автомат;Кабель;Довжина, м;Втрата, %;З'єднання;Фаза");
            foreach (var l in Lines) o.AppendLine($"{l.No};{Q(l.Home.Name)};{Q(l.Name)};{l.P:0};{Ink.One(l.I)};{l.Curve};{Q(l.Full)};{Ink.One(l.Length)};{Ink.One(l.Fall)};{Topos[l.Topo]};L{l.Ph + 1}");
            return o.ToString();
        }

        // MARK: умови на диску

        public static string FileOf(string root, Room r) => string.IsNullOrEmpty(r.Object) ? Path.Combine(r.Folder, "elektryka.json") : FileOf(root, r.Object);
        public static string FileOf(string root, string project) => Path.Combine(root, "elektryka " + Client.Safe(project) + ".json");
        public static string Text(NetSettings s) => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(s);
        public static NetSettings Parse(string t) { var s = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<NetSettings>(t) ?? new NetSettings(); s.Groups = s.Groups ?? new List<GroupDef>(); s.Names = s.Names ?? new Dictionary<string, string>(); s.Board = s.Board ?? new BoardSpec(); s.Panels = s.Panels ?? new List<PanelDef>(); s.Where = s.Where ?? new Dictionary<string, int>(); s.Ways = s.Ways ?? new Dictionary<string, Way>(); s.Heights = s.Heights ?? new Dictionary<string, double>(); foreach (var p in s.Panels) p.Board = p.Board ?? new BoardSpec(); return s; }
        public static NetSettings Load(string root, Room r)
        {
            return Read(FileOf(root, r)) ?? new NetSettings();
        }
        public static NetSettings Read(string f)
        {
            try { if (File.Exists(f)) return Parse(File.ReadAllText(f, Encoding.UTF8)); }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException) { }
            return null;
        }
        public static void Save(string root, Room r, NetSettings s) => File.WriteAllText(FileOf(root, r), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(s), Encoding.UTF8);
    }
}
