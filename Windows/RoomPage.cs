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
    class RoomPage : UserControl
    {
        static readonly string[] Kinds = Kind.All.Select(k => k.Name).Where(n => n != "Світильник").ToArray();
        public readonly PlanView Plan = new PlanView { Dock = DockStyle.Fill };
        public readonly WallView Wall = new WallView { Dock = DockStyle.Fill, Visible = false };
        public readonly NetView Chart = new NetView { Dock = DockStyle.Fill, Visible = false };
        public readonly BoardView Board = new BoardView { Dock = DockStyle.Fill, Visible = false };
        readonly Gallery home = new Gallery { Dock = DockStyle.Fill, Visible = false };
        readonly ComboBox rooms = new Pick { Width = 240 };
        readonly FlowLayoutPanel top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10, 8, 6, 2), BackColor = Ink.Paper }, tools = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
        readonly TableLayoutPanel side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 8), AutoScroll = true };
        readonly Dictionary<string, WallPhoto> photos = new Dictionary<string, WallPhoto>(); readonly HashSet<string> busy = new HashSet<string>();
        readonly List<(string folder, string title, string obj, Room r)> known = new List<(string, string, string, Room)>();
        readonly FlowLayoutPanel heads = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 0) }; readonly Panel panel = new CardPanel { Dock = DockStyle.Right, Width = 356, Padding = new Padding(8, 8, 9, 12) };
        readonly List<Room> mates = new List<Room>(); NetSettings set = new NetSettings(); Net net;
        Room room; bool filling, checks; string tab = "plan"; bool walls => tab == "wall"; bool plan => tab == "plan"; bool board => tab == "board"; public string Folder; public event Action<string> Say;

        public Room Room => room;

        public RoomPage()
        {
            BackColor = Ink.Paper;
            rooms.Margin = new Padding(3, 2, 4, 2); Ink.Tip(rooms, "Яку кімнату показати");
            top.Controls.Add(rooms);
            top.Controls.Add(Menu("Кімната ▾", m =>
            {
                Item(m, "Назвати…", room != null, Rename);
                Item(m, "Відкрити теку", room != null, () => System.Diagnostics.Process.Start("explorer.exe", "\"" + room.Folder + "\""));
                Item(m, "Показати приклад", Folder != null, Example);
            }));
            top.Controls.Add(Menu("Зберегти ▾", m =>
            {
                bool on = room != null && room.Walls.Count > 0;
                Item(m, "Увесь проєкт у PDF", on, () => Export("Проєкт.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, ProjectPdf())));
                Item(m, "Специфікація для Excel", on && net?.Lines.Count > 0, () => Export("Специфікація.csv", "Таблиця|*.csv", f => File.WriteAllText(f, net.Csv(), new UTF8Encoding(true))));
                m.Items.Add(new ToolStripSeparator());
                Item(m, "План у PDF", on, () => Export("План.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, Pdf(PlanImage(false)))));
                Item(m, "План у DXF для FreeCAD і AutoCAD", on, () => Export("План.dxf", "DXF|*.dxf", f => File.WriteAllText(f, room.Dxf(), Encoding.ASCII)));
                Item(m, "План картинкою", on, () => Export("План.png", "PNG|*.png", f => { using (var b = PlanImage(false)) b.Save(f, ImageFormat.Png); }));
                Item(m, "Фото цієї стіни", on && walls && Wall.Photo != null, () => Export($"Стіна {Wall.Wall.Id + 1}.jpg", "JPEG|*.jpg", f => { using (var b = new Bitmap(Wall.Photo.Image)) b.Save(f, ImageFormat.Jpeg); }));
                Item(m, "Розміри текстом", on, () => Export("Розміри.txt", "Текст|*.txt", f => File.WriteAllText(f, Report(), Encoding.UTF8)));
            }));
            top.Controls.Add(tools); panel.Controls.Add(side); panel.Controls.Add(heads);
            var mid = new Panel { Dock = DockStyle.Fill }; mid.Controls.Add(Plan); mid.Controls.Add(Wall); mid.Controls.Add(Chart); mid.Controls.Add(Board); mid.Controls.Add(home); mid.Controls.Add(top);
            Controls.Add(mid); Controls.Add(panel);
            home.Open += f => { Choose(f); WantPlan?.Invoke(); }; Plan.Kit = () => Instruments(Plan, Plan.Tool, k => Plan.Tool = k); Wall.Kit = () => Instruments(Wall, Wall.Tool, k => { Wall.Tool = k; Wall.From = Wall.To = null; }); Plan.Near1 = Wall.Near1 = Actions;
            Plan.FitHint = "Показати весь план"; Wall.FitHint = "Показати всю стіну"; Board.FitHint = "Показати весь щит"; Wall.OpenPanel += () => WantBoard?.Invoke();
            Board.Kit = BoardKit; Board.Near1 = BoardActions; Board.Say += t => Say?.Invoke(t); Board.Changed += Side; Board.Edit = EditBoard;
            rooms.SelectedIndexChanged += (s, e) => { if (!filling && rooms.SelectedIndex >= 0) Open(known[rooms.SelectedIndex].folder); };
            Chart.Changed += () => { Plan.SelLine = Chart.Sel; Side(); }; Plan.WantMenu += MarkMenu;
            Plan.Changed += () => { Recalc(); Tools(); Side(); }; Wall.Changed += () => { Recalc(); if (Wall.Tool != null && Wall.Tool != "measure") { Wall.Tool = null; Tools(); } Side(); };
            Plan.OpenWall += () => ShowWall(Plan.Sel);
            Tools(); Side();
        }

        /// Кімнати одного об'єкта рахуються разом: щит у них спільний.
        void Recalc()
        {
            net = room == null ? null : new Net(new[] { room }.Concat(mates).ToList(), set); Plan.Net = Wall.Net = Chart.Net = Board.Net = net; Board.Room = room; if (Board.SelMod != null) Board.SelMod = net?.Board.Spec.Mods.FirstOrDefault(m => m.Id == Board.SelMod.Id); if (Board.SelWire != null) Board.SelWire = net?.Board.Spec.Wires.FirstOrDefault(w => w.Id == Board.SelWire.Id); Board.Stale();
            if (Chart.Sel != null) Chart.Sel = net?.Lines.FirstOrDefault(l => l.Key == Chart.Sel.Key); Plan.SelLine = Plan.SelLine == null ? null : net?.Lines.FirstOrDefault(l => l.Key == Plan.SelLine.Key); Chart.Invalidate(); Plan.Invalidate();
        }
        void Mates()
        {
            mates.Clear(); if (room == null || string.IsNullOrEmpty(room.Object)) return;
            foreach (var k in known.Where(k => k.folder != room.Folder && k.obj == room.Object)) try { mates.Add(Room.Load(k.folder)); } catch (Exception e) when (!(e is OutOfMemoryException)) { }
        }
        readonly List<string> past = new List<string>(), next = new List<string>();
        void Settings(Action a) { past.Add(Net.Text(set)); if (past.Count > 60) past.RemoveAt(0); next.Clear(); a(); Keep(); Fresh(); }
        void Keep() { try { Net.Save(Folder ?? "", room, set); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Умови мережі не збережено: " + e.Message); } }
        void Swap(List<string> a, List<string> b) { b.Add(Net.Text(set)); set = Net.Parse(a[a.Count - 1]); a.RemoveAt(a.Count - 1); Keep(); Fresh(); }

        // MARK: щит

        /// Перша ж правка робить щит ручним: далі програма його сама не перебудовує.
        void EditBoard(Action<BoardSpec> a) { Settings(() => { if (!set.Board.Manual) { set.Board = net.Board.Spec; set.Board.Manual = true; } a(set.Board); set.Board.Mend(); }); }
        List<Tip> BoardKit()
        {
            Tip T(string icon, string text, string hint, bool on, Action a, bool gap = false) => new Tip { Icon = icon, Text = text, Hint = hint, On = on, Do = () => { a(); Board.Stale(); }, Gap = gap };
            var o = new List<Tip> { T("board", "Спереду", "Модулі й проводи, як у справжньому щиті", !Board.Scheme, () => { Board.Scheme = false; Board.Fit(); }), T("docs", "Схема", "Однолінійна схема того самого щита", Board.Scheme, () => { Board.Scheme = true; Board.Fit(); }) };
            if (Board.Scheme) return o; o.Add(T("sock", "Фаза", "Показати чи сховати фазні проводи", Board.ShowL, () => Board.ShowL = !Board.ShowL, true)); o.Add(T("sock", "Нуль", "Показати чи сховати нульові проводи", Board.ShowN, () => Board.ShowN = !Board.ShowN)); o.Add(T("sock", "Земля", "Показати чи сховати провід заземлення", Board.ShowPe, () => Board.ShowPe = !Board.ShowPe)); return o;
        }
        List<Tip> BoardActions()
        {
            var o = new List<Tip>(); Tip T(string icon, string text, Action a) => new Tip { Icon = icon, Text = text, Do = a }; if (Board.SelWire?.Comb == true) { int id = Board.SelWire.Id; o.Add(T("misc", "На перемички", () => EditBoard(b => { foreach (var w in b.CombOf(b.Wires.First(w => w.Id == id))) w.Comb = false; }))); o.Add(T("del", "Прибрати", DropBoard)); }
            else if (Board.SelWire != null) { if (Board.SelWire.Via != null) { int id = Board.SelWire.Id; o.Add(T("undo", "Авто", () => EditBoard(b => b.Wires.First(w => w.Id == id).Via = null))); } o.Add(T("del", "Від'єднати", DropBoard)); }
            else if (Board.SelMod != null) { int id = Board.SelMod.Id; var row = net.Board.Spec.Row(Board.SelMod); if (row.Count > 1 && Enumerable.Range(1, row.Count - 1).Any(i => !net.Board.Spec.Wires.Any(w => w.Comb && w.Has($"m{row[i].Id}:1") && w.Has($"m{row[i - 1].Id}:1")))) o.Add(T("board", "Гребінка", () => EditBoard(b => b.Comb(b.Mods.First(m => m.Id == id))))); if (net.Board.Spec.Wires.Any(w => BoardNet.ModOf(w.A) == id || BoardNet.ModOf(w.B) == id)) o.Add(T("misc", "Від'єднати все", () => EditBoard(b => b.Wires.RemoveAll(w => BoardNet.ModOf(w.A) == id || BoardNet.ModOf(w.B) == id)))); o.Add(T("del", "Прибрати", DropBoard)); } return o;
        }
        void DropBoard()
        {
            if (Board.SelWire != null) { int id = Board.SelWire.Id; EditBoard(b => { var w = b.Wires.First(x => x.Id == id); if (w.Comb) { var all = b.CombOf(w); b.Wires.RemoveAll(all.Contains); } else b.Wires.Remove(w); }); }
            else if (Board.SelMod != null) { int id = Board.SelMod.Id; EditBoard(b => { b.Mods.RemoveAll(m => m.Id == id); b.Wires.RemoveAll(w => BoardNet.ModOf(w.A) == id || BoardNet.ModOf(w.B) == id); }); }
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
            Settings(() => { if (l.Def != null) { var d = set.Groups.First(g => g.Id == l.Def.Id); d.Name = n; d.Color = c; } else if (n == l.Key) set.Names.Remove(l.Key); else set.Names[l.Key] = n; });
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
            known.Clear(); known.AddRange(all.Select(x => (x.Item1, x.Item2, x.Item4, x.Item5)));
            home.Forget(); Cards();
            filling = true; rooms.Items.Clear(); rooms.Items.AddRange(known.Select(k => (object)k.title).ToArray());
            int at = room == null ? -1 : known.FindIndex(k => k.folder == room.Folder); rooms.SelectedIndex = at; filling = false;
            if (at >= 0) { Mates(); Recalc(); }
            if (at < 0) { if (known.Count > 0) rooms.SelectedIndex = 0; else { room = null; Bind(); } }
        }

        void Cards() { home.Items = known.Select(k => (k.folder, k.title, room != null && k.folder == room.Folder ? room : k.r)).ToList(); home.Current = room?.Folder; home.Invalidate(); }
        public void Choose(string folder) { int i = known.FindIndex(k => k.folder == folder); if (i >= 0) rooms.SelectedIndex = i; }

        public void Open(string folder)
        {
            if (room != null && room.Folder == folder) return;
            foreach (var p in photos.Values) p.Image.Dispose(); photos.Clear();
            try { room = Room.Load(folder); if (room.Error != null) Say?.Invoke(room.Error); }
            catch (Exception e) when (!(e is OutOfMemoryException)) { room = null; Say?.Invoke("Кімната не відкрилася: " + e.Message); }
            Bind();
        }

        void Bind()
        {
            set = room == null ? new NetSettings() : Net.Load(Folder ?? "", room); past.Clear(); next.Clear(); Board.SelMod = null; Board.SelWire = null; Board.SelLine = null; Board.Fit(); Mates(); Plan.SelLine = null; Chart.Sel = null; Chart.Top0(); Recalc();
            Plan.Room = Wall.Room = room; Plan.Sel = null; Plan.SelMark = null; Wall.Photo = null; Wall.Sel = null; Wall.Spot = Wall.From = Wall.To = null;
            Wall.Wall = room?.Walls.FirstOrDefault(w => w.Real); Plan.Fit(); Wall.Fit(); if (walls) LoadPhoto(); Tools(); Side();
        }

        void Example()
        {
            var d = Path.Combine(Folder, "Приклад кімнати");
            if (!File.Exists(Path.Combine(d, "kimnata.json"))) { Cursor = Cursors.WaitCursor; try { Demo.Make(d, 1200, 900, 32); } finally { Cursor = Cursors.Default; } }
            Reload(); rooms.SelectedIndex = known.FindIndex(k => k.folder == d);
        }

        public void ShowTab(string name)
        {
            tab = name; bool first = tab == "home"; checks = checks && (plan || walls); home.Visible = first; top.Visible = panel.Visible = !first; Plan.Visible = plan; Wall.Visible = walls; Chart.Visible = !plan && !walls && !first && !board; Board.Visible = board; Chart.Page = name; Chart.Top0(); if (walls && Plan.Sel != null) Wall.Wall = Plan.Sel;
            if (first) { if (room != null) home.Forget(room.Folder); Cards(); }
            if (walls) LoadPhoto(); Plan.Tool = null; Tools(); Side();
        }
        /// Нова тема або розмір тексту: рядки інструментів і панель будуються заново.
        public void Restyle() { panel.Width = (int)(LogicalToDeviceUnits(330) * Ink.Scale) + LogicalToDeviceUnits(26); home.Forget(); Tools(); Side(); Plan.Invalidate(); Wall.Invalidate(); Chart.Invalidate(); }
        public event Action WantWall;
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

        void Tools()
        {
            tools.SuspendLayout(); Clear(tools);
            if (room != null)
            {
                if (walls)
                {
                    var list = room.Walls.Where(w => w.Real).ToList(); int i = list.IndexOf(Wall.Wall);
                    void Go(int d) { Plan.SelMark = null; ShowWall(list[(i + d + list.Count) % list.Count]); }
                    tools.Controls.Add(Btn("◀", () => Go(-1), false, list.Count > 1)); tools.Controls.Add(new Label { Text = $"Стіна {i + 1} з {list.Count}", AutoSize = true, Margin = new Padding(4, 9, 4, 0) }); tools.Controls.Add(Btn("▶", () => Go(1), false, list.Count > 1));
                }
                else if (plan)
                {
                    tools.Controls.Add(Menu("Шари ▾", m =>
                    {
                        void L(string t, bool on, Action a) => Item(m, t, true, () => { a(); Plan.Invalidate(); }, on);
                        L("Розетки", Plan.ShowPower, () => Plan.ShowPower = !Plan.ShowPower); L("Світло", Plan.ShowLight, () => Plan.ShowLight = !Plan.ShowLight); L("Слабкий струм", Plan.ShowLow, () => Plan.ShowLow = !Plan.ShowLow); L("Траси кабелю", Plan.ShowCables, () => Plan.ShowCables = !Plan.ShowCables);
                        L("Розміри", Plan.ShowDims, () => Plan.ShowDims = !Plan.ShowDims); L("Меблі", Plan.ShowThings, () => Plan.ShowThings = !Plan.ShowThings);
                    }));
                    var sq = Btn("Прямі кути", () => Change(() => room.Square = !room.Square), room.Square); Ink.Tip(sq, "Вирівняти стіни під 90°: скан часто дає кут на 1–2° убік"); tools.Controls.Add(sq); Ink.Tip(tools.Controls[0], "Що показувати на плані: розетки, світло, траси, меблі");
                }
            }
            tools.ResumeLayout(); Plan.Invalidate(); Wall.Invalidate(); Changed?.Invoke();
        }
        public event Action Changed; bool draft => plan || walls || tab == "home";
        /// На плані й стінах скасовуються правки кімнати, на решті сторінок – правки щита й умов.
        public bool CanUndo => room != null && (draft ? room.CanUndo : past.Count > 0); public bool CanRedo => room != null && (draft ? room.CanRedo : next.Count > 0);
        public void Undo() { if (!CanUndo) return; if (draft) { room.Undo(); Fresh(); } else Swap(past, next); }
        public void Redo() { if (!CanRedo) return; if (draft) { room.Redo(); Fresh(); } else Swap(next, past); }

        /// Панель унизу: що поставити.
        List<Tip> Instruments(Sheet on, string now, Action<string> set)
        {
            void Take(string k) { set(now == k ? null : k); if (k != null && now != k) { Plan.SelMark = null; Plan.Sel = null; if (!walls) Plan.SelLine = null; else Wall.Sel = null; } Tools(); Side(); }
            Tip T(string icon, string text, string k, bool gap = false) => new Tip { Icon = icon, Text = text, On = now == k, Gap = gap, Do = () => Take(k) };
            var o = new List<Tip> { T("arrow", "Вибрати", null), T("sock", "Розетка", "Розетка", true), T("sw", "Вимикач", "Вимикач") }; if (plan) o.Add(T("light", "Світло", "Світильник"));
            bool other = now != null && now != "measure" && !o.Any(t => t.On); string name = other ? now : "Інше";
            o.Add(new Tip { Icon = other ? Kind.Of(now).Icon : "more", Text = name, On = other, Do = () => { var m = MenuColors.Make(Font); foreach (var k in Kinds.Where(k => k != "Розетка" && k != "Вимикач")) Item(m, k, true, () => Take(k), now == k); var z = on.Spot(name); MenuColors.Open(m, on, z.X, z.Y - m.PreferredSize.Height, z); } });
            if (walls) o.Add(T("ruler", "Виміряти", "measure", true)); return o;
        }
        /// Дії біля вибраного предмета.
        List<Tip> Actions()
        {
            var o = new List<Tip>(); Tip T(string icon, string text, Action a) => new Tip { Icon = icon, Text = text, Do = a }; var m = walls ? Wall.Sel : Plan.SelMark;
            if (m != null)
            {
                if (walls) o.Add(T("plan", "На плані", () => { Plan.SelMark = m; Plan.Sel = null; WantPlan?.Invoke(); })); else if (m.Wall >= 0) o.Add(T("wall", "На стіні", () => ShowWall(room.Walls[m.Wall])));
                o.Add(T("copy", "Ще одна", () => Twin(m))); o.Add(T("del", "Видалити", () => Change(() => room.Marks.Remove(m))));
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
            if (!room.Marks.Contains(Plan.SelMark)) Plan.SelMark = null; Plan.Many.RemoveWhere(m => !room.Marks.Contains(m)); if (!room.Marks.Contains(Wall.Sel)) Wall.Sel = null;
            Recalc(); Wall.Invalidate(); if (IsHandleCreated) BeginInvoke(new Action(() => { Rebuild(); }));
        }
        /// Поки кнопку миші натиснуто, панель не чіпаємо: інакше клацання губиться.
        async void Rebuild() { while (MouseButtons != MouseButtons.None) await Task.Delay(30); if (!IsDisposed) { Tools(); Side(); } }
        void MarkMenu(Mark m, Point at)
        {
            var menu = MenuColors.Make(Font); if (m.Wall >= 0) Item(menu, "Показати на стіні", true, () => ShowWall(room.Walls[m.Wall]));
            Item(menu, "Поставити таку саму поруч", true, () => Twin(m));
            Item(menu, "Видалити", true, () => Change(() => room.Marks.Remove(m))); menu.Show(Plan, at);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (room != null && !(ActiveControl is TextBoxBase))
            {
                if (k == (Keys.Control | Keys.Z)) { Undo(); return true; }
                if (k == (Keys.Control | Keys.Y)) { Redo(); return true; }
                if (k == Keys.Escape) { if (board) { Board.Cancel(); return true; } Plan.Many.Clear(); Wall.Tool = Plan.Tool = null; Chart.Sel = Plan.SelLine = null; Wall.Sel = null; Plan.Sel = null; Plan.SelMark = null; Fresh(); return true; }
                if (board) { if (k == Keys.Delete && (Board.SelMod != null || Board.SelWire != null)) { DropBoard(); return true; } return base.ProcessCmdKey(ref msg, k); }
                var m = walls ? Wall.Sel : Plan.SelMark; if (k == Keys.Delete && m != null) { Change(() => room.Marks.Remove(m)); return true; }
            }
            if (room != null && plan && !(ActiveControl is TextBoxBase) && !(ActiveControl is ComboBox))
            {
                var t = k == Keys.R ? "Розетка" : k == Keys.B ? "Вимикач" : k == Keys.C ? "Світильник" : k == Keys.V ? "" : null; if (t != null) { Plan.Tool = t == "" ? null : t; Tools(); Side(); return true; }
            }
            return base.ProcessCmdKey(ref msg, k);
        }

        // MARK: права панель

        void Side()
        {
            side.SuspendLayout(); Clear(side); side.RowStyles.Clear();
            Heads(); int wide = (int)(LogicalToDeviceUnits(302) * Ink.Scale);
            void Text(string t, bool head = false, Color? c = null) => side.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(wide, 0), ForeColor = c ?? (head ? Ink.Text : Ink.Soft), Font = new Font(head ? "Segoe UI Semibold" : "Segoe UI", head ? Font.Size + 2 : Font.Size), Margin = new Padding(0, head ? 2 : 1, 0, head ? 4 : 5) });
            void Row(string a, string b) { var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = wide, Margin = new Padding(0, 0, 0, 2) }; p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.55f)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.45f)); p.Controls.Add(new Label { Text = a, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(0) }); p.Controls.Add(new Label { Text = b, AutoSize = true, ForeColor = Ink.Text, Font = new Font("Segoe UI Semibold", Font.Size), Margin = new Padding(0), Anchor = AnchorStyles.Right }); side.Controls.Add(p); }
            TextBox Input(string label, string value, string button, Action<string> ok)
            {
                Text(label); var p = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6), WrapContents = false }; var en = new Entry(value, Font) { Width = (int)(LogicalToDeviceUnits(120) * Ink.Scale), Margin = new Padding(0, 2, 6, 0) }; var t = en.Box;
                t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ok(t.Text); } }; p.Controls.Add(en); p.Controls.Add(Btn(button, () => ok(t.Text), true)); side.Controls.Add(p); return t;
            }
            void Pair(string label, Control c) { var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = wide, Margin = new Padding(0, 0, 0, 3) }; p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.44f)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.56f)); p.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Ink.Soft, Anchor = AnchorStyles.Left, Margin = new Padding(0) }); c.Width = (int)(wide * 0.55f); c.Margin = new Padding(0, 0, 0, 2); p.Controls.Add(c); side.Controls.Add(p); }
            void Field(string label, string value, Func<string, bool> set) { var en = new Entry(value, Font); var t = en.Box; string last = value; void Go() { if (t.Text == last || t.IsDisposed) return; last = t.Text; if (!set(t.Text)) { last = value; t.Text = value; } } t.Leave += (s, e) => Go(); t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } }; Pair(label, en); }
            void Num(string label, double now, double min, double max, Action<double> set, string f = "0.#") => Field(label, now.ToString(f).Replace('.', ','), s => { var v = Ink.Number(s); if (v == null || v < min || v > max) { Say?.Invoke($"{label}: введи число від {min:0.#} до {max:0.#}"); return false; } set(v.Value); return true; });
            void Pick(string label, (string id, string name)[] list, string now, Action<string> set) { var c = new Pick { Font = Font }; c.Items.AddRange(list.Select(x => (object)x.name).ToArray()); c.SelectedIndex = Array.FindIndex(list, x => x.id == now); c.DropDownWidth = Math.Max(1, (int)(wide * 0.8f)); c.MaxDropDownItems = 14; c.SelectionChangeCommitted += (s, e) => { if (c.SelectedIndex >= 0) set(list[c.SelectedIndex].id); }; Pair(label, c); }
            void Tick(string label, bool on, Action<bool> set) { var c = new CheckBox { Text = label, Checked = on, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(0, 2, 0, 2) }; c.CheckedChanged += (s, e) => set(c.Checked); side.Controls.Add(c); }
            void LineInfo(Line l)
            {
                Text($"Лінія {l.No}: {l.Name}", true); side.Controls.Add(Btn(l.Def != null ? "Назва й колір" : "Перейменувати", () => RenameLine(l))); Row("Потужність", Net.Kw(l.P)); Row("Струм", Net.Am(l.I)); Row("Автомат", l.Curve); Row("Кабель", l.Cable); Row("Довжина", Ink.One(l.Length) + " м"); Row("Втрата напруги", Ink.One(Math.Max(l.Drop, l.DropThin)) + "%");
                if (l.Mix)
                {
                    GroupDef D() => set.Groups.First(g => g.Id == l.Def.Id); Text("Розетки й світло разом", true); Pick("З'єднання", new[] { ("box", "Через коробку"), ("term", "Два кабелі в автомат") }, l.Join, v => Settings(() => D().Join = v));
                    Pick("До світла", new[] { ("0", $"Авто: {Net.Mm(l.Thin)}"), ("1.5", "1,5 мм²"), ("2.5", "2,5 мм²") }, l.Def.Light == 0 ? "0" : l.Def.Light < 2 ? "1.5" : "2.5", v => Settings(() => D().Light = v == "0" ? 0 : v == "1.5" ? 1.5 : 2.5)); if (!set.Board.Manual) Pick("Автомат", new[] { ("0", $"Авто: {l.Breaker} А"), ("10", "10 А"), ("16", "16 А") }, l.Def.Breaker.ToString(), v => Settings(() => D().Breaker = int.Parse(v)));
                    Text("Автомат один, тож разом із розетками вимкнеться й світло.");
                }
                if (l.Def != null) side.Controls.Add(Btn("Видалити групу", () => Settings(() => set.Groups.RemoveAll(g => g.Id == l.Def.Id))));
            }
            void GroupPick(List<Mark> marks) { int now = marks.Select(m => m.Group).Distinct().Count() == 1 ? marks[0].Group : -1; if (now > 0 && !set.Groups.Any(g => g.Id == now)) now = 0; Pick("Група", new[] { ("0", "Авто") }.Concat(set.Groups.Select(g => (g.Id.ToString(), g.Name))).Concat(new[] { ("new", "+ Нова група…") }).ToArray(), now.ToString(), v => PutGroup(marks, v)); }
            if (room != null && checks) Problems(wide);
            else if (room != null && board) BoardSide();
            else if (room != null && !plan && !walls)
            {
                if (Chart.Sel != null) { LineInfo(Chart.Sel); foreach (var g in Chart.Sel.Dots.GroupBy(d => d.Title)) Row(g.Key, g.Count() + " шт."); side.Controls.Add(Btn("Показати на плані", () => { Plan.SelLine = Chart.Sel; Plan.SelMark = null; Plan.Sel = null; WantPlan?.Invoke(); })); }
                else if (tab == "docs") { Text("Документи", true); Text("Проєкт у PDF містить план, траси, групи, щит і специфікацію."); side.Controls.Add(Btn("Зберегти проєкт у PDF", () => Export("Проєкт.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, ProjectPdf())), true)); if (net.Lines.Count > 0) side.Controls.Add(Btn("Специфікація для Excel", () => Export("Специфікація.csv", "Таблиця|*.csv", f => File.WriteAllText(f, net.Csv(), new UTF8Encoding(true))))); side.Controls.Add(Btn("План у DXF", () => Export("План.dxf", "DXF|*.dxf", f => File.WriteAllText(f, room.Dxf(), Encoding.ASCII))));
                    Text("Норми в розрахунку", true); Text($"Звірено з текстом {Norm.Checked}."); foreach (var q in Norm.All) { Text($"{q.What}: {q.Value}", false, Ink.Text); Text(q.Source, false, q.Seen ? (Color?)null : Ink.Alert); }
                }
                else
                {
                    Text("Умови мережі", true); Num("Дозволено, кВт", set.Limit, 1, 100, v => Settings(() => set.Limit = v)); Num("Одночасно, %", set.Together, 20, 100, v => Settings(() => set.Together = v));
                    Pick("Мережа", new[] { ("1", "1 фаза, 230 В"), ("3", "3 фази, 400 В") }, set.Phases.ToString(), v => Settings(() => set.Phases = int.Parse(v))); Pick("Траса", new[] { ("ceil", "Під стелею"), ("wall", "Уздовж стін"), ("floor", "По підлозі") }, set.Way, v => Settings(() => set.Way = v)); Pick("З'єднання", new[] { ("auto", "За навантаженням"), ("loop", "Шлейфом"), ("box", "Через коробки"), ("star", "Зіркою від щита") }, set.Topo, v => Settings(() => set.Topo = v));
                    Text("Резерв без світла", true); Num("Годин роботи", set.Hours, 1, 72, v => Settings(() => set.Hours = v)); if (net.Backup > 0) { Row("На резерві", Net.Kw(net.Backup)); Row("Інвертор від", (Math.Ceiling(net.Backup * 1.3 / 100) * 100).ToString("0") + " Вт"); Row("Акумулятор від", Ink.One(net.Battery) + " кВт·год"); } else Text("Познач на плані, що має працювати без світла.");
                    if (mates.Count > 0) Text("Разом із кімнатами: " + string.Join(", ", mates.Select(m => m.Title)) + ".");
                    Text("Розрахунок попередній. Перед монтажем його має перевірити електрик.", false, Ink.Alert);
                }
            }
            else if (room == null) { Text("Кімнати", true); Text("Тут з'явиться план, фото стін і розміри. Скани приходять із телефона самі."); }
            else
            {
                var mark = walls ? Wall.Sel : Plan.SelMark; var wall = walls ? Wall.Wall : Plan.Sel; var named = room.Walls.Where(w => w.Real).ToList();
                if (Plan.Tool != null && plan && mark == null) { Text(Plan.Tool, true); Text(Plan.Tool == "Світильник" ? "Клацни в кімнаті, де висітиме світильник." : "Клацни біля стіни, де поставити. Можна кілька підряд. Esc завершує."); }
                else if (plan && Plan.Many.Count > 1) { var many = Plan.Many.ToList(); Text($"Вибрано: {many.Count}", true); GroupPick(many); side.Controls.Add(Btn("Видалити всі", () => Change(() => room.Marks.RemoveAll(m => many.Contains(m))))); Text("Ctrl і клацання додає або прибирає точку."); }
                else if (mark != null)
                {
                    var m = mark; var dot = net.Dots.FirstOrDefault(d => d.M == m); var k = Kind.Of(m.Kind); var line = net.Lines.FirstOrDefault(l => l.Dots.Any(d => d.M == m)); Text(dot?.Title ?? m.Kind, true);
                    if (m.Wall >= 0) Pick("Вид", (Kinds.Contains(m.Kind) ? Kinds : Kinds.Concat(new[] { m.Kind })).Select(x => (x, x)).ToArray(), m.Kind, v => Change(() => m.Kind = v));
                    if (k.Name == "Розетка") Pick("Прилад", Appliance.All.Select(a => (a.Id, a.Name)).ToArray(), Appliance.Of(m.Load).Id, v => Change(() => { m.Load = v; m.Watts = null; }));
                    if (dot?.Light == true)
                    {
                        bool strip = dot.L.Id == "strip"; Pick("Лампа", Lamp.All.Select(a => (a.Id, a.Name)).ToArray(), dot.L.Id, v => Change(() => { m.Lamp = v; m.Watts = null; })); Num(strip ? "Вт на метр" : "Вт на лампу", m.Watts ?? dot.L.W, 0, 2000, v => Change(() => m.Watts = v)); Num(strip ? "Метрів" : "Скільки ламп", m.Count, 1, 100, v => Change(() => m.Count = (int)Math.Round(v)), "0");
                    }
                    else if (k.Power) Num("Потужність, Вт", dot?.W ?? 0, 0, 20000, v => Change(() => m.Watts = v));
                    if (k.Power || m.Kind == "Вимикач") GroupPick(new List<Mark> { m });
                    if (m.Wall >= 0)
                    {
                        var w = room.Walls[m.Wall]; var rx = room.Ref(m, true); var ry = room.Ref(m, false);
                        Text("Відстань у сантиметрах від:"); string Up(string a) => char.ToUpper(a[0]) + a.Substring(1);
                        void Far(bool x, double d, double top) { Num(Up((x ? rx : ry).name), d * 100, 0, top * 100, v => Change(() => room.Away(m, x, v / 100)), "0.#"); }
                        Far(true, room.Gap(m, true), w.Length); Far(false, room.Gap(m, false), w.Height * room.Hk);
                        if (walls) Text("Жовту точку на кінці розміру перетягни туди, звідки міряти."); else if (m.Rx != "L" || m.Ry != "F") Text("Звідки міряти, видно на стіні.");
                    }
                    if (m.Wall >= 0 && !k.Power && m.Kind != "Вимикач")
                    {
                        var z = room.SizeOf(m); if (m.Kind == "Щит") { Row("Корпус", $"{z.w * 1000:0} × {z.h * 1000:0} мм"); side.Controls.Add(Btn("Відкрити щит", () => WantBoard?.Invoke(), true)); }
                        else if (z.w >= 0.1) { Num("Ширина, см", z.w * 100, 3, 300, v => Change(() => m.Wide = v / 100)); Num("Висота, см", z.h * 100, 3, 300, v => Change(() => m.Tall = v / 100)); }
                    }
                    if (k.Name == "Розетка" || m.Kind == "Вимикач")
                    {
                        Pick("Монтаж", Mounts.All, m.Mount, v => Change(() => m.Mount = v)); if (m.Kind == "Вимикач") Pick("Тип", Mounts.Switches, m.Switch, v => Change(() => m.Switch = v));
                        Pick("Місць у рамці", Enumerable.Range(1, 5).Select(i => (i.ToString(), i.ToString())).ToArray(), m.Places.ToString(), v => Change(() => m.Places = int.Parse(v))); Pick("Захист", new[] { ("20", "IP20"), ("44", "IP44"), ("54", "IP54"), ("65", "IP65") }, m.Ip.ToString(), v => Change(() => m.Ip = int.Parse(v)));
                    }
                    Field("Примітка", m.Note, s => { Change(() => m.Note = s.Trim()); return true; });
                    if (k.Power || m.Kind == "Вимикач") Tick("Розумний дім" + (m.Kind == "Вимикач" ? " (потрібен нуль)" : ""), m.Smart, v => Change(() => m.Smart = v));
                    if (k.Power) Tick("Працює без світла", m.Backup, v => Change(() => m.Backup = v));
                    if (line != null) { Row("Лінія " + line.No, line.Name); Row("Струм лінії", Net.Am(line.I)); Row("Кабель", line.Cable); Row("Автомат", line.Curve); }
                    var low = net.Low.FirstOrDefault(l => l.D.M == m); if (low != null) { Row("Кабель", k.Cable); Row("Довжина", Ink.One(low.Length) + " м"); }
                }
                else if (wall != null)
                {
                    Text($"Стіна {named.IndexOf(wall) + 1}", true);
                    Row("За сканом", Ink.M(wall.Scan) + " м"); if (Math.Abs(wall.Length - wall.Scan) > 0.0005) Row("Зараз", Ink.M(wall.Length) + " м");
                    double holes = wall.Holes.Sum(h => h.W * wall.K * h.H * room.Hk); Row("Площа без прорізів", (wall.Length * wall.Height * room.Hk - holes).ToString("0.0").Replace('.', ',') + " м²");
                    foreach (var h in wall.Holes) Row(h.Kind == "doors" ? "Двері" : h.Kind == "windows" ? "Вікно" : "Проріз", $"{Ink.M(h.W * wall.K)} × {Ink.M(h.H * room.Hk)}");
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
                    Num("Від щита сюди, м", room.Feed, 0, 200, v => Change(() => room.Feed = v)); Tick("Вологе приміщення", room.IsWet, v => Change(() => room.Wet = v));
                    if (Plan.SelLine != null) LineInfo(Plan.SelLine); else if (net.Lines.Count > 0) { Row("Груп", net.Lines.Count.ToString()); Row("Потужність", Net.Kw(net.Demand)); }
                    side.Controls.Add(Btn("Розетки й світло на один автомат", OneLine)); Text("Клацни стіну, щоб виправити її розмір. Подвійне клацання відкриває її фото. Ctrl і клацання вибирає кілька розеток.");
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
            void BoardSide()
            {
                var b = net.Board.Spec; var m = Board.SelMod; var w = Board.SelWire;
                if (m != null)
                {
                    int id = m.Id; Mod X(BoardSpec q) => q.Mods.First(z => z.Id == id); var l = net.Lines.FirstOrDefault(z => z.Key == m.Line); Text(l?.Name ?? m.K.Name, true); Row("Модуль", m.K.Short + $", {m.K.W} мод.");
                    if (m.Kind == "cb" || m.Kind == "rcbo") Pick("Лінія", new[] { ("", "Резерв") }.Concat(net.Lines.Select(z => (z.Key, z.No + ". " + z.Name))).ToArray(), l?.Key ?? "", v => EditBoard(q => { foreach (var o in q.Mods) if (v != "" && o.Line == v) o.Line = ""; X(q).Line = v; }));
                    if (m.A > 0) Pick("Номінал", new[] { 6, 10, 16, 20, 25, 32, 40, 50, 63, 80 }.Concat(new[] { m.A }).Distinct().OrderBy(z => z).Select(z => (z.ToString(), z + " А")).ToArray(), m.A.ToString(), v => EditBoard(q => X(q).A = int.Parse(v)));
                    foreach (var t in m.K.Terms) { var to = b.Wires.Where(z => z.Has($"m{id}:{t.Id}")).Select(z => Board.Title(z.Other($"m{id}:{t.Id}"))).ToArray(); Text($"Клема {t.Label}: {(to.Length == 0 ? "порожня" : string.Join("; ", to))}", false, to.Length == 0 ? Ink.Alert : (Color?)null); }
                    if (l != null) LineInfo(l); return;
                }
                if (w?.Comb == true)
                {
                    var all = b.CombOf(w); var ids = all.SelectMany(z => new[] { BoardNet.ModOf(z.A), BoardNet.ModOf(z.B) }).Distinct().Select(z => b.Mods.First(y => y.Id == z)).OrderBy(z => z.Pos).ToList(); bool two = all.Any(z => z.Pole == "N"); Text("Гребінка", true); Row("Полюси", two ? "Фаза й нуль" : "Фаза"); Row("Довжина", $"{ids.Sum(z => z.K.W)} модулів"); foreach (var z in ids) Text(net.Board.NameOf(z)); Text("Одна шина замість перемичок. Живлення заходить в один із модулів."); return;
                }
                if (w != null)
                {
                    int id = w.Id; bool inner = BoardNet.ModOf(w.A) != 0 && BoardNet.ModOf(w.B) != 0 || w.A.StartsWith("b:") && BoardNet.ModOf(w.B) != 0 || w.B.StartsWith("b:") && BoardNet.ModOf(w.A) != 0; Text(w.Pole == "L" ? "Фазний провід" : w.Pole == "N" ? "Нульовий провід" : "Провід заземлення", true); Text("Від: " + Board.Title(w.A)); Text("До: " + Board.Title(w.B));
                    if (inner) { Pick("Переріз", new[] { 1.5, 2.5, 4, 6, 10, 16 }.Select(z => (z.ToString(System.Globalization.CultureInfo.InvariantCulture), Net.Mm(z))).ToArray(), w.S.ToString(System.Globalization.CultureInfo.InvariantCulture), v => EditBoard(q => q.Wires.First(z => z.Id == id).S = Ink.Number(v).Value)); Pick("Жила", new[] { ("1", "Багатожильна"), ("0", "Моножила") }, w.Flex ? "1" : "0", v => EditBoard(q => q.Wires.First(z => z.Id == id).Flex = v == "1")); if (w.Flex) Text("На кінцях потрібні наконечники НШВІ. Їх додано в специфікацію."); } else Row("Переріз", Net.Mm(w.S));
                    Text(w.Via == null ? "Потягни провід за будь-який відрізок, щоб прокласти по-своєму." : "Прокладено вручну, програма цей шлях не змінює."); if (w.Via != null) side.Controls.Add(Btn("Автоматичний шлях", () => EditBoard(q => q.Wires.First(z => z.Id == id).Via = null))); side.Controls.Add(Btn("Від'єднати", DropBoard)); return;
                }
                if (Board.SelLine != null && net.Lines.FirstOrDefault(z => z.Key == Board.SelLine) is Line sl) { LineInfo(sl); return; }
                Text("Корпус щита", true); int busy = b.Mods.Sum(z => z.K.W); void Fits(Action<BoardSpec> a) { var t = Net.Parse(Net.Text(new NetSettings { Board = b })).Board; a(t); if (t.Mods.Any(z => z.Rail >= t.Rails || z.Pos + z.K.W > t.Per)) { Say?.Invoke("Спершу звільни місце: модулі не вмістяться"); Side(); return; } if (set.Board.Manual) EditBoard(a); else Settings(() => a(set.Board)); }
                Pick("Монтаж", new[] { ("in", "Вбудований"), ("out", "Накладний") }, b.Mount, v => Fits(q => q.Mount = v)); Pick("DIN-рейок", Enumerable.Range(1, 6).Select(z => (z.ToString(), z.ToString())).ToArray(), b.Rails.ToString(), v => Fits(q => q.Rails = int.Parse(v))); Pick("На рейці", new[] { 8, 12, 18, 24 }.Select(z => (z.ToString(), z + " модулів")).ToArray(), b.Per.ToString(), v => { if (!set.Board.Manual) Settings(() => { set.Board.Per = int.Parse(v); set.Board.Rails = 0; }); else Fits(q => q.Per = int.Parse(v)); });
                Num("Глибина, мм", b.Depth, 50, 400, v => Fits(q => q.Depth = (int)v), "0"); if (b.Mount == "in") Num("Стіна, мм", b.WallT, 50, 800, v => Fits(q => q.WallT = (int)v), "0"); Pick("Матеріал", new[] { ("plastic", "Пластик"), ("metal", "Метал") }, b.Mat, v => Fits(q => q.Mat = v)); Pick("Захист", new[] { ("30", "IP30"), ("40", "IP40"), ("54", "IP54"), ("65", "IP65") }, b.Ip.ToString(), v => Fits(q => q.Ip = int.Parse(v)));
                Row("Зайнято", $"{busy} з {b.Rails * b.Per} модулів"); Row("Розмір", $"{b.Width * 1000:0} × {b.High * 1000:0} мм");
                if (set.Board.Manual) { Text("Щит змінено вручну."); if (b.Wires.Any(z => z.Via != null)) side.Controls.Add(Btn("Усі проводи – автоматично", () => EditBoard(q => { foreach (var z in q.Wires) z.Via = null; }))); side.Controls.Add(Btn("Зібрати автоматично", () => { if (MessageBox.Show(FindForm(), "Зібрати щит наново? Твої модулі й проводи заміняться. Повернути їх можна кнопкою «Скасувати».", "Щит", MessageBoxButtons.OKCancel) == DialogResult.OK) Settings(() => set.Board.Manual = false); })); } else Text("Щит зібрано автоматично. Клацни клему, потім іншу – з'явиться провід. Проводи й модулі можна перетягувати.");
                var bad = net.Board.Problems; Text(bad.Count == 0 ? "Перевірка" : $"Зауваження: {bad.Count}", true); if (bad.Count == 0 && net.Lines.Count > 0) side.Controls.Add(new Label { Text = "З'єднання в порядку.", AutoSize = true, MinimumSize = new Size(wide, 0), Padding = new Padding(8), ForeColor = Ink.GoodText, BackColor = Ink.Good });
                foreach (var q in bad) { var what = q.what; var t = new Label { Text = q.text, AutoSize = true, MaximumSize = new Size(wide, 0), MinimumSize = new Size(wide, 0), Padding = new Padding(8), Margin = new Padding(0, 0, 0, 6), ForeColor = Ink.Dark ? Color.FromArgb(255, 207, 189) : Color.FromArgb(124, 42, 18), BackColor = Ink.Bad, Cursor = Cursors.Hand }; t.Click += (s, e) => { if (what == null) return; Board.SelMod = what[0] == 'm' ? b.Mods.FirstOrDefault(z => "m" + z.Id == what) : null; Board.SelWire = what[0] == 'w' ? b.Wires.FirstOrDefault(z => "w" + z.Id == what) : null; Board.SelLine = what[0] == 'k' ? what.Substring(2) : null; Board.Stale(); BeginInvoke(new Action(Side)); }; side.Controls.Add(t); }
                Text("Розташування клем типове: у твоєї моделі реле чи УЗІП воно може бути іншим.");
            }
            side.ResumeLayout(); side.AutoScroll = false; side.AutoScroll = true; Ink.Bars(side);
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

        void Rename()
        {
            using (var f = new Form { Text = "Назва", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, Font = Font, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Ink.Paper, ForeColor = Ink.Text })
            {
                Ink.Title(f); var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(14) }; var oe = new Entry(room.Object, Font) { Width = LogicalToDeviceUnits(260) }; var ne = new Entry(room.Name, Font) { Width = LogicalToDeviceUnits(260) }; TextBox o = oe.Box, n = ne.Box;
                p.Controls.Add(new Label { Text = "Об'єкт", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(oe); p.Controls.Add(new Label { Text = "Кімната", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(ne);
                var ok = Btn("Зберегти", () => f.DialogResult = DialogResult.OK, true); p.Controls.Add(new Label()); p.Controls.Add(ok); f.Controls.Add(p); f.AcceptButton = ok;
                if (f.ShowDialog(this) == DialogResult.OK) { Change(() => { room.Object = o.Text.Trim(); room.Name = n.Text.Trim(); }); Reload(); set = Net.Load(Folder ?? "", room); Fresh(); }
            }
        }

        // MARK: файли

        void Export(string name, string filter, Action<string> write)
        {
            using (var d = new SaveFileDialog { FileName = Client.Safe(room.Title) + " " + name, Filter = filter, InitialDirectory = room.Folder })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { write(d.FileName); Say?.Invoke("Збережено: " + Path.GetFileName(d.FileName)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.ExternalException) { Say?.Invoke("Не збережено: " + e.Message); }
        }

        /// Аркуш A4 у світлій темі, хоч би яка була на екрані.
        Bitmap Sheet(string title, string note, Action<Graphics, RectangleF> draw)
        {
            const int W = 2339, H = 1654; var b = new Bitmap(W, H, PixelFormat.Format24bppRgb); bool dark = Ink.Dark; float scale = Ink.Scale; Ink.Use(false); Ink.Scale = 1;
            try
            {
                b.SetResolution(96, 96); using (var g = Graphics.FromImage(b)) using (var big = new Font("Segoe UI Semibold", 30, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 22, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; draw(g, new RectangleF(60, 40, W - 120, H - 215)); g.ResetTransform();
                    g.DrawLine(Pens.Black, 60, H - 150, W - 60, H - 150); g.DrawString((string.IsNullOrEmpty(room.Object) ? "" : room.Object + ". ") + title, big, Brushes.Black, 60, H - 135); g.DrawString(note, f, Brushes.DimGray, 60, H - 88); g.DrawString(DateTime.Now.ToString("dd.MM.yyyy") + "   Скан 3D", f, Brushes.DimGray, 60, H - 54);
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
        public byte[] ProjectPdf()
        {
            var pages = new List<Bitmap>(); foreach (var r in net.Rooms) { pages.Add(PlanImage(false, r)); if (r.Marks.Count > 0) pages.Add(PlanImage(true, r)); }
            if (net.Lines.Count > 0)
            {
                using (var f = new Font("Segoe UI", 26, GraphicsUnit.Pixel)) using (var b = new Font("Segoe UI Semibold", 26, GraphicsUnit.Pixel))
                {
                    for (int at = 0; at < net.Lines.Count; at += 22) { int skip = at; pages.Add(Sheet("Групи й навантаження", Draft, (g, box) => { float y = skip == 0 ? NetView.Kpi(g, box, net, 20, false) : box.Y; Table.Draw(g, new RectangleF(box.X, y, box.Width, box.Bottom - y), f, b, Table.LineCols, Table.Lines(net), skip, null, null); })); }
                    var b0 = net.Board.Spec; foreach (bool scheme in new[] { false, true }) pages.Add(Sheet(scheme ? "Однолінійна схема щита" : "Щит, з'єднання", $"{(b0.Mount == "in" ? "Вбудований" : "Накладний")}, {b0.Width * 1000:0} × {b0.High * 1000:0} × {b0.Depth} мм, {b0.Rails} × {b0.Per} модулів, зайнято {net.Modules}. {Draft}", (g, box) => { using (var v = new BoardView { Room = room, Net = net, Scheme = scheme, Boost = 2f, Size = new Size((int)box.Width + 120, (int)box.Height + 40) }) v.Draw(g); }));
                    var bill = Table.Bill(net); for (int at = 0; at < bill.Count; at += 28) { int skip = at; pages.Add(Sheet("Специфікація", "Довжини кабелю із запасом 10%. " + Draft, (g, box) => Table.Draw(g, box, f, b, Table.BillCols, bill, skip, null, null))); }
                }
            }
            return Pdf(pages.ToArray());
        }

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
            var o = new StringBuilder(room.Title + "\r\n"); if (room.Area > 0) o.AppendLine($"Підлога {Ink.One(room.Area)} м²"); o.AppendLine($"Висота {Ink.M(room.Height)} м{(room.TapeHeight.HasValue ? ", рулетка" : "")}\r\n"); int i = 0;
            foreach (var w in room.Walls.Where(w => w.Real))
            {
                o.AppendLine($"Стіна {++i}: {Ink.M(w.Length)} м{(w.Tape.HasValue ? ", рулетка" : ", скан")}"); foreach (var h in w.Holes) o.AppendLine($"  {(h.Kind == "doors" ? "двері" : h.Kind == "windows" ? "вікно" : "проріз")} {Ink.M(h.W * w.K)} × {Ink.M(h.H * room.Hk)} м, від кута {Ink.M(h.X * w.K)} м, від підлоги {Ink.M(h.Bottom * room.Hk)} м");
                foreach (var m in room.Marks.Where(m => m.Wall == w.Id)) o.AppendLine($"  {m.Kind}: від кута {Ink.M(m.X * w.K)} м, від підлоги {Ink.M(m.Y * room.Hk)} м{(m.Note == "" ? "" : ". " + m.Note)}");
            }
            return o.ToString();
        }
    }
}
