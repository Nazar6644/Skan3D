using Microsoft.Win32;
using System;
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
                if (!first) { MessageBox.Show("Програма вже працює. Шукай її значок біля годинника.", "Скан 3D"); return; }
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
                log.AppendLine("PC TEST OK");
            }
            catch (Exception e) { log.AppendLine("PC TEST FAILED " + e); }
            File.WriteAllText(Path.Combine(dir, "result.txt"), log.ToString(), Encoding.UTF8);
        }
    }

    class MainForm : Form
    {
        const string Key = @"Software\Skan3D", Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static readonly Color Teal = Color.FromArgb(10, 94, 104);
        readonly Label status = new Label(), hint = new Label(), folderLabel = new Label();
        readonly TextBox code = new TextBox();
        readonly Button pair = new Button();
        readonly FlowLayoutPanel pairing = new FlowLayoutPanel();
        readonly ListView list = new ListView();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Client client;
        readonly RoomPage rooms = new RoomPage { Dock = DockStyle.Fill };
        readonly Panel filesPage = new Panel { Dock = DockStyle.Fill };
        readonly Button[] tabs = new Button[3];
        readonly Label bar = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true }, phone = new Label { Dock = DockStyle.Right, AutoSize = true, Padding = new Padding(0, 5, 8, 0) };
        readonly TextBox address = new TextBox { Width = 170 };
        readonly FlowLayoutPanel manual = new FlowLayoutPanel { AutoSize = true, Visible = false };
        bool quitting, told, working, askCode, hurry;
        readonly System.Collections.Generic.HashSet<string> failed = new System.Collections.Generic.HashSet<string>();

        public MainForm(bool demo)
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Skan3D");
            Directory.CreateDirectory(data);
            client = new Client(Path.Combine(data, "received.txt"))
            {
                Address = Known().FirstOrDefault(), Key = LoadKey(),
                Folder = Get("folder") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Скан 3D")
            };

            Text = "Скан 3D";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10f);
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

            status.AutoSize = true;
            status.Font = new Font("Segoe UI Semibold", 16f);
            status.ForeColor = Teal;
            hint.AutoSize = true;
            hint.ForeColor = Color.FromArgb(80, 80, 80);
            hint.Margin = new Padding(3, 2, 3, 10);

            code.Font = new Font("Segoe UI", 14f);
            code.Width = 240;
            code.MaxLength = 24;
            StyleButton(pair, "З'єднати", true);
            pairing.AutoSize = true;
            pairing.Controls.AddRange(new Control[] {
                new Label { Text = "Код з телефона:", AutoSize = true, Margin = new Padding(3, 10, 6, 0) }, code, pair });
            pair.Click += async (s, e) => await DoPair();
            code.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await DoPair(); } };

            address.Font = code.Font;
            var tryIt = new Button();
            StyleButton(tryIt, "Знайти", true);
            manual.Controls.AddRange(new Control[] { new Label { Text = "Адреса з телефона:", AutoSize = true, Margin = new Padding(3, 10, 6, 0) }, address, tryIt });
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
                    if (d.ShowDialog(this) == DialogResult.OK) { client.Folder = d.SelectedPath; Set("folder", d.SelectedPath); ShowFolder(); rooms.Folder = d.SelectedPath; rooms.Reload(); FillList(); }
            }));

            var auto = new CheckBox { Text = "Запускати разом з Windows", AutoSize = true, Margin = new Padding(3, 6, 20, 0) };
            using (var k = Registry.CurrentUser.OpenSubKey(Run)) auto.Checked = k?.GetValue("Skan3D") != null;
            auto.CheckedChanged += (s, e) =>
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Run))
                    if (auto.Checked) k.SetValue("Skan3D", "\"" + Application.ExecutablePath + "\" --tray"); else k.DeleteValue("Skan3D", false);
            };
            folderLabel.AutoSize = true;
            folderLabel.ForeColor = Color.FromArgb(80, 80, 80);
            folderLabel.Margin = new Padding(3, 7, 3, 0);
            var bottom = new FlowLayoutPanel { AutoSize = true };
            bottom.Controls.AddRange(new Control[] { auto, folderLabel });

            root.Controls.Add(status, 0, 0);
            root.Controls.Add(hint, 0, 1);
            root.Controls.Add(pairing, 0, 2);
            root.Controls.Add(manual, 0, 3);
            root.Controls.Add(list, 0, 4);
            root.Controls.Add(buttons, 0, 5);
            root.Controls.Add(bottom, 0, 6);
            filesPage.Controls.Add(root);
            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(rooms);
            body.Controls.Add(filesPage);
            var rail = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 112, BackColor = Ink.Rail, FlowDirection = FlowDirection.TopDown, Padding = new Padding(6), WrapContents = false };
            string[] names = { "План", "Стіни", "Телефон" };
            for (int i = 0; i < 3; i++)
            {
                int n = i;
                tabs[i] = new Button { Text = names[i], Width = 100, Height = 46, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, i == 2 ? 18 : 0, 0, 4), UseVisualStyleBackColor = false };
                tabs[i].FlatAppearance.BorderSize = 0;
                tabs[i].Click += (s, e) => Show(n);
                rail.Controls.Add(tabs[i]);
            }
            var foot = new Panel { Dock = DockStyle.Bottom, Height = 28, BackColor = Ink.Panel, ForeColor = Ink.Soft, Padding = new Padding(10, 0, 0, 0) };
            foot.Controls.Add(bar);
            foot.Controls.Add(phone);
            Controls.Add(body);
            Controls.Add(rail);
            Controls.Add(foot);
            rooms.Say += t => bar.Text = t;
            rooms.WantWall += () => Show(1);
            rooms.Folder = client.Folder;
            bar.Text = "Коліщатко: масштаб. Тягни мишею: рух. F: вмістити все";
            ShowFolder();

            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += async (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (f.All(Library.IsScan)) Import(f); else await Send(f); };

            Show(0);
            if (demo)
            {
                Say("Знайшов телефон. Введи код", "На iPhone відкрий «Скан 3D» і вибери внизу «Ноутбук».", true);
                code.Text = "1111 2222 3333 4444";
                return;
            }

            tray.Icon = Icon;
            tray.Text = "Скан 3D";
            tray.Visible = true;
            tray.DoubleClick += (s, e) => Restore();
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Items.Add("Відкрити", null, (s, e) => Restore());
            tray.ContextMenuStrip.Items.Add("Вийти", null, (s, e) => { quitting = true; Close(); });
            FormClosing += (s, e) =>
            {
                if (quitting || e.CloseReason != CloseReason.UserClosing) { tray.Visible = false; return; }
                e.Cancel = true;
                Hide();
                if (!told) { told = true; tray.ShowBalloonTip(4000, "Скан 3D працює далі", "Щоб закрити зовсім, натисни правою кнопкою на значок і вибери «Вийти».", ToolTipIcon.Info); }
            };
            Shown += async (s, e) =>
            {
                if (WindowState == FormWindowState.Minimized) Hide();
                try { rooms.Reload(); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { bar.Text = x.Message; }
                FillList();
                if (client.Key == null) Show(2);
                await Loop();
            };
        }

        static void StyleButton(Button b, string text, bool main)
        {
            b.Text = text;
            b.AutoSize = true;
            b.Padding = new Padding(8, 3, 8, 3);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Teal;
            b.BackColor = main ? Teal : Color.White;
            b.ForeColor = main ? Color.White : Teal;
        }
        static Button Make(string text, bool main, Action click)
        {
            var b = new Button();
            StyleButton(b, text, main);
            b.Click += (s, e) => click();
            return b;
        }

        static string Get(string n) { using (var k = Registry.CurrentUser.OpenSubKey(Key)) return k?.GetValue(n) as string; }
        /// Ключ зашифровано для твого облікового запису Windows.
        static byte[] LoadKey()
        {
            try { var s = Get("key"); return s == null ? null : ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser); }
            catch { return null; }
        }
        static void Set(string n, string v) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) if (v == null) k.DeleteValue(n, false); else k.SetValue(n, v); }

        void Restore() { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); }
        void ShowFolder() => folderLabel.Text = "Тека: " + client.Folder;
        void Say(string a, string b, bool needCode = false) { status.Text = a; hint.Text = b; pairing.Visible = needCode; phone.Text = a; }

        void Show(int n)
        {
            for (int i = 0; i < 3; i++) { tabs[i].BackColor = i == n ? Ink.Paper : Ink.Rail; tabs[i].ForeColor = i == n ? Ink.Text : Color.FromArgb(230, 238, 236); }
            rooms.Visible = n < 2;
            filesPage.Visible = n == 2;
            if (n < 2) rooms.ShowTab(n == 1);
        }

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
                r.Edit(() => { w.Tape = 4.92; r.Marks.Add(new Mark { Wall = w.Id, X = 0.9, Y = 0.3, Kind = "Розетка" }); r.Marks.Add(new Mark { Wall = w.Id, X = 3.8, Y = 0.3, Kind = "Розетка" }); });
                f.rooms.Plan.Sel = w;
                void Wait(int ms) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(20); } }
                void Save(string name) { Wait(300); using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(name); } }
                f.Show(0);
                Save(path);
                f.Show(1);
                for (int i = 0; i < 100 && f.rooms.Wall.Photo == null; i++) Wait(200);
                f.rooms.Wall.Sel = r.Marks.Last();
                f.rooms.Wall.Spot = new PointF((float)(3.8 * w.K), 2.38f);
                f.Show(1);
                Save(Path.ChangeExtension(path, null) + "2.png");
                f.Show(2);
                Save(Path.ChangeExtension(path, null) + "3.png");
                f.Say("Телефона не видно", "Кабель: телефон не під'єднано або на ньому не натиснуто «Довіряти».\r\nWi-Fi: ноутбук у мережі 192.168.0.x. Телефон має бути в тій самій: порівняй із його адресою на вкладці «Ноутбук».");
                f.manual.Visible = true;
                Save(Path.ChangeExtension(path, null) + "5.png");
                using (var b = f.rooms.PlanImage()) b.Save(Path.ChangeExtension(path, null) + "4.png");
                File.WriteAllBytes(Path.Combine(dir, "plan.pdf"), RoomPage.Pdf(f.rooms.PlanImage()));
            }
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
            if (Library.IsRoom(folder)) { rooms.Reload(); rooms.Choose(folder); Show(0); return; }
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
            var a = Client.Typed(address.Text);
            if (a == null) { hint.Text = "Адреса виглядає так: 192.168.0.15. Вона є на телефоні внизу, на вкладці «Ноутбук»."; return; }
            Remember(a);
            hurry = true;
            Say("Пробую " + a + "…", "");
        }
        static string[] Known() => (Get("address") ?? "").Split(';').Where(x => x != "").ToArray();
        static void Remember(string a) => Set("address", string.Join(";", new[] { a }.Concat(Known()).Distinct().Take(6)));

        /// Чекає, але одразу прокидається, коли натиснули кнопку.
        async Task Pause(int ms) { for (int i = 0; i < ms / 100 && !hurry && !IsDisposed; i++) await Task.Delay(100); }

        async Task DoPair()
        {
            var c = new string(code.Text.Where(char.IsDigit).ToArray());
            if (client.Address == null) { hint.Text = "Телефона ще не видно. Під'єднай його кабелем або введи адресу з його екрана."; return; }
            if (c.Length != 16) { hint.Text = "Код має 16 цифр. Його видно на екрані телефона."; return; }
            pair.Enabled = false;
            try
            {
                await client.Pair(c);
                Set("key", Convert.ToBase64String(ProtectedData.Protect(client.Key, null, DataProtectionScope.CurrentUser)));
                askCode = false;
                code.Clear();
                Say("З'єднано", "Отримую скани з телефона…");
                hurry = true;
            }
            catch (NotPaired) { hint.Text = "Код не підійшов. Перевір його на екрані телефона: щоразу він новий."; }
            catch { hint.Text = "Телефон не відповів. Перевір, чи відкритий на ньому екран з кодом."; }
            pair.Enabled = true;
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
            if (client.Key == null) { MessageBox.Show(this, "Спершу з'єднай програму з телефоном.", "Скан 3D"); return; }
            foreach (var f in files.Where(File.Exists))
            {
                Say("Надсилаю на телефон", Path.GetFileName(f));
                try { await client.Upload(f); Say("Надіслано на телефон", Path.GetFileName(f) + " лежить у «Мої скани» → «З комп'ютера»."); }
                catch { Say("Не надіслано", Path.GetFileName(f) + ": відкрий «Скан 3D» на телефоні й спробуй ще раз."); return; }
            }
        }

        async Task Loop()
        {
            bool online = false;
            int misses = 0;
            while (!IsDisposed)
            {
                Build();
                hurry = false;
                try
                {
                    // Кабель швидший і надійніший, тому переходимо на нього, щойно його під'єднали.
                    if (online && client.Address != Client.Cable && await Client.IsPhone(Client.Cable)) client.Address = Client.Cable;
                    if (!online)
                    {
                        if (!manual.Visible) Say("Шукаю телефон…", "Відкрий на iPhone «Скан 3D».");
                        var found = await Client.Find(Known());
                        if (found == null)
                        {
                            Say("Телефона не видно", await Client.Why());
                            manual.Visible = true;
                            await Pause(3000);
                            continue;
                        }
                        client.Address = found;
                        if (found != Client.Cable) Remember(found);
                        online = true;
                        manual.Visible = false;
                    }
                    if (client.Key == null || askCode)
                    {
                        if (!pairing.Visible) { Say("Знайшов телефон. Введи код", "На iPhone відкрий «Скан 3D» і вибери внизу «Ноутбук».", true); code.Focus(); }
                        if (!await Client.IsPhone(client.Address, 4000) && ++misses >= 3) { online = false; misses = 0; }
                        await Pause(2000);
                        continue;
                    }
                    var how = client.Address == Client.Cable ? "через кабель" : "через Wi-Fi";
                    var got = await client.Sync(p => Say("Отримую скани " + how, p), g =>
                    {
                        if (g.File == "kimnata.json") { rooms.Reload(); bar.Text = "Прийшла нова кімната: вибери її у списку вгорі"; }
                    });
                    misses = 0;
                    if (got.Count > 0) { FillList(); rooms.Reload(); tray.ShowBalloonTip(4000, "Нові скани на ноутбуці", $"Отримано файлів: {got.Count}", ToolTipIcon.Info); }
                    if (got.Count > 0 || !status.Text.StartsWith("Надіс")) Say("Телефон на зв'язку " + how, "Обмін зашифровано. Нові скани з'являться тут самі. Двічі клацни скан, щоб відкрити.");
                }
                catch (NotPaired) { askCode = true; }
                catch (DiskError e) { Say("Не можу записати файл", e.Message + " Вибери іншу теку кнопкою «Змінити теку…»."); }
                catch (Exception e) when (!(e is OutOfMemoryException))
                {
                    // Один обрив ще не означає, що телефон зник.
                    if (++misses < 3) Say("Зв'язок перервався, відновлюю…", "Те, що вже передано, не пропаде.");
                    else { online = false; misses = 0; }
                }
                await Pause(misses > 0 ? 1000 : 3000);
            }
        }
    }
}
