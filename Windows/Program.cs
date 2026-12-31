using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
            if (args.Length == 4 && args[0] == "--selftest") { SelfTest(args[1], args[2], args[3]); return; }
            if (args.Length == 2 && args[0] == "--shot")
            {
                using (var f = new MainForm(true))
                {
                    f.Show();
                    Application.DoEvents();
                    using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(Point.Empty, f.Size)); b.Save(args[1]); }
                }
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

        static void SelfTest(string url, string code, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            try
            {
                Task.Run(async () =>
                {
                    var c = new Client(Path.Combine(dir, "state.txt")) { Url = url, Folder = Path.Combine(dir, "scans") };
                    void Need(bool ok, string what) { log.AppendLine((ok ? "ok " : "FAIL ") + what); if (!ok) throw new Exception(what); }
                    Need(await Client.IsPhone(url), "телефон знайдено");
                    try { await c.Pair("000000"); Need(false, "неправильний код"); } catch (NotPaired) { Need(true, "неправильний код відхилено"); }
                    await c.Pair(code);
                    var got = await c.Sync(_ => { });
                    Need(got.Count == 3, "файлів отримано: " + got.Count);
                    Need(new FileInfo(got[0].Path).Length == 2000000, "розмір: " + got[0].Path);
                    Need(got.All(g => g.Path.StartsWith(c.Folder + "\\")), "усе в межах теки");
                    Need((await c.Sync(_ => { })).Count == 0, "повторно нічого не качає");
                    File.Delete(got[0].Path);
                    Need((await new Client(Path.Combine(dir, "state.txt")) { Url = url, Token = c.Token, Folder = c.Folder }.Sync(_ => { })).Count == 0, "пам'ятає після перезапуску");
                    var up = Path.Combine(dir, "Деталь №1.stl");
                    File.WriteAllBytes(up, new byte[700000]);
                    await c.Upload(up);
                    c.Token = "x";
                    try { await c.Sync(_ => { }); Need(false, "чужий ключ"); } catch (NotPaired) { Need(true, "чужий ключ відхилено"); }
                }).GetAwaiter().GetResult();
                var fused = Fusion.SelfTest(dir);
                log.AppendLine(fused);
                if (!fused.StartsWith("ok")) throw new Exception("fusion");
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
        bool quitting, told, working;
        readonly System.Collections.Generic.HashSet<string> failed = new System.Collections.Generic.HashSet<string>();

        public MainForm(bool demo)
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Skan3D");
            Directory.CreateDirectory(data);
            client = new Client(Path.Combine(data, "received.txt"))
            {
                Url = Get("url"), Token = Get("token"),
                Folder = Get("folder") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Скан 3D")
            };

            Text = "Скан 3D";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10f);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(720, 500);
            MinimumSize = new Size(600, 420);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            AllowDrop = true;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(20, 16, 20, 16) };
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
            code.Width = 130;
            code.MaxLength = 6;
            StyleButton(pair, "З'єднати", true);
            pairing.AutoSize = true;
            pairing.Controls.AddRange(new Control[] {
                new Label { Text = "Код з телефона:", AutoSize = true, Margin = new Padding(3, 10, 6, 0) }, code, pair });
            pair.Click += async (s, e) => await DoPair();
            code.KeyDown += async (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await DoPair(); } };

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.BorderStyle = BorderStyle.FixedSingle;
            list.Columns.Add("Скан", 300);
            list.Columns.Add("Файл", 180);
            list.Columns.Add("Розмір", 90, HorizontalAlignment.Right);
            list.Columns.Add("Час", 80);
            list.DoubleClick += (s, e) =>
            {
                if (list.SelectedItems.Count > 0 && File.Exists((string)list.SelectedItems[0].Tag))
                    Process.Start("explorer.exe", "/select,\"" + list.SelectedItems[0].Tag + "\"");
            };

            var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
            buttons.Controls.Add(Make("Відкрити теку", true, () => { Directory.CreateDirectory(client.Folder); Process.Start("explorer.exe", "\"" + client.Folder + "\""); }));
            buttons.Controls.Add(Make("Надіслати на телефон…", false, async () =>
            {
                using (var d = new OpenFileDialog { Multiselect = true, Title = "Файли для телефона" })
                    if (d.ShowDialog(this) == DialogResult.OK) await Send(d.FileNames);
            }));
            buttons.Controls.Add(Make("Змінити теку…", false, () =>
            {
                using (var d = new FolderBrowserDialog { SelectedPath = client.Folder, Description = "Куди складати нові скани" })
                    if (d.ShowDialog(this) == DialogResult.OK) { client.Folder = d.SelectedPath; Set("folder", d.SelectedPath); ShowFolder(); }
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

            root.Controls.Add(status);
            root.Controls.Add(hint);
            root.Controls.Add(pairing);
            root.Controls.Add(list);
            root.Controls.Add(buttons);
            root.Controls.Add(bottom);
            Controls.Add(root);
            ShowFolder();

            DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += async (s, e) => await Send((string[])e.Data.GetData(DataFormats.FileDrop));

            if (demo)
            {
                Say("Знайшов телефон. Введи код", "На iPhone відкрий «Скан 3D» і натисни значок ноутбука вгорі праворуч.", true);
                code.Text = "111222";
                AddRow(new Received { Scan = "Приміщення 2026-12-31 11-55-02", File = "room-full.obj", Path = "", Size = 4300000 });
                list.Items.Insert(0, new ListViewItem(new[] { "Для ноутбука 2026-12-31 12-20-11", "Складаю модель…", "45%", "" }));
                AddRow(new Received { Scan = "Дрібний предмет 2026-12-31 12-01-40", File = "model.stl", Path = "", Size = 1900000 });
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
        static void Set(string n, string v) { using (var k = Registry.CurrentUser.CreateSubKey(Key)) if (v == null) k.DeleteValue(n, false); else k.SetValue(n, v); }

        void Restore() { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); }
        void ShowFolder() => folderLabel.Text = "Тека: " + client.Folder;
        void Say(string a, string b, bool needCode = false) { status.Text = a; hint.Text = b; pairing.Visible = needCode; }

        void AddRow(Received r)
        {
            var size = r.Size >= 1048576 ? $"{r.Size / 1048576.0:0.0} МБ" : $"{Math.Max(1, r.Size / 1024)} КБ";
            list.Items.Insert(0, new ListViewItem(new[] { r.Scan, r.File, size, DateTime.Now.ToString("HH:mm") }) { Tag = r.Path });
        }

        async Task DoPair()
        {
            var c = code.Text.Trim();
            if (c.Length != 6 || client.Url == null) return;
            pair.Enabled = false;
            try
            {
                await client.Pair(c);
                Set("token", client.Token);
                code.Clear();
                Say("З'єднано", "Отримую скани з телефона…");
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
                    var row = new ListViewItem(new[] { scan, "Складаю модель…", "0%", "" }) { Tag = next };
                    list.Items.Insert(0, row);
                    var report = new Progress<int>(p => { if (row.SubItems[1].Text.StartsWith("Складаю")) row.SubItems[2].Text = p + "%"; });
                    try
                    {
                        await Task.Run(() => Fusion.Process(next, ((IProgress<int>)report).Report));
                        var ply = new FileInfo(Path.Combine(Path.GetDirectoryName(next), "model.ply"));
                        row.Tag = ply.FullName;
                        row.SubItems[1].Text = "model.ply, model.stl";
                        row.SubItems[2].Text = $"{ply.Length / 1048576.0:0.0} МБ";
                        row.SubItems[3].Text = DateTime.Now.ToString("HH:mm");
                        tray.ShowBalloonTip(4000, "Модель готова", scan, ToolTipIcon.Info);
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
            if (client.Token == null) { MessageBox.Show(this, "Спершу з'єднай програму з телефоном.", "Скан 3D"); return; }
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
            while (!IsDisposed)
            {
                Build();
                try
                {
                    if (!online)
                    {
                        if (!pairing.Visible) Say("Шукаю телефон…", "Відкрий «Скан 3D» на iPhone. Телефон і ноутбук мають бути в одній мережі Wi-Fi.");
                        var url = await Client.Find(client.Url);
                        if (url == null) { if (pairing.Visible) Say("Шукаю телефон…", "Відкрий «Скан 3D» на iPhone."); await Task.Delay(4000); continue; }
                        client.Url = url;
                        Set("url", url);
                        online = true;
                    }
                    if (client.Token == null)
                    {
                        if (!pairing.Visible) { Say("Знайшов телефон. Введи код", "На iPhone відкрий «Скан 3D» і натисни значок ноутбука вгорі праворуч.", true); code.Focus(); }
                        if (!await Client.IsPhone(client.Url, 4000)) online = false;
                        await Task.Delay(2000);
                        continue;
                    }
                    var got = await client.Sync(p => Say("Отримую скани", p));
                    foreach (var g in got) AddRow(g);
                    if (got.Count > 0) tray.ShowBalloonTip(4000, "Нові скани на ноутбуці", $"Отримано файлів: {got.Count}", ToolTipIcon.Info);
                    if (got.Count > 0 || !status.Text.StartsWith("Надіс")) Say("Телефон на зв'язку", "Нові скани з'являться тут самі. Щоб надіслати файл на телефон, перетягни його сюди.");
                }
                catch (NotPaired) { client.Token = null; Set("token", null); }
                catch (UnauthorizedAccessException) { Say("Не можу записати файл", "Вибери іншу теку кнопкою «Змінити теку…»."); }
                catch { online = false; }
                await Task.Delay(4000);
            }
        }
    }
}
