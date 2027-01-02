using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Skan3D
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 2 && args[0] == "--selftest") { Test(args[1]); return; }
            if (args.Length == 2 && args[0] == "--blender") { string r; try { Directory.CreateDirectory(args[1]); r = SceneTest.Blender(args[1]); } catch (Exception e) { r = "BLENDER FAILED " + e; } File.WriteAllText(Path.Combine(args[1], "blender.txt"), r); return; }
            if (args.Length == 2 && args[0] == "--shot") {
                try
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    // Перевірка працює без головного циклу, тому контекст вікна ставимо самі.
                    WindowsFormsSynchronizationContext.AutoInstall = false;
                    SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                    MainForm.Shots(args[1]);
                }
                catch (Exception e) { File.WriteAllText(args[1] + ".txt", "SHOT FAILED " + e); Environment.Exit(1); }
                return;
            }
            using (var one = new Mutex(true, "Skan3D-Windows", out bool first))
            {
                if (!first) { MessageBox.Show("Програма вже працює. Шукай її значок біля годинника.", "VOLTUM"); return; }
                MainForm.Look();
                var form = new MainForm(false);
                if (args.Contains("--tray")) { form.WindowState = FormWindowState.Minimized; form.ShowInTaskbar = false; }
                Application.Run(form);
            }
        }

        static void Test(string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            try
            {
                Task.Run(() => SelfTest.Run(dir, l => log.AppendLine(l))).GetAwaiter().GetResult();
                var fused = Fusion.SelfTest(dir);
                log.AppendLine(fused);
                if (!fused.StartsWith("ok")) throw new Exception("fusion");
                Demo.Test(dir, l => log.AppendLine(l));
                ElectricTest.Run(dir, l => log.AppendLine(l));
                SceneTest.Run(dir, l => log.AppendLine(l)); SiteTest.Run(Path.Combine(dir, "sait"), l => log.AppendLine(l));
                log.AppendLine("PC TEST OK");
            }
            catch (Exception e) { log.AppendLine("PC TEST FAILED " + e); }
            File.WriteAllText(Path.Combine(dir, "result.txt"), log.ToString(), Encoding.UTF8);
        }
    }

    class MainForm : Form
    {
        const string Key = @"Software\Skan3D", Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly Label folderLabel = new Label(), why = new Label { AutoSize = true, Margin = new Padding(3, 2, 3, 6), Visible = false };
        readonly Pipe site, scan; IEnumerable<Pipe> Pipes => new[] { site, scan };
        readonly ListView list = new ListView();
        readonly NotifyIcon tray = new NotifyIcon();
        Client client => scan.C;
        readonly RoomPage rooms = new RoomPage { Dock = DockStyle.Fill };
        readonly Panel filesPage = new Panel { Dock = DockStyle.Fill };
        static readonly (string id, string name)[] Pages = { ("home", "Проєкти"), ("draw", "Креслення"), ("plan", "План"), ("wall", "Стіна"), ("load", "Навантаження"), ("board", "Щит"), ("docs", "Документи"), ("work", "Роботи") };
        readonly TopBar steps = new TopBar { Dock = DockStyle.Top, Steps = Pages };
        readonly Label bar = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        readonly Entry addressBox = new Entry("", new Font("Segoe UI", 14f)) { Width = 190 }; TextBox address => addressBox.Box;
        readonly FlowLayoutPanel manual = new FlowLayoutPanel { AutoSize = true, Visible = false };
        bool quitting, told, working, hurry;
        readonly System.Collections.Generic.HashSet<string> failed = new System.Collections.Generic.HashSet<string>();

        public MainForm(bool demo)
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Skan3D");
            Directory.CreateDirectory(data);
            var folder = Get("folder") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Скан 3D");
            site = new Pipe { Name = "VOLTUM", Reg = "key2", Where = "«Ще», тоді «Зв'язок із комп'ютером»", What = "Робота на об'єкті: план, розмітка, фото, виміри", C = new Client(Path.Combine(data, "voltum.txt")) { Port = 8081, Service = "_voltum", App = "VOLTUM", Address = Known().FirstOrDefault(), Key = LoadKey("key2"), Folder = folder } };
            scan = new Pipe { Name = "Скан 3D", Reg = "key", Where = "«Комп'ютер» угорі", What = "Скани речей, моделі та розміри", C = new Client(Path.Combine(data, "received.txt")) { Address = Known().FirstOrDefault(), Key = LoadKey("key"), Folder = folder } };
            site.Mail = new Courier(site.C, rooms);

            if (!demo) Firm.Home = data; if (!demo) rooms.Past = Path.Combine(data, "istoriia");
            if (!demo) { try { var q = (Get("boky") ?? "").Split(';'); if (q.Length == 4) { RoomPage.SideW = Math.Max(250, Math.Min(620, int.Parse(q[0]))); RoomPage.SideShut = q[1] == "1"; BoardView.PalW = Math.Max(150, Math.Min(360, int.Parse(q[2]))); BoardView.Shut = q[3] == "1"; } } catch (FormatException) { } rooms.Sized += () => Set("boky", $"{RoomPage.SideW};{(RoomPage.SideShut ? 1 : 0)};{BoardView.PalW:0};{(BoardView.Shut ? 1 : 0)}"); }
            Text = "VOLTUM";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10f * Ink.Scale);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1180, 700);
            MinimumSize = new Size(960, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ink.Paper;
            AllowDrop = true;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(20, 16, 20, 16) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var cards = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 6) }; foreach (var q in Pipes) cards.Controls.Add(Card(q)); why.ForeColor = Ink.Soft;

            var tryIt = new FlatBtn();
            StyleButton(tryIt, "Знайти", true);
            manual.Controls.AddRange(new Control[] { new Label { Text = "Адреса з телефона:", AutoSize = true, Margin = new Padding(3, 10, 6, 0) }, addressBox, tryIt });
            tryIt.Click += (s, e) => TryAddress();
            address.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; TryAddress(); } };

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Columns.Add("Скан", 330);
            list.Columns.Add("Що всередині", 260);
            list.Columns.Add("Розмір", 100, HorizontalAlignment.Right);
            list.Columns.Add("Коли", 120);
            // Останній стовпець – до краю, щоб поруч із заголовком не лишалося білої смуги.
            list.ClientSizeChanged += (s, e) => { int rest = list.ClientSize.Width - list.Columns.Cast<ColumnHeader>().Take(3).Sum(c => c.Width); if (rest > 60 && list.Columns[3].Width != rest) list.Columns[3].Width = rest; };
            list.BackColor = Ink.Field;
            list.ForeColor = Ink.Text;
            // Заголовок таблиці Windows не перефарбовує, тому малюємо його самі.
            list.OwnerDraw = true;
            list.DrawItem += (s, e) => e.DrawDefault = true;
            list.DrawSubItem += (s, e) => e.DrawDefault = true;
            list.DrawColumnHeader += (s, e) =>
            {
                using (var b = new SolidBrush(Ink.Panel)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, Rectangle.Inflate(e.Bounds, -6, 0), Ink.Soft, TextFormatFlags.VerticalCenter | (e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right : TextFormatFlags.Left));
            };
            list.DoubleClick += (s, e) => { if (list.SelectedItems.Count > 0) OpenScan((string)list.SelectedItems[0].Tag); };

            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
            buttons.Controls.Add(Make("Відкрити теку", true, () => { Directory.CreateDirectory(client.Folder); Process.Start("explorer.exe", "\"" + client.Folder + "\""); }));
            buttons.Controls.Add(Make("Додати скан із файлу…", false, () =>
            {
                using (var d = new OpenFileDialog { Multiselect = true, Title = "Архів скану або файл кімнати", Filter = "Скани|*.zip;kimnata.json;plan.dxf|Усі файли|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) Import(d.FileNames);
            }));
            buttons.Controls.Add(Make("Надіслати на телефон…", false, async () =>
            {
                using (var d = new OpenFileDialog { Multiselect = true, Title = "Файли для телефона" })
                    if (d.ShowDialog(this) == DialogResult.OK) await Send(d.FileNames);
            }));
            buttons.Controls.Add(Make("Змінити теку…", false, () =>
            {
                using (var d = new FolderBrowserDialog { SelectedPath = client.Folder, Description = "Куди складати нові скани" })
                    if (d.ShowDialog(this) == DialogResult.OK) { foreach (var q in Pipes) q.C.Folder = d.SelectedPath; Set("folder", d.SelectedPath); ShowFolder(); rooms.Folder = d.SelectedPath; rooms.Reload(); FillList(); }
            }));

            var auto = new CheckBox { Text = "Запускати разом з Windows", AutoSize = true, Margin = new Padding(3, 6, 20, 0) };
            using (var k = Registry.CurrentUser.OpenSubKey(Run)) auto.Checked = k?.GetValue("Skan3D") != null;
            // Файл програми змінив назву: автозапуск має вести на нинішній.
            if (auto.Checked && !demo) using (var k = Registry.CurrentUser.CreateSubKey(Run)) k.SetValue("Skan3D", "\"" + Application.ExecutablePath + "\" --tray");
            auto.CheckedChanged += (s, e) =>
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run))
                    if (auto.Checked) k.SetValue("Skan3D", "\"" + Application.ExecutablePath + "\" --tray"); else k.DeleteValue("Skan3D", false);
            };
            folderLabel.AutoSize = true;
            folderLabel.ForeColor = Ink.Soft;
            folderLabel.Margin = new Padding(3, 7, 3, 0);
            var bottom = new FlowLayoutPanel { AutoSize = true };
            bottom.Controls.AddRange(new Control[] { auto, folderLabel });

            root.Controls.Add(cards, 0, 0);
            root.Controls.Add(why, 0, 2);
            root.Controls.Add(manual, 0, 3);
            root.Controls.Add(list, 0, 4);
            root.Controls.Add(buttons, 0, 5);
            root.Controls.Add(bottom, 0, 6);
            filesPage.Controls.Add(root);
            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(rooms);
            body.Controls.Add(filesPage);
            steps.Go += id => { if (id == "undo") rooms.Undo(); else if (id == "redo") rooms.Redo(); else if (id == "find") Seek(); else if (id == "look") LookMenu(); else if (id == "hist") { var z = steps.Spot("hist"); var m = rooms.HistoryMenu(); MenuColors.Open(m, steps, z.Right - m.PreferredSize.Width, steps.Height, z); } else Show(id); };
            rooms.Changed += () => { steps.CanUndo = rooms.CanUndo; steps.CanRedo = rooms.CanRedo; steps.Invalidate(); };
            steps.Hint = id => id == "undo" ? rooms.UndoName : id == "redo" ? rooms.RedoName : id == "hist" ? "Історія: усі дії в проєкті" : id == "look" ? "Вигляд" : id == "phone" ? steps.Pill + ". Тут з'єднують телефон і видно отримані файли" : id == "find" ? "Знайти дію, прилад, кімнату чи документ (Ctrl+K)" : null;
            steps.Fix();
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Ink.Panel, ForeColor = Ink.Soft, Padding = new Padding(10, 0, 0, 0) };
            foot.Controls.Add(bar);
            Controls.Add(body);
            Controls.Add(steps);
            Controls.Add(foot);
            rooms.Say += t => bar.Text = t;
            rooms.WantWall += () => Show("wall");
            rooms.WantPlan += () => Show("plan");
            rooms.WantHome += () => Show("home");
            rooms.WantBoard += () => Show("board"); rooms.WantDraw += () => Show("draw"); rooms.WantWork += () => Show("work"); rooms.WantDocs += () => Show("docs");
            rooms.Folder = client.Folder;
            bar.Text = "F1: усі клавіші";
            ShowFolder();

            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += async (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f.All(Library.IsScan)) Import(f); else await Send(f); };

            rooms.Restyle();
            ForeColor = Ink.Text;
            foreach (var t in Pipes.Select(q => q.Code.Box).Concat(new[] { address })) { t.BackColor = Ink.Field; t.ForeColor = Ink.Text; }
            HandleCreated += (s, e) => { Ink.Title(this); steps.Fix(); };
            Show("home");
            if (demo)
            {
                Say(site, "Знайшов телефон. Введи код", AskFor(site), true); site.Code.Box.Text = "1111 2222 3333 4444"; scan.Online = true; Say(scan, "На зв'язку через кабель", "Усе передано.");
                return;
            }

            RoomPage.Swift = true; tray.Icon = Icon;
            tray.Text = "VOLTUM";
            tray.Visible = true;
            tray.DoubleClick += (s, e) => Restore();
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Items.Add("Відкрити", null, (s, e) => Restore());
            tray.ContextMenuStrip.Items.Add("Вийти", null, (s, e) => { quitting = true; Close(); });
            FormClosing += (s, e) =>
            {
                if (rooms.Draw.Visible) rooms.SyncDraft();
                if (quitting || e.CloseReason != CloseReason.UserClosing) { tray.Visible = false; return; }
                e.Cancel = true;
                Hide();
                if (!told) { told = true; tray.ShowBalloonTip(4000, "VOLTUM працює далі", "Щоб закрити зовсім, натисни правою кнопкою на значок і вибери «Вийти».", ToolTipIcon.Info); }
            };
            Shown += async (s, e) =>
            {
                if (WindowState == FormWindowState.Minimized) Hide();
                try { rooms.Reload(); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { bar.Text = x.Message; }
                FillList();
                if (Pipes.All(q => q.C.Key == null)) Show("phone");
                await Task.WhenAll(Pipes.Select(Loop));
            };
        }

        /// Пошук по всій програмі.
        List<Deed> Deeds() { var o = steps.Steps.Select(s => new Deed { Icon = s.id, Name = s.name, What = "сторінка", Do = () => Show(s.id) }).Concat(rooms.Deeds(Show)).ToList(); o.Add(new Deed { Icon = "undo", Name = rooms.UndoName, What = "Ctrl+Z", Do = rooms.Undo }); o.Add(new Deed { Icon = "redo", Name = rooms.RedoName, What = "Ctrl+Y", Do = rooms.Redo }); foreach (var (id, t) in new[] { ("light", "Світла тема"), ("dark", "Темна тема") }) o.Add(new Deed { Icon = "look", Name = t, What = "вигляд програми", Do = () => { Set("theme", id); Restyle(id == "dark"); } }); return o; }
        void Seek() { if (OwnedForms.OfType<Seeker>().Any()) return; new Seeker(Deeds(), this).Show(); }
        protected override bool ProcessCmdKey(ref Message msg, Keys k) { if (k == (Keys.Control | Keys.K)) { Seek(); return true; } return base.ProcessCmdKey(ref msg, k); }

        static void StyleButton(Button b, string text, bool main)
        {
            b.Text = text;
            b.AutoSize = true;
            b.Padding = new Padding(8, 3, 8, 3);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Ink.Petrol;
            b.BackColor = main ? Ink.Petrol : Ink.Field;
            b.ForeColor = main ? Ink.OnPetrol : Ink.Petrol;
        }
        static Button Make(string text, bool main, Action click)
        {
            var b = new FlatBtn();
            StyleButton(b, text, main);
            b.Click += (s, e) => click();
            return b;
        }

        static string Get(string n) { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k?.GetValue(n) as string; }
        /// Ключ зашифровано для твого облікового запису Windows.
        static byte[] LoadKey(string name)
        {
            try { var s = Get(name); return s == null ? null : ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser); }
            catch { return null; }
        }
        static void Set(string n, string v) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) if (v == null) k.DeleteValue(n, false); else k.SetValue(n, v); }

        void Restore() { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); }
        void ShowFolder() => folderLabel.Text = "Тека: " + client.Folder;
        void Say(Pipe p, string a, string b, bool needCode = false)
        {
            if (p.Status.Text != a) p.Status.Text = a; if (p.Hint.Text != b) p.Hint.Text = b; p.Row.Visible = needCode; p.Status.ForeColor = p.Online ? Ink.GoodText : Ink.Text; bool live = Pipes.Any(q => q.Online && q.C.Key != null && !q.Ask); string pill = live ? "Телефон на зв'язку" : Pipes.All(q => q.C.Key == null) ? "З'єднати телефон" : "Телефон не поруч"; if (steps.Live != live || steps.Pill != pill) { steps.Live = live; steps.Pill = pill; steps.Invalidate(); }
        }
        static string AskFor(Pipe p) => $"На iPhone відкрий {p.Name}, вибери {p.Where}. Код треба ввести лише раз.";
        /// Картка додатка: що це, стан зв'язку й поле для коду.
        Control Card(Pipe p)
        {
            var c = new CardPanel { Width = (int)(520 * Ink.Scale), Height = (int)(176 * Ink.Scale), Margin = new Padding(0, 0, 12, 6), Padding = new Padding(18, 14, 18, 14) }; int w = c.Width - 44; Label L(float size, bool bold, Color color) => new Label { AutoSize = true, MaximumSize = new Size(w, 0), Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size * Ink.Scale), ForeColor = color, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 3) };
            var all = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ink.Field }; var name = L(13, true, Ink.Text); name.Text = p.Name; var what = L(10, false, Ink.Soft); what.Text = p.What; p.Status = L(11, true, Ink.Text); p.Status.Margin = new Padding(0, 8, 0, 2); p.Hint = L(10, false, Ink.Soft); StyleButton(p.Pair, "З'єднати", true); p.Row.Controls.AddRange(new Control[] { p.Code, p.Pair }); p.Code.Margin = new Padding(0, 3, 8, 0); p.Code.Box.MaxLength = 24; p.Code.Box.AccessibleName = "Код з телефона, " + p.Name; p.Pair.Click += async (s, e) => await DoPair(p); p.Code.Box.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await DoPair(p); } };
            all.Controls.AddRange(new Control[] { name, what, p.Status, p.Hint, p.Row }); c.Controls.Add(all); return c;
        }

        void Show(string id)
        {
            steps.On = id;
            steps.Invalidate();
            bool phoneTab = id == "phone";
            rooms.Visible = !phoneTab;
            filesPage.Visible = phoneTab;
            if (!phoneTab) rooms.ShowTab(id);
            bar.Text = id == "plan" || id == "wall" ? "Коліщатко: масштаб. Пробіл або середня кнопка: рух. F: вмістити все. F1: усі клавіші" + (id == "plan" ? ". S розетка, B вимикач, C світло" : "") : id == "board" ? "Клацни клему, потім іншу: з'явиться провід. Модулі тягни по рейках. Delete прибирає, Esc скасовує. F1: усі клавіші" : id == "draw" ? "Кімнату тягни від кута до кута, розмір набирай цифрами в см. F1: усі клавіші" : id == "load" ? "Клацни групу, щоб побачити подробиці й показати її на плані" : "";
        }

        /// Тема й розмір тексту – до створення вікна: його частини беруть кольори вже під час створення.
        public static void Look()
        {
            Ink.Use(WantDark());
            Ink.Scale = Ink.Number(Get("size")) is double z && z >= 1 && z <= 1.5 ? (float)z : 1;
        }
        static bool WantDark()
        {
            var t = Get("theme");
            if (t != null) return t == "dark";
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        void Restyle(bool dark)
        {
            var map = Ink.Use(dark);
            SuspendLayout();
            Font = new Font("Segoe UI", 10f * Ink.Scale);
            Ink.Repaint(this, map);
            steps.Fix();
            rooms.Restyle();
            ResumeLayout(true);
            if (IsHandleCreated) Ink.Title(this);
        }
        void LookMenu()
        {
            var m = MenuColors.Make(Font);
            void Theme(string id, string t) => MenuColors.Item(m, t, () => { Set("theme", id); Restyle(WantDark()); }, true, Get("theme") == id);
            Theme(null, "Тема як у Windows"); Theme("light", "Світла"); Theme("dark", "Темна");
            m.Items.Add(new ToolStripSeparator());
            void Size(string v, string t) => MenuColors.Item(m, t, () => { Set("size", v); Ink.Scale = (float)Ink.Number(v).Value; Restyle(Ink.Dark); }, true, Math.Abs(Ink.Scale - Ink.Number(v).Value) < 0.01);
            Size("1", "Текст звичайний"); Size("1.15", "Текст більший"); Size("1.3", "Текст великий");
            var z = steps.Spot("look");
            MenuColors.Open(m, steps, z.Right - m.PreferredSize.Width, steps.Height, z);
        }

        /// Будинок на два поверхи з трьома щитами: сторінка проєктів, дерево щитів, шини, вибір рамкою, перелік клавіш.
        static void Projects(string path, string from)
        {
            var root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "shots2"); if (Directory.Exists(root)) Directory.Delete(root, true); Directory.CreateDirectory(root); var src = Path.Combine(from, "Приклад кімнати");
            Room Make(string name, int floor, string kind) { var d = Path.Combine(root, name); Directory.CreateDirectory(d); foreach (var f in Directory.GetFiles(src)) if (Path.GetFileName(f) != "pravky.json" && !f.EndsWith("elektryka.json")) File.Copy(f, Path.Combine(d, Path.GetFileName(f))); var r = Room.Load(d); r.Edit(() => { r.Object = ""; r.Name = name; r.Floor = floor; if (kind == "") return; Demo.Wire(r, r.Walls.OrderByDescending(x => x.Scan).First().Id); if (kind == "mini") { foreach (var m in r.Marks.Where(m => m.Kind == "Розетка").Skip(3).ToList()) r.Marks.Remove(m); } if (kind == "no") r.Marks.RemoveAll(m => m.Kind == "Щит"); }); return r; }
            Make("Вітальня", 1, "all"); Make("Кухня", 1, "no"); Make("Спальня", 2, "mini"); Make("Гараж", 1, "mini"); Make("Кабінет на Шевченка", 1, ""); Project.New(root, "Квартира, Набережна 12", "flat", "", ""); Project.New(root, "Будинок, Опришівці", "house", "Іван Петрович", "");
            foreach (var n in new[] { "Вітальня", "Кухня", "Спальня", "Гараж" }) { var all = Project.All(root, Directory.GetDirectories(root).Select(Room.Load)); Project.Move(root, all.SelectMany(p => p.Rooms).First(r => r.Name == n), all.First(p => p.Rooms.Any(r => r.Name == n)), all.First(p => p.Name.StartsWith("Будинок"))); new Net(all.First(p => p.Name.StartsWith("Будинок")).Rooms, all.First(p => p.Name.StartsWith("Будинок")).Set); }
            using (var f = new MainForm(true))
            {
                f.rooms.Folder = f.client.Folder = root; f.Show(); f.rooms.Reload(); void Wait(int ms) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(20); } }
                void Save(string n) { Wait(400); using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.ChangeExtension(path, null) + n + ".png"); } }
                f.Show("home"); Save("18"); f.rooms.GoProject("o:будинок, опришівці"); Save("19"); f.Show("board"); f.rooms.Board.Whole = true; f.rooms.Board.Stale(); f.Show("board"); Save("20"); f.rooms.ShowPanel(1); Save("21"); f.rooms.ShowPanel(0); BoardView.Shelf.Add("bus"); f.rooms.Board.Add("bn4"); Save("22");
                f.rooms.Undo(); f.rooms.Choose(Path.Combine(root, "Вітальня")); f.Show("plan"); foreach (var m in f.rooms.Room.Marks.Where(m => m.Kind == "Розетка").Take(3)) f.rooms.Plan.Many.Add(m); f.rooms.Plan.Settle(); Save("23");
                f.rooms.Plan.Many.Clear(); f.rooms.Plan.Many.Add(f.rooms.Room.Marks.First(m => m.Kind == "Розетка")); f.rooms.Plan.Settle(); f.rooms.Plan.Type('1'); f.rooms.Plan.Type('2'); f.rooms.Plan.Type('0'); Save("24");
                using (var t = new System.Windows.Forms.Timer { Interval = 700 }) { t.Tick += (s, e) => { t.Stop(); var d = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal); if (d == null) return; using (var b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size)); b.Save(Path.ChangeExtension(path, null) + "25.png"); } d.Close(); }; t.Start(); f.rooms.Keys0(); }
                File.WriteAllBytes(Path.ChangeExtension(path, null) + "2.pdf", f.rooms.ProjectPdf());
                // Резерв, слабкострумовий щит, документи.
                f.rooms.Plan.Typed = ""; f.rooms.Plan.Many.Clear(); BoardView.Shelf.Clear(); BoardView.Shelf.Add("res"); f.rooms.Try0(s => { s.Reserve = "both"; s.LowBoard = "on"; }); f.Show("load"); Save("26"); f.Show("board"); f.rooms.ShowKind("res"); Save("27"); f.rooms.ShowKind("low"); Save("28"); f.Show("docs"); f.rooms.GoDoc("loads"); Save("29"); f.rooms.GoDoc("contract"); Save("30");
                File.WriteAllBytes(Path.ChangeExtension(path, null) + "3.pdf", f.rooms.PackPdf(f.rooms.Docs.All.Select(d => d.Id)));
                // Креслення з нуля: так, як це робить людина.
                Project.New(root, "Новий дім", "house", "", ""); f.rooms.Reload(); f.rooms.GoProject("o:новий дім"); f.Show("draw"); Save("31"); f.rooms.Sketch(); Save("32"); f.Show("plan"); Save("33");
                // Версія 4: помічник, коробки, картки груп, живий щит, графік відключень, наліпки.
                f.rooms.Arrange("live"); Save("34"); f.rooms.GoProject("o:будинок, опришівці"); f.rooms.Choose(Path.Combine(root, "Вітальня")); f.rooms.Try0(s => { s.Topo = "box"; s.Brand = "vvgls"; s.LayAll = "gofrw"; s.Outage = Energy.Plans[3].mask; }); f.Show("plan"); f.rooms.PutBoxes(); var jb = f.rooms.Room.Marks.FirstOrDefault(m => m.Kind == Net.BoxKind); if (jb != null) { f.rooms.Plan.SelMark = jb; f.rooms.Plan.Settle0(); } Save("35");
                f.Show("board"); f.rooms.ShowPanel(0); Save("36"); f.rooms.Board.GoLive(true); var hit = f.rooms.Board.Net.Root.Lines.First(l => !l.Feeder && !l.Lit); f.rooms.Board.SelLine = hit.Key; f.rooms.Board.Live.Short(hit); f.rooms.ShowPanel(0); f.rooms.Board.SelLine = hit.Key; Save("37"); f.rooms.Board.GoLive(false); f.Show("load"); f.rooms.SideEnd(900); Save("38"); f.Show("docs"); f.rooms.GoDoc("labels"); Save("39"); f.Show("plan"); f.rooms.Plan.SelMark = null; f.rooms.Plan.SelLine = f.rooms.Board.Net.Lines.First(l => l.Key.StartsWith("sock")); f.rooms.Plan.Settle0(); Save("40");
                // Імпорт із Blender: вікно з тим, що знайдено, і готове креслення.
                var (own, its) = SceneTest.House0(Path.GetDirectoryName(root)); var file = Path.Combine(root, "Будинок біля річки.glb"); File.WriteAllBytes(file, Scene3.Glb(Model3.Make(own, its, new Net(own, its)), "Дім")); var found = House.Find(Scene3.Open(file)); File.Delete(file);
                using (var t = new System.Windows.Forms.Timer { Interval = 700 }) { t.Tick += (s, e) => { t.Stop(); var d = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal); if (d == null) return; using (var b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size)); b.Save(Path.ChangeExtension(path, null) + "41.png"); } d.Close(); }; t.Start(); double w = 0, o = 0.4; f.rooms.Preview(found, "Будинок біля річки.blend", ref w, ref o); }
                Project.New(root, "Будинок біля річки", "house", "", ""); f.rooms.Reload(); f.rooms.Build(Project.All(root, Directory.GetDirectories(root).Select(Room.Load)).First(p => p.Name == "Будинок біля річки").Key, found); f.Show("draw"); Save("42"); f.Show("plan"); Save("43"); f.Show("board"); Save("44");
                using (var t = new System.Windows.Forms.Timer { Interval = 700 }) { t.Tick += (s, e) => { t.Stop(); var d = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal); if (d == null) return; using (var b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size)); b.Save(Path.ChangeExtension(path, null) + "45.png"); } d.Close(); }; t.Start(); double w = 0, o = 0.4; f.rooms.Preview(SceneTest.Shell0(), "Мій дім.blend", ref w, ref o); }
                f.Show("draw"); f.rooms.Draw.Tool = "cut"; f.rooms.Draw.Aim(new P2(2, 0.3)); f.rooms.Restyle(); Save("46");
                // Версія 5: стеля, підлога, об'єм, пакет документів.
                f.rooms.Demo5(); f.Show("plan"); f.rooms.GoLayer(""); Save("47"); f.rooms.GoLayer("top"); Save("48"); f.rooms.GoLayer("floor"); Save("49"); f.rooms.GoLayer("3d"); Save("50"); f.rooms.GoLayer(""); f.Show("docs"); f.rooms.GoDoc("title"); f.rooms.Docs.Finish(); Save("51"); f.rooms.GoDoc("general"); Save("52"); f.rooms.GoDoc("estimate"); Save("53"); File.WriteAllBytes(Path.ChangeExtension(path, null) + "5.docx", f.rooms.WordOf(f.rooms.Docs.All)); File.WriteAllBytes(Path.ChangeExtension(path, null) + "5.xlsx", f.rooms.ExcelAll()); f.rooms.Draw.Tool = null;
                Again(f, root, path);
                f.Show("plan"); { var all = f.Deeds(); int N(string q) => Seeker.Match(all, q).Count; if (all.Count < 90 || N("кошторис") == 0 || N("розетк") < 3 || N("тепла підлога") == 0 || N("щось неіснуюче") != 0 || Seeker.Match(all, "договір")[0].Name != "Договір") throw new Exception("Пошук дій: " + all.Count); foreach (var q in new[] { "договір", "кухня", "план стелі", "люстра", "вимикач" }) { Seeker.Match(all, q)[0].Do(); Application.DoEvents(); } } f.rooms.GoLayer(""); f.rooms.Plan.Tool = null; Save("54"); using (var k = new Seeker(f.Deeds(), f)) { k.Show(); k.Type0("світ"); Wait(300); using (var b = new Bitmap(k.Width, k.Height)) { k.DrawToBitmap(b, new Rectangle(Point.Empty, k.Size)); b.Save(Path.ChangeExtension(path, null) + "55.png"); } }
                { f.TopMost = true; f.Location = new Point(0, 0); f.Activate(); void Real(string n) { Wait(700); try { using (var b = new Bitmap(f.Width, f.Height)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(f.Location, Point.Empty, f.Size); b.Save(Path.ChangeExtension(path, null) + n + ".png"); } } catch (System.ComponentModel.Win32Exception) { } }
                  f.Show("plan"); Real("56"); { Gpu.Reset0(); f.rooms.Plan.Refresh(); f.Refresh(); if (Gpu.Dead) throw new Exception("Відеокарта не відновилася: " + Gpu.Why); Wait(200); var v = f.rooms.Plan; var at = v.PointToScreen(new Point(6, v.Height - 6)); using (var b = new Bitmap(1, 1)) { bool got = true; try { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(at, Point.Empty, b.Size); } catch (System.ComponentModel.Win32Exception) { got = false; } var q = b.GetPixel(0, 0); if (got && Math.Abs(q.R - Ink.Paper.R) + Math.Abs(q.G - Ink.Paper.G) + Math.Abs(q.B - Ink.Paper.B) > 12) throw new Exception("На екрані лишився старий кадр: " + q); } } f.rooms.GoLayer("top"); Real("59"); f.rooms.GoLayer("3d"); Real("60"); f.rooms.GoLayer(""); f.Show("wall"); Real("61"); f.Show("draw"); Real("62"); f.Show("load"); Real("63"); f.Show("home"); Real("64"); f.Show("plan"); f.Restyle(true); Real("65"); f.Restyle(false); f.Show("docs"); f.rooms.GoDoc("title"); f.rooms.Docs.Finish(); Application.DoEvents(); f.rooms.Docs.Refresh(); f.rooms.Docs.Press0("address"); Real("57"); f.Show("board"); Real("58"); File.AppendAllText(Path.ChangeExtension(path, null) + ".png.txt", Flicker(f)); f.TopMost = false; }
                // Спільний проєкт із телефоном.
                f.rooms.Reload(); f.rooms.GoProject("o:будинок, опришівці"); f.rooms.Choose(Path.Combine(root, "Вітальня")); f.Show("plan"); SiteTest.Live(f.rooms, Wait, "o:будинок, опришівці"); f.rooms.Choose(Path.Combine(root, "Вітальня"));
                Speed(f, Path.ChangeExtension(path, null) + ".png.txt");
                f.Size = new Size(1500, 950); f.rooms.DemoWork(Path.Combine(root, "Будинок, Опришівці, з об'єкта")); f.Show("work"); Save("70"); f.rooms.WorkView.Go("n:dn" + "Клієнт просить ще одну розетку біля холодильника".Length); Save("71"); f.Show("plan"); Save("72"); f.Show("docs"); f.rooms.GoDoc("hiddenpics"); f.rooms.Docs.Finish(); Save("73"); f.rooms.GoDoc("loop"); f.rooms.Docs.Finish(); Save("74"); { var t0 = Stopwatch.StartNew(); do { f.rooms.Parcels(); Wait(100); } while (f.rooms.PackNow == null && t0.ElapsedMilliseconds < 60000); if (f.rooms.PackNow != null) File.WriteAllBytes(Path.ChangeExtension(path, null) + ".proekt.json", f.rooms.PackNow); }
            }
        }

        /// Скільки триває кадр і кожен крок після клацання.
        static void Speed(MainForm f, string to)
        {
            var o = new System.Text.StringBuilder(); var F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy; double T(int n, Action a) { a(); var all = new List<double>(); for (int i = 0; i < n; i++) { var t = Stopwatch.StartNew(); a(); all.Add(t.Elapsed.TotalMilliseconds); } all.Sort(); return all[all.Count / 2]; } void P(string n, double ms) => o.AppendLine($"FRAME {n}: {ms:0.0} ms"); var p = f.rooms; var b = p.Board; void Call(string m) => typeof(RoomPage).GetMethod(m, F, null, Type.EmptyTypes, null).Invoke(p, null);
            foreach (var z in new[] { new Size(1100, 800), new Size(1920, 1080), new Size(2560, 1440) }) { f.WindowState = FormWindowState.Normal; f.Size = z; Application.DoEvents();
                foreach (var tab in new[] { "board", "live", "plan", "wall" }) { f.Show(tab == "live" ? "board" : tab); if (tab == "board" || tab == "live") b.GoLive(tab == "live"); Control c = tab == "plan" ? p.Plan : tab == "wall" ? (Control)p.Wall : b; Application.DoEvents(); using (var bm = new Bitmap(c.Width, c.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using (var g = System.Drawing.Graphics.FromImage(bm)) { var paint = c.GetType().GetMethod("OnPaint", F, null, new[] { typeof(PaintEventArgs) }, null); double one = T(15, () => paint.Invoke(c, new object[] { new PaintEventArgs(g, c.ClientRectangle) })); P($"{tab} {c.Width}x{c.Height}", one); } P($"  {tab} on screen", T(10, () => c.Refresh())); b.GoLive(false); } }
            foreach (var z in new[] { new Size(1300, 900), new Size(1900, 1250), new Size(3000, 1900) }) foreach (bool live in new[] { false, true }) using (var v = new BoardView { Room = p.Room, Net = b.Net, Size = z }) { if (live) v.GoLive(true); using (var bm = new Bitmap(z.Width, z.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using (var g = System.Drawing.Graphics.FromImage(bm)) P($"big {(live ? "live" : "board")} {z.Width}x{z.Height}", T(10, () => typeof(BoardView).GetMethod("OnPaint", F, null, new[] { typeof(PaintEventArgs) }, null).Invoke(v, new object[] { new PaintEventArgs(g, v.ClientRectangle) }))); }
            foreach (var z in new[] { new Size(1900, 1250), new Size(3000, 1900) }) using (var v = new PlanView { Room = p.Room, Net = b.Net, Size = z }) using (var bm = new Bitmap(z.Width, z.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using (var g = System.Drawing.Graphics.FromImage(bm)) P($"big plan {z.Width}x{z.Height}", T(10, () => typeof(PlanView).GetMethod("OnPaint", F, null, new[] { typeof(PaintEventArgs) }, null).Invoke(v, new object[] { new PaintEventArgs(g, v.ClientRectangle) })));
            foreach (var tab in new[] { "board", "load", "plan" }) { f.Show(tab); Application.DoEvents(); RoomPage.Lap = new double[4]; P($"Side {tab}", T(9, () => Call("Side"))); o.AppendLine("FRAME   clear/build/resume/scroll: " + string.Join(" / ", RoomPage.Lap.Select(x => (x / 10).ToString("0.0")))); }
            using (var h = new Form { Size = new Size(500, 900), ShowInTaskbar = false }) { var box = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 }; h.Controls.Add(box); h.Show(); void K(string n, Func<Control> mk) => P("  20 " + n, T(8, () => { box.SuspendLayout(); foreach (Control c in box.Controls.Cast<Control>().ToList()) c.Dispose(); for (int i = 0; i < 20; i++) box.Controls.Add(mk()); box.ResumeLayout(); })); var ft = p.Font; K("Duo", () => new Duo("Потужність", "1,2 кВт", 300, ft)); K("Label", () => new Label { Text = "Текст підказки на один рядок", AutoSize = true, MaximumSize = new Size(300, 0) }); K("Entry", () => new Entry("12", ft)); K("Pick", () => { var c = new Pick { Font = ft }; c.Items.AddRange(new object[] { "a", "b", "c" }); c.SelectedIndex = 0; return c; }); K("Pick in Slot", () => { var c = new Pick { Font = ft }; c.Items.AddRange(new object[] { "a", "b", "c" }); c.SelectedIndex = 0; return new Slot("Назва", c, 300, ft); }); K("FlatBtn", () => new FlatBtn { Text = "Кнопка", AutoSize = true, FlatStyle = FlatStyle.Flat }); }
            { var z = new Size(1900, 1250); using (var bm = new Bitmap(z.Width, z.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(bm)) using (var v = new BoardView { Room = p.Room, Net = b.Net, Size = z }) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; var box = new RectangleF(300, 20, 900, 1100); P("  dots", T(8, () => typeof(Sheet).GetMethod("Dots0", F).Invoke(v, new object[] { g }))); P("  clear", T(8, () => g.Clear(Color.White))); P("  draw only", T(8, () => v.Draw(g))); P("  gradient box", T(8, () => { using (var q = Ink.Round(box, 20)) using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(box, Color.White, Color.Gray, 90f)) g.FillPath(br, q); })); P("  solid box", T(8, () => { using (var q = Ink.Round(box, 20)) using (var br = new SolidBrush(Color.White)) g.FillPath(br, q); })); P("  card", T(8, () => Ink.Card(g, box, 20, Color.White, 2))); BoardView.ShowLoads = false; v.Stale(); P("  draw, no cards", T(8, () => v.Draw(g))); v.ShowL = v.ShowN = v.ShowPe = false; P("  draw, no wires", T(8, () => v.Draw(g))); BoardView.ShowLoads = true; } }
            f.Show("board"); P("Side()", T(10, () => Call("Side"))); P("Tools()", T(10, () => Call("Tools"))); P("Recalc()", T(10, () => Call("Recalc"))); P("Fresh()", T(10, () => Call("Fresh"))); P("Keep() disk", T(10, () => Call("Keep"))); P("board Lay", T(10, () => { b.Stale(); typeof(BoardView).GetMethod("Lay", F).Invoke(b, null); })); P("1000 Font", T(10, () => { for (int i = 0; i < 1000; i++) using (new Font("Segoe UI Semibold", 13.5f, GraphicsUnit.Pixel)) { } })); P("1000 Pen", T(10, () => { for (int i = 0; i < 1000; i++) using (new Pen(Color.Red, 2)) { } })); P("1000 Brush", T(10, () => { for (int i = 0; i < 1000; i++) using (new SolidBrush(Color.Red)) { } }));
            Flat8(f, P, T, o); File.AppendAllText(to, o.ToString());
        }
        /// Квартира з восьми кімнат і сотнею точок: так виглядає справжня робота.
        static void Flat8(MainForm f, Action<string, double> P, Func<int, Action, double> T, System.Text.StringBuilder o)
        {
            var p = f.rooms; var F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy; void Call(string m, params object[] a) => typeof(RoomPage).GetMethods(F).First(x => x.Name == m && x.GetParameters().Length == a.Length).Invoke(p, a); var root = p.Folder; Project.New(root, "Вісім кімнат", "flat", "", ""); p.Reload(); p.GoProject("o:вісім кімнат"); f.Show("draw"); p.Sketch8(); f.Show("plan"); Application.DoEvents(); foreach (var r in p.Plan.Around.Concat(new[] { p.Plan.Room }).ToList()) { p.Plan.Step(r); p.Arrange(Assist.Guess(r)); } p.Demo5(); Application.DoEvents();
            o.AppendLine("FRAME flat rooms " + (p.Plan.Around.Count + 1) + " marks " + p.Plan.Net.Dots.Count + " lines " + p.Plan.Net.Lines.Count); var z = new Size(1500, 900); using (var bm = new Bitmap(z.Width, z.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(bm)) { var v = p.Plan; double One(string n, Action on, Action off) { on(); double t = T(6, () => v.Draw(g)); P("flat " + n, t); off(); return t; } One("all", () => { }, () => { }); One("no glow", () => v.ShowLight = false, () => v.ShowLight = true); One("no cables", () => v.ShowCables = false, () => v.ShowCables = true); One("no things", () => v.ShowThings = false, () => v.ShowThings = true); One("no marks", () => v.ShowLight = v.ShowPower = v.ShowLow = false, () => v.ShowLight = v.ShowPower = v.ShowLow = true); One("top", () => v.Layer = "top", () => v.Layer = ""); One("floor", () => v.Layer = "floor", () => v.Layer = ""); }
            o.AppendLine($"FRAME gpu ready {Gpu.Ready} frames {Gpu.Frames} why {Gpu.Why}"); { var v = p.Plan; v.Refresh(); foreach (var (n, on, off) in new (string, Action, Action)[] { ("all", () => { }, () => { }), ("no glow", () => v.ShowLight = false, () => v.ShowLight = true), ("no cables", () => v.ShowCables = false, () => v.ShowCables = true), ("no things", () => v.ShowThings = false, () => v.ShowThings = true), ("top", () => v.Layer = "top", () => v.Layer = ""), ("floor", () => v.Layer = "floor", () => v.Layer = "") }) { on(); v.Refresh(); Gpu.Code = Gpu.Card = 0; long f0 = Gpu.Frames; P("screen " + n, T(8, () => v.Refresh())); long fn = Math.Max(1, Gpu.Frames - f0); o.AppendLine($"FRAME   own code {Gpu.Code / fn:0.0} ms, card {Gpu.Card / fn:0.0} ms"); off(); } Gpu.Dead = true; P("screen all, no gpu", T(6, () => v.Refresh())); Gpu.Dead = false; }
            P("flat Recalc", T(6, () => Call("Recalc"))); P("flat Around0", T(6, () => Call("Around0"))); P("flat Tools", T(6, () => Call("Tools"))); P("flat Side", T(6, () => Call("Side"))); P("flat Remember", T(6, () => Call("Remember"))); P("flat plan screen", T(6, () => p.Plan.Refresh())); P("flat Step", T(6, () => p.Plan.Step(p.Plan.Around[0]))); foreach (var t in new[] { "wall", "load", "board", "docs", "plan", "home" }) P("flat Show " + t, T(4, () => { f.Show(t == "plan" ? "wall" : "plan"); Application.DoEvents(); var w = Stopwatch.StartNew(); f.Show(t); f.Refresh(); last = w.Elapsed.TotalMilliseconds; }) * 0 + last);
            f.Show("plan"); Application.DoEvents(); p.Docs.Stale(); { double worst = 0, sum = 0; var all = Stopwatch.StartNew(); var one = Stopwatch.StartNew(); f.Show("docs"); do { Application.DoEvents(); double t = one.Elapsed.TotalMilliseconds; worst = Math.Max(worst, t); sum += t; one.Restart(); System.Threading.Thread.Sleep(1); } while (p.Docs.Working && all.ElapsedMilliseconds < 60000); P("docs behind all", all.Elapsed.TotalMilliseconds); P("docs behind worst stall", worst); o.AppendLine("FRAME docs behind error " + RoomPage.Broken); if (RoomPage.Broken != null || p.Docs.Working) throw new Exception("Документи у фоні не склалися: " + RoomPage.Broken); }
            f.Show("docs"); foreach (var pack in new[] { "client", "work", "end" }) { p.Pack = pack; Call("FillDocs"); p.Docs.Finish(); foreach (var d in p.Docs.All) P($"flat doc {pack} {d.Id}", T(1, () => { foreach (var b in p.Docs.Make(d)) b.Dispose(); })); } P("flat docs paint", T(5, () => p.Docs.Refresh())); p.GoLayer("3d"); P("flat 3d", T(5, () => p.Space.Draw(1500, 900).Dispose()));
        }
        /// Стежить за екраном, поки вікно безперервно перемальовується: жоден знімок не має помітно відрізнятися від готового кадру.
        static string Flicker(MainForm f)
        {
            var o = new System.Text.StringBuilder(); var p = f.rooms; var F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public; void Call(string m) => typeof(RoomPage).GetMethod(m, F, null, Type.EmptyTypes, null).Invoke(p, null);
            int[] Grab(Rectangle r) { using (var b = new Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); var d = b.LockBits(new Rectangle(Point.Empty, b.Size), System.Drawing.Imaging.ImageLockMode.ReadOnly, b.PixelFormat); var a = new int[r.Width * r.Height]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); return a; } }
            (double worst, int bad, int all) Watch(Control c, Action again)
            {
                again(); Application.DoEvents(); Thread.Sleep(150); Application.DoEvents(); var r = Rectangle.Intersect(c.RectangleToScreen(c.ClientRectangle), Screen.PrimaryScreen.WorkingArea); if (r.Width < 50) return (-1, 0, 0); var want = Grab(r); double worst = 0; int bad = 0, all = 0; bool stop = false;
                var t = new Thread(() => { while (!stop) { var now = Grab(r); int n = 0; for (int i = 0; i < now.Length; i++) { int a = now[i], b = want[i]; if (Math.Abs((a & 255) - (b & 255)) + Math.Abs((a >> 8 & 255) - (b >> 8 & 255)) + Math.Abs((a >> 16 & 255) - (b >> 16 & 255)) > 40) n++; } double q = 100.0 * n / now.Length; worst = Math.Max(worst, q); if (q > 2) bad++; all++; } }); t.Start(); var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 2500) { again(); Application.DoEvents(); } stop = true; t.Join(); return (worst, bad, all);
            }
            // Перехід між сторінками: кожен знімок має бути або однією сторінкою, або іншою.
            (double worst, int bad, int all) Turn(string a, string b0)
            {
                var c = p.Plan.Parent; int[] Ref(string id) { f.Show(id); for (int i = 0; i < 4; i++) { Application.DoEvents(); Thread.Sleep(60); } return Grab(c.RectangleToScreen(c.ClientRectangle)); } var r = c.RectangleToScreen(c.ClientRectangle); var A = Ref(a); var B = Ref(b0); double worst = 0; int bad = 0, all = 0; bool stop = false; double D(int[] x, int[] y) { int n = 0; for (int i = 0; i < x.Length; i++) { int q = x[i], w0 = y[i]; if (Math.Abs((q & 255) - (w0 & 255)) + Math.Abs((q >> 8 & 255) - (w0 >> 8 & 255)) + Math.Abs((q >> 16 & 255) - (w0 >> 16 & 255)) > 40) n++; } return 100.0 * n / x.Length; }
                RoomPage.Swift = true; var t = new Thread(() => { while (!stop) { var now = Grab(r); double q = Math.Min(D(now, A), D(now, B)); worst = Math.Max(worst, q); if (q > 2) bad++; all++; } }); t.Start(); var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 4000) { foreach (var id in new[] { a, b0 }) { f.Show(id); var z = Stopwatch.StartNew(); while (z.ElapsedMilliseconds < 120) Application.DoEvents(); } } stop = true; t.Join(); RoomPage.Swift = false; return (worst, bad, all);
            }
            void Say0(string n, (double worst, int bad, int all) x) { o.AppendLine($"FRAME flicker {n}: worst {x.worst:0.0}%, bad {x.bad} of {x.all}"); if (!n.Contains("old") && x.all > 20 && x.bad > x.all / 4) throw new Exception("Мерехтить: " + n); }
            try
            {
                f.Show("plan"); p.Plan.Refresh(); Gpu.Veil0(p.Plan, true); Say0("plan, old way", Watch(p.Plan, () => p.Plan.Refresh())); Gpu.Veil0(p.Plan, false); Say0("plan", Watch(p.Plan, () => p.Plan.Refresh())); var side = p.Plan.FindForm().Controls.Cast<Control>().ToList(); Say0("plan side", Watch(p.SidePanel, () => Call("Side"))); Say0("top bar", Watch(f.steps, () => f.steps.Refresh()));
                f.Show("load"); Say0("load", Watch(p.Chart, () => p.Chart.Refresh())); Say0("load side", Watch(p.SidePanel, () => Call("Side"))); f.Show("board"); Say0("board", Watch(p.Board, () => p.Board.Refresh())); Say0("board side", Watch(p.SidePanel, () => Call("Side"))); f.Show("docs"); p.Docs.Finish(); for (int i = 0; i < 6; i++) { p.Docs.Refresh(); Application.DoEvents(); } Say0("docs", Watch(p.Docs, () => p.Docs.Refresh())); var wait = Stopwatch.StartNew(); Say0("docs while building", Watch(p.Docs, () => { if (!p.Docs.Working) p.Docs.Stale(); })); while (p.Docs.Working && wait.ElapsedMilliseconds < 30000) Application.DoEvents(); f.Show("plan"); p.GoLayer("3d"); Say0("3d", Watch(p.Space, () => p.Space.Refresh())); p.GoLayer(""); Say0("plan to board", Turn("plan", "board")); Say0("plan to load", Turn("plan", "load")); Say0("plan to docs", Turn("plan", "docs")); f.Show("home");
            }
            catch (System.ComponentModel.Win32Exception e) { o.AppendLine("FRAME flicker: no screen " + e.Message); }
            return o.ToString();
        }
        /// Будинок приймають удруге: електрика має прийти з проєкту, де вона вже є.
        static void Again(MainForm f, string root, string path)
        {
                { var src = Project.All(root, Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, "kimnata.json"))).Select(Room.Load)).First(p => p.Name == "Будинок біля річки"); var bare = House.Find(SceneTest.Rich(Model3.Make(src.Rooms, src.Set, null).Where(s => !s.Note.StartsWith("{")).ToList(), 460000)); f.rooms.Reload(); var from = f.rooms.Twin0(bare); if (from == null || from.Name != src.Name) throw new Exception("Повторний імпорт: не знайдено проєкту з тими самими кімнатами"); if (RoomPage.Missing(bare) == null) throw new Exception("Повторний імпорт: мовчить, що розеток немає"); int want = src.Rooms.Sum(r => r.Marks.Count), lines = new Net(src.Rooms, src.Set).Lines.Count; Project.New(root, "Вдруге", "house", "", ""); f.rooms.Reload(); var got = f.rooms.Build("o:вдруге", bare, from); if (got.put != want || got.lost != 0 || f.rooms.Plan.Net.Lines.Count != lines) throw new Exception($"Повторний імпорт: точок {got.put} з {want}, не на місці {got.lost}, груп {f.rooms.Plan.Net.Lines.Count} з {lines}");
                  // Модель лежить у проєкті, видно її на плані й у 3D, а креслення й електрика від неї не залежать.
                  {
                      var p = f.rooms; if (!p.HasModel) throw new Exception("Модель Blender не збереглася в проєкті"); void Pic(string no) { Application.DoEvents(); f.Refresh(); Application.DoEvents(); using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.ChangeExtension(path, null) + no + ".png"); } } f.Show("plan"); Pic("67"); p.GoLayer("3d"); p.Space.Fit(); Pic("68"); var say = new System.Text.StringBuilder(); void P(string n, double ms) => say.AppendLine($"FRAME {n}: {ms:0.0} ms"); double Mid(Action a) { var l = new List<double>(); for (int i = 0; i < 7; i++) { var w = Stopwatch.StartNew(); a(); l.Add(w.Elapsed.TotalMilliseconds); } l.Sort(); return l[3]; }
                      say.AppendLine("FRAME model triangles " + p.Space.Scene.Sum(s => s.Count)); P("model 3d 1500x900", Mid(() => { using (p.Space.Draw(1500, 900)) { } })); P("model 3d 750x450", Mid(() => { using (p.Space.Draw(750, 450)) { } })); var own = Whole.Load(Whole.FileOf(root, "Вдруге")); P("model load", Mid(() => Whole.Load(Whole.FileOf(root, "Вдруге")))); P("model top", Mid(() => { using (own.Top(1, 0, 150).b) { } })); p.GoLayer(""); var v = p.Plan; P("model plan screen", Mid(() => v.Refresh())); v.UsePhoto = false; P("plan without model", Mid(() => v.Refresh())); v.UsePhoto = true; f.Show("draw"); Pic("69"); File.AppendAllText(Path.ChangeExtension(path, null) + ".png.txt", say.ToString());
                  }
                  f.rooms.GoProject("o:будинок біля річки"); var back = Project.All(root, Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, "kimnata.json"))).Select(Room.Load)).First(p => p.Name == src.Name); f.rooms.Choose(back.Rooms.First(r => r.Name == "Вітальня").Folder); f.Show("home");
                  bare = House.Find(Model3.Make(src.Rooms, src.Set, null).Where(s => !s.Note.StartsWith("{")).ToList()); using (var t = new System.Windows.Forms.Timer { Interval = 700 }) { t.Tick += (s, e) => { t.Stop(); var d = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal); if (d == null) return; using (var b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size)); b.Save(Path.ChangeExtension(path, null) + "66.png"); } d.Close(); }; t.Start(); double w = 0, o = 0.4; f.rooms.Preview(bare, "Будинок біля річки.blend", ref w, ref o); } }
        }
        static double last;
        /// Знімки вікна для перевірки: план, стіна, телефон.
        public static void Shots(string path)
        {
            var dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), "shots");
            using (var f = new MainForm(true))
            {
                f.rooms.Folder = dir;
                f.client.Folder = dir;
                Demo.Make(Path.Combine(dir, "Приклад кімнати"), 1200, 900, 32);
                f.FillList();
                f.Show();
                f.rooms.Reload();
                var r = f.rooms.Room;
                var w = r.Walls.OrderByDescending(x => x.Scan).First();
                void Wait(int ms) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(20); } }
                void Save(string n) { Wait(300); using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.ChangeExtension(path, null) + n + ".png"); } }
                r.Edit(() => { w.Tape = 4.92; Demo.Wire(r, w.Id); });
                Net.Save(dir, r, new NetSettings());
                f.rooms.Reload();
                f.Show("plan");
                f.rooms.Plan.SelMark = r.Marks.First(m => m.Load == "kettle");
                f.Show("plan");
                Save("");
                f.Show("home");
                Save("11");
                f.rooms.Plan.SelMark = null;
                f.rooms.Plan.Sel = w;
                f.Show("wall");
                for (int i = 0; i < 100 && f.rooms.Wall.Photo == null; i++) Wait(200);
                f.rooms.Wall.Sel = r.Marks.First(m => m.Wall == w.Id && m.Kind == "Розетка");
                f.rooms.Wall.Spot = new PointF((float)(0.9 * w.K), 2.38f);
                f.Show("wall");
                Save("2");
                f.Show("load");
                Save("3");
                f.Show("board");
                Save("4");
                f.rooms.Board.Scheme = true;
                f.rooms.Board.Stale();
                Save("12");
                f.rooms.Board.Scheme = false;
                f.rooms.Plan.SelMark = null;
                f.rooms.Plan.Sel = r.Walls[r.Marks.First(m => m.Kind == "Щит").Wall];
                f.Show("wall");
                Wait(1500);
                f.rooms.Wall.Photo = null;
                f.rooms.Wall.Sel = r.Marks.First(m => m.Kind == "Щит");
                f.rooms.Wall.Spot = null;
                f.Show("wall");
                Save("13");
                // Спільна група: справжнє вікно назви, далі навантаження й щит.
                f.Show("plan");
                using (var t = new System.Windows.Forms.Timer { Interval = 700 })
                {
                    t.Tick += (s, e) => { t.Stop(); var d = Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal); if (d == null) return; using (var b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(Point.Empty, d.Size)); b.Save(Path.ChangeExtension(path, null) + "14.png"); } d.DialogResult = DialogResult.OK; };
                    t.Start();
                    f.rooms.OneLine();
                }
                f.Show("load");
                f.rooms.ShowLast();
                Save("15");
                f.Show("board");
                Save("16");
                f.rooms.Board.Add("sock");
                Save("17");
                f.rooms.Undo();
                f.rooms.Undo();
                f.Show("plan");
                while (r.Marks.Any(m => m.Group != 0) && r.CanUndo) r.Undo();
                f.rooms.Plan.Sel = null;
                f.Restyle(true);
                f.Show("plan");
                Save("5");
                f.Show("docs");
                Save("6");
                f.why.Text = "Кабель: телефон не під'єднано або на ньому не натиснуто «Довіряти».\r\nWi-Fi: ноутбук у мережі 192.168.0.x."; f.why.Visible = f.manual.Visible = true;
                f.Show("phone");
                Save("7");
                Ink.Scale = 1.3f; f.Restyle(false); f.Show("load"); Save("8");
                Ink.Scale = 1; f.Restyle(false); r.Marks.First(m => m.Load == "tvs").Load = "hob"; r.Marks.RemoveAll(m => m.Kind == "Щит"); f.Show("plan"); f.rooms.ShowChecks(); Save("9");
                File.WriteAllBytes(Path.ChangeExtension(path, null) + ".pdf", f.rooms.ProjectPdf());
                // Друге клацання на кнопці має закрити меню, третє – відкрити знову.
                var at = f.steps;
                ContextMenuStrip Click() { var m = MenuColors.Make(f.Font); MenuColors.Item(m, "Пункт", () => { }); MenuColors.Open(m, at, 0, at.Height); Wait(100); return m; }
                Cursor.Position = at.PointToScreen(new Point(20, 20));
                var menu = Click();
                if (!menu.Visible) throw new Exception("меню не відкрилося");
                menu.Close(ToolStripDropDownCloseReason.AppClicked);
                if (Click().Visible) throw new Exception("друге клацання не закрило меню");
                menu = Click();
                if (!menu.Visible) throw new Exception("третє клацання не відкрило меню");
                menu.Close();
            }
            Ink.Use(false); Projects(path, dir);
            // Запуск одразу в темній темі.
            Ink.Use(true);
            using (var f = new MainForm(true))
            {
                f.rooms.Folder = f.client.Folder = dir;
                f.Show();
                f.rooms.Reload();
                f.rooms.Plan.SelMark = f.rooms.Room.Marks.First(m => m.Kind == "Вимикач");
                f.Show("plan");
                var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 400) { Application.DoEvents(); Thread.Sleep(20); }
                using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(Path.ChangeExtension(path, null) + "10.png"); }
            }
            Ink.Use(false);
        }

        /// Усі скани з теки, а не лише отримані сьогодні.
        void FillList()
        {
            var keep = list.Items.Cast<ListViewItem>().Where(i => i.SubItems[1].Text.StartsWith("Складаю")).ToList();
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var k in keep) list.Items.Add(k);
            foreach (var d in Library.Scans(client.Folder).Where(d => !keep.Any(k => k.Text == Path.GetFileName(d.Folder))))
                list.Items.Add(new ListViewItem(new[] { Path.GetFileName(d.Folder), d.What, $"{d.Size / 1048576.0:0.0} МБ", d.When.ToString("dd.MM HH:mm") }) { Tag = d.Folder });
            list.EndUpdate();
        }

        void OpenScan(string folder)
        {
            if (!Directory.Exists(folder)) return;
            if (Library.IsRoom(folder)) { rooms.Reload(); rooms.Choose(folder); Show("plan"); return; }
            Process.Start("explorer.exe", "\"" + folder + "\"");
        }

        void Import(string[] files)
        {
            string last = null;
            foreach (var f in files)
                try { last = Library.Import(f, client.Folder); }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { MessageBox.Show(this, Path.GetFileName(f) + ": " + e.Message, "Скан 3D"); }
            FillList(); rooms.Reload();
            if (last != null) OpenScan(last);
        }

        void TryAddress()
        {
            var a = Client.Typed(address.Text); why.Visible = true;
            if (a == null) { why.Text = "Адреса виглядає так: 192.168.0.15. Вона є на телефоні, на екрані зв'язку."; return; }
            Remember(a); hurry = true; why.Text = "Пробую " + a.Split(':')[0] + "…";
        }
        static string[] Known() => (Get("address") ?? "").Split(';').Where(x => x != "").ToArray();
        static void Remember(string a) { a = a.Split(':')[0] + ":8080"; Set("address", string.Join(";", new[] { a }.Concat(Known()).Distinct().Take(6))); }

        /// Чекає, але одразу прокидається, коли натиснули кнопку.
        async Task Pause(int ms) { for (int i = 0; i < ms / 100 && !hurry && !IsDisposed; i++) await Task.Delay(100); }

        async Task DoPair(Pipe p)
        {
            var c = new string(p.Code.Box.Text.Where(char.IsDigit).ToArray());
            if (!p.Online) { p.Hint.Text = "Телефона ще не видно. Під'єднай його кабелем або введи адресу з його екрана."; return; }
            if (c.Length != 16) { p.Hint.Text = "Код має 16 цифр. Його видно на екрані телефона."; return; }
            p.Pair.Enabled = false;
            try
            {
                await p.C.Pair(c);
                Set(p.Reg, Convert.ToBase64String(ProtectedData.Protect(p.C.Key, null, DataProtectionScope.CurrentUser)));
                p.Ask = false; p.Code.Box.Clear(); Say(p, "З'єднано", "Обмінююся з телефоном…"); hurry = true;
            }
            catch (NotPaired) { p.Hint.Text = "Код не підійшов. Перевір його на екрані телефона: щоразу він новий."; }
            catch { p.Hint.Text = "Телефон не відповів. Перевір, чи відкритий на ньому екран з кодом."; }
            p.Pair.Enabled = true;
        }

        /// Шукає записи, для яких ще немає моделі, і складає їх у фоні одну за одною.
        async void Build()
        {
            if (working || !Directory.Exists(client.Folder)) return;
            working = true;
            try
            {
                while (true)
                {
                    var next = Directory.GetDirectories(client.Folder).SelectMany(d => Directory.GetFiles(d, "*.s3d"))
                        .FirstOrDefault(f => !failed.Contains(f) && !File.Exists(Path.Combine(Path.GetDirectoryName(f), "model.ply")));
                    if (next == null) break;
                    var scan = Path.GetFileName(Path.GetDirectoryName(next));
                    var row = new ListViewItem(new[] { scan, "Складаю модель…", "0%", "" }) { Tag = Path.GetDirectoryName(next) };
                    list.Items.Insert(0, row);
                    var report = new Progress<int>(p => { if (row.SubItems[1].Text.StartsWith("Складаю")) row.SubItems[2].Text = p + "%"; });
                    try
                    {
                        await Task.Run(() => Fusion.Process(next, ((IProgress<int>)report).Report));
                        var ply = new FileInfo(Path.Combine(Path.GetDirectoryName(next), "model.ply"));
                        row.Tag = ply.DirectoryName;
                        row.SubItems[1].Text = "model.ply, model.stl";
                        row.SubItems[2].Text = $"{ply.Length / 1048576.0:0.0} МБ";
                        row.SubItems[3].Text = DateTime.Now.ToString("HH:mm");
                        tray.ShowBalloonTip(4000, "Модель готова", scan, ToolTipIcon.Info);
                        FillList();
                    }
                    catch (Exception e)
                    {
                        failed.Add(next);
                        row.SubItems[1].Text = "Не склалося: " + (e is OutOfMemoryException ? "замало пам'яті, скануй меншими частинами" : e.Message);
                        row.SubItems[2].Text = "";
                    }
                    GC.Collect();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { working = false; }
        }

        async Task Send(string[] files)
        {
            var p = Pipes.FirstOrDefault(q => q.Online && q.C.Key != null); if (p == null) { MessageBox.Show(this, "Телефона зараз немає на зв'язку. Відкрий на ньому VOLTUM або «Скан 3D».", "VOLTUM"); return; }
            foreach (var f in files.Where(File.Exists))
            {
                Say(p, "Надсилаю на телефон", Path.GetFileName(f));
                try { await p.C.Upload(f); Say(p, "Надіслано на телефон", Path.GetFileName(f) + " лежить у «З комп'ютера»."); }
                catch { Say(p, "Не надіслано", Path.GetFileName(f) + ": відкрий додаток на телефоні й спробуй ще раз."); return; }
            }
        }

        /// Нова кімната стає у свій проєкт, щойно прийшла.
        void Arrived(Received g) { if (g.File != "kimnata.json") return; rooms.Reload(); rooms.Welcome(Path.GetDirectoryName(g.Path)); bar.Text = "Прийшла нова кімната: вона вже у списку проєктів"; }

        /// Зв'язок з одним додатком. Обидва працюють незалежно: на телефоні відкрито то один, то інший.
        async Task Loop(Pipe p)
        {
            var c = p.C;
            while (!IsDisposed)
            {
                if (p == scan) Build();
                hurry = false;
                try
                {
                    // Кабель швидший і надійніший, тому переходимо на нього, щойно його під'єднали.
                    if (p.Online && !c.ByCable && await Client.IsPhone(c.Wire)) c.Address = c.Wire;
                    if (!p.Online)
                    {
                        // Перебір усієї мережі – зрідка: телефон зазвичай на відомій адресі або оголошує себе сам.
                        var found = await Client.Find(Known(), c.Port, c.Service, p.Tries++ % 6 == 0 && !Pipes.Any(q => q.Online));
                        if (found == null)
                        {
                            Say(p, c.Key == null ? "Ще не з'єднано" : "Зараз не на зв'язку", $"Відкрий на iPhone {p.Name}: кабелем, у тій самій мережі Wi-Fi або через точку доступу телефона." + (c.Key == null ? "" : " Зміни передадуться самі."));
                            if (!Pipes.Any(q => q.Online)) { if (p == site) { why.Text = await Client.Why(); why.Visible = manual.Visible = true; } } await Pause(3000);
                            continue;
                        }
                        c.Address = found;
                        if (!c.ByCable) Remember(found);
                        p.Online = true; p.Tries = 0; why.Visible = manual.Visible = false;
                    }
                    if (c.Key == null || p.Ask)
                    {
                        if (!p.Row.Visible) { Say(p, "Знайшов телефон. Введи код", AskFor(p), true); if (filesPage.Visible) p.Code.Box.Focus(); }
                        if (!await Client.IsPhone(c.Address, 4000) && ++p.Misses >= 3) { p.Online = false; p.Misses = 0; }
                        await Pause(2000);
                        continue;
                    }
                    var how = c.ByCable ? "через кабель" : "через Wi-Fi"; void Step(string t) => Say(p, "Обмін " + how, t);
                    var got = p.Mail != null ? await p.Mail.Round(Step, Arrived) : await c.Sync(Step, Arrived);
                    p.Misses = 0;
                    if (got.Count > 0) { FillList(); if (got.Any(g => g.File == "kimnata.json" || g.File == "plan.dxf")) rooms.Reload(); else rooms.Arrived0(); tray.ShowBalloonTip(4000, p == site ? "Нове з об'єкта" : "Нові скани", $"Отримано файлів: {got.Count}", ToolTipIcon.Info); }
                    Say(p, "На зв'язку " + how, p.Mail?.Last is DateTime t ? $"Передано о {t:HH:mm}: {p.Mail.What}." : "Обмін зашифровано. Усе нове передається саме.");
                }
                catch (NotPaired) { p.Ask = true; }
                catch (DiskError e) { Say(p, "Не можу записати файл", e.Message + " Вибери іншу теку кнопкою «Змінити теку…»."); }
                catch (Exception e) when (!(e is OutOfMemoryException))
                {
                    // Один обрив ще не означає, що телефон зник.
                    if (++p.Misses < 3) Say(p, "Зв'язок перервався, відновлюю…", "Те, що вже передано, не пропаде.");
                    else { p.Online = false; p.Misses = 0; }
                }
                await Pause(p.Misses > 0 ? 1000 : 3000);
            }
        }
    }

    /// Один додаток на телефоні: свій порт, код і стан зв'язку.
    class Pipe
    {
        public string Name, Reg, Where, What; public Client C; public Courier Mail; public Label Status, Hint; public readonly Entry Code = new Entry("", new Font("Segoe UI", 13f)) { Width = 240 }; public readonly Button Pair = new FlatBtn(); public readonly FlowLayoutPanel Row = new FlowLayoutPanel { AutoSize = true, Visible = false, Margin = new Padding(0, 4, 0, 0) }; public bool Online, Ask; public int Misses, Tries;
    }
}
