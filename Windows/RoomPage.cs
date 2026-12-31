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
        readonly ComboBox rooms = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300, FlatStyle = FlatStyle.Flat, BackColor = Ink.Field, ForeColor = Ink.Text };
        readonly FlowLayoutPanel tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 4), BackColor = Ink.Paper };
        readonly TableLayoutPanel side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 8), AutoScroll = true };
        readonly Dictionary<string, WallPhoto> photos = new Dictionary<string, WallPhoto>(); readonly HashSet<string> busy = new HashSet<string>();
        readonly List<(string folder, string title, string obj)> known = new List<(string, string, string)>();
        readonly FlowLayoutPanel heads = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 0) }; readonly Panel panel = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Ink.Panel };
        readonly List<Room> mates = new List<Room>(); NetSettings set = new NetSettings(); Net net;
        Room room; bool filling, checks; string tab = "plan"; bool walls => tab == "wall"; bool plan => tab == "plan"; public string Folder; public event Action<string> Say;

        public Room Room => room;

        public RoomPage()
        {
            BackColor = Ink.Paper;
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 6, 6, 2), BackColor = Ink.Panel };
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
            panel.Controls.Add(side); panel.Controls.Add(heads);
            var mid = new Panel { Dock = DockStyle.Fill }; mid.Controls.Add(Plan); mid.Controls.Add(Wall); mid.Controls.Add(Chart); mid.Controls.Add(tools);
            Controls.Add(mid); Controls.Add(panel); Controls.Add(top);
            rooms.SelectedIndexChanged += (s, e) => { if (!filling && rooms.SelectedIndex >= 0) Open(known[rooms.SelectedIndex].folder); };
            Chart.Changed += () => { Plan.SelLine = Chart.Sel; Side(); }; Plan.WantMenu += MarkMenu;
            Plan.Changed += () => { Recalc(); Tools(); Side(); }; Wall.Changed += () => { Recalc(); if (Wall.Tool != null && Wall.Tool != "measure") { Wall.Tool = null; Tools(); } Side(); };
            Plan.OpenWall += () => ShowWall(Plan.Sel);
            Tools(); Side();
        }

        /// Кімнати одного об'єкта рахуються разом: щит у них спільний.
        void Recalc()
        {
            net = room == null ? null : new Net(new[] { room }.Concat(mates).ToList(), set); Plan.Net = Wall.Net = Chart.Net = net;
            if (Chart.Sel != null) Chart.Sel = net?.Lines.FirstOrDefault(l => l.Name == Chart.Sel.Name); Plan.SelLine = Plan.SelLine == null ? null : net?.Lines.FirstOrDefault(l => l.Name == Plan.SelLine.Name); Chart.Invalidate(); Plan.Invalidate();
        }
        void Mates()
        {
            mates.Clear(); if (room == null || string.IsNullOrEmpty(room.Object)) return;
            foreach (var k in known.Where(k => k.folder != room.Folder && k.obj == room.Object)) try { mates.Add(Room.Load(k.folder)); } catch (Exception e) when (!(e is OutOfMemoryException)) { }
        }
        void Settings(Action a)
        {
            a(); try { Net.Save(Folder ?? "", room, set); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Умови мережі не збережено: " + e.Message); }
            Fresh();
        }

        // MARK: кімнати

        /// Оновлює перелік; нову кімнату відкриває, лише якщо нічого не відкрито.
        public void Reload()
        {
            if (Folder == null) return;
            var all = !Directory.Exists(Folder) ? new List<(string, string, DateTime, string)>() : Directory.GetDirectories(Folder).Where(Library.IsRoom).Select(d =>
            {
                try { var r = Room.Load(d); return (d, (string.IsNullOrEmpty(r.Object) ? "" : r.Object + ": ") + r.Title, r.Created, r.Object); }
                catch (Exception e) when (!(e is OutOfMemoryException)) { return (d, Path.GetFileName(d) + " (не читається)", Directory.GetCreationTime(d), ""); }
            }).OrderByDescending(x => x.Item3).ToList();
            known.Clear(); known.AddRange(all.Select(x => (x.Item1, x.Item2, x.Item4)));
            filling = true; rooms.Items.Clear(); rooms.Items.AddRange(known.Select(k => (object)k.title).ToArray());
            int at = room == null ? -1 : known.FindIndex(k => k.folder == room.Folder); rooms.SelectedIndex = at; filling = false;
            if (at >= 0) { Mates(); Recalc(); }
            if (at < 0) { if (known.Count > 0) rooms.SelectedIndex = 0; else { room = null; Bind(); } }
        }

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
            set = room == null ? new NetSettings() : Net.Load(Folder ?? "", room); Mates(); Plan.SelLine = null; Chart.Sel = null; Chart.Top0(); Recalc();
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
            tab = name; checks = checks && (plan || walls); Plan.Visible = plan; Wall.Visible = walls; Chart.Visible = !plan && !walls; Chart.Page = name; Chart.Top0(); if (walls && Plan.Sel != null) Wall.Wall = Plan.Sel;
            if (walls) LoadPhoto(); Plan.Tool = null; Tools(); Side();
        }
        /// Нова тема або розмір тексту: рядки інструментів і панель будуються заново.
        public void Restyle() { panel.Width = (int)(LogicalToDeviceUnits(300) * Ink.Scale); Tools(); Side(); Plan.Invalidate(); Wall.Invalidate(); Chart.Invalidate(); }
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
            var b = new Button { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = on ? Ink.Petrol : Ink.Field, ForeColor = on ? Ink.OnPetrol : Ink.Text, Enabled = enabled, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(2), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderColor = on ? Ink.Petrol : Ink.Edge; b.Click += (s, e) => a(); return b;
        }
        static Button Menu(string t, Action<ContextMenuStrip> fill)
        {
            Button b = null; b = Btn(t, () => { var m = MenuColors.Make(b.Font); fill(m); m.Show(b, 0, b.Height); }); return b;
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
                    tools.Controls.Add(Btn("◀", () => Go(-1), false, list.Count > 1)); tools.Controls.Add(new Label { Text = $"Стіна {i + 1} з {list.Count}", AutoSize = true, Margin = new Padding(4, 10, 4, 0) }); tools.Controls.Add(Btn("▶", () => Go(1), false, list.Count > 1));
                    void T(string name, string t) => tools.Controls.Add(Btn(t, () => { Wall.Tool = Wall.Tool == name ? null : name; Wall.From = Wall.To = null; Wall.Invalidate(); Tools(); Side(); }, Wall.Tool == name));
                    T("Розетка", "Розетка"); T("Вимикач", "Вимикач");
                    bool other = Wall.Tool != null && !new[] { "Розетка", "Вимикач", "measure" }.Contains(Wall.Tool); Button b = null;
                    b = Btn(other ? Wall.Tool + " ▾" : "Інше ▾", () => { var m = MenuColors.Make(Font); foreach (var k in Kinds.Where(k => k != "Розетка" && k != "Вимикач")) Item(m, k, true, () => { Wall.Tool = k; Tools(); Side(); }); m.Show(b, 0, b.Height); }, other); tools.Controls.Add(b);
                    T("measure", "Виміряти");
                }
                else if (plan)
                {
                    void T(string name, string t) => tools.Controls.Add(Btn(t, () => { Plan.Tool = Plan.Tool == name ? null : name; Tools(); Side(); }, Plan.Tool == name));
                    T(null, "Вибрати"); T("Розетка", "Розетка"); T("Вимикач", "Вимикач"); T("Світильник", "Світло");
                    bool other = Plan.Tool != null && !new[] { "Розетка", "Вимикач", "Світильник" }.Contains(Plan.Tool); Button b = null;
                    b = Btn(other ? Plan.Tool + " ▾" : "Інше ▾", () => { var m = MenuColors.Make(Font); foreach (var k in Kinds.Where(k => k != "Розетка" && k != "Вимикач")) Item(m, k, true, () => { Plan.Tool = k; Tools(); Side(); }); m.Show(b, 0, b.Height); }, other); tools.Controls.Add(b);
                    tools.Controls.Add(Menu("Шари ▾", m =>
                    {
                        void L(string t, bool on, Action a) => Item(m, t, true, () => { a(); Plan.Invalidate(); }, on);
                        L("Розетки", Plan.ShowPower, () => Plan.ShowPower = !Plan.ShowPower); L("Світло", Plan.ShowLight, () => Plan.ShowLight = !Plan.ShowLight); L("Слабкий струм", Plan.ShowLow, () => Plan.ShowLow = !Plan.ShowLow); L("Траси кабелю", Plan.ShowCables, () => Plan.ShowCables = !Plan.ShowCables);
                        L("Розміри", Plan.ShowDims, () => Plan.ShowDims = !Plan.ShowDims); L("Меблі", Plan.ShowThings, () => Plan.ShowThings = !Plan.ShowThings);
                    }));
                    tools.Controls.Add(Btn("Прямі кути", () => Change(() => room.Square = !room.Square), room.Square));
                }
                if (plan || walls) tools.Controls.Add(Btn("Вмістити", () => { Plan.Fit(); Wall.Fit(); }));
                tools.Controls.Add(Btn("Скасувати", () => { room.Undo(); Fresh(); }, false, room.CanUndo)); tools.Controls.Add(Btn("Повернути", () => { room.Redo(); Fresh(); }, false, room.CanRedo));
            }
            tools.ResumeLayout();
        }
        void Change(Action a)
        {
            try { room.Edit(a); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Правку не збережено: " + e.Message); }
            Fresh();
        }
        void Fresh()
        {
            if (!room.Marks.Contains(Plan.SelMark)) Plan.SelMark = null; if (!room.Marks.Contains(Wall.Sel)) Wall.Sel = null;
            Recalc(); Wall.Invalidate(); if (IsHandleCreated) BeginInvoke(new Action(() => { Rebuild(); }));
        }
        /// Поки кнопку миші натиснуто, панель не чіпаємо: інакше клацання губиться.
        async void Rebuild() { while (MouseButtons != MouseButtons.None) await Task.Delay(30); if (!IsDisposed) { Tools(); Side(); } }
        void MarkMenu(Mark m, Point at)
        {
            var menu = MenuColors.Make(Font); if (m.Wall >= 0) Item(menu, "Показати на стіні", true, () => ShowWall(room.Walls[m.Wall]));
            Item(menu, "Поставити таку саму поруч", true, () => { var c = m.Copy(); if (c.Wall < 0) c.X = c.X < 0.8 ? c.X + 0.15 : c.X - 0.15; else { var w = room.Walls[c.Wall]; c.X = c.X + 0.3 < w.Scan ? c.X + 0.3 : Math.Max(0, c.X - 0.3); } Plan.SelMark = c; Change(() => room.Marks.Add(c)); });
            Item(menu, "Видалити", true, () => Change(() => room.Marks.Remove(m))); menu.Show(Plan, at);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (room != null && !(ActiveControl is TextBoxBase))
            {
                if (k == (Keys.Control | Keys.Z)) { room.Undo(); Fresh(); return true; }
                if (k == (Keys.Control | Keys.Y)) { room.Redo(); Fresh(); return true; }
                if (k == Keys.Escape) { Wall.Tool = Plan.Tool = null; Chart.Sel = Plan.SelLine = null; Wall.Sel = null; Plan.Sel = null; Plan.SelMark = null; Fresh(); return true; }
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
            Heads(); int wide = (int)(LogicalToDeviceUnits(268) * Ink.Scale);
            void Text(string t, bool head = false, Color? c = null) => side.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(wide, 0), ForeColor = c ?? (head ? Ink.Text : Ink.Soft), Font = new Font(head ? "Segoe UI Semibold" : "Segoe UI", head ? Font.Size + 2 : Font.Size), Margin = new Padding(0, head ? 2 : 1, 0, head ? 4 : 5) });
            void Row(string a, string b) { var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = wide, Margin = new Padding(0, 0, 0, 2) }; p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.55f)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.45f)); p.Controls.Add(new Label { Text = a, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(0) }); p.Controls.Add(new Label { Text = b, AutoSize = true, ForeColor = Ink.Text, Font = new Font("Segoe UI Semibold", Font.Size), Margin = new Padding(0), Anchor = AnchorStyles.Right }); side.Controls.Add(p); }
            TextBox Input(string label, string value, string button, Action<string> ok)
            {
                Text(label); var p = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6), WrapContents = false }; var t = new TextBox { Text = value, Width = (int)(LogicalToDeviceUnits(110) * Ink.Scale), BorderStyle = BorderStyle.FixedSingle, BackColor = Ink.Field, ForeColor = Ink.Text, Font = new Font("Segoe UI", Font.Size + 2), Margin = new Padding(0, 2, 6, 0) };
                t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ok(t.Text); } }; p.Controls.Add(t); p.Controls.Add(Btn(button, () => ok(t.Text), true)); side.Controls.Add(p); return t;
            }
            void Pair(string label, Control c) { var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = wide, Margin = new Padding(0, 0, 0, 3) }; p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.46f)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.54f)); p.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(0, 5, 0, 0) }); c.Width = (int)(wide * 0.52f); c.Margin = new Padding(0); p.Controls.Add(c); side.Controls.Add(p); }
            void Field(string label, string value, Func<string, bool> set) { var t = new TextBox { Text = value, BorderStyle = BorderStyle.FixedSingle, BackColor = Ink.Field, ForeColor = Ink.Text }; string last = value; void Go() { if (t.Text == last || t.IsDisposed) return; last = t.Text; if (!set(t.Text)) { last = value; t.Text = value; } } t.Leave += (s, e) => Go(); t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Go(); } }; Pair(label, t); }
            void Num(string label, double now, double min, double max, Action<double> set, string f = "0.#") => Field(label, now.ToString(f).Replace('.', ','), s => { var v = Ink.Number(s); if (v == null || v < min || v > max) { Say?.Invoke($"{label}: введи число від {min:0.#} до {max:0.#}"); return false; } set(v.Value); return true; });
            void Pick(string label, (string id, string name)[] list, string now, Action<string> set) { var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Ink.Field, ForeColor = Ink.Text }; c.Items.AddRange(list.Select(x => (object)x.name).ToArray()); c.SelectedIndex = Array.FindIndex(list, x => x.id == now); c.DropDownWidth = Math.Max(1, (int)(wide * 0.75f)); c.MaxDropDownItems = 14; c.SelectionChangeCommitted += (s, e) => { if (c.SelectedIndex >= 0) set(list[c.SelectedIndex].id); }; Pair(label, c); }
            void Tick(string label, bool on, Action<bool> set) { var c = new CheckBox { Text = label, Checked = on, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(0, 2, 0, 2) }; c.CheckedChanged += (s, e) => set(c.Checked); side.Controls.Add(c); }
            void LineInfo(Line l) { Text($"Лінія {l.No}: {l.Name}", true); Row("Потужність", Net.Kw(l.P)); Row("Струм", Net.Am(l.I)); Row("Автомат", l.Curve); Row("Кабель", l.Cable); Row("Довжина", Ink.One(l.Length) + " м"); Row("Втрата напруги", Ink.One(l.Drop) + "%"); }
            if (room != null && checks) Problems(wide);
            else if (room != null && !plan && !walls)
            {
                if (Chart.Sel != null) { LineInfo(Chart.Sel); foreach (var g in Chart.Sel.Dots.GroupBy(d => d.Title)) Row(g.Key, g.Count() + " шт."); side.Controls.Add(Btn("Показати на плані", () => { Plan.SelLine = Chart.Sel; Plan.SelMark = null; Plan.Sel = null; WantPlan?.Invoke(); })); }
                else if (tab == "docs") { Text("Документи", true); Text("Проєкт у PDF містить план, траси, групи, щит і специфікацію."); side.Controls.Add(Btn("Зберегти проєкт у PDF", () => Export("Проєкт.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, ProjectPdf())), true)); if (net.Lines.Count > 0) side.Controls.Add(Btn("Специфікація для Excel", () => Export("Специфікація.csv", "Таблиця|*.csv", f => File.WriteAllText(f, net.Csv(), new UTF8Encoding(true))))); side.Controls.Add(Btn("План у DXF", () => Export("План.dxf", "DXF|*.dxf", f => File.WriteAllText(f, room.Dxf(), Encoding.ASCII)))); }
                else
                {
                    Text("Умови мережі", true); Num("Дозволено, кВт", set.Limit, 1, 100, v => Settings(() => set.Limit = v)); Num("Одночасно, %", set.Together, 20, 100, v => Settings(() => set.Together = v));
                    Pick("Мережа", new[] { ("1", "1 фаза, 230 В"), ("3", "3 фази, 400 В") }, set.Phases.ToString(), v => Settings(() => set.Phases = int.Parse(v))); Pick("Траса", new[] { ("ceil", "Під стелею"), ("wall", "Уздовж стін"), ("floor", "По підлозі") }, set.Way, v => Settings(() => set.Way = v)); Pick("З'єднання", new[] { ("auto", "За навантаженням"), ("loop", "Шлейфом"), ("box", "Через коробки"), ("star", "Зіркою від щита") }, set.Topo, v => Settings(() => set.Topo = v));
                    if (tab == "board" && net.Shell > 0) { Row("Зайнято модулів", net.Modules.ToString()); Row("Щит", net.Shell + " модулів"); }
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
                else if (mark != null)
                {
                    var m = mark; var dot = net.Dots.FirstOrDefault(d => d.M == m); var k = Kind.Of(m.Kind); var line = net.Lines.FirstOrDefault(l => l.Dots.Any(d => d.M == m)); Text(dot?.Title ?? m.Kind, true);
                    if (m.Wall >= 0) Pick("Вид", (Kinds.Contains(m.Kind) ? Kinds : Kinds.Concat(new[] { m.Kind })).Select(x => (x, x)).ToArray(), m.Kind, v => Change(() => m.Kind = v));
                    if (k.Name == "Розетка") Pick("Прилад", Appliance.All.Select(a => (a.Id, a.Name)).ToArray(), Appliance.Of(m.Load).Id, v => Change(() => { m.Load = v; m.Watts = null; }));
                    if (k.Power) { Num("Потужність, Вт", dot?.W ?? 0, 0, 20000, v => Change(() => m.Watts = v)); }
                    if (k.Power || m.Kind == "Вимикач") Pick("Група", new[] { ("0", "Авто") }.Concat(Enumerable.Range(1, 9).Select(i => (i.ToString(), "Своя " + i))).ToArray(), m.Group.ToString(), v => Change(() => m.Group = int.Parse(v)));
                    if (m.Wall >= 0) { var w = room.Walls[m.Wall]; Num("Від кута, см", m.X * w.K * 100, 0, w.Length * 100, v => Change(() => m.X = v / 100 / w.K), "0"); Num("Від підлоги, см", m.Y * room.Hk * 100, 0, w.Height * room.Hk * 100, v => Change(() => m.Y = v / 100 / room.Hk), "0"); }
                    Field("Примітка", m.Note, s => { Change(() => m.Note = s.Trim()); return true; });
                    if (k.Power || m.Kind == "Вимикач") Tick("Розумний дім" + (m.Kind == "Вимикач" ? " (потрібен нуль)" : ""), m.Smart, v => Change(() => m.Smart = v));
                    if (k.Power) Tick("Працює без світла", m.Backup, v => Change(() => m.Backup = v));
                    if (line != null) { Row("Лінія " + line.No, line.Name); Row("Струм лінії", Net.Am(line.I)); Row("Кабель", line.Cable); Row("Автомат", line.Curve); }
                    var low = net.Low.FirstOrDefault(l => l.D.M == m); if (low != null) { Row("Кабель", k.Cable); Row("Довжина", Ink.One(low.Length) + " м"); }
                    var bb = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 4, 0, 0) }; if (!walls && m.Wall >= 0) bb.Controls.Add(Btn("На стіні", () => ShowWall(room.Walls[m.Wall]))); bb.Controls.Add(Btn("Видалити", () => Change(() => room.Marks.Remove(m)))); side.Controls.Add(bb);
                }
                else if (wall != null)
                {
                    Text($"Стіна {named.IndexOf(wall) + 1}", true);
                    Row("За сканом", Ink.M(wall.Scan) + " м"); if (Math.Abs(wall.Length - wall.Scan) > 0.0005) Row("Зараз", Ink.M(wall.Length) + " м");
                    double holes = wall.Holes.Sum(h => h.W * wall.K * h.H * room.Hk); Row("Площа без прорізів", (wall.Length * wall.Height * room.Hk - holes).ToString("0.0").Replace('.', ',') + " м²");
                    foreach (var h in wall.Holes) Row(h.Kind == "doors" ? "Двері" : h.Kind == "windows" ? "Вікно" : "Проріз", $"{Ink.M(h.W * wall.K)} × {Ink.M(h.H * room.Hk)}");
                    Input("Довжина за рулеткою, м", wall.Tape.HasValue ? Ink.M(wall.Tape.Value) : "", "Виправити", s => SetTape(wall, s));
                    if (wall.Tape.HasValue) side.Controls.Add(Btn("Повернути розмір скану", () => Change(() => wall.Tape = null)));
                    if (!walls) side.Controls.Add(Btn("Показати фото стіни", () => ShowWall(wall)));
                    else if (Wall.Photo != null) { if (Wall.Photo.Clear < 0.98) Text($"Стіну відкрито видно на {Wall.Photo.Clear * 100:0}%. Блідіше – меблі перед нею{(Wall.Photo.Seen < 0.995 ? ", штриховка – не знято" : "")}."); }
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
                    Text("Клацни стіну, щоб виправити її розмір. Подвійне клацання відкриває її фото.");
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
            side.ResumeLayout();
        }

        public event Action WantPlan;
        void Heads()
        {
            Clear(heads); heads.Visible = room != null && (plan || walls); if (!heads.Visible) return; int n = net.Problems.Count;
            heads.Controls.Add(Btn("Властивості", () => { checks = false; Side(); }, !checks)); heads.Controls.Add(Btn(n > 0 ? $"Перевірка: {n}" : "Перевірка", () => { checks = true; Side(); }, checks));
        }
        void Problems(int wide)
        {
            if (net.Problems.Count == 0) side.Controls.Add(new Label { Text = "Зауважень немає.", AutoSize = true, ForeColor = Ink.Soft });
            foreach (var p in net.Problems)
            {
                var q = p; var l = new Label { Text = p.text, AutoSize = true, MaximumSize = new Size(wide, 0), MinimumSize = new Size(wide, 0), Padding = new Padding(8), Margin = new Padding(0, 0, 0, 6), BorderStyle = BorderStyle.FixedSingle, ForeColor = Ink.Alert, BackColor = Ink.Paper, Cursor = Cursors.Hand };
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
                Ink.Title(f); var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(14) }; TextBox o = new TextBox { Text = room.Object, Width = 240, BackColor = Ink.Field, ForeColor = Ink.Text }, n = new TextBox { Text = room.Name, Width = 240, BackColor = Ink.Field, ForeColor = Ink.Text };
                p.Controls.Add(new Label { Text = "Об'єкт", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(o); p.Controls.Add(new Label { Text = "Кімната", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(n);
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
                    pages.Add(Sheet("Щит", $"Щит на {net.Shell} модулів, зайнято {net.Modules}. {Draft}", (g, box) => NetView.Board(g, box, net, null, null)));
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
