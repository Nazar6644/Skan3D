using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Кошик проєктів: видалене лежить у теці «Кошик» поруч зі сканами, доки його не повернуть або не зітруть.
    static class Trash
    {
        public static string Home(string root) => Path.Combine(root, "Кошик"); const string Mark = "zapys.txt";
        /// Кладе в кошик теки кімнат і файл розрахунку одним записом.
        public static void Put(string root, string title, IEnumerable<string> dirs, string file)
        {
            string name = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss ") + Client.Safe(title), to = Path.Combine(Home(root), name); for (int i = 2; Directory.Exists(to); i++) to = Path.Combine(Home(root), name + " (" + i + ")"); Directory.CreateDirectory(to); File.WriteAllText(Path.Combine(to, Mark), title);
            foreach (var d in dirs.Where(Directory.Exists)) Directory.Move(d, Path.Combine(to, Path.GetFileName(d))); if (file != null) foreach (var f in new[] { file, Whole.Of(file), Work.Of(file) }.Where(File.Exists)) File.Move(f, Path.Combine(to, Path.GetFileName(f)));
        }
        public static List<(string dir, string title, DateTime at, int rooms)> All(string root) => !Directory.Exists(Home(root)) ? new List<(string, string, DateTime, int)>() : Directory.GetDirectories(Home(root)).Where(d => File.Exists(Path.Combine(d, Mark))).Select(d => (d, File.ReadAllText(Path.Combine(d, Mark)), DateTime.TryParseExact(Path.GetFileName(d).Substring(0, Math.Min(19, Path.GetFileName(d).Length)), "yyyy-MM-dd HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out var t) ? t : Directory.GetCreationTime(d), Directory.GetDirectories(d).Length)).OrderByDescending(x => x.Item3).ToList();
        /// Повертає на місце. null – вдалося, інакше причина.
        public static string Back(string root, string dir)
        {
            var dirs = Directory.GetDirectories(dir); var files = Directory.GetFiles(dir).Where(f => Path.GetFileName(f) != Mark).ToArray(); var busy = dirs.Select(Path.GetFileName).FirstOrDefault(n => Directory.Exists(Path.Combine(root, n))) ?? files.Select(Path.GetFileName).FirstOrDefault(n => File.Exists(Path.Combine(root, n))); if (busy != null) return "Таке вже є: " + busy.Replace("elektryka ", "").Replace(".json", "");
            foreach (var d in dirs) Directory.Move(d, Path.Combine(root, Path.GetFileName(d))); foreach (var f in files) File.Move(f, Path.Combine(root, Path.GetFileName(f))); Directory.Delete(dir, true); return null;
        }
    }

    partial class RoomPage
    {
        bool Sure(string t, string title) => Ask0 != null ? Ask0(t) : MessageBox.Show(FindForm(), t, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK; public Func<string, bool> Ask0;
        static string Rooms0(int n) => n == 0 ? "кімнат немає" : n % 10 == 1 && n % 100 != 11 ? n + " кімната" : n % 10 > 1 && n % 10 < 5 && (n % 100 < 10 || n % 100 > 20) ? n + " кімнати" : n + " кімнат";
        void DropProject(string key)
        {
            var p = projects.FirstOrDefault(x => x.Key == key); if (p == null) return; if (!Sure($"Видалити проєкт «{p.Title}»?\n\nУ кошик підуть: {Rooms0(p.Rooms.Count)}, креслення, групи, щити й дані документів. Звідти їх можна повернути.", "Видалити проєкт")) return;
            if (Cur?.Key == key) Flush(); string file = p.Name != "" ? Net.FileOf(Folder, p.Name) : null; if (!Try(() => Trash.Put(Folder, p.Title, p.Rooms.Select(r => r.Folder).Concat(p.Name != "" ? new[] { Work.DirOf(Folder, p.Name) } : new string[0]), file))) { Reload(); return; } Gone(null); Say?.Invoke($"«{p.Title}» у кошику");
        }
        void DropRoom(string folder)
        {
            var r = known.FirstOrDefault(k => k.folder == folder).r; if (r == null) return; if (!Sure($"Видалити кімнату «{r.Title}»?\n\nУ кошик підуть її план, фото й точок: {r.Marks.Count}. Звідти її можна повернути.", "Видалити кімнату")) return; string key = Project.KeyOf(r), dir = Path.GetFileName(folder); var p = projects.FirstOrDefault(x => x.Key == key);
            if (p != null && p.Name == "") { DropOne(r, null); return; }
            // Накреслену кімнату прибираємо й з креслення, інакше воно створило б її знову.
            if (p?.Set.Plan != null && p.Set.Plan.Rooms.RemoveAll(d => d.Dir == dir) > 0) { if (Cur?.Key == key) { set.Plan = p.Set.Plan; Keep(); } else Try(() => p.Save(Folder)); } DropOne(r, key);
        }
        void DropOne(Room r, string key) { if (Cur?.Key == key) Flush(); if (Try(() => Trash.Put(Folder, r.Title, new[] { r.Folder }, null))) { if (key != null) Forget0(key); Gone(key); Say?.Invoke($"«{r.Title}» у кошику"); } else Reload(); }
        void Gone(string key) { room = null; empty = null; set = new NetSettings(); synced.Clear(); Reload(); if (room == null && empty == null) { net = null; Bind(); } GoProject(key != null && projects.Any(p => p.Key == key) ? key : null); }
        /// Свій прилад: лишається в каталозі й у самому проєкті.
        void OwnTool(Appliance was, Mark m)
        {
            using (var f = Dialog(was == null ? "Свій прилад" : was.Name))
            {
                var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) }; int w = LogicalToDeviceUnits(320); Entry E(string t, string v) { p.Controls.Add(new Label { Text = t, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 6, 3, 1) }); var e = new Entry(v, Font) { Width = w }; p.Controls.Add(e); return e; } CheckBox K(string t, bool on) { var c = new CheckBox { Text = t, Checked = on, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(3, 5, 3, 0) }; p.Controls.Add(c); return c; } string S(double v) => v.ToString("0.##").Replace('.', ',');
                var name = E("Назва", was?.Name ?? ""); var watt = E("Потужність, Вт", was == null ? "" : S(was.W)); var cos = E("cos φ: нагрівач 1, двигун 0,8", S(was?.Cos ?? 1)); var kick = E("Пуск, у скільки разів більше: двигун 3–7", S(was?.Kick ?? 1)); var day = E("Годин роботи за добу", S(was?.Day ?? 1)); var own = K("Потрібна окрема лінія", was?.Own ?? false); var wet = K("Працює з водою", was?.Wet ?? false); var bad = new Label { AutoSize = true, MaximumSize = new Size(w, 0), ForeColor = Ink.Alert }; p.Controls.Add(bad);
                var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Зберегти", () => { double? W0 = Ink.Number(watt.Box.Text), c = Ink.Number(cos.Box.Text), k = Ink.Number(kick.Box.Text), d = Ink.Number(day.Box.Text); bad.Text = name.Box.Text.Trim() == "" ? "Дай приладу назву" : W0 == null || W0 <= 0 || W0 > 50000 ? "Потужність: від 1 до 50000 Вт" : c == null || c < 0.3 || c > 1 ? "cos φ: від 0,3 до 1" : k == null || k < 1 || k > 12 ? "Пуск: від 1 до 12 разів" : d == null || d < 0 || d > 24 ? "Годин: від 0 до 24" : ""; if (bad.Text == "") f.DialogResult = DialogResult.OK; }, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; if (f.ShowDialog(FindForm()) != DialogResult.OK) { Side(); return; }
                var a = new Appliance { Mine = true, Id = was?.Id ?? "own" + DateTime.Now.Ticks, Name = name.Box.Text.Trim(), W = Ink.Number(watt.Box.Text).Value, Cos = Ink.Number(cos.Box.Text).Value, Kick = Ink.Number(kick.Box.Text).Value, Day = Ink.Number(day.Box.Text).Value, Own = own.Checked, Wet = wet.Checked }; KeepTool(a); if (m.Load != a.Id || m.Watts != null) Change(() => { m.Load = a.Id; m.Watts = null; });
            }
        }
        void KeepTool(Appliance a) { var f = Firm.Me; if (f.Tools == null) f.Tools = new List<Appliance>(); f.Tools.RemoveAll(q => q.Id == a.Id); f.Tools.Add(a); Try(() => f.Save()); Settings(() => { if (set.Tools == null) set.Tools = new List<Appliance>(); set.Tools.RemoveAll(q => q.Id == a.Id); set.Tools.Add(a); }); }
        static bool ArrangeLow = true;
        public void Arrange(string type) { var o = Assist.Make(room, type, ArrangeLow); if (o.Count == 0) { Say?.Invoke("Усе потрібне вже стоїть, або стіни кімнати ще не замкнено"); return; } Change(() => room.Marks.AddRange(o)); var g = o.GroupBy(m => Kind.Of(m.Kind).Name).Select(q => $"{q.Key.ToLower()} {q.Count()}"); Say?.Invoke("Поставлено: " + string.Join(", ", g) + ". Перетягни, що треба; Ctrl+Z скасовує"); }
        /// Прилад із картки під щитом – на плані, хай у якій кімнаті.
        void FindDot(Dot d) { int id = d.M.Id; if (d.R != room) Choose(d.R.Folder); var m = room?.Marks.FirstOrDefault(q => q.Id == id); if (m == null) return; Plan.SelMark = m; Plan.Sel = m.Wall < 0 ? null : room.Walls[m.Wall]; Plan.SelLine = null; WantPlan?.Invoke(); }
        /// Програма лише пропонує: коробки можна пересунути, прибрати або скасувати все одним кроком.
        /// Для знімків: бокова панель донизу.
        public void SideEnd(int y) { side.AutoScrollPosition = new System.Drawing.Point(0, y); }
        public void PutBoxes() { var o = net.Suggest(room); if (o.Count == 0) return; Change(() => room.Marks.AddRange(o)); Say?.Invoke($"Поставлено коробок: {o.Count}. Їх можна перетягнути, Ctrl+Z скасовує"); }
        /// Свій кабель лишається в каталозі для всіх проєктів.
        void OwnCord(bool low, Action<string> pick)
        {
            using (var f = Dialog("Свій кабель"))
            {
                var p = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) }; int w = LogicalToDeviceUnits(320); Entry E(string t, string v) { p.Controls.Add(new Label { Text = t, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 6, 3, 1) }); var e = new Entry(v, Font) { Width = w }; p.Controls.Add(e); return e; } CheckBox K(string t, bool on) { var c = new CheckBox { Text = t, Checked = on, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(3, 5, 3, 0) }; p.Controls.Add(c); return c; }
                var name = E("Марка", ""); var what = E("Примітка", ""); var dia = E("Зовнішній діаметр, мм (необов'язково)", ""); var al = low ? null : K("Алюмінієві жили", false); var wall = K("Можна в стіні", true); var air = K("Можна надворі", false); var earth = K("Можна в землі", false);
                var end = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 12, 0, 0) }; var ok = Btn("Додати", () => { if (name.Box.Text.Trim() == "") { name.Box.Focus(); return; } f.DialogResult = DialogResult.OK; }, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; if (f.ShowDialog(FindForm()) != DialogResult.OK) return;
                var c0 = new Cord { Id = "own" + DateTime.Now.Ticks, Own = true, Group = "Свої", Name = name.Box.Text.Trim(), What = what.Box.Text.Trim(), Dia = Ink.Number(dia.Box.Text) ?? 0, Low = low, Al = al?.Checked == true, Where = "i" + (wall.Checked ? "w" : "") + (air.Checked ? "o" : "") + (earth.Checked ? "g" : ""), Sizes = low ? new double[0] : Cords.All[0].Sizes }; if (Firm.Me.Cords == null) Firm.Me.Cords = new List<Cord>(); Firm.Me.Cords.Add(c0); Try(() => Firm.Me.Save()); pick(c0.Id);
            }
        }
        void TrashMenu(ContextMenuStrip m)
        {
            var all = Trash.All(Folder); foreach (var t in all.Take(20)) { var x = t; var one = MenuColors.Item(m, $"Повернути: {x.title.Replace("&", "&&")}{(x.rooms > 1 ? ", " + Rooms0(x.rooms) : "")}", () => { string why = null; if (!Try(() => why = Trash.Back(Folder, x.dir))) return; if (why != null) { Say?.Invoke(why); return; } Gone(null); Say?.Invoke($"«{x.title}» повернуто"); }, true, false); one.ShortcutKeyDisplayString = x.at.ToString("dd.MM HH:mm"); }
            m.Items.Add(new ToolStripSeparator()); Item(m, "Спорожнити кошик…", all.Count > 0, () => { if (Sure($"Стерти назавжди все, що в кошику: записів – {all.Count}? Повернути буде неможливо.", "Кошик") && Try(() => Directory.Delete(Trash.Home(Folder), true))) { Cards(); Say?.Invoke("Кошик порожній"); } });
        }
    }
}
