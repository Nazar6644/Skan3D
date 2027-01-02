using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Skan3D
{
    /// План і стіни кімнати: головна частина програми.
    partial class RoomPage : UserControl
    {
        static readonly string[] Kinds = Kind.All.Select(k => k.Name).Where(n => n != "Світильник").ToArray();
        public readonly PlanView Plan = new PlanView { Dock = DockStyle.Fill };
        public readonly WallView Wall = new WallView { Dock = DockStyle.Fill, Visible = false };
        public readonly NetView Chart = new NetView { Dock = DockStyle.Fill, Visible = false };
        public readonly BoardView Board = new BoardView { Dock = DockStyle.Fill, Visible = false };
        public readonly DraftView Draw = new DraftView { Dock = DockStyle.Fill, Visible = false }; HashSet<string> synced = new HashSet<string>();
        readonly Gallery home = new Gallery { Dock = DockStyle.Fill, Visible = false };
        readonly ComboBox rooms = new Pick { Width = 240 };
        readonly FlowLayoutPanel top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10, 8, 6, 2), BackColor = Ink.Paper }, tools = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        readonly TableLayoutPanel side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 8), AutoScroll = true };
        readonly Dictionary<string, WallPhoto> photos = new Dictionary<string, WallPhoto>(); readonly HashSet<string> busy = new HashSet<string>();
        readonly List<(string folder, string title, string obj, Room r)> known = new List<(string, string, string, Room)>();
        readonly FlowLayoutPanel heads = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 0) }; readonly Panel panel = new CardPanel { Dock = DockStyle.Right, Width = 356, Padding = new Padding(8, 8, 9, 12) }; readonly Grip grip = new Grip { Dock = DockStyle.Right };
        /// Ширина правої панелі без урахування масштабу екрана; SideShut – згорнута.
        public static int SideW = 330; public static bool SideShut; public event Action Sized; int Wide0 => (int)(LogicalToDeviceUnits(SideW - 28) * Ink.Scale);
        readonly List<Room> mates = new List<Room>(); NetSettings set = new NetSettings(); Net net; int panelId;
        /// Проєкти теки; shown – відкритий на сторінці проєктів, null – видно всі. empty – відкритий проєкт без кімнат.
        List<Project> projects = new List<Project>(); string shown, find = "", sort = "new"; bool stay; Project empty; readonly List<(string folder, string title)> listed = new List<(string, string)>();
        readonly FlowLayoutPanel shelf = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(18, 12, 18, 2), Visible = false, BackColor = Ink.Paper }; readonly Button back;
        Room room; bool filling, checks; string tab = "plan"; bool walls => tab == "wall"; bool plan => tab == "plan"; bool draw => tab == "draw"; bool board => tab == "board"; public string Folder; public event Action<string> Say;

        public Room Room => room;

        public RoomPage()
        {
            BackColor = Ink.Paper;
            back = Btn("‹ Проєкт", () => GoProject(room == null ? null : Project.KeyOf(room))); Ink.Tip(back, "До кімнат цього проєкту"); top.Controls.Add(back);
            rooms.Margin = new Padding(3, 2, 4, 2); Ink.Tip(rooms, "Яку кімнату проєкту показати");
            top.Controls.Add(rooms);
            top.Controls.Add(Menu("Кімната ▾", m =>
            {
                Item(m, "Назвати…", room != null, Rename);
                Item(m, "Відкрити теку", room != null, () => System.Diagnostics.Process.Start("explorer.exe", "\"" + room.Folder + "\""));
                Item(m, "Забрати меблі й плитку з Blender…", set.Plan != null && set.Plan.Rooms.Count > 0, GearFromBlender); Item(m, "Показати приклад", Folder != null, Example);
            }));
            top.Controls.Add(Menu("Зберегти ▾", m =>
            {
                bool on = room != null && room.Walls.Count > 0;
                Item(m, "Увесь проєкт у PDF", on, () => Behind("Проєкт.pdf", "PDF|*.pdf", q => q.ProjectPdf()));
                Item(m, "Таблиці для Excel", on && net?.Lines.Count > 0, () => Behind("Електрика.xlsx", "Excel|*.xlsx", q => q.ExcelAll()));
                m.Items.Add(new ToolStripSeparator());
                Item(m, "Відкрити у Blender", on, () => ToBlend(true)); Item(m, "Сцена для Blender, .blend", on, () => ToBlend(false)); Item(m, "Сцена .glb для Blender та інших програм", on, ToGlb); m.Items.Add(new ToolStripSeparator());
                Item(m, "План у PDF", on, () => Export("План.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, Pdf(PlanImage(false)))));
                Item(m, "План у DXF для FreeCAD і AutoCAD", on, () => Export("План.dxf", "DXF|*.dxf", f => File.WriteAllText(f, room.Dxf(), Encoding.ASCII)));
                Item(m, "План картинкою", on, () => Export("План.png", "PNG|*.png", f => { using (var b = PlanImage(false)) b.Save(f, ImageFormat.Png); }));
                Item(m, "Фото цієї стіни", on && walls && Wall.Photo != null, () => Export($"Стіна {room.No(Wall.Wall)}.jpg", "JPEG|*.jpg", f => { using (var b = new Bitmap(Wall.Photo.Image)) b.Save(f, ImageFormat.Jpeg); }));
                Item(m, "Розміри текстом", on, () => Export("Розміри.txt", "Текст|*.txt", f => File.WriteAllText(f, Report(), Encoding.UTF8)));
            }));
            top.Controls.Add(tools); panel.Controls.Add(side); panel.Controls.Add(heads);
            var mid = new Panel { Dock = DockStyle.Fill }; mid.Controls.Add(Plan); mid.Controls.Add(Space); Space.Picked += FindSolid; mid.Controls.Add(Wall); mid.Controls.Add(Chart); mid.Controls.Add(Board); mid.Controls.Add(Draw); mid.Controls.Add(Docs); mid.Controls.Add(WorkView); WorkInit(); mid.Controls.Add(home); mid.Controls.Add(shelf); mid.Controls.Add(top);
            Controls.Add(mid); Controls.Add(grip); Controls.Add(panel); int w0 = 0; grip.Start = () => w0 = SideShut ? 0 : SideW; grip.Pull = d => { int w = (int)(w0 + d / Math.Max(0.1f, LogicalToDeviceUnits(100) / 100f * Ink.Scale)); SideShut = w < 170; if (!SideShut) SideW = Math.Max(250, Math.Min(620, w)); Fold(); }; grip.Done = moved => { if (!moved) { SideShut = !SideShut; Fold(); } Side(); Sized?.Invoke(); };
            Board.Sized += () => Sized?.Invoke();
            home.Open += OpenTile; home.Menu += TileMenu; home.Dropped += DropTile; home.Remove += k => { if (k.StartsWith("x:")) return; if (shown == null) DropProject(k); else DropRoom(k); }; Plan.Kit = () => Instruments(Plan, Plan.Tool, k => Plan.Tool = k); Wall.Kit = () => Instruments(Wall, Wall.Tool, k => { Wall.Tool = k; Wall.From = Wall.To = null; }); Plan.Near1 = Wall.Near1 = Actions;
            Plan.FitHint = "Показати весь план"; Wall.FitHint = "Показати всю стіну"; Board.FitHint = "Показати весь щит"; Wall.OpenPanel += () => WantBoard?.Invoke();
            Docs.Make = d => { Papers.Live = true; try { return Render(d); } finally { Papers.Live = false; } }; Docs.Later = LaterDoc; Docs.Changed += Side; Docs.Tick += TickDoc; Docs.Packed += p => { Pack = p; FillDocs(); Side(); }; Docs.Edit += EditSlot; Docs.Press += id => { if (id == "firm") AskFirm(); };
            Draw.Kit = DrawKit; Draw.Near1 = DrawNear; Draw.Say += t => Say?.Invoke(t); Draw.Changed += () => { if (draw) Side(); }; Draw.Commit = d => Settings(() => set.Plan = d); Draw.Under = () => { try { using (var b = new Bitmap(Path.Combine(Folder, set.Plan.Back))) return new Bitmap(b); } catch (ArgumentException) { return null; } };
            Board.Kit = BoardKit; Board.Near1 = BoardActions; Board.Say += t => Say?.Invoke(t); Board.OpenPanel += ShowPanel; Board.Find += FindDot; Board.Rewire = Rewire; Plan.Lay = LayCable;
            Wall.Jogged = (m, d) => { var k = Net.DirOf(room) + "|" + m.Id; Settings(() => { if (!set.Ways.TryGetValue(k, out var w)) set.Ways[k] = w = new Way(); w.Jog = Math.Abs(d) < 0.02 ? 0 : d; }); Say?.Invoke("Спуск кабелю пересунуто"); };
            Wall.Lifted = h => { Settings(() => set.Heights[Net.DirOf(room) + "|" + Wall.Wall.Id] = h); Say?.Invoke("Висота траси на цій стіні: " + Ink.M(h) + " м"); }; Board.Move = PutCables; Board.Slide = (q, at, first) => Settings(() => Spec0.PutBus(q, at, first)); Ask = t => MessageBox.Show(FindForm(), t, "Щит", MessageBoxButtons.OKCancel) == DialogResult.OK; Room.Edited += OnRoom; Disposed += (s, e) => { Room.Edited -= OnRoom; Flush(); }; Board.Changed += Later; Board.Edit = EditBoard;
            rooms.SelectedIndexChanged += (s, e) => { if (!filling && rooms.SelectedIndex >= 0) Open(listed[rooms.SelectedIndex].folder); };
            Chart.Changed += () => { Plan.SelLine = Chart.Sel; Later(); }; Plan.WantMenu += (m, at) => MarkMenu(Plan, m, at); Wall.Many = Plan.Many; Wall.WantMenu += (m, at) => MarkMenu(Wall, m, at); Board.WantMenu += BoardMenu;
            Plan.Changed += () => { Recalc(); Tools(); Later(); }; Wall.Changed += () => { Recalc(); if (Wall.Tool != null && Wall.Tool != "measure") { Wall.Tool = null; Tools(); } Later(); };
            Plan.OpenWall += () => ShowWall(Plan.Sel); Plan.Enter = Swap;
            Tools(); Side();
        }

        /// Кімнати одного об'єкта рахуються разом: щит у них спільний.
        void Recalc()
        {
            net = room == null ? null : new Net(new[] { room }.Concat(mates).ToList(), set); if (net != null) { net.Cur = net.Nodes.FirstOrDefault(n => n.Id == panelId) ?? net.Root; try { foreach (var r in net.Touched) r.Save(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Правку не збережено: " + e.Message); } if (net.Renewed) Keep(); } Plan.Net = Wall.Net = Chart.Net = Board.Net = net; Around0(); Work1(); Moved(); if (net == null) Board.GoLive(false); else Board.Live?.Attach(net); Board.Room = room; if (Board.SelMod != null) Board.SelMod = net?.Board.Spec.Mods.FirstOrDefault(m => m.Id == Board.SelMod.Id); if (Board.SelWire != null) Board.SelWire = net?.Board.Spec.Wires.FirstOrDefault(w => w.Id == Board.SelWire.Id); Board.Stale();
            if (Chart.Sel != null) Chart.Sel = net?.Lines.FirstOrDefault(l => l.Key == Chart.Sel.Key); Plan.SelLine = Plan.SelLine == null ? null : net?.Lines.FirstOrDefault(l => l.Key == Plan.SelLine.Key); Chart.Invalidate(); Plan.Invalidate();
        }
        void Mates()
        {
            mates.Clear(); if (room == null || string.IsNullOrEmpty(room.Object)) return;
            var key = Project.KeyOf(room); foreach (var k in known.Where(k => k.folder != room.Folder && k.r != null && Project.KeyOf(k.r) == key)) try { mates.Add(Room.Load(k.folder)); } catch (Exception e) when (!(e is OutOfMemoryException)) { }
        }
        // MARK: історія

        /// Тека для історій; null – не зберігати.
        public string Past; History hist = new History(null); string histKey; bool open, quiet; string glue; System.Windows.Forms.Timer later;
        Room Of(string dir) => new[] { room }.Concat(mates).FirstOrDefault(q => q != null && Path.GetFileName(q.Folder) == dir);
        int? No(string key) => net?.Lines.FirstOrDefault(l => l.Key == key)?.No;
        Dictionary<string, string> Live() { var o = new Dictionary<string, string> { ["set"] = Net.Text(set) }; foreach (var q in new[] { room }.Concat(mates)) if (q != null) o[Path.GetFileName(q.Folder)] = q.State(); return o; }
        void Push(string key, string was, string now, Func<string> what)
        {
            if (was == now) return; string t; try { t = what(); } catch (Exception e) when (!(e is OutOfMemoryException)) { t = "Зміна"; } hist.Push(key, was, now, t, open, glue);
            // Усе, що сталося за одне клацання, – один крок.
            if (!open && IsHandleCreated) { open = true; BeginInvoke(new Action(() => open = false)); }
        }
        void OnRoom(Room q, string was, string now) { if (!quiet && (q == room || mates.Contains(q))) Push(Path.GetFileName(q.Folder), was, now, () => History.RoomDiff(was, now, mates.Count > 0 ? q.Title : "")); }
        void Remember() { hist.Marks = Live().ToDictionary(x => x.Key, x => History.Hash(x.Value)); if (later == null) { later = new System.Windows.Forms.Timer { Interval = 1500 }; later.Tick += (s, e) => { later.Stop(); hist.Save(); }; } later.Stop(); later.Start(); }
        public void Flush() { if (later?.Enabled == true) { later.Stop(); hist.Save(true); } }
        bool hold; void Recall() { if (hold) return; var key = Cur?.Key ?? ""; if (key == histKey) return; Flush(); histKey = key; hist = key == "" ? new History(null) : History.Load(PastFile(key), Live()); }
        string PastFile(string key) => Past == null ? null : Path.Combine(Past, History.Hash((Folder + "|" + key).ToLowerInvariant()).Replace('/', '_').Replace('+', '-').TrimEnd('=') + ".gz");
        void Forget0(params string[] keys) { Flush(); foreach (var k in keys.Where(k => k != null)) Try(() => { var f = PastFile(k); if (f != null && File.Exists(f)) File.Delete(f); }); histKey = null; hist = new History(null); }
        void Apply(Dictionary<string, string> state)
        {
            quiet = true; try { foreach (var x in state) if (x.Key == "set") { set = Net.Parse(x.Value); Keep(); Draw.D = set.Plan ?? new Draft(); Draw.Invalidate(); } else Of(x.Key)?.Reset(x.Value); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Правку не збережено: " + e.Message); } finally { quiet = false; }
        }
        /// Повертає проєкт на мить після n-го кроку.
        public void GoTo(int n)
        {
            n = Math.Max(0, Math.Min(hist.Steps.Count, n)); if (n == hist.Pos) return; bool back = n < hist.Pos; var s = back ? hist.Steps[n] : hist.Steps[n - 1]; int many = Math.Abs(n - hist.Pos); var state = new Dictionary<string, string>();
            if (back) for (int i = hist.Pos - 1; i >= n; i--) foreach (var x in hist.Steps[i].Was) state[x.Key] = x.Value; else for (int i = hist.Pos; i < n; i++) foreach (var x in hist.Steps[i].Now) state[x.Key] = x.Value;
            hist.Pos = n; Board.Cancel(); Apply(state); if (!draw) SyncDraft(); Fresh(); List(); if (home.Visible) Cards(); Say?.Invoke((back ? "Скасовано: " : "Повернуто: ") + (many == 1 ? s.What : $"кроків – {many}"));
        }
        public bool CanUndo => hist.CanUndo; public bool CanRedo => hist.CanRedo; public void Undo() { if (Board.Visible && Board.StepBack() || Plan.Visible && Plan.StepBack()) return; if (CanUndo) GoTo(hist.Pos - 1); } public void Redo() { if (CanRedo) GoTo(hist.Pos + 1); }
        public string UndoName => CanUndo ? "Скасувати: " + hist.Steps[hist.Pos - 1].What : "Скасувати"; public string RedoName => CanRedo ? "Повернути: " + hist.Steps[hist.Pos].What : "Повернути";
        public ContextMenuStrip HistoryMenu()
        {
            var m = MenuColors.Make(Font); m.MaximumSize = new Size(LogicalToDeviceUnits(560), LogicalToDeviceUnits(520)); string When(DateTime d) => d.Date == DateTime.Today ? d.ToString("HH:mm") : d.ToString("dd.MM HH:mm");
            for (int i = hist.Steps.Count; i >= 1; i--) { int n = i; var s = hist.Steps[i - 1]; var t = MenuColors.Item(m, s.What.Replace("&", "&&"), () => GoTo(n), true, i == hist.Pos); t.ShortcutKeyDisplayString = When(s.At); if (i > hist.Pos) t.ForeColor = Ink.Soft; }
            MenuColors.Item(m, "Початок", () => GoTo(0), true, hist.Pos == 0); return m;
        }
        void Settings(Action a) => Settings(a, null);
        /// early – стан щита до правки, коли його ще збирала програма: лише для назви кроку.
        void Settings(Action a, NetSettings early) { var was = Net.Text(set); a(); Draw.D = set.Plan ?? new Draft(); var now = Net.Text(set); Push("set", was, now, () => History.Settings(early ?? Net.Parse(was), Net.Parse(now), No)); Keep(); Fresh(); }
        void Keep() { Moved(); try { if (room != null) Net.Save(Folder ?? "", room, set); else if (empty != null) { empty.Set = set; empty.Save(Folder); } var p = Cur; if (p != null) p.Set = set; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Умови мережі не збережено: " + e.Message); } }

        // MARK: щит

        /// Перша ж правка робить щит ручним: далі програма його сама не перебудовує.
void EditBoard(Action<BoardSpec> a)
        {
            NetSettings early = null; if (!net.Cur.Source.Manual) { early = Net.Parse(Net.Text(set)); var auto = Net.Parse(Net.Text(new NetSettings { Board = net.Board.Spec })).Board; auto.Manual = true; if (net.Cur.Def == null) early.Board = auto; else early.Panels.First(p => p.Id == net.Cur.Id).Board = auto; }
            Settings(() => { if (!net.Cur.Source.Manual) { var b = net.Board.Spec; b.Manual = true; if (net.Cur.Def == null) set.Board = b; else set.Panels.First(p => p.Id == net.Cur.Id).Board = b; } Spec0.Freeze(net.Board.Buses); a(Spec0); Spec0.Mend(); }, early);
        }
        /// Кінець проводу на іншу клему; зайняту – з дозволу міняє місцями.
        void Rewire(int id, bool a, string to)
        {
            BoardSpec Copy() => Net.Parse(Net.Text(new NetSettings { Board = net.Board.Spec })).Board; var why = Copy().Rewire(id, a, to, false); bool swap = false;
            if (why == "Клема зайнята") { why = Copy().Rewire(id, a, to, true); swap = true; if (why == null) { var w = net.Board.Spec.Wires.First(x => x.Id != id && !x.Comb && x.Has(to)); if (!Ask($"Клема {net.Board.Code(to)} зайнята: звідти йде провід до {net.Board.Code(w.Other(to))}. Поміняти ці два проводи місцями?")) { Side(); return; } } }
            if (why != null) { Say?.Invoke(why); Side(); return; } EditBoard(b => b.Rewire(id, a, to, swap)); Board.SelMod = null; Board.SelWire = net.Board.Spec.Wires.FirstOrDefault(w => w.Id == id); Board.Invalidate(); Say?.Invoke("Провід перепідключено: " + net.Board.Code(to));
        }
        /// Нові місця кабелів, зліва направо. Ручні шляхи переставлених кабелів скидаються: вони вели до старого місця.
        void PutCables(List<(string key, bool top)> all)
        {
            Settings(() => { var s = Spec0; var was = s.Exits ?? new Dictionary<string, Exit>(); var now = new Dictionary<string, Exit>(); foreach (bool top in new[] { true, false }) { var own = all.Where(q => q.top == top).ToList(); for (int i = 0; i < own.Count; i++) now[own[i].key] = new Exit { Top = top, X = (i + 0.5) / own.Count }; } foreach (var w in s.Wires) foreach (var n in new[] { w.A, w.B }) if (now.TryGetValue(BoardSpec.Site(n), out var e) && (!was.TryGetValue(BoardSpec.Site(n), out var q) || q.Top != e.Top)) { if (e.Top || q != null) w.Via = null; } s.Exits = now; });
        }
        void Side0(Func<string, bool> which, bool top) => PutCables(Board.Cables0().Select(q => (q.key, which(q.key) ? top : q.top)).ToList());
        void LayCable(Mark m, int from, List<P2> via) { var k = Net.DirOf(room) + "|" + m.Id; Settings(() => { if (!set.Ways.TryGetValue(k, out var w)) set.Ways[k] = w = new Way(); w.From = from; w.Via = via.SelectMany(q => new[] { Math.Round(q.X, 3), Math.Round(q.Y, 3) }).ToList(); }); Say?.Invoke("Трасу прокладено вручну"); }
        bool Handmade(Mark m) => set.Ways.ContainsKey(Net.DirOf(room) + "|" + m.Id);
        void AutoCable(IEnumerable<Mark> all) { var keys = all.Select(m => Net.DirOf(room) + "|" + m.Id).ToList(); Settings(() => { foreach (var k in keys) set.Ways.Remove(k); }); }
        /// Запитання «так чи ні»; у перевірках відповідає сама перевірка.
        public Func<string, bool> Ask = null;
        /// Корпус відкритого щита в налаштуваннях проєкту.
        BoardSpec Spec0 => set.Panels.FirstOrDefault(p => p.Id == net.Cur.Id)?.Board ?? set.Board;
        public void ShowPanel(int id) { panelId = id; Board.SelMod = null; Board.SelWire = null; Board.SelLine = null; Board.Whole = false; Board.Cancel(); Recalc(); Board.Fit(); Tools(); Side(); }
        /// Порядок дерева: щит, одразу за ним ті, що живляться від нього.
        string Order(PanelNode n) => (n.Parent == null ? "" : Order(n.Parent)) + n.Id.ToString("000") + "/";
        List<Tip> BoardKit()
        {
            Tip T(string icon, string text, string hint, bool on, Action a, bool gap = false) => new Tip { Icon = icon, Text = text, Hint = hint, On = on, Do = () => { a(); Board.Stale(); }, Gap = gap };
            var o = new List<Tip> { T("board", "Спереду", "Модулі й проводи, як у справжньому щиті", !Board.Scheme, () => { Board.Scheme = false; Board.Fit(); }), T("docs", "Схема", "Однолінійна схема того самого щита", Board.Scheme, () => { Board.Scheme = true; Board.Fit(); }) };
            if (Board.Whole) return new List<Tip>(); var live = T("load", "Живий щит", "Клацай автомати й прилади: видно, що під напругою і що вимкнеться", Board.Live != null, () => Board.GoLive(Board.Live == null)); if (Board.Live != null) return new List<Tip> { new Tip { Icon = "arrow", Text = "Редагувати", Hint = "Повернутися до складання щита (Esc)", Do = () => Board.GoLive(false) }, live }; o.Add(live); if (Board.Scheme) return o; if (net.Cur.Lines.Count > 0) o.Add(T("look", "Прилади", "Картки груп під щитом: що на кожній лінії", BoardView.ShowLoads, () => { BoardView.ShowLoads = !BoardView.ShowLoads; Board.Fit(); })); o.Add(T("sock", "Фаза", "Показати чи сховати фазні проводи", Board.ShowL, () => Board.ShowL = !Board.ShowL, true)); o.Add(T("sock", "Нуль", "Показати чи сховати нульові проводи", Board.ShowN, () => Board.ShowN = !Board.ShowN)); o.Add(T("sock", "Земля", "Показати чи сховати провід заземлення", Board.ShowPe, () => Board.ShowPe = !Board.ShowPe)); return o;
        }
        List<Tip> BoardActions()
        {
            var o = new List<Tip>(); if (Board.Live != null) return o; Tip T(string icon, string text, Action a) => new Tip { Icon = icon, Text = text, Do = a }; if (Board.Many.Count > 1) { o.Add(T("copy", "Ще такі", () => { CopyMods(); PasteMods(); })); o.Add(T("del", "Прибрати всі", DropBoard)); return o; } if (Board.SelWire?.Comb == true) { int id = Board.SelWire.Id; o.Add(T("misc", "На перемички", () => EditBoard(b => { foreach (var w in b.CombOf(b.Wires.First(w => w.Id == id))) { w.Comb = false; w.Bar = 0; } }))); o.Add(T("del", "Прибрати", DropBoard)); }
            else if (Board.SelWire != null) { if (Board.SelWire.Via != null) { int id = Board.SelWire.Id; o.Add(T("undo", "Авто", () => EditBoard(b => b.Wires.First(w => w.Id == id).Via = null))); } o.Add(T("del", "Від'єднати", DropBoard)); }
            else if (Board.SelMod != null) { int id = Board.SelMod.Id; var row = net.Board.Spec.Row(Board.SelMod); if (row.Count > 1 && Enumerable.Range(1, row.Count - 1).Any(i => !net.Board.Spec.Wires.Any(w => w.Comb && w.Has($"m{row[i].Id}:1") && w.Has($"m{row[i - 1].Id}:1")))) o.Add(T("board", "Гребінка", () => EditBoard(b => b.Comb(b.Mods.First(m => m.Id == id))))); if (net.Board.Spec.Wires.Any(w => BoardNet.ModOf(w.A) == id || BoardNet.ModOf(w.B) == id)) o.Add(T("misc", "Від'єднати все", () => EditBoard(b => b.Wires.RemoveAll(w => BoardNet.ModOf(w.A) == id || BoardNet.ModOf(w.B) == id)))); o.Add(T("del", "Прибрати", DropBoard)); } return o;
        }
        void DropBoard()
        {
            if (Board.SelWire != null) { int id = Board.SelWire.Id; EditBoard(b => { var w = b.Wires.First(x => x.Id == id); if (w.Comb) { var all = b.CombOf(w); b.Wires.RemoveAll(all.Contains); } else b.Wires.Remove(w); }); }
            else if (Board.SelMod != null || Board.Many.Count > 1) { var ids = Board.Many.Count > 1 ? new HashSet<int>(Board.Many) : new HashSet<int> { Board.SelMod.Id }; EditBoard(b => { b.Mods.RemoveAll(m => ids.Contains(m.Id)); b.Wires.RemoveAll(w => ids.Contains(BoardNet.ModOf(w.A)) || ids.Contains(BoardNet.ModOf(w.B))); }); Board.Many.Clear(); }
        }
        public event Action WantBoard;
        /// Вибирає останню лінію (для знімків).
        public void ShowLast() { Chart.Sel = net.Lines.LastOrDefault(); Side(); Chart.Invalidate(); }

        // MARK: групи

        /// Вікно назви й кольору групи. Повертає false, якщо передумали.
        bool AskGroup(string title, ref string name, ref int color, bool colors)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, BackColor = Ink.Paper, ForeColor = Ink.Text, Padding = new Padding(14) })
            {
                Ink.Title(f); var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12) }; p.Controls.Add(new Label { Text = "Назва", AutoSize = true, ForeColor = Ink.Soft }); var n = new Entry(name, Font) { Width = LogicalToDeviceUnits(300) }; p.Controls.Add(n); int pick = color;
                if (colors)
                {
                    p.Controls.Add(new Label { Text = "Колір на плані й у щиті", AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 10, 3, 2) }); var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false }; var all = new List<Button>(); void Mark() { for (int i = 0; i < all.Count; i++) all[i].Text = (i == 0 ? "Авто" : "") + (pick == i - 1 ? i == 0 ? " ✓" : "✓" : ""); }
                    for (int i = -1; i < 6; i++) { int c = i; var b = Btn(" ", () => { pick = c; Mark(); }); if (c >= 0) { b.AutoSize = false; b.Size = new Size(Ink.Row(b), Ink.Row(b)); b.Padding = new Padding(0); b.BackColor = Ink.Groups[c]; b.ForeColor = Ink.Dark ? Ink.OnPetrol : Color.White; b.AccessibleName = "Колір " + (c + 1); } all.Add(b); row.Controls.Add(b); } Mark(); p.Controls.Add(row);
                }
                var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Готово", () => { if (n.Box.Text.Trim() == "") { n.Box.Focus(); return; } f.DialogResult = DialogResult.OK; }, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; f.Shown += (s, e) => { n.Box.Focus(); n.Box.SelectAll(); };
                if (f.ShowDialog(FindForm()) != DialogResult.OK) return false; name = n.Box.Text.Trim(); color = pick; return true;
            }
        }
        int NewGroup(string name) { string n = name; int c = -1; if (!AskGroup("Нова група", ref n, ref c, true)) return 0; int id = set.Groups.Select(g => g.Id).Concat(net.Rooms.SelectMany(r => r.Marks).Select(m => m.Group)).DefaultIfEmpty(0).Max() + 1; Settings(() => { set.Named = true; set.Groups.Add(new GroupDef { Id = id, Name = n, Color = c }); }); return id; }
        void RenameLine(Line l)
        {
            string n = l.Name; int c = l.Def?.Color ?? -1; if (!AskGroup("Назва групи", ref n, ref c, l.Def != null)) return;
            Settings(() => { if (l.Def != null) { var d = set.Groups.First(g => g.Id == l.Def.Id); d.Name = n; d.Color = c; } else if (n == l.Auto) set.Names.Remove(l.Key); else set.Names[l.Key] = n; });
        }
        void PutGroup(IEnumerable<Mark> marks, string v) { var list = marks.ToList(); int id = v == "new" ? NewGroup("") : int.Parse(v); if (v == "new" && id == 0) { Side(); return; } Change(() => { foreach (var m in list) m.Group = id; }); }
        /// Усі розетки, світло й вимикачі кімнати – в одну групу; потужні прилади лишаються на своїх лініях.
        public void OneLine()
        {
            var list = net.Dots.Where(d => d.R == room && (d.Light || d.M.Kind == "Вимикач" || d.Socket && !d.A.Own && d.W <= 3600)).Select(d => d.M).ToList(); if (list.Count == 0) { Say?.Invoke("Спершу постав розетки й світло"); return; } int id = NewGroup(room.Title + ": розетки й світло"); if (id != 0) Change(() => { foreach (var m in list) m.Group = id; });
        }

        // MARK: кімнати

        /// Оновлює перелік; нову кімнату відкриває, лише якщо нічого не відкрито.
        public void Reload()
        {
            if (Folder == null) return;
            var all = !Directory.Exists(Folder) ? new List<(string, string, DateTime, string, Room)>() : Directory.GetDirectories(Folder).Where(Library.IsRoom).Select(d =>
            {
                try { var r = Room.Load(d); return (d, (string.IsNullOrEmpty(r.Object) ? "" : r.Object + ": ") + r.Title, r.Created, r.Object, r); }
                catch (Exception e) when (!(e is OutOfMemoryException)) { return (d, Path.GetFileName(d) + " (не читається)", Directory.GetCreationTime(d), "", (Room)null); }
            }).OrderByDescending(x => x.Item3).ToList();
            works.Clear(); Moved(); known.Clear(); known.AddRange(all.Select(x => (x.Item1, x.Item2, x.Item4, x.Item5))); projects = Project.All(Folder, known.Where(k => k.r != null).Select(k => k.r)); home.Forget();
            if (empty != null) { empty = projects.FirstOrDefault(p => p.Key == empty.Key && p.Rooms.Count == 0); if (empty == null && room == null) { var p = projects.FirstOrDefault(x => x.Key == shown); if (p?.Rooms.Count > 0) { Open(p.Rooms[0].Folder); Cards(); return; } } }
            bool here = room != null && known.Any(k => k.folder == room.Folder); if (here) { List(); Mates(); Recalc(); }
            else if (empty == null) { var first = known.FirstOrDefault(k => k.r != null); if (first.folder != null) { room = null; Open(first.folder); } else { room = null; List(); Bind(); } }
            Cards();
        }
        Project Cur => room != null ? projects.FirstOrDefault(p => p.Key == Project.KeyOf(room)) : empty;
        /// Кімнати відкритого проєкту у верхньому списку.
        void List()
        {
            listed.Clear(); var p = Cur; if (p != null) listed.AddRange(p.Rooms.Select(r => (r.Folder, r.Title + (p.Rooms.Any(q => q.Floor != p.Rooms[0].Floor) ? ", " + Room.FloorName(r.Floor) : ""))));
            filling = true; rooms.Items.Clear(); rooms.Items.AddRange(listed.Select(k => (object)k.title).ToArray()); rooms.SelectedIndex = room == null ? -1 : listed.FindIndex(k => k.folder == room.Folder); filling = false; rooms.Visible = listed.Count > 1 || p?.Name == ""; back.Text = "‹ " + (p == null ? "Проєкти" : p.Name != "" ? p.Name : "Проєкти");
        }

        // MARK: проєкти

        void Cards()
        {
            string Ago(DateTime d) { int n = (DateTime.Today - d.Date).Days; return d == DateTime.MinValue ? "" : n <= 0 ? "змінено сьогодні, " + d.ToString("HH:mm") : n == 1 ? "змінено вчора" : "змінено " + d.ToString("dd.MM.yyyy"); } string J(params string[] a) => string.Join(", ", a.Where(x => !string.IsNullOrEmpty(x)));
            var one = shown == null ? null : projects.FirstOrDefault(p => p.Key == shown); if (one == null) shown = null; Room Live(Room r) => room != null && r.Folder == room.Folder ? room : r; home.Movable = one == null;
            if (one == null)
            {
                var q = projects.Where(p => find == "" || new[] { p.Title, p.Set.Client, p.Set.Address }.Concat(p.Rooms.Select(r => r.Title)).Any(t => (t ?? "").IndexOf(find, StringComparison.CurrentCultureIgnoreCase) >= 0)); q = sort == "name" ? q.OrderBy(p => p.Title, StringComparer.CurrentCulture) : sort == "area" ? q.OrderByDescending(p => p.Area) : q.OrderByDescending(p => p.Changed);
                home.Items = q.Select(p => new Tile { Key = p.Key, Title = p.Title, Rooms = p.Rooms.Select(Live).ToList(), Info = J(p.Name == "" ? "Одна кімната" : Project.TypeName(p.Set.Type), p.Rooms.Count > 1 ? "кімнат: " + p.Rooms.Count : "", p.Area > 0 ? Ink.One(p.Area) + " м²" : ""), Note = J(p.Set.Client, Ago(p.Changed)) }).ToList();
                if (find == "") home.Items.AddRange(known.Where(k => k.r == null).Select(k => new Tile { Key = "x:" + k.folder, Title = k.title })); home.Current = Cur?.Key; home.Empty = find != "" ? "Нічого не знайдено." : "Проєктів ще немає. Зіскануй кімнату телефоном: вона прийде сюди сама.\nАбо створи порожній проєкт і додай кімнати потім.";
            }
            else
            {
                bool floors = one.Set.Type == "house" || one.Rooms.Any(r => r.Floor != 1); home.Items = one.Rooms.Select(Live).OrderBy(r => r.Floor).ThenBy(r => r.Created).Select(r => new Tile { Key = r.Folder, Title = r.Title, Rooms = { r }, Section = floors ? Room.FloorName(r.Floor) : "", Info = J(r.Area > 0 ? Ink.One(r.Area) + " м²" : "", r.Photos.Count > 0 ? "фото: " + r.Photos.Count : "", r.Marks.Count > 0 ? "точок: " + r.Marks.Count : "") }).ToList();
                home.Current = room?.Folder; home.Empty = $"У цьому проєкті ще немає кімнат.\nСкан із телефона потрапить сюди сам, якщо в телефоні вказати об'єкт «{one.Title}».\nВже зіскановану кімнату додай кнопкою «+ Кімната»."; }
            Shelf(one); home.Invalidate();
        }
        void Shelf(Project one)
        {
            var box = shelf.Controls.OfType<Entry>().FirstOrDefault(); if (one == null && box != null && box.ContainsFocus) return; shelf.SuspendLayout(); Clear(shelf);
            shelf.Controls.Add(one == null ? (Control)new Label { Text = "Проєкти", AutoSize = true, ForeColor = Ink.Text, Font = new Font("Segoe UI Semibold", 17f * Ink.Scale), Margin = new Padding(0, 0, 18, 0) } : Btn("‹ Усі проєкти", () => GoProject(null)));
            if (one == null)
            {
                shelf.Controls.Add(Menu("+ Новий проєкт ▾", m => { Item(m, "Порожній…", Folder != null, () => NewProject(null)); Item(m, "Імпорт із Blender…", Folder != null, FromBlender); Item(m, "Накреслити з нуля…", Folder != null, () => { if (NewProject(null) != null) { WantDraw?.Invoke(); Draw.Tool = "room"; Side(); } }); Item(m, "Зі скану у файлі…", Folder != null, () => { var d = AskScan(); if (d != null) NewProject(d); }); Item(m, "Показати приклад кімнати", Folder != null, Example); }));
                shelf.Controls.Add(new Label { Text = "Пошук", AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(16, 9, 4, 0) }); var en = new Entry(find, Font) { Width = (int)(LogicalToDeviceUnits(190) * Ink.Scale), Margin = new Padding(0, 3, 10, 0) }; en.Box.AccessibleName = "Пошук проєкту"; en.Box.TextChanged += (s, e) => { find = en.Box.Text.Trim(); home.Top0(); Cards(); }; shelf.Controls.Add(en);
                var list = new[] { ("new", "Спершу нові"), ("name", "За назвою"), ("area", "За площею") }; var c = new Pick { Font = Font, Width = (int)(LogicalToDeviceUnits(135) * Ink.Scale), Margin = new Padding(3, 3, 3, 0) }; c.Items.AddRange(list.Select(x => (object)x.Item2).ToArray()); c.SelectedIndex = Array.FindIndex(list, x => x.Item1 == sort); c.SelectionChangeCommitted += (s, e) => { sort = list[c.SelectedIndex].Item1; Cards(); }; shelf.Controls.Add(c); int gone = Folder == null ? 0 : Trash.All(Folder).Count; if (gone > 0) shelf.Controls.Add(Menu($"Кошик: {gone} ▾", TrashMenu));
            }
            else
            {
                shelf.Controls.Add(new Label { Text = one.Title, AutoSize = true, ForeColor = Ink.Text, Font = new Font("Segoe UI Semibold", 15f * Ink.Scale), Margin = new Padding(8, 0, 14, 0) });
                shelf.Controls.Add(Menu("+ Кімната ▾", m =>
                {
                    if (one.Name != "") Item(m, "Накреслити за розмірами", true, () => { WantDraw?.Invoke(); Draw.Tool = "room"; Side(); }); Item(m, "Зі скану у файлі…", true, () => { var d = AskScan(); if (d != null) Carry(d, one.Key); }); Item(m, "Сканувати телефоном", true, () => MessageBox.Show(FindForm(), $"У телефоні на сторінці скану вкажи об'єкт «{one.Title}». Кімната прийде одразу в цей проєкт.", "Скан із телефона"));
                    var free = projects.Where(p => p.Name == "" && p.Key != one.Key).Take(14).ToList(); if (free.Count > 0 && one.Name != "") { m.Items.Add(new ToolStripSeparator()); foreach (var p in free) Item(m, "Додати: " + p.Title, true, () => Carry(p.Rooms[0].Folder, one.Key)); }
                }));
            }
            shelf.ResumeLayout();
        }
        public event Action WantHome;
        public void GoProject(string key)
        {
            shown = key; stay = true; var p = projects.FirstOrDefault(x => x.Key == key);
            if (p != null) { if (p.Rooms.Count == 0) { empty = p; room = null; List(); Bind(); } else { empty = null; if (room == null || Project.KeyOf(room) != p.Key) Open(p.Rooms[0].Folder); } } home.Top0(); WantHome?.Invoke(); stay = false;
        }
        void OpenTile(string key)
        {
            if (key.StartsWith("x:")) { Say?.Invoke("Цей скан не читається. Спробуй передати його ще раз"); return; }
            if (shown == null) { GoProject(key); return; } Choose(key); WantPlan?.Invoke();
        }
        void TileMenu(string key, Point at)
        {
            var m = MenuColors.Make(Font); if (key.StartsWith("x:")) { Item(m, "Відкрити теку", true, () => System.Diagnostics.Process.Start("explorer.exe", "\"" + key.Substring(2) + "\"")); m.Show(home, at); return; }
            void Into(string folder, string now) { foreach (var q in projects.Where(x => x.Name != "" && x.Key != now).OrderByDescending(x => x.Changed).Take(12)) Item(m, $"Перенести в «{q.Title}»", true, () => Carry(folder, q.Key)); }
            if (shown == null)
            {
                var p = projects.First(x => x.Key == key); Item(m, "Відкрити", true, () => OpenTile(key)); Item(m, p.Name == "" ? "Назвати проєкт…" : "Перейменувати…", true, () => AskRename(p)); if (p.Rooms.Count == 1) { m.Items.Add(new ToolStripSeparator()); Into(p.Rooms[0].Folder, p.Key); } m.Items.Add(new ToolStripSeparator()); Item(m, "Видалити проєкт…", true, () => DropProject(key));
            }
            else
            {
                var r = known.First(k => k.folder == key).r; Item(m, "Відкрити", true, () => OpenTile(key)); Item(m, "Відкрити теку", true, () => System.Diagnostics.Process.Start("explorer.exe", "\"" + key + "\"")); m.Items.Add(new ToolStripSeparator());
                if (set.Type == "house") foreach (int f in new[] { -1, 1, 2, 3, 4 }) { int z = f; Item(m, Room.FloorName(f), true, () => { Choose(key); Change(() => room.Floor = z); Reload(); }, r.Floor == f); } m.Items.Add(new ToolStripSeparator()); Into(key, shown); if (Cur?.Name != "") Item(m, "Зробити окремим проєктом", true, () => Carry(key, null)); m.Items.Add(new ToolStripSeparator()); Item(m, "Видалити кімнату…", true, () => DropRoom(key));
            }
            m.Show(home, at);
        }
        void DropTile(string a, string b)
        {
            if (shown != null || a.StartsWith("x:") || b.StartsWith("x:")) return; var p = projects.First(x => x.Key == a); var q = projects.First(x => x.Key == b); if (p.Rooms.Count != 1) { Say?.Invoke("Перетягнути можна проєкт з однією кімнатою. З більшого перенось кімнати по одній"); return; }
            if (q.Name != "") Carry(p.Rooms[0].Folder, q.Key); else { string other = q.Rooms[0].Folder; var n = NewProject(p.Rooms[0].Folder, false); if (n != null) Carry(other, n); }
        }
        /// Кімнати на диску свіжіші за ті, що в пам'яті, тому перед перенесенням перечитуємо їх.
        List<Project> Disk() => Project.All(Folder, known.Select(k => k.folder).Where(Directory.Exists).Select(d => { try { return Room.Load(d); } catch (Exception e) when (!(e is OutOfMemoryException)) { return null; } }).Where(r => r != null));
        bool Try(Action a) { try { a(); return true; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { MessageBox.Show(FindForm(), "Не вийшло зберегти: " + e.Message, "Проєкт"); return false; } }
        void Again(string key) { string f = room?.Folder; room = null; empty = null; Reload0(f); GoProject(key); }
        void Reload0(string folder) { Reload(); if (folder != null && known.Any(k => k.folder == folder)) { room = null; Open(folder); } }
        void Carry(string folder, string key) { var all = Disk(); var from = all.FirstOrDefault(p => p.Rooms.Any(r => r.Folder == folder)); if (from == null) { Reload(); all = Disk(); from = all.FirstOrDefault(p => p.Rooms.Any(r => r.Folder == folder)); } var to = key == null ? null : all.FirstOrDefault(p => p.Key == key); if (from == null || key != null && to == null) return; Forget0(from.Key, to?.Key, key ?? "r:" + folder); if (Try(() => Project.Move(Folder, from.Rooms.First(r => r.Folder == folder), from, to))) { Again(key ?? "r:" + folder); Say?.Invoke(key == null ? "Кімната тепер окремий проєкт" : $"Кімнату додано в «{to.Title}»"); } }
        string AskScan() { using (var d = new OpenFileDialog { Title = "Архів скану або файл кімнати", Filter = "Скани|*.zip;kimnata.json;plan.dxf|Усі файли|*.*" }) { if (d.ShowDialog(FindForm()) != DialogResult.OK) return null; string got = null; try { got = Library.Import(d.FileName, Folder); } catch (Exception e) when (!(e is OutOfMemoryException)) { MessageBox.Show(FindForm(), "Скан не додано: " + e.Message, "Скан"); return null; } if (!Library.IsRoom(got)) { MessageBox.Show(FindForm(), "У цьому файлі немає кімнати.", "Скан"); return null; } Reload(); return got; } }
        /// Створює проєкт і, якщо задано, одразу кладе в нього кімнату. Повертає його ключ.
        string NewProject(string folder, bool go = true, string start = "", string kind = "flat")
        {
            string name = start, type = kind, client = "", address = ""; Project p = null; while (p == null) { if (!AskProject("Новий проєкт", ref name, ref type, ref client, ref address, true)) return null; string a = name, b = type, c = client, d = address; if (!Try(() => p = Project.New(Folder, a, b, c, d))) return null; if (p == null) MessageBox.Show(FindForm(), "Проєкт із такою назвою вже є.", "Новий проєкт"); }
            if (folder != null) Carry(folder, p.Key); else { Reload(); if (go) GoProject(p.Key); } return p.Key;
        }
        void AskRename(Project p) { string n = p.Title, t = "", c = "", a = ""; if (AskProject("Назва проєкту", ref n, ref t, ref c, ref a, false)) SetName(p.Key, n); }
        bool SetName(string key, string name)
        {
            var p = Disk().FirstOrDefault(x => x.Key == key); if (p == null) return false; bool ok = false; if (!Try(() => ok = p.Rename(Folder, name))) return false; if (!ok) { MessageBox.Show(FindForm(), "Проєкт із такою назвою вже є.", "Назва проєкту"); return false; } bool inside = shown != null; Again(inside ? p.Key : null); return true;
        }
        bool AskProject(string title, ref string name, ref string type, ref string client, ref string address, bool all)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, BackColor = Ink.Paper, ForeColor = Ink.Text })
            {
                Ink.Title(f); var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) }; int w = LogicalToDeviceUnits(340); Entry E(string t, string v) { p.Controls.Add(new Label { Text = t, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 6, 3, 1) }); var e = new Entry(v, Font) { Width = w }; p.Controls.Add(e); return e; }
                var n = E("Назва або адреса", name); Pick k = null; Entry c = null, a = null; if (all) { p.Controls.Add(new Label { Text = "Що це", AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 6, 3, 1) }); k = new Pick { Font = Font, Width = w }; k.Items.AddRange(Project.Types.Select(x => (object)x.name).ToArray()); string now = type; k.SelectedIndex = Math.Max(0, Array.FindIndex(Project.Types, x => x.id == now)); p.Controls.Add(k); c = E("Клієнт, якщо є", client); a = E("Адреса, якщо відрізняється від назви", address); }
                var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn(all ? "Створити" : "Зберегти", () => { if (n.Box.Text.Trim() == "") { n.Box.Focus(); return; } f.DialogResult = DialogResult.OK; }, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; f.Shown += (s, e) => { n.Box.Focus(); n.Box.SelectAll(); };
                if (f.ShowDialog(FindForm()) != DialogResult.OK) return false; name = n.Box.Text.Trim(); if (all) { type = Project.Types[k.SelectedIndex].id; client = c.Box.Text.Trim(); address = a.Box.Text.Trim(); } return true;
            }
        }
        /// Усі групи й кімнати в іншому щиті: прапорці біля ліній.
        void AskLines()
        {
            using (var f = new Form { Text = "Лінії щита «" + net.Cur.Name + "»", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, BackColor = Ink.Paper, ForeColor = Ink.Text })
            {
                Ink.Title(f); var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) }; p.Controls.Add(new Label { Text = "Познач усе, що має живитися від цього щита.", AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 0, 3, 6) }); var lines = net.Lines.Where(l => !l.Feeder).ToList();
                var c = new CheckedListBox { CheckOnClick = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Ink.Field, ForeColor = Ink.Text, Font = Font, IntegralHeight = false, Size = new Size(LogicalToDeviceUnits(420), LogicalToDeviceUnits(Math.Min(420, 30 + 24 * lines.Count))) }; foreach (var l in lines) c.Items.Add($"{l.No}. {l.Name}" + (l.Home != net.Cur ? "   (" + l.Home.Name + ")" : ""), l.Home == net.Cur); p.Controls.Add(c);
                var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Готово", () => f.DialogResult = DialogResult.OK, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no;
                if (f.ShowDialog(FindForm()) != DialogResult.OK) return; int id = net.Cur.Id, home0 = net.Cur.Parent?.Id ?? net.Nodes.First(n => n != net.Cur).Id; Settings(() => { for (int i = 0; i < lines.Count; i++) { bool on = c.GetItemChecked(i); if (on == (lines[i].Home == net.Cur)) continue; set.Where[lines[i].Key] = on ? id : home0; } });
            }
        }
        void AddPanel()
        {
            string name = "Щит " + (net.Nodes.Count + 1); int c = -1; if (!AskGroup("Новий щит", ref name, ref c, false)) return; int id = set.Panels.Select(p => p.Id).DefaultIfEmpty(0).Max() + 1, up = net.Cur.Id; Settings(() => set.Panels.Add(new PanelDef { Id = id, Name = name, Parent = up })); ShowPanel(id); Say?.Invoke("Щит додано. Постав його на плані, щоб порахувати кабель живлення, і вибери його лінії");
        }
        void DropPanel()
        {
            var n = net.Cur; if (n.Def != null && n.Def.Kind != "") { if (MessageBox.Show(FindForm(), $"Прибрати «{n.Name}»?", "Щит", MessageBoxButtons.OKCancel) == DialogResult.OK) { bool low = n.Low; int up = n.Parent.Id; Settings(() => { if (low) set.LowBoard = "off"; else set.Reserve = "none"; foreach (var k in set.Where.Where(w => w.Value == n.Id).Select(w => w.Key).ToList()) set.Where.Remove(k); foreach (var p in set.Panels.Where(p => p.Parent == n.Id)) p.Parent = up; set.Panels.RemoveAll(p => p.Id == n.Id); }); ShowPanel(up); } return; }
            if (n.Def == null || MessageBox.Show(FindForm(), $"Прибрати «{n.Name}»? Його лінії повернуться в «{n.Parent.Name}».", "Щит", MessageBoxButtons.OKCancel) != DialogResult.OK) return; var d = n.Dot; if (d != null) Try(() => d.R.Edit(() => d.R.Marks.Remove(d.M)));
            Settings(() => { foreach (var p in set.Panels.Where(p => p.Parent == n.Id)) p.Parent = n.Def.Parent; foreach (var k in set.Where.Where(w => w.Value == n.Id).Select(w => w.Key).ToList()) set.Where[k] = n.Def.Parent; set.Panels.RemoveAll(p => p.Id == n.Id); }); ShowPanel(n.Def.Parent);
        }

        public void Choose(string folder) { if (room?.Folder != folder && known.Any(k => k.folder == folder)) Open(folder); }

        public void Open(string folder)
        {
            if (room != null && room.Folder == folder) return;
            foreach (var p in photos.Values) p.Image.Dispose(); photos.Clear();
            try { room = Room.Load(folder); if (room.Error != null) Say?.Invoke(room.Error); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { room = null; Say?.Invoke("Кімната не відкрилася: " + e.Message); }
            if (room != null) empty = null; List(); Bind();
        }

        void Bind()
        {
            set = room == null ? empty?.Set ?? new NetSettings() : Net.Load(Folder ?? "", room); panelId = 0; Board.SelMod = null; Board.SelWire = null; Board.SelLine = null; Board.Fit(); Mates(); Draw.D = set.Plan ?? new Draft(); Draw.SelRoom = Draw.SelEdge = Draw.SelHole = -1; Draw.Tool = null; Draw.Forget(); synced = new HashSet<string>(Draw.D.Rooms.Select(r => r.Dir)); Draw.Whole(); Plan.SelLine = null; Chart.Sel = null; Chart.Top0(); Recalc(); Recall();
            Plan.Room = Wall.Room = room; Real1(); Around0(); Plan.Sel = null; Plan.SelMark = null; Wall.Photo = null; Wall.Sel = null; Wall.Spot = Wall.From = Wall.To = null;
            Wall.Wall = room?.Walls.FirstOrDefault(w => w.Real); Plan.Fit(); Wall.Fit(); if (tab == "docs") { Docs.Visible = room != null; if (room != null) FillDocs(); } if (walls) LoadPhoto(); if (tab == "work") { WorkView.Visible = room != null; Work1(); } Tools(); Side();
        }

        void Example()
        {
            var d = Path.Combine(Folder, "Приклад кімнати");
            if (!File.Exists(Path.Combine(d, "kimnata.json"))) { Cursor = Cursors.WaitCursor; try { Demo.Make(d, 1200, 900, 32); } finally { Cursor = Cursors.Default; } }
            Reload(); Choose(d); WantPlan?.Invoke();
        }

        public void ShowTab(string name) { Ink.Hold(this, true); try { ShowTab0(name); } finally { Ink.Hold(this, false); } if (Swift) { Parent?.Update(); Seen0(); } }
        void ShowTab0(string name)
        {
            if (draw && name != "draw") SyncDraft(); if (draw && name != "draw" && Draw.R0 is DraftRoom dr && room != null && Path.GetFileName(room.Folder) != dr.Dir) Open(Path.Combine(Folder, dr.Dir)); bool into = name == "draw" && !draw; tab = name; if (into) PullDraft(); Draw.Visible = draw; bool first = tab == "home"; if (first && !stay) shown = null; checks = checks && (plan || walls); home.Visible = first; top.Visible = !first; shelf.Visible = first; Fold(); Space0(); Wall.Visible = walls; Chart.Visible = !plan && !walls && !first && !board && !draw && (tab != "docs" && tab != "work" || room == null); WorkView.Visible = tab == "work" && room != null; if (WorkView.Visible) Work1(); Docs.Visible = tab == "docs" && room != null; if (Docs.Visible) FillDocs(); else Docs.Stale(); Board.Visible = board; Chart.Page = name; Chart.Top0(); if (walls && Plan.Sel != null) Wall.Wall = Plan.Sel;
            if (first) { if (room != null) home.Forget(room.Folder); Cards(); }
            if (walls) LoadPhoto(); Plan.Tool = null; Tools(); if (Swift) Later(); else Side();
        }
        /// Сторінка спершу малює креслення, а панель збирає слідом. Перевірки це вимикають: їм потрібен готовий стан одразу.
        public static bool Swift;
        /// Нова тема або розмір тексту: рядки інструментів і панель будуються заново.
        void Fold() { bool seen = tab != "home" || shown != null; grip.Visible = seen; grip.Shut = SideShut; panel.Visible = seen && !SideShut; panel.Width = (int)(LogicalToDeviceUnits(SideW) * Ink.Scale) + LogicalToDeviceUnits(26); grip.Invalidate(); }
        public void Restyle() { Fold(); home.Forget(); Tools(); Side(); Plan.Invalidate(); Wall.Invalidate(); Chart.Invalidate(); }
        public event Action WantWall;

        // MARK: креслення з нуля

        public event Action WantDraw; bool CanDraw => Cur != null && Cur.Name != "";
        /// Перед кресленням забирає назви й розміри, змінені на інших сторінках.
        void PullDraft()
        {
            if (!CanDraw) { Draw.Whole(); return; } if (set.Plan != null) { var d = set.Plan.Copy(); d.Pull(new[] { room }.Concat(mates).Where(r => r != null)); var was = Net.Text(set); var old = set.Plan; set.Plan = d; if (Net.Text(set) != was) { Keep(); Remember(); } else set.Plan = old; }
            Draw.D = set.Plan ?? new Draft(); if (room != null && Draw.D.Rooms.Any()) Draw.Floor = room.Floor; Draw.Whole();
        }
        /// Робить із креслення кімнати проєкту: далі на них ставлять розетки так само, як на скани.
        public void SyncDraft()
        {
            var p = Cur; if (p == null || p.Name == "" || Folder == null) return; var now = (set.Plan ?? new Draft()).Rooms.Select(r => r.Dir).ToList(); bool any = false; if (!Try(() => any = Skan3D.Draft.Sync(Folder, p.Name, set.Plan, synced.Except(now).ToList()))) return; synced = new HashSet<string>(now); if (!any) return;
            string key = p.Key, keep = draw && Draw.R0 != null ? Path.Combine(Folder, Draw.R0.Dir) : room?.Folder; hold = true; int at = panelId; Room first = null; if (keep == null || !Directory.Exists(keep)) { first = Disk().FirstOrDefault(x => x.Key == key)?.Rooms.FirstOrDefault(); keep = first?.Folder; }
            try { if (keep != null) { room = null; empty = null; Reload0(keep); } else { room = null; empty = p; p.Rooms.Clear(); p.Set = set; Keep(); Reload(); empty = projects.FirstOrDefault(x => x.Key == key) ?? p; Bind(); } } finally { hold = false; } Recall(); panelId = at; Recalc(); Remember();
        }
        List<Tip> DrawKit()
        {
            if (!CanDraw) return new List<Tip>(); Tip T(string icon, string text, string k, string hint, bool gap = false) => new Tip { Icon = icon, Text = text, Hint = hint, On = Draw.Tool == k, Gap = gap, Do = () => { Draw.Tool = Draw.Tool == k ? null : k; Side(); } };
            var o = new List<Tip> { T("arrow", "Вибрати", null, "Вибір і перетягування (V)"), T("room", "Кімната", "room", "Прямокутна: протягни від кута до кута (K)", true), T("poly", "По стінах", "poly", "Кут за кутом, будь-яка форма (W)"), T("cut", "Перегородка", "cut", "Поділити кімнату: клацни біля стіни, від якої піде перегородка (P)"), T("yard", "Двір", "yard", "Ділянка надворі"), T("door", "Двері", "doors", "Клацни стіну (D)", true), T("win", "Вікно", "windows", "Клацни стіну (N)"), T("gap", "Прохід", "openings", "Проріз без дверей") };
            o.Add(new Tip { Icon = "under", Text = "Підкладка", Hint = "Фото або скан старого плану під кресленням", Gap = true, On = Draw.Tool == "scale", Do = () => { var m = MenuColors.Make(Font); Item(m, "Вибрати картинку плану…", true, PickUnder); Item(m, "Виставити масштаб за відомим розміром", Draw.D.Back != "", () => { Draw.Tool = "scale"; Say?.Invoke("Протягни лінію вздовж відомого розміру, тоді набери його"); }); Item(m, "Прибрати підкладку", Draw.D.Back != "", () => Draw.Edit(d => d.Back = "")); var z = Draw.Spot("Підкладка"); MenuColors.Open(m, Draw, z.X, z.Y - m.PreferredSize.Height, z); } }); return o;
        }
        List<Tip> DrawNear()
        {
            var o = new List<Tip>(); Tip T(string icon, string text, string hint, Action a) => new Tip { Icon = icon, Text = text, Hint = hint, Do = a }; if (Draw.R0 == null) return o;
            if (Draw.H0r != null) { if (Draw.H0r.Kind == "doors") o.Add(T("mirror", "Інакше", "Змінити, куди відчиняються двері", () => Draw.EditHole(h => h.Side = (h.Side + 1) % 4))); } else if (Draw.SelEdge >= 0) { o.Add(T("poly", "Злам", "Поділити стіну, щоб зробити уступ", Draw.Corner)); o.Add(T("minus", "Спростити", "Прибрати кут у кінці цієї стіни", Draw.Straight)); return o; } else { o.Add(T("redo", "Повернути", "На 90° (R)", Draw.Turn)); o.Add(T("mirror", "Відбити", "Дзеркально (M)", Draw.Mirror)); o.Add(T("copy", "Копія", "Ще одна така сама (Ctrl+D)", Draw.Twin)); }
            o.Add(T("del", "Видалити", "Delete", Draw.Delete)); return o;
        }
        void PickUnder()
        {
            using (var d = new OpenFileDialog { Title = "Картинка плану", Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp" }) { if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try { string name = "Підкладка " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".jpg"; using (var b = new Bitmap(d.FileName)) { float k = Math.Min(1, 3200f / Math.Max(b.Width, b.Height)); using (var s = new Bitmap(b, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k)))) s.Save(Path.Combine(Folder, name), ImageFormat.Jpeg); } Draw.Edit(q => { q.Back = name; q.BackX = q.BackY = 0; q.BackW = 10; }); Draw.Whole(); Draw.Tool = "scale"; Say?.Invoke("Тепер протягни лінію вздовж відомого розміру й набери його в сантиметрах"); }
                catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.ExternalException) { Say?.Invoke("Картинку не відкрито: " + e.Message); } }
        }
        public void ShowWall(Wall w)
        {
            if (w == null) return;
            Plan.Sel = w; Wall.Wall = w; Wall.Sel = Plan.SelMark; Wall.Spot = null; Wall.From = Wall.To = null; Wall.Fit(); WantWall?.Invoke();
        }

        async void LoadPhoto()
        {
            Wall.Photo = null; Wall.Busy = false; Wall.Invalidate();
            Room r = room; Wall w = Wall.Wall; if (r == null || w == null || r.Photos.Count == 0) return;
            var key = r.Folder + "|" + w.Id;
            if (photos.TryGetValue(key, out var have)) { Wall.Photo = have; Side(); return; }
            Wall.Busy = true; if (!busy.Add(key)) return;
            WallPhoto made = null;
            try { made = await Task.Run(() => WallPhoto.Get(r, w)); }
            catch (OutOfMemoryException) { Say?.Invoke("Замало пам'яті для фото стіни. Закрий зайві програми й спробуй ще раз."); }
            catch (Exception e) { Say?.Invoke("Фото стіни не склалося: " + e.Message); }
            busy.Remove(key); if (IsDisposed) return;
            if (r != room) { made?.Image.Dispose(); return; }
            if (made != null) photos[key] = made;
            if (Wall.Wall == w) { Wall.Busy = false; Wall.Photo = made; Wall.Invalidate(); if (walls) Side(); }
        }

        // MARK: інструменти

        static Button Btn(string t, Action a, bool on = false, bool enabled = true)
        {
            var b = new FlatBtn { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = on ? Ink.Petrol : Ink.Field, ForeColor = on ? Ink.OnPetrol : Ink.Text, Enabled = enabled, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(2), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderColor = on ? Ink.Petrol : Ink.Edge; b.Click += (s, e) => a(); return b;
        }
        static Button Menu(string t, Action<ContextMenuStrip> fill)
        {
            Button b = null; b = Btn(t, () => { var m = MenuColors.Make(b.Font); fill(m); MenuColors.Open(m, b, 0, b.Height); }); return b;
        }
        static void Item(ContextMenuStrip m, string t, bool on, Action a, bool check = false) => MenuColors.Item(m, t, a, on, check);

        void Clear(Control c) { var old = c.Controls.Cast<Control>().ToArray(); c.Controls.Clear(); foreach (var o in old) { (o as PictureBox)?.Image?.Dispose(); o.Dispose(); } }

        void Whole0(bool all) { if (WholePlan == all) return; WholePlan = all; Around0(); Plan.Fit(); Tools(); }
        string toolsKey; /// Від чого залежать кнопки над кресленням: поки це те саме, їх не чіпаємо.
        string ToolsKey() => string.Join("|", tab, room?.Folder, room == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(room), plan ? Plan.Layer : "", Storey0.Count > 0, walls ? room?.Walls.Where(w => w.Real).Count() + "/" + Wall.Wall?.Id : "", Ink.Dark, Ink.Scale, Font.Size, net?.Problems.Count, Board.Live != null, Board.Whole, board && net != null ? string.Join(",", net.Nodes.Select(n => n.Id + n.Name + n.Depth)) + net.Cur?.Id : "", model != null, UseModel, plan && Solid3 ? "" + CutWalls + Space.Gear + oneFloor + Space.Only + net?.Rooms.Select(r => r.Storey).Distinct().Count() + net?.Lines.FirstOrDefault(l => l.No == Space.Only)?.Name : "", net == null);
        void Tools()
        {
            var tk = ToolsKey(); if (tk == toolsKey && tools.Controls.Count > 0) { Plan.Invalidate(); Wall.Invalidate(); Changed?.Invoke(); return; } toolsKey = tk;
            tools.SuspendLayout(); Clear(tools);
            if (room != null)
            {
                if (walls)
                {
                    var list = room.Walls.Where(w => w.Real).OrderBy(room.No).ToList(); int i = list.IndexOf(Wall.Wall);
                    void Go(int d) { Plan.SelMark = null; ShowWall(list[(i + d + list.Count) % list.Count]); }
                    tools.Controls.Add(Btn("◀", () => Go(-1), false, list.Count > 1)); tools.Controls.Add(new Label { Text = $"Стіна {room.No(list[i])} з {list.Count}", AutoSize = true, Margin = new Padding(4, 9, 4, 0) }); tools.Controls.Add(Btn("▶", () => Go(1), false, list.Count > 1)); Layers0();
                }
                else if (board && net.Nodes.Count > 1)
                {
                    var order = net.Nodes.OrderBy(Order).ToList(); var c = new Pick { Font = Font, Width = (int)(LogicalToDeviceUnits(210) * Ink.Scale), Margin = new Padding(3, 2, 4, 2), AccessibleName = "Щит" }; c.Items.AddRange(order.Select(n => (object)(new string(' ', n.Depth * 3) + n.Name)).ToArray()); c.SelectedIndex = Board.Whole ? -1 : order.IndexOf(net.Cur); c.SelectionChangeCommitted += (s, e) => ShowPanel(order[c.SelectedIndex].Id); tools.Controls.Add(c);
                    tools.Controls.Add(Btn("Усі щити", () => { Board.Whole = !Board.Whole; Board.Cancel(); Board.Stale(); Board.Fit(); Tools(); Side(); }, Board.Whole));
                }
                else if (plan)
                {
                    Layers0(); if (Solid3) SpaceTools(); else {
                    tools.Controls.Add(Menu("Розставити ▾", m => { MenuColors.Head(m, "Розетки, світло, вимикачі за нормами"); string g = Assist.Guess(room); foreach (var t in Assist.Types) Item(m, t.name, true, () => Arrange(t.id), t.id == g); m.Items.Add(new ToolStripSeparator()); Item(m, "Разом зі слабкострумовими точками", true, () => { ArrangeLow = !ArrangeLow; }, ArrangeLow); Item(m, "Розподільчі коробки", net.Suggest(room).Count > 0, PutBoxes); })); Ink.Tip(tools.Controls[tools.Controls.Count - 1], "Програма сама пропонує місця. Наявне не чіпає, Ctrl+Z скасовує");
                    tools.Controls.Add(Menu("Вигляд ▾", m =>
                    {
                        void L(string t, bool on, Action a) => Item(m, t, true, () => { a(); Plan.Invalidate(); }, on); if (Storey0.Count > 0) { Item(m, "Увесь поверх", true, () => Whole0(true), WholePlan); Item(m, "Лише ця кімната", true, () => Whole0(false), !WholePlan); } if (model != null) { MenuColors.Head(m, "Меблі й підлога"); Item(m, "Як у Blender", true, () => Real0(true), UseModel); Item(m, "Умовними знаками", true, () => Real0(false), !UseModel); } MenuColors.Head(m, "Що показувати");
                        L("Розетки", Plan.ShowPower, () => Plan.ShowPower = !Plan.ShowPower); L("Світло", Plan.ShowLight, () => Plan.ShowLight = !Plan.ShowLight); L("Слабкострумові системи", Plan.ShowLow, () => Plan.ShowLow = !Plan.ShowLow); L("Траси кабелю", Plan.ShowCables, () => Plan.ShowCables = !Plan.ShowCables);
                        L("Розміри", Plan.ShowDims, () => Plan.ShowDims = !Plan.ShowDims); L("Меблі", Plan.ShowThings, () => Plan.ShowThings = !Plan.ShowThings); MenuColors.Head(m, "Кімната"); Item(m, "Прямі кути стін", true, () => Change(() => room.Square = !room.Square), room.Square);
                    })); Ink.Tip(tools.Controls[tools.Controls.Count - 1], "Увесь поверх чи одна кімната, що показувати на плані, прямі кути"); }
                }
            }
            if (room != null && net != null && (board || tab == "load") && Board.Live == null) { int n = net.Problems.Count; var c = Btn(n == 0 ? "✓ Схема в порядку" : $"Зауважень: {n}", () => { WantPlan?.Invoke(); checks = true; Fresh(); Side(); }); c.BackColor = n == 0 ? Ink.Good : Ink.Bad; c.ForeColor = n == 0 ? Ink.GoodText : Ink.Alert; c.FlatAppearance.BorderColor = c.BackColor; Ink.Tip(c, n == 0 ? "Програма не бачить помилок у групах, кабелях і щитах" : "Показати, що саме не так"); tools.Controls.Add(c); }
            tools.ResumeLayout(); Plan.Invalidate(); Wall.Invalidate(); Changed?.Invoke();
        }
        public event Action Changed; bool draft => plan || walls;
        /// На плані й стінах скасовуються правки кімнати, на решті сторінок – правки щита й умов.

        /// Панель унизу: що поставити.
        List<Tip> Instruments(Sheet on, string now, Action<string> set)
        {
            void Take(string k) { set(now == k ? null : k); if (k != null && now != k) { Plan.SelMark = null; Plan.Sel = null; if (!walls) Plan.SelLine = null; else Wall.Sel = null; } Tools(); Side(); }
            if (on == Plan && Plan.Layer != "") return LayerKit(Take); Tip T(string icon, string text, string k, bool gap = false) => new Tip { Icon = icon, Text = text, On = now == k, Gap = gap, Do = () => Take(k) };
            var o = new List<Tip> { T("arrow", "Вибрати", null), T("sock", "Розетка", "Розетка", true), T("sw", "Вимикач", "Вимикач") }; if (plan) o.Add(T("light", "Світло", "Світильник"));
            bool other = now != null && now != "measure" && !o.Any(t => t.On); string name = other ? now : "Інше";
            o.Add(new Tip { Icon = other ? Kind.Of(now).Icon : "more", Text = name, On = other, Do = () => { var m = MenuColors.Make(Font); foreach (var (title, names) in Kind.Parts) { MenuColors.Head(m, title); foreach (var k in names) Item(m, k, true, () => Take(k), now == k); } var z = on.Spot(name); MenuColors.Open(m, on, z.X, z.Y - m.PreferredSize.Height, z); } });
            if (walls) o.Add(T("ruler", "Виміряти", "measure", true)); return o;
        }
        /// Дії біля вибраного предмета.
        List<Tip> Actions()
        {
            var o = new List<Tip>(); Tip T(string icon, string text, Action a) => new Tip { Icon = icon, Text = text, Do = a }; var m = walls ? Wall.Sel : Plan.SelMark;
            if (m == null && plan && Plan.SelPiece != null) return PieceKit(); if (m != null)
            {
                if (walls) o.Add(T("plan", "На плані", () => { Plan.SelMark = m; Plan.Sel = null; WantPlan?.Invoke(); })); else if (m.Wall >= 0) o.Add(T("wall", "На стіні", () => ShowWall(room.Walls[m.Wall])));
                if (plan && net != null && net.Lines.Any(l => l.Path.Any(q => q.to?.M == m)) | net?.Low.Any(l => l.D.M == m) == true) o.Add(T("undo", "Кабель", () => { if (Plan.StartWire(m)) Say?.Invoke("Веди кабель: кожне клацання – поворот, клацни прилад, щоб закінчити. Backspace забирає останній"); })); if (Handmade(m)) o.Add(T("fit", "Авто", () => AutoCable(new[] { m }))); o.Add(T("copy", "Ще одна", () => Twin(m))); o.Add(T("del", "Видалити", () => Change(() => room.Marks.Remove(m))));
            }
            else if (plan && Plan.Sel != null) o.Add(T("wall", "Відкрити стіну", () => ShowWall(Plan.Sel)));
            return o;
        }
        void Twin(Mark m)
        {
            var c = m.Copy(); c.Id = 0; if (c.Wall < 0) c.X = c.X < 0.8 ? c.X + 0.15 : c.X - 0.15; else { var w = room.Walls[c.Wall]; c.X = c.X + 0.3 < w.Scan ? c.X + 0.3 : Math.Max(0, c.X - 0.3); }
            if (walls) Wall.Sel = c; else Plan.SelMark = c; Change(() => room.Marks.Add(c));
        }
        void Change(Action a)
        {
            try { room.Edit(a); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Правку не збережено: " + e.Message); }
            Fresh();
        }
        void Fresh()
        {
            Real1(); if (room == null) { Draw.Invalidate(); Remember(); if (IsHandleCreated) BeginInvoke(new Action(Rebuild)); return; }
            if (tab == "docs" && IsHandleCreated) BeginInvoke(new Action(() => { if (tab == "docs" && room != null) FillDocs(); })); if (!room.Marks.Contains(Plan.SelMark)) Plan.SelMark = null; Plan.Many.RemoveWhere(m => !room.Marks.Contains(m)); if (!room.Marks.Contains(Wall.Sel)) Wall.Sel = null;
            Recalc(); Remember(); Wall.Invalidate(); if (IsHandleCreated) BeginInvoke(new Action(() => { Rebuild(); }));
        }
        /// Поки кнопку миші натиснуто, панель не чіпаємо: інакше клацання губиться.
        async void Rebuild() { while (MouseButtons != MouseButtons.None) await Task.Delay(30); if (!IsDisposed) { Tools(); Side(); } }
        // MARK: вибране, буфер і меню

        /// Вибрані точки на плані чи стіні.
        List<Mark> Chosen0() { if (Plan.Many.Count > 1) return Plan.Many.Where(m => !walls || m.Wall == Wall.Wall?.Id).ToList(); var m0 = walls ? Wall.Sel : Plan.SelMark; return m0 == null ? new List<Mark>() : new List<Mark> { m0 }; }
        class Clip { public Mark M; public P2 Off; public double Dx, Dy; }
        static List<Clip> clip = new List<Clip>(); static string clipFrom = ""; static List<Mod> mods = new List<Mod>();
        void Take(List<Mark> list) { if (list.Count == 0) return; var a = list[0]; var o = room.Spot(a); double K(Mark m) => m.Wall < 0 ? 0 : m.X * room.Walls[m.Wall].K; clip = list.Select(m => new Clip { M = m.Copy(), Off = room.Spot(m) - o, Dx = K(m) - K(a), Dy = (m.Y - a.Y) * room.Hk }).ToList(); clipFrom = Project.KeyOf(room); Say?.Invoke(list.Count == 1 ? "Скопійовано. Ctrl+V поставить там, де миша" : $"Скопійовано: {list.Count}. Ctrl+V поставить там, де миша"); }
        /// Ставить копії біля миші; at = null – поруч з оригіналом.
        void Put(PointF? at)
        {
            if (clip.Count == 0 || room == null || !room.Walls.Any(w => w.Real)) return; var made = new List<Mark>(); var w0 = Wall.Wall; if (walls && w0 == null) return;
            foreach (var c in clip)
            {
                var m = c.M.Copy(); m.Id = 0; m.Panel = -1; m.Ox = m.Oy = null; m.Rx = "L"; m.Ry = "F"; if (clipFrom != Project.KeyOf(room)) m.Group = 0;
                if (walls) { if (m.Wall < 0) continue; double x, y; if (at == null) { x = clip[0].M.X * w0.K + 0.3; y = clip[0].M.Y * room.Hk; } else { x = at.Value.X; y = w0.Height * room.Hk - at.Value.Y; } m.Wall = w0.Id; m.X = Math.Round(Math.Max(0, Math.Min(w0.Length, x + c.Dx)) / w0.K, 3); m.Y = Math.Round(Math.Max(0, Math.Min(w0.Height * room.Hk, y + c.Dy)) / room.Hk, 3); }
                else { var p = at == null ? room.Spot(clip[0].M) + new P2(0.3, 0.3) : new P2(at.Value.X, at.Value.Y); room.Put(m, p + c.Off); } made.Add(m);
            }
            if (made.Count == 0) { Say?.Invoke("Світильники ставляться на плані, а не на стіні"); return; } Change(() => room.Marks.AddRange(made)); Plan.Many.Clear(); if (made.Count > 1) foreach (var m in made) Plan.Many.Add(m); if (walls) { Wall.Sel = made.Count == 1 ? made[0] : null; } else { Plan.SelMark = made.Count == 1 ? made[0] : null; Plan.Sel = null; } Fresh();
        }
        void Kill(List<Mark> list) { if (list.Count == 0) return; Change(() => room.Marks.RemoveAll(list.Contains)); Plan.Many.Clear(); }
        void CopyMods() { var ids = Board.Many.Count > 1 ? Board.Many : new HashSet<int>(Board.SelMod == null ? new int[0] : new[] { Board.SelMod.Id }); var l = net.Board.Spec.Mods.Where(m => ids.Contains(m.Id)).OrderBy(m => m.Rail).ThenBy(m => m.Pos).ToList(); if (l.Count == 0) return; mods = l.Select(m => new Mod { Kind = m.Kind, A = m.A }).ToList(); Say?.Invoke("Скопійовано модулів: " + l.Count); }
        /// Копії стають на перші вільні місця, без проводів і ліній.
        void PasteMods()
        {
            if (mods.Count == 0) return; var t = Net.Parse(Net.Text(new NetSettings { Board = net.Board.Spec })).Board; int added = 0; bool Do(BoardSpec b, List<int> ids) { foreach (var m in mods) { var at = b.Free(m.K.W); if (at == null) return false; int id = b.NextId; b.Mods.Add(new Mod { Id = id, Kind = m.Kind, A = m.A, Rail = at.Value.rail, Pos = at.Value.pos }); ids.Add(id); added++; } return true; }
            if (!Do(t, new List<int>())) { Say?.Invoke("Немає місця: додай рейку в корпусі"); return; } var made = new List<int>(); EditBoard(b => Do(b, made)); Board.SelMod = null; Board.Many.Clear(); foreach (int i in made) Board.Many.Add(i); Board.Settle();
        }
        void Mirror(List<Mark> list)
        {
            if (list.Count == 0) return; var ids = list.Select(m => room.Marks.IndexOf(m)).ToList(); Change(() => { foreach (int i in ids) { var m = room.Marks[i]; m.X = Math.Round(m.Wall < 0 ? 1 - m.X : Math.Max(0, room.Walls[m.Wall].Scan - m.X), 3); m.Rx = m.Rx == "L" ? "R" : m.Rx == "R" ? "L" : m.Rx; m.Ox = null; } }); Say?.Invoke("Віддзеркалено відносно середини стіни");
        }
        /// Стрілки: 1 см, із Shift 10 см.
        void Nudge(int dx, int dy, bool big)
        {
            double k = big ? 0.1 : 0.01; var list = Chosen0(); if (list.Count == 0) return; var ids = list.Select(m => room.Marks.IndexOf(m)).ToList();
            Change(() =>
            {
                foreach (int i in ids)
                {
                    var m = room.Marks[i]; if (m.Wall < 0) { var b = room.Spot(m); room.Put(m, b + new P2(dx * k, dy * k)); continue; } var w = room.Walls[m.Wall];
                    if (walls) { m.X = Math.Round(Math.Max(0, Math.Min(w.Length, m.X * w.K + dx * k)) / w.K, 4); m.Y = Math.Round(Math.Max(0, Math.Min(w.Height * room.Hk, m.Y * room.Hk - dy * k)) / room.Hk, 4); }
                    else { var u = (w.B - w.A).Unit; double t = new P2(dx * k, dy * k).Dot(u); m.X = Math.Round(Math.Max(0, Math.Min(w.Length, m.X * w.K + t)) / w.K, 4); }
                }
            });
        }
        static void Key(ContextMenuStrip m, string t, string key, bool on, Action a) { var i = MenuColors.Item(m, t, a, on); i.ShortcutKeyDisplayString = key; }
        void MarkMenu(Sheet on, Mark m, Point at)
        {
            var menu = MenuColors.Make(Font); var list = Chosen0(); var spot = on.Mouse0; bool many = list.Count > 1;
            if (m != null)
            {
                if (!many && m.Wall >= 0) { if (walls) Item(menu, "Показати на плані", true, () => { Plan.SelMark = m; WantPlan?.Invoke(); }); else Item(menu, "Показати на стіні", true, () => ShowWall(room.Walls[m.Wall])); } if (!many && m.Kind == "Щит") Item(menu, "Відкрити щит", true, () => { ShowPanel(m.Panel); WantBoard?.Invoke(); }); if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
                Key(menu, "Копіювати", "Ctrl+C", true, () => Take(list)); Key(menu, many ? "Ще такі самі поруч" : "Ще одна така поруч", "Ctrl+D", true, () => { Take(list); Put(null); }); Key(menu, "Віддзеркалити", "M", true, () => Mirror(list)); if (net.Lines.Any(l => l.Dots.Any(d => list.Contains(d.M)))) { menu.Items.Add(new ToolStripSeparator()); foreach (var g in set.Groups.Take(8)) { int id = g.Id; Item(menu, "У групу «" + g.Name + "»", true, () => PutGroup(list, id.ToString()), list.All(x => x.Group == id)); } Item(menu, "У нову групу…", true, () => PutGroup(list, "new")); }
                menu.Items.Add(new ToolStripSeparator()); Key(menu, many ? "Видалити всі" : "Видалити", "Delete", true, () => Kill(list));
            }
            else
            {
                void Add(string kind) { if (room == null || spot == null) return; var a = new Mark { Kind = kind, Y = Kind.Of(kind).H }; if (walls) { var w = Wall.Wall; a.Wall = w.Id; a.X = Math.Round(Math.Max(0, Math.Min(w.Length, spot.Value.X)) / w.K, 3); a.Y = Math.Round(Math.Max(0, Math.Min(w.Height * room.Hk, w.Height * room.Hk - spot.Value.Y)) / room.Hk, 3); } else room.Put(a, new P2(spot.Value.X, spot.Value.Y)); if (walls) Wall.Sel = a; else Plan.SelMark = a; Change(() => room.Marks.Add(a)); }
                bool ok = room.Walls.Any(w => w.Real); foreach (var k in new[] { "Розетка", "Вимикач" }) { var z = k; Item(menu, z + " тут", ok, () => Add(z)); } if (!walls) Item(menu, "Світильник тут", ok && room.Loop > 2, () => Add("Світильник")); Item(menu, "Розподільча коробка тут", ok, () => Add(Net.BoxKind)); Item(menu, "Щит тут", ok, () => Add("Щит")); menu.Items.Add(new ToolStripSeparator());
                Key(menu, "Вставити", "Ctrl+V", clip.Count > 0, () => Put(spot)); Key(menu, "Вибрати все", "Ctrl+A", room.Marks.Count > 0, All); Key(menu, "Вмістити все", "F", true, on.Fit);
            }
            menu.Show(on, at);
        }
        void BoardMenu(Point at)
        {
            if (Board.Live != null) return;
            var menu = MenuColors.Make(Font); foreach (var t in BoardActions()) Item(menu, t.Text, true, t.Do); if (menu.Items.Count > 0) menu.Items.Add(new ToolStripSeparator());
            Key(menu, "Копіювати модулі", "Ctrl+C", Board.SelMod != null || Board.Many.Count > 1, CopyMods); Key(menu, "Вставити модулі", "Ctrl+V", mods.Count > 0, PasteMods); Key(menu, "Вибрати всі модулі", "Ctrl+A", true, All); Key(menu, "Вмістити все", "F", true, Board.Fit); menu.Show(Board, at);
        }
        void All()
        {
            if (board) { if (Board.Scheme || Board.Whole) return; foreach (var m in net.Board.Spec.Mods) Board.Many.Add(m.Id); Board.Settle(); return; }
            Plan.Many.Clear(); foreach (var m in room.Marks.Where(m => !walls || m.Wall == Wall.Wall?.Id)) Plan.Many.Add(m); if (walls) Wall.Settle(); else Plan.Settle();
        }
        static readonly (string head, (string key, string what)[] keys)[] Help = {
            ("Миша", new[] { ("Коліщатко", "масштаб"), ("Середня кнопка", "рухати креслення"), ("Пробіл і тягнути", "рухати креслення, зручно на тачпаді"), ("Тягнути по порожньому", "рамка вибору"), ("Shift або Ctrl і клацання", "додати до вибору"), ("Права кнопка", "меню дій"), ("Подвійне клацання", "стіна або щит") }),
            ("План і стіна", new[] { ("S, B, C", "розетка, вимикач, світло"), ("V", "вибирати"), ("Цифри й Enter", "точна відстань у см, Tab – висота"), ("Стрілки", "на 1 см, із Shift на 10 см"), ("M", "віддзеркалити по стіні"), ("Тягнути за кабель", "прокласти по-своєму: на плані, а на стіні спуск і висоту") }),
            ("Креслення", new[] { ("K, W, P, D, N", "кімната, по стінах, перегородка, двері, вікно"), ("Цифри й Enter", "точний розмір у см, Tab – інший розмір"), ("R, M", "повернути, відбити"), ("Shift", "стіна під будь-яким кутом") }),
            ("Щит", new[] { ("Стрілки", "модуль рейкою чи на сусідню"), ("Backspace або Ctrl+Z", "забрати останній поворот проводу"), ("Тягнути за клему", "перепідключити провід"), ("Тягнути за шину N чи PE", "переставити між рядами"), ("Тягнути за номер кабелю", "переставити вгору, вниз, убік"), ("Край гребінки", "потягни, щоб змінити довжину") }),
            ("Усюди", new[] { ("Ctrl+K", "знайти будь-що: прилад, кімнату, документ, дію"), ("Ctrl+Z, Ctrl+Y", "скасувати, повернути; годинник угорі – усі дії"), ("Ctrl+C, Ctrl+V, Ctrl+D", "копіювати, вставити, ще одну поруч"), ("Ctrl+A", "вибрати все"), ("Delete", "видалити"), ("Esc", "скинути вибір"), ("F", "вмістити все"), ("F1", "цей перелік") }) };
        public void Keys0()
        {
            using (var f = new Form { Text = "Миша й клавіші", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, BackColor = Ink.Paper, ForeColor = Ink.Text })
            {
                Ink.Title(f); var two = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(16) }; for (int c = 0; c < 2; c++)
                {
                    var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, c == 0 ? 28 : 0, 0) }; foreach (var part in (c == 0 ? Help.Take(3) : Help.Skip(3))) { var h = new Label { Text = part.head, AutoSize = true, Font = new Font("Segoe UI Semibold", Font.Size + 2), Margin = new Padding(0, 8, 0, 4) }; p.Controls.Add(h); p.SetColumnSpan(h, 2); foreach (var k in part.keys) { p.Controls.Add(new Label { Text = k.key, AutoSize = true, Font = new Font("Segoe UI Semibold", Font.Size), Margin = new Padding(0, 2, 16, 2) }); p.Controls.Add(new Label { Text = k.what, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(0, 2, 0, 2) }); } } two.Controls.Add(p);
                }
                var ok = Btn("Зрозуміло", () => f.Close(), true); two.Controls.Add(ok); f.Controls.Add(two); f.AcceptButton = ok; f.CancelButton = ok; f.ShowDialog(FindForm());
            }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.F1) { Keys0(); return true; }
            var who = ActiveControl; while (who is ContainerControl q && q.ActiveControl != null) who = q.ActiveControl; bool text = who is TextBoxBase, pick = text || who is ComboBox || who is ListControl; var on = walls ? (Sheet)Wall : plan ? Plan : board ? Board : null;
            bool z0 = k == (Keys.Control | Keys.Z), y0 = k == (Keys.Control | Keys.Y) || k == (Keys.Control | Keys.Shift | Keys.Z); if (z0 || y0) { if (who is TextBoxBase tb && tb.Modified) return base.ProcessCmdKey(ref msg, k); if (text) on?.Focus(); if (z0) Undo(); else Redo(); return true; }
            if (draw && !text && !pick && CanDraw)
            {
                if (Draw.Typed != "") { if (k == Keys.Enter) { Draw.Enter0(); return true; } if (k == Keys.Escape) { Draw.Typed = ""; Draw.Invalidate(); return true; } if (k == Keys.Back) { Draw.Typed = Draw.Typed.Substring(0, Draw.Typed.Length - 1); Draw.Invalidate(); return true; } }
                if (k == Keys.Tab && Draw.Ask != null) { Draw.Second = !Draw.Second; Draw.Invalidate(); return true; } if (k == Keys.Escape) { Draw.Cancel(); return true; } if (k == Keys.Back && Draw.StepBack()) return true; if (k == Keys.Delete) { Draw.Delete(); return true; } if (k == Keys.F) { Draw.Whole(); return true; } if (k == Keys.R) { Draw.Turn(); return true; } if (k == Keys.M) { Draw.Mirror(); return true; } if (k == (Keys.Control | Keys.D)) { Draw.Twin(); return true; }
                var bare0 = k & ~Keys.Shift; double st = (k & Keys.Shift) != 0 ? 0.1 : 0.01; if (Draw.R0 != null && (bare0 == Keys.Left || bare0 == Keys.Right || bare0 == Keys.Up || bare0 == Keys.Down)) { glue = "draw"; try { Draw.Shift0(bare0 == Keys.Left ? -st : bare0 == Keys.Right ? st : 0, bare0 == Keys.Up ? -st : bare0 == Keys.Down ? st : 0); } finally { glue = null; } return true; }
                var nt = k == Keys.K ? "room" : k == Keys.W ? "poly" : k == Keys.P ? "cut" : k == Keys.D ? "doors" : k == Keys.N ? "windows" : k == Keys.V ? "" : null; if (nt != null) { Draw.Tool = nt == "" ? null : nt; Side(); return true; }
            }
            if (room == null || text) return base.ProcessCmdKey(ref msg, k);
            if (on != null && on.Typed != "") { if (k == Keys.Enter) { on.Enter0(); return true; } if (k == Keys.Escape) { on.Typed = ""; on.Invalidate(); return true; } if (k == Keys.Back) { on.Typed = on.Typed.Substring(0, on.Typed.Length - 1); on.Invalidate(); return true; } if (k == Keys.Tab) { on.Second = !on.Second; on.Invalidate(); return true; } }
            if (k == Keys.Escape && plan && Plan.Wire != null) { Plan.Wire = null; Plan.Invalidate(); return true; } if (k == Keys.Back && plan && Plan.StepBack()) return true;
            if (k == Keys.Escape) { if (board && Board.Live != null) { Board.GoLive(false); Tools(); Side(); return true; } if (board) { Board.Cancel(); return true; } Plan.Many.Clear(); Wall.Tool = Plan.Tool = null; Chart.Sel = Plan.SelLine = null; Wall.Sel = null; Plan.Sel = null; Plan.SelMark = null; Fresh(); return true; }
            if (on == null || pick) return base.ProcessCmdKey(ref msg, k);
            if (k == (Keys.Control | Keys.A)) { All(); return true; }
            bool big = (k & Keys.Shift) != 0; var bare = k & ~Keys.Shift; int dx = bare == Keys.Left ? -1 : bare == Keys.Right ? 1 : 0, dy = bare == Keys.Up ? -1 : bare == Keys.Down ? 1 : 0;
            if (board && Board.Live != null) return base.ProcessCmdKey(ref msg, k);
            if (board)
            {
                if (k == Keys.Delete && (Board.SelMod != null || Board.SelWire != null || Board.Many.Count > 1)) { DropBoard(); return true; } if (k == Keys.Back && Board.StepBack()) return true;
                if (!Board.Scheme && !Board.Whole) { if (dx != 0 || dy != 0) { glue = "mods"; try { Board.Nudge(big ? dx * 3 : dx, dy); } finally { glue = null; } return true; } if (k == (Keys.Control | Keys.C)) { CopyMods(); return true; } if (k == (Keys.Control | Keys.V)) { PasteMods(); return true; } if (k == (Keys.Control | Keys.D)) { CopyMods(); PasteMods(); return true; } } return base.ProcessCmdKey(ref msg, k);
            }
            if (k == Keys.Delete && plan && Plan.SelPiece != null && Plan.SelMark == null) { EditPiece(Plan.SelPiece, null); return true; } var list = Chosen0(); if (k == Keys.Delete && list.Count > 0) { Kill(list); return true; } if ((dx != 0 || dy != 0) && list.Count > 0) { glue = "marks" + string.Join(",", list.Select(q => q.Id)); try { Nudge(dx, dy, big); } finally { glue = null; } return true; }
            if (k == (Keys.Control | Keys.C)) { Take(list); return true; } if (k == (Keys.Control | Keys.V)) { Put(on.Mouse0); return true; } if (k == (Keys.Control | Keys.D) && list.Count > 0) { Take(list); Put(null); return true; } if (k == Keys.M && list.Count > 0) { Mirror(list); return true; }
            var t = k == Keys.S ? "Розетка" : k == Keys.B ? "Вимикач" : k == Keys.C && plan ? "Світильник" : k == Keys.V ? "" : null; if (t != null) { if (plan) Plan.Tool = t == "" ? null : t; else Wall.Tool = t == "" ? null : t; Tools(); Side(); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        // MARK: права панель

        public Control SidePanel => panel; bool sideWait;
        /// Спершу видно відгук на кресленні, одразу за ним оновлюється бокова панель – один раз, скільки б змін не сталося за клацання.
        void Later() { if (!IsHandleCreated) { Side(); return; } if (sideWait) return; sideWait = true; BeginInvoke((Action)(() => { if (!sideWait || IsDisposed) return; Seen0(); Side(); })); }
        /// Одразу показує зміни на кресленні, не чекаючи панелі.
        void Seen0() { foreach (var c in new Control[] { Plan, Wall, Board, Chart, Draw, Space }) if (c.Visible) c.Update(); }
        public static double[] Lap = new double[4];
        void Side()
        {
            sideWait = false; var lap = System.Diagnostics.Stopwatch.StartNew(); void Mark0(int i) { Lap[i] += lap.Elapsed.TotalMilliseconds; lap.Restart(); } Ink.Hold(side, true); side.SuspendLayout(); Clear(side); side.RowStyles.Clear(); Mark0(0);
            Heads(); int wide = Wide0;
            void Text(string t, bool head = false, Color? c = null) => side.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(wide, 0), ForeColor = c ?? (head ? Ink.Text : Ink.Soft), Font = new Font(head ? "Segoe UI Semibold" : "Segoe UI", head ? Font.Size + 2 : Font.Size), Margin = new Padding(0, head ? 2 : 1, 0, head ? 4 : 5) });
            void Row(string a, string b) => side.Controls.Add(new Duo(a, b, wide, Font));
            TextBox Input(string label, string value, string button, Action<string> ok)
            {
                Text(label); var p = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6), WrapContents = false }; var en = new Entry(value, Font) { Width = (int)(LogicalToDeviceUnits(120) * Ink.Scale), Margin = new Padding(0, 2, 6, 0) }; var t = en.Box;
                t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ok(t.Text); } }; p.Controls.Add(en); p.Controls.Add(Btn(button, () => ok(t.Text), true)); side.Controls.Add(p); return t;
            }
            void Pair(string label, Control c) => side.Controls.Add(new Slot(label, c, wide, Font));
            Action enter = null;
            void Field(string label, string value, Func<string, bool> set) { var en = new Entry(value, Font); var t = en.Box; var into = enter; if (into != null) t.Enter += (s, e) => into(); string last = value; void Go() { t.Modified = false; if (t.Text == last || t.IsDisposed) return; last = t.Text; if (!set(t.Text)) { last = value; t.Text = value; } } t.Leave += (s, e) => Go(); t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } }; Pair(label, en); }
            void Num(string label, double now, double min, double max, Action<double> set, string f = "0.#") => Field(label, now.ToString(f).Replace('.', ','), s => { var v = Ink.Number(s); if (v == null || v < min || v > max) { Say?.Invoke($"{label}: введи число від {min:0.#} до {max:0.#}"); return false; } set(v.Value); return true; });
            void Pick(string label, (string id, string name)[] list, string now, Action<string> set) { var c = new Pick { Font = Font }; c.Items.AddRange(list.Select(x => (object)x.name).ToArray()); c.SelectedIndex = Array.FindIndex(list, x => x.id == now); c.DropDownWidth = Math.Max(1, (int)(wide * 0.8f)); c.MaxDropDownItems = 14; c.SelectionChangeCommitted += (s, e) => { if (c.SelectedIndex >= 0) set(list[c.SelectedIndex].id); }; Pair(label, c); }
            void Tick(string label, bool on, Action<bool> set) { var c = new CheckBox { Text = label, Checked = on, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(0, 2, 0, 2) }; c.CheckedChanged += (s, e) => set(c.Checked); side.Controls.Add(c); }
            void BoxInfo(Mark m)
            {
                var b = net.Boxes.FirstOrDefault(x => x.Dot.M == m); if (b == null) return; Row("Номер", "К" + b.No); var here = net.Lines.Where(l => Net.Tapped(l) && l.Dots.Any(d => d.R == room)).ToList();
                Pick("Для лінії", new[] { ("", "Для всіх у кімнаті") }.Concat(here.Select(l => (l.Key, l.No + ". " + l.Name))).ToArray(), here.Any(l => l.Key == m.Tap) ? m.Tap : "", v => Change(() => m.Tap = v));
                Pick("Розмір", new[] { ("", "Авто: " + JointBox.NameOf(b.Need)) }.Concat(JointBox.Sizes.Select(s => (s.id, s.name))).ToArray(), m.Sort ?? "", v => Change(() => m.Sort = v)); Pick("Захист", new[] { ("20", "IP20"), ("44", "IP44"), ("54", "IP54"), ("65", "IP65") }, m.Ip.ToString(), v => Change(() => m.Ip = int.Parse(v)));
                if (b.Cables.Count == 0) { Text(here.Count == 0 ? "У кімнаті немає ліній зі з'єднанням у коробках. У властивостях проєкту вибери «З'єднання: через коробки»." : "Кабелі сюди ще не йдуть.", false, Ink.Alert); return; }
                Text("Кабелі", true); foreach (var g in b.Cables.GroupBy(c => c.line)) { Row($"{g.Key.No}. {g.Key.Name}", g.Count() + " шт."); foreach (var q in g.GroupBy(c => c.what)) Row("  " + q.Key, q.Count() > 1 ? "× " + q.Count() : ""); }
                Text("З'єднати жили", true); foreach (var j in b.Joints) Row($"{j.Line.No}. {j.Wire}", j.Ways + " разом"); Row("Конекторів", b.Clips.ToString()); if (b.Full) Text("Тісно: візьми " + JointBox.NameOf(b.Need) + ".", false, Ink.Alert);
            }
            /// Кнопка з меню каталогу кабелів.
            void CordBtn(string label, string now, string id, bool low, Action<string> set0) { Button b = null; b = Btn(now + " ▾", () => { var m = MenuColors.Make(Font); Cords.Menu(m, id, low, set0, () => OwnCord(low, set0)); MenuColors.Open(m, b, 0, b.Height); }); Ink.Tip(b, Cords.Of(id).What); Pair(label, b); }
            /// Живий щит: мережа, аварії, журнал.
            void LiveSide(Live v)
            {
                void Act(Action a) { a(); Board.Invalidate(); Side(); } void Group(params (string t, Action a, bool on)[] b) { var p = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(wide, 0), Margin = new Padding(0, 0, 0, 6) }; foreach (var q in b) { var x = Btn(q.t, () => Act(q.a), q.on); x.Margin = new Padding(0, 0, 5, 5); p.Controls.Add(x); } side.Controls.Add(p); }
                Text("Живий щит", true); double sum = net.Lines.Where(l => !l.Feeder).Sum(l => v.Flows[l.Key].W); Row("Споживання", Net.Kw(sum)); int on = net.Lines.Count(l => v.Flows[l.Key].On); Row("Ліній під напругою", on + " з " + net.Lines.Count);
                Text("Мережа", true); var g = new List<(string, Action, bool)> { ("230 В", () => v.Grid(230), v.Volt == 230 && !v.Torn), ("Немає світла", () => v.Grid(0), v.Volt == 0), ("160 В", () => v.Grid(160), v.Volt == 160), ("280 В", () => v.Grid(280), v.Volt == 280), ("Відгорів нуль", v.Tear, v.Torn) }; if (net.Backed?.Gen == true) g.Add((net.Backed.Station ? v.Gen ? "Станція ввімкнена" : "Увімкнути станцію" : v.Gen ? "Генератор працює" : "Завести генератор", () => { v.Gen = !v.Gen; v.Solve(); v.Settle(); }, v.Gen)); Group(g.ToArray());
                Text("Аварія на лінії", true); var ls = net.Cur.Lines.Where(l => !l.Feeder).ToList(); var sel = ls.FirstOrDefault(l => l.Key == Board.SelLine) ?? ls.FirstOrDefault();
                if (sel != null) { Pick("Лінія", ls.Select(l => (l.Key, l.No + ". " + l.Name)).ToArray(), sel.Key, k => Act(() => Board.SelLine = k)); Group(("Коротке замикання", () => v.Short(sel), false), ("Фаза на корпус", () => v.Leak(sel, 5000), false), ("Витік 30 мА", () => v.Leak(sel, 30), false), ("Ще +2 кВт", () => { v.Heavy[sel.Key] = (v.Heavy.TryGetValue(sel.Key, out var h) ? h : 0) + 2000; v.Solve(); v.Settle(); }, false)); var f = v.Flows[sel.Key]; Row("Струм зараз", Net.Am(f.I)); Row("Струм замикання в кінці", Faults.Min(net, sel).ToString("0") + " А"); }
                side.Controls.Add(Btn("Скинути все", () => Act(v.Reset), true)); Text("Журнал", true); if (v.Log.Count == 0) Text("Клацай автомати, прилади в картках або кнопки аварій. Тут з'явиться, що вимкнулося й чому."); foreach (var q in v.Log.Take(12)) { Text(q.Title, false, q.Bad ? Ink.Alert : Ink.Text); Text(q.Why); } Text("Це навчальний розрахунок. На справжньому щиті аварій не влаштовуй.");
            }
            void CordOf(string key, Cord now, string lay, double s, bool low, double[] sizes, double need)
            {
                LineCord own = set.Cables != null && set.Cables.TryGetValue(key, out var c0) ? c0 : null; void Put(Action<LineCord> a) => Settings(() => { if (set.Cables == null) set.Cables = new Dictionary<string, LineCord>(); if (!set.Cables.TryGetValue(key, out var c)) set.Cables[key] = c = new LineCord(); a(c); if (c.Id == "" && c.Lay == "" && c.S == 0) set.Cables.Remove(key); });
                CordBtn("Кабель", now.Name, now.Id, low, v => Put(c => { c.Id = v; if (!low && c.S > 0 && !Cords.Of(v).Sizes.Contains(c.S)) c.S = 0; })); if (!low) Pick("Переріз", new[] { ("0", "Авто: " + Net.Mm(need)) }.Concat(sizes.Where(z => Cords.Table(now).Any(t => t.s == z)).Select(z => (z.ToString(System.Globalization.CultureInfo.InvariantCulture), Net.Mm(z)))).ToArray(), (own?.S ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture), v => Put(c => c.S = Ink.Number(v) ?? 0));
                Pick("Прокладання", new[] { ("", "Як у проєкті") }.Concat(Cords.Lays.Select(q => (q.id == "" ? "wall" : q.id, q.name))).ToArray(), own?.Lay ?? "", v => Put(c => c.Lay = v)); if (own != null && own.Id != "") side.Controls.Add(Btn("Кабель як у проєкті", () => Put(c => c.Id = "")));
            }
            void LineInfo(Line l)
            {
                Text($"Лінія {l.No}: {l.Name}", true); side.Controls.Add(Btn(l.Def != null ? "Назва й колір" : "Перейменувати", () => RenameLine(l))); Row("Потужність", Net.Kw(l.P)); Row("Струм", Net.Am(l.I)); Row("Автомат", l.Curve); CordOf(l.Key, l.Cord, l.Lay, l.Section, false, l.Cord.Sizes, l.Need); Row("Кабель", l.Cable); if (l.Hose > 0) Row("Гофра або труба", l.Hose + " мм"); if (Cords.Fault(l.Cord, l.Lay, l.Section, l.Feeder) is string bad0) Text(bad0, false, Ink.Alert); Row("Довжина", Ink.One(l.Length) + " м"); Row("Втрата напруги", Ink.One(l.Fall) + "%"); foreach (var jb in net.Boxes.Where(b => b.Cables.Any(c => c.line == l))) Row(jb.Title, jb.Dot.R.Title); var hand = l.Dots.Where(d => d.R == room && Handmade(d.M)).Select(d => d.M).ToList(); if (hand.Count > 0) side.Controls.Add(Btn("Автоматична траса", () => AutoCable(hand)));
                if (board && !Board.Scheme && !Board.Whole && l.Home == net.Cur) Pick("Вихід зі щита", new[] { ("1", "Зверху"), ("0", "Знизу") }, net.Board.Spec.OnTop("c:" + l.Key) ? "1" : "0", v => Side0(q => q.Length > 2 && q.Substring(2) == l.Key, v == "1"));
                if (l.Feeder) { int to = l.Feeds.Id; side.Controls.Add(Btn("Відкрити цей щит", () => { ShowPanel(to); WantBoard?.Invoke(); }, true)); return; }
                if (net.Nodes.Count(n => !n.Low) > 1) Pick("Щит", net.Nodes.Where(n => !n.Low).Select(n => (n.Id.ToString(), n.Name)).ToArray(), l.Home.Id.ToString(), v => Settings(() => set.Where[l.Key] = int.Parse(v)));
                if (l.Mix)
                {
                    GroupDef D() => set.Groups.First(g => g.Id == l.Def.Id); Text("Розетки й світло разом", true); Pick("З'єднання", new[] { ("box", "Через коробку"), ("term", "Два кабелі в автомат") }, l.Join, v => Settings(() => D().Join = v));
                    Pick("До світла", new[] { ("0", $"Авто: {Net.Mm(l.Thin)}"), ("1.5", "1,5 мм²"), ("2.5", "2,5 мм²") }, l.Def.Light == 0 ? "0" : l.Def.Light < 2 ? "1.5" : "2.5", v => Settings(() => D().Light = v == "0" ? 0 : v == "1.5" ? 1.5 : 2.5)); if (!l.Home.Source.Manual) Pick("Автомат", new[] { ("0", $"Авто: {l.Breaker} А"), ("10", "10 А"), ("16", "16 А") }, l.Def.Breaker.ToString(), v => Settings(() => D().Breaker = int.Parse(v)));
                    Text("Автомат один, тож разом із розетками вимкнеться й світло.");
                }
                if (l.Def != null) side.Controls.Add(Btn("Видалити групу", () => Settings(() => set.Groups.RemoveAll(g => g.Id == l.Def.Id))));
            }
            void GroupPick(List<Mark> marks) { int now = marks.Select(m => m.Group).Distinct().Count() == 1 ? marks[0].Group : -1; if (now > 0 && !set.Groups.Any(g => g.Id == now)) now = 0; Pick("Група", new[] { ("0", "Авто") }.Concat(set.Groups.Select(g => (g.Id.ToString(), g.Name))).Concat(new[] { ("new", "+ Нова група…") }).ToArray(), now.ToString(), v => PutGroup(marks, v)); }
            void DrawSide()
            {
                Text("Креслення", true); if (!CanDraw) { Text("Креслення належить проєкту. Створи проєкт, і тут можна буде накреслити його кімнати за розмірами."); side.Controls.Add(Btn("Новий проєкт…", () => { if (NewProject(null, true) != null) WantDraw?.Invoke(); }, true)); if (Cur != null) side.Controls.Add(Btn("Дати назву цьому проєкту…", () => { AskRename(Cur); WantDraw?.Invoke(); })); return; }
                var d = Draw.D; var floors = d.Rooms.Select(r => r.Floor).Concat(new[] { -1, 1, 2, 3, 4, Draw.Floor }).Distinct().OrderBy(z => z).ToArray(); if (set.Type == "house" || d.Rooms.Any(r => r.Floor != 1)) Pick("Поверх", floors.Select(z => (z.ToString(), Room.FloorName(z))).ToArray(), Draw.Floor.ToString(), v => { Draw.Floor = int.Parse(v); Draw.SelRoom = Draw.SelEdge = Draw.SelHole = -1; Draw.Whole(); Side(); }); var r0 = Draw.R0; var h0 = Draw.H0r; int id = r0?.Id ?? -1; DraftRoom Q(Draft n) => n.Rooms.First(r => r.Id == id);
                if (r0 == null)
                {
                    Num("Висота кімнат, м", d.H, 1.8, 8, v => Draw.Edit(n => { foreach (var r in n.Rooms.Where(r => !r.Yard && Math.Abs(r.H - n.H) < 0.001)) r.H = v; n.H = v; }), "0.00"); Num("Перегородка, см", d.Thick * 100, 1, 80, v => Draw.Edit(n => n.Thick = v / 100)); if (d.Rooms.Count > 0) { Row("Кімнат", d.Rooms.Count(r => !r.Yard).ToString()); Row("Площа", Ink.One(d.Rooms.Where(r => !r.Yard).Sum(r => r.Area)) + " м²"); }
                    Text("Розміри внутрішні, від стіни до стіни. Кімнати прилипають одна до одної через перегородку. Двері між ними з'являються з обох боків."); Text(Draw.Tool == "cut" ? "Перегородка: наведи мишу до стіни, від якої вона піде, і клацни. Або набери відступ від лівого кута в сантиметрах і натисни Enter." : "Клацни стіну, набери довжину в сантиметрах і натисни Enter."); if (d.Rooms.Count > 0) { side.Controls.Add(Btn("Готово, ставити розетки", () => WantPlan?.Invoke(), true)); } return;
                }
                Field("Назва", r0.Title, v => { Draw.Edit(n => Q(n).Name = v.Trim()); return true; });
                if (h0 != null)
                {
                    Text(h0.Kind == "doors" ? "Двері" : h0.Kind == "windows" ? "Вікно" : "Прохід", true); double l = r0.Len(h0.Edge); Num("Ширина, см", h0.W * 100, 30, 1000, v => Draw.EditHole(h => h.W = v / 100)); Num("Висота, см", h0.H * 100, 30, 600, v => Draw.EditHole(h => h.H = v / 100)); if (h0.Kind == "windows") Num("Від підлоги, см", h0.Bottom * 100, 0, 400, v => Draw.EditHole(h => h.Bottom = v / 100)); Num("Від лівого кута, см", h0.X * 100, 0, 5000, v => Draw.EditHole(h => h.X = v / 100)); Num("Від правого кута, см", (l - h0.X - h0.W) * 100, 0, 5000, v => Draw.EditHole(h => h.X = l - h.W - v / 100));
                    if (h0.Bottom + h0.H > r0.H) Text("Отвір вищий за кімнату.", false, Ink.Alert); side.Controls.Add(Btn("Видалити", Draw.Delete)); return;
                }
                Row("Площа", Ink.One(r0.Area) + " м²"); Num(r0.Yard ? "Висота огорожі, м" : "Висота, м", r0.H, 0.3, 12, v => Draw.Edit(n => Q(n).H = v), "0.00"); if (set.Type == "house") Pick("Поверх", floors.Select(z => (z.ToString(), Room.FloorName(z))).ToArray(), r0.Floor.ToString(), v => { Draw.Edit(n => Q(n).Floor = int.Parse(v)); Draw.Floor = int.Parse(v); Draw.Invalidate(); }); Text("Стіни, см", true);
                for (int i = 0; i < r0.N; i++) { int e = (r0.First + i) % r0.N; enter = () => { if (Draw.SelEdge == e && Draw.SelHole < 0) return; Draw.SelEdge = e; Draw.SelHole = -1; Draw.Invalidate(); }; Num("Стіна " + (i + 1), r0.Len(e) * 100, 10, 20000, v => { Draw.SelEdge = e; Draw.Edit(n => Q(n).Resize(e, v / 100)); }); } enter = null; Text("Номери видно на кресленні. Стіну можна потягнути, кут теж. Щоб зробити уступ, вибери стіну й натисни «Злам»."); side.Controls.Add(Btn("Повернути на 90°", Draw.Turn)); side.Controls.Add(Btn("Видалити кімнату", Draw.Delete));
            }
            if (tab == "home") HomeSide(); else if (draw) DrawSide();
            else if (room != null && checks) Problems(wide);
            else if (room != null && board) BoardSide();
            else if (room != null && tab == "work") WorkSide(new Fields { Text = (t, h, c) => Text(t, h, c), Row = Row, Num = (a, b, c, d, e, f) => Num(a, b, c, d, e, f), Pick = Pick, Field = Field, Tick = Tick, Add = c => side.Controls.Add(c) }, wide);
            else if (room != null && !plan && !walls)
            {
                if (Chart.Sel != null) { LineInfo(Chart.Sel); foreach (var g in Chart.Sel.Dots.GroupBy(d => d.Title)) Row(g.Key, g.Count() + " шт."); side.Controls.Add(Btn("Показати на плані", () => { Plan.SelLine = Chart.Sel; Plan.SelMark = null; Plan.Sel = null; WantPlan?.Invoke(); })); }
                else if (tab == "docs" && Docs.Now is Doc dc)
                {
                    DocsSide(new Fields { Text = (t, h, c) => Text(t, h, c), Row = Row, Num = (a, b, c, d, e, f) => Num(a, b, c, d, e, f), Pick = Pick, Field = Field, Tick = Tick, Add = c => side.Controls.Add(c) }, dc); 
if (dc.Id == "notes" || dc.Id == "loads") { Text("Норми в розрахунку", true); Text($"Звірено з текстом {Norm.Checked}."); foreach (var q in Norm.All) { Text($"{q.What}: {q.Value}", false, Ink.Text); Text(q.Source, false, q.Seen ? (Color?)null : Ink.Alert); } }
                }
                else
                {
                    Text("Умови мережі", true); Num("Дозволено, кВт", set.Limit, 1, 100, v => Settings(() => set.Limit = v)); Num("Одночасно, %", set.Together, 20, 100, v => Settings(() => set.Together = v));
                    Pick("Мережа", new[] { ("1", "1 фаза, 230 В"), ("3", "3 фази, 400 В") }, set.Phases.ToString(), v => Settings(() => set.Phases = int.Parse(v))); Pick("Траса", new[] { ("ceil", "Під стелею"), ("wall", "Уздовж стін"), ("floor", "По підлозі") }, set.Way, v => Settings(() => set.Way = v)); Pick("З'єднання", new[] { ("auto", "За навантаженням"), ("loop", "Шлейфом"), ("box", "Через коробки"), ("deep", "У глибоких підрозетниках"), ("star", "Зіркою від щита") }, set.Topo, v => Settings(() => set.Topo = v));
                    CordBtn("Кабель", Cords.Of(set.Brand).Name, set.Brand, false, v => Settings(() => set.Brand = v)); Pick("Прокладання", Cords.Lays.Select(q => (q.id, q.name)).ToArray(), set.LayAll ?? "", v => Settings(() => set.LayAll = v)); Pick("Жили в коробках", Catalog.Joints.Select(j => (j.id, j.name)).ToArray(), set.Joint, v => Settings(() => set.Joint = v)); Num("Петля на вводі, Ом (0 – не міряли)", set.Loop, 0, 10, v => Settings(() => set.Loop = v), "0.##"); ReserveSide(); EnergySide();
                    if (mates.Count > 0) Text("Разом із кімнатами: " + string.Join(", ", mates.Select(m => m.Title)) + ".");
                    Text("Розрахунок попередній. Перед монтажем його має перевірити електрик.", false, Ink.Alert);
                }
            }
            else if (room == null) { Text("Проєкт без кімнат", true); Text("Тут з'явиться план, фото стін і розміри. Скани приходять із телефона самі."); }
            else
            {
                var mark = walls ? Wall.Sel : Plan.SelMark; var wall = walls ? Wall.Wall : Plan.Sel; var named = room.Walls.Where(w => w.Real).ToList(); var fields = new Fields { Text = (t, h, c) => Text(t, h, c), Row = Row, Num = (a, b, c, d, e, f) => Num(a, b, c, d, e, f), Pick = Pick, Field = Field, Tick = Tick, Add = c => side.Controls.Add(c) };
                if (LayerSide(fields, mark)) { }
                else if (Plan.Tool != null && plan && mark == null) { Text(Plan.Tool, true); Text(Plan.Tool == "Світильник" ? "Клацни в кімнаті, де висітиме світильник." : Plan.Tool == Net.BoxKind ? "Клацни біля стіни або на стелі. Кабелі підуть через коробку, довжини перерахуються." : "Клацни біля стіни, де поставити. Можна кілька підряд. Esc завершує."); }
                else if (Plan.Many.Count > 1) { var many = Plan.Many.ToList(); Text($"Вибрано: {many.Count}", true); GroupPick(many); if (net.Nodes.Count > 1) { var ls = net.Lines.Where(l => !l.Feeder && l.Dots.Any(d => many.Contains(d.M))).ToList(); if (ls.Count > 0) Pick("Щит їхніх ліній", net.Nodes.Where(n => !n.Low).Select(n => (n.Id.ToString(), n.Name)).ToArray(), ls.All(l => l.Home == ls[0].Home) ? ls[0].Home.Id.ToString() : "", v => Settings(() => { foreach (var l in ls) set.Where[l.Key] = int.Parse(v); })); } side.Controls.Add(Btn("Видалити всі", () => Kill(many))); Text("Тягни будь-яку з них: рухаються всі. Shift і клацання додає або прибирає точку."); }
                else if (mark != null)
                {
                    var m = mark; var dot = net.Dots.FirstOrDefault(d => d.M == m); var k = Kind.Of(m.Kind); var line = net.LineOf(m); Text(dot?.Title ?? m.Kind, true);
                    if (m.Wall >= 0) Pick("Вид", (Kinds.Contains(m.Kind) ? Kinds : Kinds.Concat(new[] { m.Kind })).Select(x => (x, x)).ToArray(), m.Kind, v => Change(() => m.Kind = v));
                    if (k.Name == "Розетка") { Pick("Прилад", Appliance.Every.Select(a => (a.Id, a.Name)).Concat(new[] { ("+", "Свій прилад…") }).ToArray(), Appliance.Of(m.Load).Id, v => { if (v == "+") { OwnTool(null, m); return; } Change(() => { m.Load = v; m.Watts = null; }); }); if (dot?.A.Mine == true) side.Controls.Add(Btn("Змінити цей прилад", () => OwnTool(dot.A, m))); }
                    if (dot?.Light == true)
                    {
                        LampSide(fields, m);
                    }
                    else if (k.Power) Num("Потужність, Вт", dot?.W ?? 0, 0, 20000, v => Change(() => m.Watts = v));
                    if (m.Kind == "Вимикач") SwitchSide(fields, m); if (m.Kind == Net.BoxKind) BoxInfo(m); if (k.Power || m.Kind == "Вимикач") GroupPick(new List<Mark> { m });
                    if (m.Wall >= 0)
                    {
                        var w = room.Walls[m.Wall]; var rx = room.Ref(m, true); var ry = room.Ref(m, false);
                        Text("Відстань у сантиметрах від:"); string Up(string a) => char.ToUpper(a[0]) + a.Substring(1);
                        void Far(bool x, double d, double top) { Num(Up((x ? rx : ry).name), d * 100, 0, top * 100, v => Change(() => room.Away(m, x, v / 100)), "0.#"); }
                        Far(true, room.Gap(m, true), w.Length); Far(false, room.Gap(m, false), w.Height * room.Hk);
                        if (walls) Text("Жовту точку на кінці розміру перетягни туди, звідки міряти."); else if (m.Rx != "L" || m.Ry != "F") Text("Звідки міряти, видно на стіні.");
                    }
                    if (m.Wall >= 0 && !k.Power && m.Kind != "Вимикач" && m.Kind != Net.BoxKind)
                    {
                        var z = room.SizeOf(m); if (m.Kind == "Щит") { if (net.Nodes.Count > 1) { Row("Це", net.Nodes.FirstOrDefault(n => n.Id == m.Panel)?.Name ?? ""); var free = net.Nodes.Where(n => n.Dot == null || n.Id == m.Panel).ToList(); if (free.Count > 1) Pick("Який щит", free.Select(n => (n.Id.ToString(), n.Name)).ToArray(), m.Panel.ToString(), v => Change(() => m.Panel = int.Parse(v))); } Row("Корпус", $"{z.w * 1000:0} × {z.h * 1000:0} мм"); side.Controls.Add(Btn("Відкрити щит", () => { ShowPanel(m.Panel); WantBoard?.Invoke(); }, true)); }
                        else if (m.Kind == "Слабкострумова шафа") { Row("Корпус", $"{z.w * 1000:0} × {z.h * 1000:0} мм"); side.Controls.Add(Btn("Відкрити щит", () => { if (!net.Nodes.Any(n => n.Low)) Settings(() => set.LowBoard = "on"); ShowPanel(net.Nodes.First(n => n.Low).Id); WantBoard?.Invoke(); }, true)); }
                        else if (z.w >= 0.1) { Num("Ширина, см", z.w * 100, 3, 300, v => Change(() => m.Wide = v / 100)); Num("Висота, см", z.h * 100, 3, 300, v => Change(() => m.Tall = v / 100)); }
                    }
                    if (k.Name == "Розетка" || m.Kind == "Вимикач")
                    {
                        if (k.Name == "Розетка") Pick("Вид", Mounts.Sockets.Select(q => (q.id, q.name)).ToArray(), m.Sort ?? "", v => Change(() => m.Sort = v)); Pick("Монтаж", Mounts.All, m.Mount, v => Change(() => m.Mount = v)); if (m.Kind == "Вимикач") Pick("Тип", Mounts.Switches, m.Switch, v => Change(() => m.Switch = v));
                        Pick("Місць у рамці", Enumerable.Range(1, 5).Select(i => (i.ToString(), i.ToString())).ToArray(), m.Places.ToString(), v => Change(() => m.Places = int.Parse(v))); Pick("Захист", new[] { ("20", "IP20"), ("44", "IP44"), ("54", "IP54"), ("65", "IP65") }, m.Ip.ToString(), v => Change(() => m.Ip = int.Parse(v)));
                    }
                    Field("Примітка", m.Note, s => { Change(() => m.Note = s.Trim()); return true; });
                    if (dot != null && dot.W > 0) Num("Годин на добу", m.Day ?? (dot.Light ? 5 : dot.A.Day), 0, 24, v => Change(() => m.Day = v)); if (k.Power || m.Kind == "Вимикач") Tick("Розумний дім" + (m.Kind == "Вимикач" ? " (потрібен нуль)" : ""), m.Smart, v => Change(() => m.Smart = v));
                    if (k.Power) Tick("Працює без світла", m.Backup, v => Change(() => m.Backup = v));
                    if (line != null) { Row("Лінія " + line.No, line.Name); Row("Струм лінії", Net.Am(line.I)); Row("Кабель", line.Full); Row("Прокладання", line.LayText); Row("Автомат", line.Curve); }
                    var low = net.Low.FirstOrDefault(l => l.D.M == m); if (low != null) { CordOf(low.Key, low.Cord, low.Lay, 0, true, null, 0); Row("Довжина", Ink.One(low.Length) + " м"); }
                }
                else if (wall != null)
                {
                    Text($"Стіна {room.No(wall)}", true);
                    Row("За сканом", Ink.M(wall.Scan) + " м"); if (Math.Abs(wall.Length - wall.Scan) > 0.0005) Row("Зараз", Ink.M(wall.Length) + " м");
                    double holes = wall.Holes.Sum(h => h.W * wall.K * h.H * room.Hk); Row("Площа без прорізів", (wall.Length * wall.Height * room.Hk - holes).ToString("0.0").Replace('.', ',') + " м²");
                    foreach (var h in wall.Holes) Row(h.Kind == "doors" ? "Двері" : h.Kind == "windows" ? "Вікно" : "Проріз", $"{Ink.M(h.W * wall.K)} × {Ink.M(h.H * room.Hk)}");
                    Pick("Матеріал", global::Skan3D.Wall.Stuffs, wall.Stuff, v => Change(() => { wall.Stuff = v; foreach (var q in room.Marks.Where(q => q.Wall == wall.Id && (q.Mount == "con" || q.Mount == "gyp"))) q.Mount = v == "gyp" || v == "wood" ? "gyp" : "con"; })); Tick("Несуча", wall.Bearing, v => Change(() => wall.Bearing = v)); Tick("З плиткою", wall.Tile, v => Change(() => wall.Tile = v)); side.Controls.Add(Btn("Такі самі всі стіни кімнати", () => Change(() => { foreach (var w in room.Walls) { w.Stuff = wall.Stuff; foreach (var q in room.Marks.Where(q => q.Wall == w.Id && (q.Mount == "con" || q.Mount == "gyp"))) q.Mount = w.Stuff == "gyp" || w.Stuff == "wood" ? "gyp" : "con"; } }))); if (wall.Bearing && wall.Stuff == "conc") Text("Несучий бетон: горизонтальних штроб не роблять, арматуру не чіпають. Кабель веди стелею або підлогою.", false, Ink.Alert);
                    Input("Довжина за рулеткою, м", wall.Tape.HasValue ? Ink.M(wall.Tape.Value) : "", "Виправити", s => SetTape(wall, s));
                    if (wall.Tape.HasValue) side.Controls.Add(Btn("Повернути розмір скану", () => Change(() => wall.Tape = null)));
                    if (walls && Wall.Photo != null) { if (Wall.Photo.Clear < 0.98) Text($"Стіну відкрито видно на {Wall.Photo.Clear * 100:0}%. Блідіше – меблі перед нею{(Wall.Photo.Seen < 0.995 ? ", штриховка – не знято" : "")}."); }
                }
                else
                {
                    Text(room.Title, true); if (room.Area > 0) Row("Підлога", Ink.One(room.Area) + " м²"); Row("Висота", Ink.M(room.Height) + " м"); Row("Стін", named.Count.ToString()); Row("Фото", room.Photos.Count.ToString());
                    Input("Висота за рулеткою, м", room.TapeHeight.HasValue ? Ink.M(room.TapeHeight.Value) : "", "Виправити", s =>
                    {
                        if (s.Trim() == "") { Change(() => room.TapeHeight = null); return; }
                        var v = Ink.Meters(s); double was = room.Walls.Select(w => w.Height).DefaultIfEmpty(2.7).Max(); if (v == null || Math.Abs(v.Value / was - 1) > 0.3) { Say?.Invoke("Перевір висоту: вона надто відрізняється від скану"); return; }
                        Change(() => room.TapeHeight = v);
                    });
                    if (set.Type == "house" || net.Rooms.Any(q => q.Floor != 1)) Pick("Поверх", Enumerable.Range(-2, 12).Where(q => q != 0).Select(q => (q.ToString(), Room.FloorName(q))).ToArray(), room.Floor.ToString(), v => { Change(() => room.Floor = int.Parse(v)); List(); });
                    if (net?.Panel != null && room.With(net.Panel.R)) Text("Відстань від щита рахується з креслення."); else Num("Від щита сюди, м", room.Feed, 0, 200, v => Change(() => room.Feed = v)); Tick("Вологе приміщення", room.IsWet, v => Change(() => room.Wet = v));
                    if (Plan.SelLine != null) LineInfo(Plan.SelLine); else if (net.Lines.Count > 0) { Row("Груп", net.Lines.Count.ToString()); Row("Потужність", Net.Kw(net.Demand)); }
                    side.Controls.Add(Btn("Розетки й світло на один автомат", OneLine)); if (net.Suggest(room).Count is int sug && sug > 0) { side.Controls.Add(Btn($"Розставити коробки: {sug}", PutBoxes)); } Text("Клацни стіну, щоб виправити її розмір. Подвійне клацання відкриває її фото. Ctrl і клацання вибирає кілька розеток.");
                    if (room.Simple) Text("Це вимір без фото, висоту вікон від підлоги в ньому не записано. Щоб мати фото стін, скануй режимом «Приміщення».");
                    if (room.Loop == 0) Text("Стіни не утворили замкнений контур, тому площу не пораховано.", false, Ink.Alert);
                }
                if (room.Conflict > 0.01) Text($"Заміри суперечать один одному на {room.Conflict * 100:0} см. Перевір їх ще раз.", false, Ink.Alert);
                if (walls && Wall.SpotScan is var q && q.HasValue)
                {
                    var b = WallPhoto.Crop(room, wall, q.Value.x, q.Value.h, LogicalToDeviceUnits(200), out var file);
                    if (b != null) { Text("Оригінальне фото цього місця"); var pic = new PictureBox { Image = b, Size = b.Size, Cursor = Cursors.Hand, Margin = new Padding(0, 0, 0, 4) }; pic.Click += (s, e) => System.Diagnostics.Process.Start(file); side.Controls.Add(pic); Text("Клацни, щоб відкрити повністю."); }
                }
                else if (walls && mark == null) Text(Wall.Tool == "measure" ? "Проведи лінію між двома точками на стіні." : Wall.Tool != null ? $"Клацни на фото там, де {Wall.Tool.ToLower()}." : "Клацни будь-де на стіні, щоб побачити оригінальне фото цього місця.");
            }
            void HomeSide()
            {
                var p = Cur; if (p == null || shown == null) return; Text("Проєкт", true); string key = p.Key;
                Field("Назва", p.Title, v => { if (v.Trim() == "") return false; BeginInvoke(new Action(() => { if (!SetName(key, v)) Side(); })); return true; });
                if (p.Name == "") Text("Дай назву, щоб додавати сюди інші кімнати.");
                else
                {
                    Pick("Що це", Project.Types, set.Type, v => { Settings(() => set.Type = v); Cards(); }); Field("Клієнт", set.Client, v => { Settings(() => set.Client = v.Trim()); return true; }); Field("Адреса", set.Address, v => { Settings(() => set.Address = v.Trim()); return true; });
                }
                if (p.Rooms.Count == 0) { side.Controls.Add(Btn("Видалити проєкт…", () => DropProject(p.Key))); return; }
                Row("Кімнат", p.Rooms.Count.ToString()); if (p.Area > 0) Row("Площа", Ink.One(p.Area) + " м²"); if (net == null) return;
                if (net.Lines.Count > 0) { Row("Розрахункова потужність", Net.Kw(net.Demand)); Row("Груп", net.Lines.Count(l => !l.Feeder).ToString()); if (net.Problems.Count > 0) Row("Зауважень", net.Problems.Count.ToString()); }
                if (net.Lines.Count > 0) { Text(net.Nodes.Count > 1 ? "Щити" : "Щит", true); foreach (var n in net.Nodes.OrderBy(Order)) { int id = n.Id; side.Controls.Add(Btn(new string(' ', n.Depth * 3) + n.Name, () => { ShowPanel(id); WantBoard?.Invoke(); })); } }
                side.Controls.Add(Btn("Зберегти все у PDF", () => Behind("Проєкт.pdf", "PDF|*.pdf", q => q.ProjectPdf()), true)); side.Controls.Add(Btn("Реквізити фірми…", AskFirm)); side.Controls.Add(Btn("Видалити проєкт…", () => DropProject(p.Key))); if (p.Name != "" && set.Type == "house") Text("Поверх кімнати вибери правою кнопкою на картці.");
            }
            void LowAsk() { if (!net.Nodes.Any(z => z.Low)) side.Controls.Add(Btn("Додати слабкострумовий щит", () => { Settings(() => set.LowBoard = "on"); ShowPanel(net.Nodes.First(z => z.Low).Id); Say?.Invoke("Щит зібрано за тим, що стоїть на плані: інтернет, ТВ, камери, датчики"); })); if (set.Reserve == "none") side.Controls.Add(Btn("Додати резерв живлення", () => { Settings(() => set.Reserve = "inv"); ShowPanel(net.Nodes.First(z => z.Res).Id); })); }
            void EnergySide()
            {
                var en = new Energy(net); Text("Енергія за добу", true); var day = new DayView(en, Energy.Mask(set), net.Backed?.Inv == true || net.Backed?.Station == true, v => Settings(() => set.Outage = v)) { Width = wide, Height = (int)(Ink.Row(this) * 2.3), Font = Font, Margin = new Padding(0, 0, 0, 4) }; side.Controls.Add(day); var now = Energy.Mask(set);
                Pick("Відключення", Energy.Plans.Select(q => (q.mask, q.name)).Concat(Energy.Plans.Any(q => q.mask == now) ? new (string, string)[0] : new[] { (now, "Свій графік") }).ToArray(), now, v => Settings(() => set.Outage = v)); Text("Темне – світла немає, стовпчики – заряд. Клацай години або веди мишею."); foreach (var q in en.Rows(net)) Row(q.what, q.value); if (en.Empty > 0 && en.Dark > 0 && net.Backed != null) Text($"За такого графіка резерв не дотягує {en.Empty} год на добу: треба більше ємності або швидший заряд.", false, Ink.Alert);
                if (en.Top.Count > 0) Text("Найбільше беруть: " + string.Join(", ", en.Top.Select(q => $"{q.name.ToLower()} {Ink.One(q.kwh)} кВт·год")) + "."); Num("Ціна кВт·год, грн", set.Tariff, 0, 100, v => Settings(() => set.Tariff = v), "0.##");
            }
            void ReserveSide()
            {
                Text("Резервне живлення", true); Pick("Від чого", new[] { ("none", "Без резерву"), ("inv", "Інвертор з батареєю"), ("sta", "Зарядна станція"), ("gen", "Генератор"), ("both", "Інвертор і генератор") }, set.Reserve, v => Settings(() => set.Reserve = v)); var r = net.Backed;
                if (r == null) { Text(net.Backup > 0 ? $"Позначено на плані: {Net.Kw(net.Backup)}. Вибери, від чого їх живити, і програма збере щит резерву." : "Познач на плані, що має працювати без світла, і вибери джерело."); return; }
                if (r.Inv)
                {
                    Num("Годин роботи", set.Hours, 0.5, 72, v => Settings(() => set.Hours = v)); Pick("Батарея", new[] { ("lfp", "LiFePO₄"), ("agm", "AGM або GEL") }, set.Chem, v => Settings(() => set.Chem = v)); Pick("Напруга", new[] { ("12", "12 В"), ("24", "24 В"), ("48", "48 В") }, set.BatV.ToString("0"), v => Settings(() => set.BatV = int.Parse(v)));
                    Num("Інвертор, Вт", r.InvW, 0, 50000, v => Settings(() => set.InvW = v), "0"); Num("Ємність, кВт·год", r.Kwh, 0, 200, v => Settings(() => set.BatKwh = v)); Num("Струм заряду, А", r.ChargeA, 0, 300, v => Settings(() => set.ChargeA = v), "0"); Num("Кабель до батареї, м", set.DcLen, 0.3, 10, v => Settings(() => set.DcLen = v));
                }
                if (r.Station) { Num("Годин роботи", set.Hours, 0.5, 72, v => Settings(() => set.Hours = v)); Num("Ємність, кВт·год", r.Kwh, 0, 200, v => Settings(() => set.BatKwh = v)); } if (r.Gen) { Num(r.Station ? "Вихід станції, Вт" : "Генератор, Вт", r.GenW, 0, 50000, v => Settings(() => set.GenW = v), "0"); Pick("Перемикання", new[] { ("0", "Вручну, I-0-II"), ("1", "Само, АВР") }, set.AutoSwitch ? "1" : "0", v => Settings(() => set.AutoSwitch = v == "1")); }
                Text("Потужність, ємність і струм програма підбирає сама. Введи своє число або 0, щоб знову рахувала вона."); foreach (var q in r.Rows(set)) Row(q.what, q.value); foreach (var t in r.Notes(set)) Text(t, false, Ink.Alert);
                if (tab != "board") side.Controls.Add(Btn("Відкрити щит резерву", () => { ShowPanel(net.Nodes.First(n => n.Res).Id); WantBoard?.Invoke(); }, true)); Text("Пусковий струм узято типовий, точний – у паспорті приладу. Коли працює батарея, нуль і землю має з'єднати сам інвертор: перевір це в його інструкції.");
            }
            void Node()
            {
                var n = net.Cur; if (net.Nodes.Count < 2) { side.Controls.Add(Btn("Додати ще один щит", AddPanel)); LowAsk(); return; }
                Text(n.Name, true); Field("Назва", n.Name, v => { v = v.Trim(); if (v == "") return false; Settings(() => { if (n.Def == null) set.Main = v; else { var d = set.Panels.First(q => q.Id == n.Id); d.Name = v; } }); return true; });
                if (n.Def != null)
                {
                    Pick("Живиться від", net.Nodes.Where(q => !q.Under(n) && !q.Low).Select(q => (q.Id.ToString(), q.Name)).ToArray(), n.Parent.Id.ToString(), v => Settings(() => set.Panels.First(q => q.Id == n.Id).Parent = int.Parse(v)));
                    if (n.Dot == null) { Num("Кабель до нього, м", n.Def.Far, 0.5, 300, v => Settings(() => set.Panels.First(q => q.Id == n.Id).Far = v)); Text("Постав щит на плані: тоді довжина порахується сама."); }
                    Row("Живлення", n.Feeder.Curve); Row("Кабель", $"{n.Feeder.Cable}, {Ink.One(n.Feeder.Length)} м"); Row("Втрата до щита", Ink.One(n.Up) + "%");
                }
                Row("Потужність", Net.Kw(n.Demand)); Row("Струм", Net.Am(n.Current)); if (n.Low) { Row("Кабелів", net.Low.Count.ToString()); Row("Споживання", Net.Kw(n.Extra)); } else side.Controls.Add(Btn("Які лінії тут…", AskLines)); side.Controls.Add(Btn("Додати ще один щит", AddPanel)); LowAsk(); if (n.Def != null) side.Controls.Add(Btn("Прибрати цей щит", DropPanel));
            }
            void BoardSide()
            {
                if (Board.Live != null) { LiveSide(Board.Live); return; }
                if (Board.Whole) { Text("Усі щити", true); Text("Клацни щит, щоб його відкрити."); foreach (var q in net.Nodes) { Row(q.Name, $"{Net.Kw(q.Demand)}"); } side.Controls.Add(Btn("Додати ще один щит", AddPanel)); return; }
                var b = net.Board.Spec; var m = Board.SelMod; var w = Board.SelWire;
                if (Board.Many.Count > 1) { Text($"Вибрано модулів: {Board.Many.Count}", true); Text("Тягни будь-який: рухаються всі. Стрілки зсувають точно."); side.Controls.Add(Btn("Прибрати всі", DropBoard)); return; }
                if (m != null)
                {
                    int id = m.Id; Mod X(BoardSpec q) => q.Mods.First(z => z.Id == id); var l = net.Lines.FirstOrDefault(z => z.Key == m.Line); Text(l?.Name ?? m.K.Name, true); Row("Модуль", m.K.Short + $", {m.K.W} мод.");
                    if (m.K.What != "") Text(m.K.What + "."); if (m.K.Serves) Pick("Лінія", new[] { ("", "Резерв") }.Concat(net.Cur.Lines.Select(z => (z.Key, z.No + ". " + z.Name))).ToArray(), l?.Key ?? "", v => EditBoard(q => { foreach (var o in q.Mods) if (v != "" && o.Line == v) o.Line = ""; X(q).Line = v; }));
                    if (m.K.Bar) { string two = m.Kind.Substring(0, 2); Pick("Довжина", new[] { 2, 4, 6, 8 }.Select(z => (two + z, $"{z} модулів, {2 * z} отворів")).ToArray(), m.Kind, v => { int ww = ModKind.Of(v).W; var at = b.Free(ww, m.Rail, m.Pos, id) ?? b.Free(ww, -1, 0, id); if (at == null) { Say?.Invoke("Немає місця для такої шини"); Side(); return; } EditBoard(q => { var z = X(q); z.Kind = v; z.Rail = at.Value.rail; z.Pos = at.Value.pos; q.Wires.RemoveAll(y => new[] { y.A, y.B }.Any(n => BoardNet.ModOf(n) == id && !z.K.Terms.Any(t => t.Id == BoardNet.TermOf(n)))); }); }); Row("Зайнято отворів", b.Wires.Count(z => BoardNet.ModOf(z.A) == id || BoardNet.ModOf(z.B) == id) + " з " + m.K.Terms.Length); Text("Усі отвори з'єднані між собою. Клацни отвір, потім потрібну клему."); return; }
                    if (m.A > 0 && m.K.Unit == "А") Pick("Номінал", (m.K.Rates ?? new[] { 6, 10, 16, 20, 25, 32, 40, 50, 63, 80 }).Concat(new[] { m.A }).Distinct().OrderBy(z => z).Select(z => (z.ToString(), z + " А")).ToArray(), m.A.ToString(), v => EditBoard(q => X(q).A = int.Parse(v)));
                    if (m.K.Breaks && m.Kind != "fuse") Pick("Характеристика", new[] { ("", "Як заведено"), ("B", "B: світло, довгі лінії"), ("C", "C: звичайна"), ("D", "D: двигуни, компресори") }, m.Curve ?? "", v => EditBoard(q => X(q).Curve = v == "" ? null : v));
                    if (m.K.Rcd) { Pick("Струм витоку", new[] { 10, 30, 100, 300 }.Select(z => (z.ToString(), z + " мА")).ToArray(), (m.Leak > 0 ? m.Leak : 30).ToString(), v => EditBoard(q => X(q).Leak = int.Parse(v))); Pick("Тип", new[] { ("", "Не вказано"), ("AC", "AC: лише змінний струм"), ("A", "A: техніка з електронікою"), ("F", "F: інверторні двигуни"), ("B", "B: зарядка авто, СЕС"), ("S", "S: із затримкою, на ввід") }, m.Type ?? "", v => EditBoard(q => X(q).Type = v == "" ? null : v)); if (m.Leak > 30) Text("Більше 30 мА – це захист від пожежі, а не від ураження струмом."); }
                    if (m.K.Psu) Num("Потужність, Вт", m.A, 1, 2000, v => EditBoard(q => X(q).A = (int)v), "0"); if (m.K.Psu) Pick("Напруга", new[] { ("12", "12 В"), ("24", "24 В"), ("48", "48 В") }, (m.Volt > 0 ? m.Volt : 12).ToString(), v => EditBoard(q => X(q).Volt = int.Parse(v)));
                    if (!m.K.Serves || m.Line == "") Field("Підпис", m.Note ?? "", v => { EditBoard(q => X(q).Note = v.Trim() == "" ? null : v.Trim()); return true; });
                    foreach (var t in m.K.Terms.Where(t => m.K.Terms.Length <= 12 || b.Wires.Any(z => z.Has($"m{id}:{t.Id}")))) { var to = b.Wires.Where(z => z.Has($"m{id}:{t.Id}")).Select(z => Board.Title(z.Other($"m{id}:{t.Id}"))).ToArray(); Text($"Клема {BoardNet.TermName(m, t.Id)}: {(to.Length == 0 ? "порожня" : string.Join("; ", to))}", false, to.Length == 0 && m.K.Must(t) ? Ink.Alert : (Color?)null); }
                    if (l != null) LineInfo(l); return;
                }
                if (w?.Comb == true)
                {
                    var ids = b.Under(w); var all = b.CombOf(w); int id = w.Id; Text("Гребінка", true); Row("Полюси", w.Bar > 0 ? "Три фази" : all.Any(z => z.Pole == "N") ? "Фаза й нуль" : "Фаза"); Row("Довжина", $"{ids.Sum(z => z.K.W)} модулів"); var span = w.Bar > 0 ? b.Solid(ids[0]) : b.Row(ids[0]); span = span.Where(z => z.Pos >= ids[0].Pos).ToList(); int min = w.Bar > 0 ? 4 : 2;
                    if (span.Count > min) Num("Скільки апаратів", w.Bar > 0 ? ids.Last().Pos - ids[0].Pos + 1 : ids.Count, min, span.Count, v => EditBoard(q => q.Resize(q.Wires.First(z => z.Id == id), span[0].Id, span[(int)v - 1].Id)), "0");
                    foreach (var z in ids) Text(net.Board.NameOf(z)); Text(w.Bar > 0 ? "Автомати чергуються: L1, L2, L3. Підведи по одному проводу до перших трьох." : "Одна шина замість перемичок. Живлення заходить в один із модулів."); Text("Потягни гребінку за край, щоб змінити довжину."); return;
                }
                if (w != null)
                {
                    int id = w.Id; bool inner = BoardNet.ModOf(w.A) != 0 && BoardNet.ModOf(w.B) != 0 || w.A.StartsWith("b:") && BoardNet.ModOf(w.B) != 0 || w.B.StartsWith("b:") && BoardNet.ModOf(w.A) != 0; Text(w.Pole == "L" ? "Фазний провід" : w.Pole == "N" ? "Нульовий провід" : w.Pole == "PE" ? "Провід заземлення" : w.Pole == "V+" ? "Плюс живлення" : w.Pole == "V-" ? "Мінус живлення" : w.Pole == "D" ? "Кабель мережі" : w.Pole == "C" ? "Телевізійний кабель" : w.Pole == "F" ? "Оптика" : "Сигнальний кабель", true); foreach (bool a in new[] { true, false })
                    {
                        bool first = a; string at = a ? w.A : w.B, site = BoardSpec.Site(at); var all = Board.Ends(w.Pole); var sites = all.Select(BoardSpec.Site).Distinct().ToList(); string Name(string z) { var n = all.First(q => BoardSpec.Site(q) == z); if (BoardNet.ModOf(n) != 0) return net.Board.NameOf(b.Mods.First(q => q.Id == BoardNet.ModOf(n))); var c = net.Board.Code(n); c = c.Substring(0, c.LastIndexOf(':')); return z.StartsWith("b:") ? "Шина " + c : c; }
                        Pick(a ? "Звідки" : "Куди", sites.Select(z => (z, Name(z))).ToArray(), site, v => { var own = all.Where(q => BoardSpec.Site(q) == v).ToList(); Rewire(id, first, own.FirstOrDefault(q => b.Load(q) == 0) ?? own.FirstOrDefault(q => b.Load(q) < b.Limit(q)) ?? own[0]); });
                        var terms = all.Where(q => BoardSpec.Site(q) == site).ToList(); string Busy(string q) { if (q == at) return ""; var w2 = b.Wires.FirstOrDefault(x => !x.Comb && x.Has(q)); return w2 != null ? " – зайнято: " + net.Board.Code(w2.Other(q)) : b.Load(q) > 0 ? " – гребінка" : " – вільно"; }
                        if (terms.Count > 1) Pick("Клема", terms.Select(q => (q, net.Board.Code(q).Substring(net.Board.Code(q).LastIndexOf(':') + 1) + Busy(q))).ToArray(), at, v => Rewire(id, first, v)); else Row("Клема", net.Board.Code(at).Substring(net.Board.Code(at).LastIndexOf(':') + 1));
                    }
                    if (w.Pole == "D" || w.Pole == "C" || w.Pole == "F") Row("Кабель", w.Pole == "D" ? "Cat 6" : w.Pole == "C" ? "RG-6" : "оптичний"); else if (inner) { Pick("Переріз", new[] { 0.22, 0.5, 0.75, 1.0, 1.5, 2.5, 4, 6, 10, 16 }.Select(z => (z.ToString(System.Globalization.CultureInfo.InvariantCulture), Net.Mm(z))).ToArray(), w.S.ToString(System.Globalization.CultureInfo.InvariantCulture), v => EditBoard(q => q.Wires.First(z => z.Id == id).S = Ink.Number(v).Value)); Pick("Жила", new[] { ("1", "Багатожильна"), ("0", "Моножила") }, w.Flex ? "1" : "0", v => EditBoard(q => q.Wires.First(z => z.Id == id).Flex = v == "1")); if (w.Flex) Text("На кінцях потрібні наконечники НШВІ. Їх додано в специфікацію."); } else Row("Переріз", Net.Mm(w.S));
                    Text(w.Via == null ? "Потягни за відрізок, щоб прокласти по-своєму, або за клему, щоб перепідключити." : "Прокладено вручну, програма цей шлях не змінює."); if (w.Via != null) side.Controls.Add(Btn("Автоматичний шлях", () => EditBoard(q => q.Wires.First(z => z.Id == id).Via = null))); side.Controls.Add(Btn("Від'єднати", DropBoard)); return;
                }
                if (Board.SelLine != null && net.Lines.FirstOrDefault(z => z.Key == Board.SelLine) is Line sl) { LineInfo(sl); return; }
                if (net.Cur.Res) ReserveSide(); if (net.Nodes.Count > 1) Node(); Text("Корпус щита", true); int busy = b.Mods.Sum(z => z.K.W); void Fits(Action<BoardSpec> a) { var t = Net.Parse(Net.Text(new NetSettings { Board = b })).Board; a(t); if (t.Mods.Any(z => z.Rail >= t.Rails || z.Pos + z.K.W > t.Per)) { Say?.Invoke("Спершу звільни місце: модулі не вмістяться"); Side(); return; } if (Spec0.Manual) EditBoard(a); else Settings(() => a(Spec0)); }
                Pick("Монтаж", new[] { ("in", "Вбудований"), ("out", "Накладний") }, b.Mount, v => Fits(q => q.Mount = v)); Pick("DIN-рейок", Enumerable.Range(1, 6).Select(z => (z.ToString(), z.ToString())).ToArray(), b.Rails.ToString(), v => Fits(q => q.Rails = int.Parse(v))); Pick("На рейці", new[] { 8, 12, 18, 24 }.Select(z => (z.ToString(), z + " модулів")).ToArray(), b.Per.ToString(), v => { if (!Spec0.Manual) Settings(() => { Spec0.Per = int.Parse(v); Spec0.Rails = 0; }); else Fits(q => q.Per = int.Parse(v)); });
                Num("Глибина, мм", b.Depth, 50, 400, v => Fits(q => q.Depth = (int)v), "0"); if (b.Mount == "in") Num("Стіна, мм", b.WallT, 50, 800, v => Fits(q => q.WallT = (int)v), "0"); Pick("Матеріал", new[] { ("plastic", "Пластик"), ("metal", "Метал") }, b.Mat, v => Fits(q => { q.Mat = v; q.Earths = null; if (q.Manual) foreach (var e in new[] { "body", "door" }) { bool on = q.EarthKeys.Contains(e); q.Earth(e, on, BoardNet.Section(net.Cur.Main)); q.Earths = null; } })); Pick("Захист", new[] { ("30", "IP30"), ("40", "IP40"), ("54", "IP54"), ("65", "IP65") }, b.Ip.ToString(), v => Fits(q => q.Ip = int.Parse(v)));
                var cab = Board.Cables0(); if (cab.Count > 0) { var ups = new[] { ("1", "Зверху"), ("0", "Знизу") }; Pick("Ввід", ups, b.OnTop("in") ? "1" : "0", v => Side0(q => q == "in", v == "1")); var rest = cab.Where(q => q.key != "in" && !q.key.StartsWith("e:")).ToList(); if (rest.Count > 0) { Pick("Кабелі ліній", ups, rest.All(q => q.top) ? "1" : rest.All(q => !q.top) ? "0" : "", v => Side0(q => q != "in" && !q.StartsWith("e:"), v == "1")); Text("Окремий кабель потягни за його номер: угору, вниз або вбік."); } }
                var places = new[] { ("0", "Угорі") }.Concat(Enumerable.Range(1, Math.Max(0, b.Rails - 1)).Select(z => (z.ToString(), "Під рейкою " + z))).Concat(new[] { ("-1", "Унизу") }).ToArray(); string At0(int z) => z >= b.Rails ? "-1" : z.ToString(); Pick("Шини N", places, At0(b.NAt), v => Settings(() => Spec0.PutBus(-1, int.Parse(v), !Spec0.PeFirst))); Pick("Шина PE", places, At0(b.PeAt), v => Settings(() => Spec0.PutBus(-2, int.Parse(v), Spec0.PeFirst))); foreach (var q in Enumerable.Range(0, net.Board.Buses).Select(i => "N" + i).Concat(new[] { "PE" })) { string bus = q; int used = b.UsedHoles(bus), now0 = b.HolesOf(bus); Pick($"Отворів {(bus == "N0" ? "N" : bus)}", BoardSpec.BusSizes.Concat(new[] { now0 }).Distinct().OrderBy(z => z).Where(z => z >= used).Select(z => (z.ToString(), $"{z}, вільно {z - used}")).ToArray(), now0.ToString(), v => { int z = int.Parse(v); if (Spec0.Manual) EditBoard(x => x.Holes[bus] = z); else Settings(() => { if (Spec0.Holes == null) Spec0.Holes = new Dictionary<string, int>(); Spec0.Holes[bus] = z; }); }); }
                Text("Заземлення за межі щита:"); foreach (var e in BoardSpec.Earthing) { string id = e.id; bool on = b.EarthKeys.Contains(id), wired = b.Wires.Any(z => z.Has($"e:{id}:PE")); Tick(e.name, on, v => Settings(() => Spec0.Earth(id, v, BoardNet.Section(net.Cur.Main)))); if (on && !wired) side.Controls.Add(Btn("Під'єднати до шини PE", () => Settings(() => Spec0.Earth(id, true, BoardNet.Section(net.Cur.Main))))); }
                Row("Зайнято", $"{busy} з {b.Rails * b.Per} модулів"); Row("Розмір", $"{b.Width * 1000:0} × {b.High * 1000:0} мм");
                if (Spec0.Manual) { Text("Щит змінено вручну."); if (b.Wires.Any(z => z.Via != null)) side.Controls.Add(Btn("Усі проводи – автоматично", () => EditBoard(q => { foreach (var z in q.Wires) z.Via = null; }))); side.Controls.Add(Btn("Зібрати автоматично", () => { if (MessageBox.Show(FindForm(), "Зібрати щит наново? Твої модулі й проводи заміняться. Повернути їх можна кнопкою «Скасувати».", "Щит", MessageBoxButtons.OKCancel) == DialogResult.OK) Settings(() => Spec0.Manual = false); })); } else Text("Щит зібрано автоматично. Клацни клему, потім іншу – з'явиться провід. Проводи й модулі можна перетягувати.");
                var bad = net.Board.Problems; Text(bad.Count == 0 ? "Перевірка" : $"Зауваження: {bad.Count}", true); if (bad.Count == 0 && (net.Cur.Lines.Count > 0 || net.Cur.Low)) side.Controls.Add(new Label { Text = "З'єднання в порядку.", AutoSize = true, MinimumSize = new Size(wide, 0), Padding = new Padding(8), ForeColor = Ink.GoodText, BackColor = Ink.Good });
                foreach (var q in bad) { var what = q.what; var t = new Label { Text = q.text, AutoSize = true, MaximumSize = new Size(wide, 0), MinimumSize = new Size(wide, 0), Padding = new Padding(8), Margin = new Padding(0, 0, 0, 6), ForeColor = Ink.Dark ? Color.FromArgb(255, 207, 189) : Color.FromArgb(124, 42, 18), BackColor = Ink.Bad, Cursor = Cursors.Hand }; t.Click += (s, e) => { if (what == null) return; Board.SelMod = what[0] == 'm' ? b.Mods.FirstOrDefault(z => "m" + z.Id == what) : null; Board.SelWire = what[0] == 'w' ? b.Wires.FirstOrDefault(z => "w" + z.Id == what) : null; Board.SelLine = what[0] == 'k' ? what.Substring(2) : null; Board.Stale(); BeginInvoke(new Action(Side)); }; side.Controls.Add(t); }
                if (net.Nodes.Count < 2) Node(); Text("Розташування клем типове: у твоєї моделі реле чи УЗІП воно може бути іншим.");
            }
            Mark0(1); side.ResumeLayout(); Mark0(2); side.AutoScroll = false; side.AutoScroll = true; Ink.Bars(side); Ink.Hold(side, false); Mark0(3);
        }

        public event Action WantPlan;
        void Heads()
        {
            Clear(heads); heads.Visible = room != null && (plan || walls); if (!heads.Visible) return; int n = net.Problems.Count;
            heads.Controls.Add(Btn("Властивості", () => { checks = false; Side(); }, !checks)); heads.Controls.Add(Btn(n > 0 ? $"Перевірка: {n}" : "Перевірка", () => { checks = true; Side(); }, checks));
        }
        public void ShowChecks() { checks = true; Fresh(); Side(); }
        void Problems(int wide)
        {
            if (net.Problems.Count == 0) side.Controls.Add(new Label { Text = "Усе гаразд: зауважень немає.", AutoSize = true, MinimumSize = new Size(wide, 0), Padding = new Padding(8), ForeColor = Ink.GoodText, BackColor = Ink.Good });
            foreach (var p in net.Problems)
            {
                var q = p; var l = new Label { Text = p.text, AutoSize = true, MaximumSize = new Size(wide, 0), MinimumSize = new Size(wide, 0), Padding = new Padding(8), Margin = new Padding(0, 0, 0, 6), ForeColor = Ink.Dark ? Color.FromArgb(255, 207, 189) : Color.FromArgb(124, 42, 18), BackColor = Ink.Bad, Cursor = Cursors.Hand };
                l.Click += (s, e) => { Plan.SelLine = q.line; if (q.dot != null && q.dot.R == room) { Plan.SelMark = q.dot.M; Plan.Sel = q.dot.M.Wall < 0 ? null : room.Walls[q.dot.M.Wall]; } checks = false; WantPlan?.Invoke(); }; side.Controls.Add(l);
            }
        }

        void SetTape(Wall w, string s)
        {
            var v = Ink.Meters(s);
            if (v == null || Math.Abs(v.Value / w.Scan - 1) > 0.3) { Say?.Invoke("Перевір число: воно надто відрізняється від скану"); return; }
            double was = w.Length; Change(() => w.Tape = v); Say?.Invoke($"План виправлено: стіна {(v.Value >= was ? "+" : "")}{(v.Value - was) * 100:0.#} см");
        }

        void Rename() { string n = room.Name ?? ""; int c = -1; if (!AskGroup("Назва кімнати", ref n, ref c, false)) return; Change(() => room.Name = n); Reload(); }

        // MARK: файли

        void Export(string name, string filter, Action<string> write)
        {
            using (var d = new SaveFileDialog { FileName = Client.Safe(room.Title) + " " + name, Filter = filter, InitialDirectory = room.Folder })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { write(d.FileName); Say?.Invoke("Збережено: " + Path.GetFileName(d.FileName)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.ExternalException) { Say?.Invoke("Не збережено: " + e.Message); }
        }

        /// Аркуш A4 у світлій темі, хоч би яка була на екрані.
/// Креслення на аркуші A4: рамка, основний напис і, якщо є, пояснення праворуч.
        Bitmap Sheet(string title, string note, Action<Graphics, RectangleF> draw, Action<Graphics, RectangleF> legend = null)
        {
            const int W = 2339, H = 1654; const float X0 = 120, Y0 = 40, X1 = W - 40, Y1 = H - 40, SH = 168, SW = 1390, LW = 500; var b = new Bitmap(W, H, PixelFormat.Format24bppRgb); bool dark = Ink.Dark; float scale = Ink.Scale; Ink.Use(false); Ink.Scale = 1;
            try
            {
                b.SetResolution(96, 96); var spots = new List<Spot>(); b.Tag = spots; using (var g = Graphics.FromImage(b)) using (var bold = new Font("Segoe UI Semibold", 23, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 21, GraphicsUnit.Pixel)) using (var small = new Font("Segoe UI", 18, GraphicsUnit.Pixel)) using (var pen = new Pen(Color.FromArgb(29, 43, 43), 3)) using (var thin = new Pen(Color.FromArgb(29, 43, 43), 1.5f)) using (var ink = new SolidBrush(Color.FromArgb(29, 43, 43))) using (var soft = new SolidBrush(Color.FromArgb(93, 109, 106)))
                {
                    g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; float w = X1 - X0 - 20 - (legend != null ? LW : 0), h = Y1 - Y0 - SH - 20; g.TranslateTransform(X0 + 10, Y0 + 10); draw(g, new RectangleF(60, 40, w - 120, h - 40)); g.ResetTransform(); g.ResetClip(); if (legend != null) legend(g, new RectangleF(X1 - LW, Y0 + 24, LW - 24, h - 30));
                    g.DrawRectangle(pen, X0, Y0, X1 - X0, Y1 - Y0); float sx = X1 - SW, sy = Y1 - SH; g.FillRectangle(Brushes.White, sx, sy, SW, SH); g.DrawRectangle(pen, sx, sy, SW, SH); g.DrawString(note, small, soft, new RectangleF(X0 + 16, sy + 8, sx - X0 - 30, SH - 12)); float c = SH / 4;
                    void Cell(float x, float y, float cw, float ch, string t, Font q = null, Brush k = null) { g.DrawRectangle(thin, sx + x, sy + y, cw, ch); if (t != null) { var s0 = Papers.Value(g, t, q ?? small, k ?? ink, new RectangleF(sx + x + 7, sy + y + (ch < 50 ? 8 : 9), cw - 10, ch - 8)); if (s0 != null) spots.Add(s0); } }
                    string me = Firm.Me.Person, day = DateTime.Now.ToString("dd.MM.yy"); string[] who = { "Розробив", "Перевірив", "Затвердив" }; Cell(0, 0, 130, c, "Посада", small, soft); Cell(130, 0, 190, c, "Прізвище", small, soft); Cell(320, 0, 110, c, "Підпис", small, soft); Cell(430, 0, 100, c, "Дата", small, soft); for (int i = 0; i < 3; i++) { Cell(0, c * (i + 1), 130, c, who[i], small, soft); Cell(130, c * (i + 1), 190, c, i == 0 ? me : ""); Cell(320, c * (i + 1), 110, c, ""); Cell(430, c * (i + 1), 100, c, i == 0 ? day : ""); }
                    Cell(530, 0, 500, 2 * c, null); g.DrawString(Cur?.Title ?? room.Title, bold, ink, new RectangleF(sx + 538, sy + 8, 484, 34), new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter }); var at = Papers.Value(g, Inlay.Of("address", set.Address, "впиши адресу"), small, ink, new RectangleF(sx + 538, sy + 46, 484, 34)); if (at != null) spots.Add(at); Cell(530, 2 * c, 500, 2 * c, title, bold);
                    Cell(1030, 0, 360, c, Inlay.Of("pn", ProjectNo, "")); Cell(1030, c, 360, c, Firm.Me.Name == "" ? "VOLTUM" : Firm.Me.Name); for (int i = 0; i < 3; i++) { Cell(1030 + 120 * i, 2 * c, 120, c, new[] { "Стадія", "Аркуш", "Аркушів" }[i], small, soft); Cell(1030 + 120 * i, 3 * c, 120, c, i == 0 ? "РП" : ""); }
                }
            }
            finally { Ink.Use(dark); Ink.Scale = scale; }
            return b;
        }
        const string Draft = "Попередній розрахунок: перед монтажем його має перевірити електрик.";
        public Bitmap PlanImage(bool cables, Room of = null)
        {
            var r = of ?? room; return Sheet(r.Title + (cables ? ". Електрика" : ". План"), cables ? $"Траси: {(set.Way == "ceil" ? "під стелею" : set.Way == "wall" ? "уздовж стін" : "по підлозі")}. Цифра біля розетки – номер групи. {Draft}" : $"Площа {Ink.One(r.Area)} м². Висота {Ink.M(r.Height)} м. Розміри в метрах, ✓ – перевірено рулеткою. Решта за сканом телефона.", (g, box) =>
            {
                using (var v = new PlanView { Room = r, Net = cables ? net : null, Size = new Size((int)box.Width + 120, (int)box.Height + 40), Boost = 2.4f, ShowDims = !cables, ShowPower = cables, ShowLight = cables, ShowLow = cables }) v.Draw(g);
            });
        }
        /// Увесь проєкт: плани, розрахунки, щити, журнали й специфікація.
        public byte[] ProjectPdf() => PackPdf(PackOf("work").Where(d => d.Id != "labels").Select(d => d.Id));

        /// Аркуші A4 картинками: відкриваються будь-де й друкуються.
        public static byte[] Pdf(params Bitmap[] pages)
        {
            var o = new MemoryStream(); var at = new List<long>(); void S(string s) { var x = Encoding.ASCII.GetBytes(s); o.Write(x, 0, x.Length); } void Obj(string s) { at.Add(o.Position); S($"{at.Count} 0 obj\n{s}\nendobj\n"); }
            S("%PDF-1.4\n"); Obj("<</Type/Catalog/Pages 2 0 R>>"); Obj($"<</Type/Pages/Kids[{string.Join(" ", pages.Select((p, i) => $"{3 + i * 3} 0 R"))}]/Count {pages.Length}>>"); const string d = "q 842 0 0 595 0 0 cm /P Do Q";
            for (int i = 0; i < pages.Length; i++)
            {
                byte[] jpg; int bw = pages[i].Width, bh = pages[i].Height; using (var b = pages[i]) using (var m = new MemoryStream()) using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L); b.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); jpg = m.ToArray(); }
                int n = 3 + i * 3; Obj($"<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Resources<</XObject<</P {n + 1} 0 R>>>>/Contents {n + 2} 0 R>>");
                at.Add(o.Position); S($"{n + 1} 0 obj\n<</Type/XObject/Subtype/Image/Width {bw}/Height {bh}/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length {jpg.Length}>>\nstream\n"); o.Write(jpg, 0, jpg.Length); S("\nendstream\nendobj\n"); Obj($"<</Length {d.Length}>>\nstream\n{d}\nendstream");
            }
            long x0 = o.Position; S($"xref\n0 {at.Count + 1}\n0000000000 65535 f \n"); foreach (var p in at) S($"{p:0000000000} 00000 n \n"); S($"trailer\n<</Size {at.Count + 1}/Root 1 0 R>>\nstartxref\n{x0}\n%%EOF\n"); return o.ToArray();
        }

        public string Report()
        {
            var o = new StringBuilder(room.Title + "\r\n"); if (room.Area > 0) o.AppendLine($"Підлога {Ink.One(room.Area)} м²"); o.AppendLine($"Висота {Ink.M(room.Height)} м{(room.TapeHeight.HasValue ? ", рулетка" : "")}\r\n"); 
            foreach (var w in room.Walls.Where(w => w.Real).OrderBy(room.No))
            {
                o.AppendLine($"Стіна {room.No(w)}: {Ink.M(w.Length)} м{(w.Tape.HasValue ? ", рулетка" : ", скан")}"); foreach (var h in w.Holes) o.AppendLine($"  {(h.Kind == "doors" ? "двері" : h.Kind == "windows" ? "вікно" : "проріз")} {Ink.M(h.W * w.K)} × {Ink.M(h.H * room.Hk)} м, від кута {Ink.M(h.X * w.K)} м, від підлоги {Ink.M(h.Bottom * room.Hk)} м");
                foreach (var m in room.Marks.Where(m => m.Wall == w.Id)) o.AppendLine($"  {m.Kind}: від кута {Ink.M(m.X * w.K)} м, від підлоги {Ink.M(m.Y * room.Hk)} м{(m.Note == "" ? "" : ". " + m.Note)}");
            }
            return o.ToString();
        }
    }
}
