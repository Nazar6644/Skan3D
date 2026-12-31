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
        static readonly string[] Kinds = { "Розетка", "Вимикач", "Щит", "Лічильник", "Вивід світла", "Інтернет чи ТВ", "Стояк", "Труби", "Батарея", "Пошкодження", "Інше" };
        public readonly PlanView Plan = new PlanView { Dock = DockStyle.Fill };
        public readonly WallView Wall = new WallView { Dock = DockStyle.Fill, Visible = false };
        readonly ComboBox rooms = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        readonly FlowLayoutPanel tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 4, 6, 4), BackColor = Ink.Paper };
        readonly TableLayoutPanel side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12, 10, 12, 8), AutoScroll = true };
        readonly Dictionary<string, WallPhoto> photos = new Dictionary<string, WallPhoto>(); readonly HashSet<string> busy = new HashSet<string>();
        readonly List<(string folder, string title)> known = new List<(string, string)>();
        Room room; bool walls, filling; public string Folder; public event Action<string> Say;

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
                Item(m, "План у PDF", on, () => Export("План.pdf", "PDF|*.pdf", f => File.WriteAllBytes(f, Pdf(PlanImage()))));
                Item(m, "План у DXF для FreeCAD і AutoCAD", on, () => Export("План.dxf", "DXF|*.dxf", f => File.WriteAllText(f, room.Dxf(), Encoding.ASCII)));
                Item(m, "План картинкою", on, () => Export("План.png", "PNG|*.png", f => { using (var b = PlanImage()) b.Save(f, ImageFormat.Png); }));
                Item(m, "Фото цієї стіни", on && walls && Wall.Photo != null, () => Export($"Стіна {Wall.Wall.Id + 1}.jpg", "JPEG|*.jpg", f => { using (var b = new Bitmap(Wall.Photo.Image)) b.Save(f, ImageFormat.Jpeg); }));
                Item(m, "Розміри текстом", on, () => Export("Розміри.txt", "Текст|*.txt", f => File.WriteAllText(f, Report(), Encoding.UTF8)));
            }));
            var panel = new Panel { Dock = DockStyle.Right, Width = 290, BackColor = Ink.Panel };
            panel.Controls.Add(side);
            var mid = new Panel { Dock = DockStyle.Fill }; mid.Controls.Add(Plan); mid.Controls.Add(Wall); mid.Controls.Add(tools);
            Controls.Add(mid); Controls.Add(panel); Controls.Add(top);
            rooms.SelectedIndexChanged += (s, e) => { if (!filling && rooms.SelectedIndex >= 0) Open(known[rooms.SelectedIndex].folder); };
            Plan.Changed += Side; Wall.Changed += () => { if (Wall.Tool != null && Wall.Tool != "measure") { Wall.Tool = null; Tools(); } Side(); };
            Plan.OpenWall += () => ShowWall(Plan.Sel);
            Tools(); Side();
        }

        // MARK: кімнати

        /// Оновлює перелік; нову кімнату відкриває, лише якщо нічого не відкрито.
        public void Reload()
        {
            if (Folder == null) return;
            var all = !Directory.Exists(Folder) ? new List<(string, string, DateTime)>() : Directory.GetDirectories(Folder).Where(Library.IsRoom).Select(d =>
            {
                try { var r = Room.Load(d); return (d, (string.IsNullOrEmpty(r.Object) ? "" : r.Object + ": ") + r.Title, r.Created); }
                catch (Exception e) when (!(e is OutOfMemoryException)) { return (d, Path.GetFileName(d) + " (не читається)", Directory.GetCreationTime(d)); }
            }).OrderByDescending(x => x.Item3).ToList();
            known.Clear(); known.AddRange(all.Select(x => (x.Item1, x.Item2)));
            filling = true; rooms.Items.Clear(); rooms.Items.AddRange(known.Select(k => (object)k.title).ToArray());
            int at = room == null ? -1 : known.FindIndex(k => k.folder == room.Folder); rooms.SelectedIndex = at; filling = false;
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
            Plan.Room = Wall.Room = room; Plan.Sel = null; Plan.SelMark = null; Wall.Photo = null; Wall.Sel = null; Wall.Spot = Wall.From = Wall.To = null;
            Wall.Wall = room?.Walls.FirstOrDefault(w => w.Real); Plan.Fit(); Wall.Fit(); if (walls) LoadPhoto(); Tools(); Side();
        }

        void Example()
        {
            var d = Path.Combine(Folder, "Приклад кімнати");
            if (!File.Exists(Path.Combine(d, "kimnata.json"))) { Cursor = Cursors.WaitCursor; try { Demo.Make(d, 1200, 900, 32); } finally { Cursor = Cursors.Default; } }
            Reload(); rooms.SelectedIndex = known.FindIndex(k => k.folder == d);
        }

        public void ShowTab(bool wall)
        {
            walls = wall; Plan.Visible = !wall; Wall.Visible = wall; if (wall && Plan.Sel != null) Wall.Wall = Plan.Sel;
            if (wall) LoadPhoto(); Tools(); Side();
        }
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
            var b = new Button { Text = t, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = on ? Ink.Petrol : Color.White, ForeColor = on ? Color.White : Ink.Text, Enabled = enabled, Padding = new Padding(6, 3, 6, 3), Margin = new Padding(2), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderColor = on ? Ink.Petrol : Color.FromArgb(122, 137, 134); b.Click += (s, e) => a(); return b;
        }
        static Button Menu(string t, Action<ContextMenuStrip> fill)
        {
            Button b = null; b = Btn(t, () => { var m = new ContextMenuStrip { Font = b.Font }; fill(m); m.Show(b, 0, b.Height); }); return b;
        }
        static void Item(ContextMenuStrip m, string t, bool on, Action a) => m.Items.Add(new ToolStripMenuItem(t, null, (s, e) => a()) { Enabled = on });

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
                    b = Btn(other ? Wall.Tool + " ▾" : "Інше ▾", () => { var m = new ContextMenuStrip { Font = Font }; foreach (var k in Kinds.Skip(2)) Item(m, k, true, () => { Wall.Tool = k; Tools(); Side(); }); m.Show(b, 0, b.Height); }, other); tools.Controls.Add(b);
                    T("measure", "Виміряти");
                }
                else
                {
                    tools.Controls.Add(Btn("Розміри", () => { Plan.ShowDims = !Plan.ShowDims; Plan.Invalidate(); Tools(); }, Plan.ShowDims));
                    tools.Controls.Add(Btn("Меблі", () => { Plan.ShowThings = !Plan.ShowThings; Plan.Invalidate(); Tools(); }, Plan.ShowThings));
                    tools.Controls.Add(Btn("Прямі кути", () => Change(() => room.Square = !room.Square), room.Square));
                }
                tools.Controls.Add(Btn("Вмістити", () => { Plan.Fit(); Wall.Fit(); }));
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
            Plan.Invalidate(); Wall.Invalidate(); BeginInvoke(new Action(() => { Tools(); Side(); }));
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (room != null && !(ActiveControl is TextBoxBase))
            {
                if (k == (Keys.Control | Keys.Z)) { room.Undo(); Fresh(); return true; }
                if (k == (Keys.Control | Keys.Y)) { room.Redo(); Fresh(); return true; }
                if (k == Keys.Escape) { Wall.Tool = null; Wall.Sel = null; Plan.Sel = null; Plan.SelMark = null; Fresh(); return true; }
                var m = walls ? Wall.Sel : Plan.SelMark; if (k == Keys.Delete && m != null) { Change(() => room.Marks.Remove(m)); return true; }
            }
            return base.ProcessCmdKey(ref msg, k);
        }

        // MARK: права панель

        void Side()
        {
            side.SuspendLayout(); Clear(side); side.RowStyles.Clear();
            int wide = LogicalToDeviceUnits(262);
            void Text(string t, bool head = false, Color? c = null) => side.Controls.Add(new Label { Text = t, AutoSize = true, MaximumSize = new Size(wide, 0), ForeColor = c ?? (head ? Ink.Text : Ink.Soft), Font = new Font(head ? "Segoe UI Semibold" : "Segoe UI", head ? Font.Size + 2 : Font.Size), Margin = new Padding(0, head ? 2 : 1, 0, head ? 4 : 5) });
            void Row(string a, string b) { var p = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = wide, Margin = new Padding(0, 0, 0, 2) }; p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.55f)); p.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide * 0.45f)); p.Controls.Add(new Label { Text = a, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(0) }); p.Controls.Add(new Label { Text = b, AutoSize = true, ForeColor = Ink.Text, Font = new Font("Segoe UI Semibold", Font.Size), Margin = new Padding(0), Anchor = AnchorStyles.Right }); side.Controls.Add(p); }
            TextBox Input(string label, string value, string button, Action<string> ok)
            {
                Text(label); var p = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6), WrapContents = false }; var t = new TextBox { Text = value, Width = LogicalToDeviceUnits(110), Font = new Font("Segoe UI", Font.Size + 2), Margin = new Padding(0, 2, 6, 0) };
                t.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ok(t.Text); } }; p.Controls.Add(t); p.Controls.Add(Btn(button, () => ok(t.Text), true)); side.Controls.Add(p); return t;
            }
            if (room == null) { Text("Кімнати", true); Text("Тут з'явиться план, фото стін і розміри. Скани приходять із телефона самі."); }
            else
            {
                var mark = walls ? Wall.Sel : Plan.SelMark; var wall = walls ? Wall.Wall : Plan.Sel; var named = room.Walls.Where(w => w.Real).ToList();
                if (mark != null) MarkSide(mark, (t, h, c) => Text(t, h, c), Input);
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

        void MarkSide(Mark m, Action<string, bool, Color?> text, Func<string, string, string, Action<string>, TextBox> input)
        {
            var w = room.Walls[m.Wall]; text(m.Kind, true, null);
            var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(220), Margin = new Padding(0, 0, 0, 6) }; kind.Items.AddRange(Kinds); if (!Kinds.Contains(m.Kind)) kind.Items.Add(m.Kind); kind.SelectedItem = m.Kind;
            kind.SelectionChangeCommitted += (s, e) => { var k = (string)kind.SelectedItem; Change(() => m.Kind = k); }; side.Controls.Add(kind);
            void Cm(string label, double now, double max, Action<double> set) => input(label, (now * 100).ToString("0"), "Змінити", s =>
            {
                if (!double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) || v < 0 || v / 100 > max) { Say?.Invoke($"Введи число від 0 до {max * 100:0} см"); return; }
                Change(() => set(v / 100));
            });
            Cm("Від лівого кута, см", m.X * w.K, w.Length, v => m.X = v / w.K); Cm("Від підлоги, см", m.Y * room.Hk, w.Height * room.Hk, v => m.Y = v / room.Hk);
            var note = input("Примітка", m.Note, "Зберегти", s => Change(() => m.Note = s.Trim())); note.Width = LogicalToDeviceUnits(150);
            side.Controls.Add(Btn("Видалити", () => Change(() => room.Marks.Remove(m)))); if (!walls) side.Controls.Add(Btn("Показати на стіні", () => ShowWall(w)));
        }

        void SetTape(Wall w, string s)
        {
            var v = Ink.Meters(s);
            if (v == null || Math.Abs(v.Value / w.Scan - 1) > 0.3) { Say?.Invoke("Перевір число: воно надто відрізняється від скану"); return; }
            double was = w.Length; Change(() => w.Tape = v); Say?.Invoke($"План виправлено: стіна {(v.Value >= was ? "+" : "")}{(v.Value - was) * 100:0.#} см");
        }

        void Rename()
        {
            using (var f = new Form { Text = "Назва", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, Font = Font, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Ink.Paper })
            {
                var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(14) }; TextBox o = new TextBox { Text = room.Object, Width = 240 }, n = new TextBox { Text = room.Name, Width = 240 };
                p.Controls.Add(new Label { Text = "Об'єкт", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(o); p.Controls.Add(new Label { Text = "Кімната", AutoSize = true, Margin = new Padding(3, 7, 10, 3) }); p.Controls.Add(n);
                var ok = Btn("Зберегти", () => f.DialogResult = DialogResult.OK, true); p.Controls.Add(new Label()); p.Controls.Add(ok); f.Controls.Add(p); f.AcceptButton = ok;
                if (f.ShowDialog(this) == DialogResult.OK) { Change(() => { room.Object = o.Text.Trim(); room.Name = n.Text.Trim(); }); Reload(); }
            }
        }

        // MARK: файли

        void Export(string name, string filter, Action<string> write)
        {
            using (var d = new SaveFileDialog { FileName = Client.Safe(room.Title) + " " + name, Filter = filter, InitialDirectory = room.Folder })
                if (d.ShowDialog(this) == DialogResult.OK)
                    try { write(d.FileName); Say?.Invoke("Збережено: " + Path.GetFileName(d.FileName)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.ExternalException) { Say?.Invoke("Не збережено: " + e.Message); }
        }

        public Bitmap PlanImage()
        {
            const int W = 2339, H = 1654; var b = new Bitmap(W, H, PixelFormat.Format24bppRgb);
            using (var v = new PlanView { Room = room, Size = new Size(W, H - 170), Boost = 2.4f }) using (var g = Graphics.FromImage(b)) using (var big = new Font("Segoe UI Semibold", 30, GraphicsUnit.Pixel)) using (var f = new Font("Segoe UI", 22, GraphicsUnit.Pixel))
            {
                g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; b.SetResolution(96, 96); v.Draw(g);
                g.DrawLine(Pens.Black, 60, H - 150, W - 60, H - 150); g.DrawString((string.IsNullOrEmpty(room.Object) ? "" : room.Object + ". ") + room.Title, big, Brushes.Black, 60, H - 135);
                g.DrawString($"Площа {Ink.One(room.Area)} м². Висота {Ink.M(room.Height)} м. Розміри в метрах, ✓ – перевірено рулеткою. Решта за сканом телефона.", f, Brushes.DimGray, 60, H - 88); g.DrawString(DateTime.Now.ToString("dd.MM.yyyy"), f, Brushes.DimGray, 60, H - 54);
            }
            return b;
        }

        /// Один аркуш A4 з картинкою: відкривається будь-де й друкується.
        public static byte[] Pdf(Bitmap b)
        {
            byte[] jpg; int bw = b.Width, bh = b.Height; using (b) using (var m = new MemoryStream()) using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L); b.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); jpg = m.ToArray(); }
            var o = new MemoryStream(); var at = new List<long>(); void S(string s) { var x = Encoding.ASCII.GetBytes(s); o.Write(x, 0, x.Length); } void Obj(string s) { at.Add(o.Position); S($"{at.Count} 0 obj\n{s}\nendobj\n"); }
            S("%PDF-1.4\n"); Obj("<</Type/Catalog/Pages 2 0 R>>"); Obj("<</Type/Pages/Kids[3 0 R]/Count 1>>"); Obj("<</Type/Page/Parent 2 0 R/MediaBox[0 0 842 595]/Resources<</XObject<</P 4 0 R>>>>/Contents 5 0 R>>");
            at.Add(o.Position); S($"4 0 obj\n<</Type/XObject/Subtype/Image/Width {bw}/Height {bh}/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length {jpg.Length}>>\nstream\n"); o.Write(jpg, 0, jpg.Length); S("\nendstream\nendobj\n");
            const string d = "q 842 0 0 595 0 0 cm /P Do Q"; Obj($"<</Length {d.Length}>>\nstream\n{d}\nendstream"); long x0 = o.Position; S($"xref\n0 {at.Count + 1}\n0000000000 65535 f \n"); foreach (var p in at) S($"{p:0000000000} 00000 n \n"); S($"trailer\n<</Size {at.Count + 1}/Root 1 0 R>>\nstartxref\n{x0}\n%%EOF\n"); return o.ToArray();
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
