using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Одна дія програми для пошуку. Нова функція потрапляє сюди одним рядком.
    class Deed { public string Name, What = "", Icon = "more", Keys = ""; public Action Do; }

    /// Пошук по всій програмі: сторінки, прилади, кімнати, групи, документи й дії. Відкривається клавішами Ctrl+K або лупою вгорі.
    class Seeker : Form
    {
        static readonly List<string> lately = new List<string>(); readonly List<Deed> all; List<Deed> seen; int at, from; readonly Entry box; readonly Lines list; public const int Rows = 9;
        class Lines : Control { public Seeker S; public Lines() { DoubleBuffered = true; Gpu.Take(this); } protected override void OnPaint(PaintEventArgs e) { using var g = Gpu.Begin(this, e); S.Draw(g); } protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = S.from + (int)(e.Y / S.Row); if (i != S.at && i < S.seen.Count) { S.at = i; Invalidate(); } } protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); S.Run(); } protected override void OnMouseWheel(MouseEventArgs e) => S.Move0(e.Delta > 0 ? -3 : 3); }
        float U => DeviceDpi / 96f; float Row => 44 * U * Ink.Scale;
        public Seeker(List<Deed> deeds, Form owner)
        {
            all = deeds; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Ink.Field; ForeColor = Ink.Text; Font = owner.Font; AccessibleName = "Пошук"; KeyPreview = true; Owner = owner; float u = DeviceDpi / 96f, k = u * Ink.Scale; int w = (int)Math.Min(owner.ClientSize.Width - 40 * u, 560 * k), pad = (int)(12 * u);
            box = new Entry("", new Font(Font.FontFamily, Font.Size * 1.15f)) { Left = pad, Top = pad, Width = w - 2 * pad, AccessibleName = "Що знайти" }; list = new Lines { S = this, Left = 1, Top = box.Bottom + pad / 2, Width = w - 2 }; Controls.Add(box); Controls.Add(list); list.Height = (int)Math.Min(Rows * Row, owner.ClientSize.Height - 90 * k - list.Top); Size = new Size(w, list.Bottom + pad / 2);
            var p = owner.PointToScreen(new Point((owner.ClientSize.Width - w) / 2, (int)(58 * k))); Location = p; box.Box.TextChanged += (s, e) => Find(box.Box.Text); Deactivate += (s, e) => { if (!IsDisposed) Close(); }; Find("");
        }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using (var p = new Pen(Ink.Edge)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ClassStyle |= 0x20000; return c; } }
        static string Plain(string s) => s.ToLower().Replace('’', '\'').Replace("'", "");
        /// Кожне слово запиту має бути в назві, поясненні чи ключових словах. Вище те, що починається із запиту.
        public static List<Deed> Match(List<Deed> all, string q)
        {
            var words = Plain(q).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0) return lately.Select(n => all.FirstOrDefault(d => d.Name == n)).Where(d => d != null).Concat(all).Distinct().ToList(); int Rank(Deed d) { string n = Plain(d.Name); int r = n.StartsWith(words[0]) ? 0 : n.Split(' ', ',', '«').Any(x => x.StartsWith(words[0])) ? 1 : n.Contains(words[0]) ? 2 : 3; return lately.Contains(d.Name) ? r * 2 : r * 2 + 1; }
            return all.Where(d => { string t = Plain(d.Name + " " + d.What + " " + d.Keys); return words.All(t.Contains); }).OrderBy(Rank).ToList();
        }
        public void Type0(string q) => box.Box.Text = q;
        void Find(string q) { seen = Match(all, q); at = from = 0; list.Invalidate(); }
        void Move0(int d) { if (seen.Count == 0) return; at = Math.Max(0, Math.Min(seen.Count - 1, at + d)); int n = Math.Max(1, (int)(list.Height / Row)); if (at < from) from = at; if (at >= from + n) from = at - n + 1; list.Invalidate(); }
        void Run() { if (at >= seen.Count) return; var d = seen[at]; lately.Remove(d.Name); lately.Insert(0, d.Name); if (lately.Count > 6) lately.RemoveAt(6); var o = Owner; Close(); o.BeginInvoke(d.Do); }
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape || k == (Keys.Control | Keys.K)) { Close(); return true; } if (k == Keys.Enter) { Run(); return true; } if (k == Keys.Down) { Move0(1); return true; } if (k == Keys.Up) { Move0(-1); return true; } if (k == Keys.PageDown) { Move0(8); return true; } if (k == Keys.PageUp) { Move0(-8); return true; } return base.ProcessCmdKey(ref msg, k);
        }
        void Draw(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Field); float u = U, k = u * Ink.Scale, h = Row; using (var name = new Font("Segoe UI Semibold", Font.Size)) using (var small = new Font("Segoe UI", Font.Size * 0.9f)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var one = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, LineAlignment = StringAlignment.Center })
            {
                if (seen.Count == 0) { g.DrawString("Нічого не знайшлося. Спробуй інше слово: «розетка», «кошторис», «щит»", small, soft, new RectangleF(16 * u, 0, list.Width - 32 * u, h * 1.4f), new StringFormat { LineAlignment = StringAlignment.Center }); return; }
                for (int i = from; i < seen.Count && (i - from) * h < list.Height; i++)
                {
                    var d = seen[i]; float y = (i - from) * h; if (i == at) using (var p = Ink.Round(new RectangleF(7 * u, y + 2 * u, list.Width - 14 * u, h - 4 * u), 8 * u)) using (var b = new SolidBrush(Ink.Dark ? Color.FromArgb(40, 78, 82) : Color.FromArgb(214, 231, 230))) g.FillPath(b, p);
                    Ink.Icon(g, d.Icon, 18 * u, y + (h - 20 * k) / 2, 20 * k, i == at ? Ink.Petrol : Ink.Soft); float x = 30 * u + 20 * k, w = Math.Min(list.Width * 0.62f, g.MeasureString(d.Name, name).Width + 4 * u); g.DrawString(d.Name, name, t, new RectangleF(x, y, Math.Min(w, list.Width - x - 12 * u), h), one); float x1 = x + w + 8 * u; if (d.What != "" && x1 < list.Width - 60 * u) g.DrawString(d.What, small, soft, new RectangleF(x1, y, list.Width - x1 - 14 * u, h), one);
                }
            }
        }
    }

    partial class RoomPage
    {
        /// Усе, що можна зробити з відкритим проєктом.
        public List<Deed> Deeds(Action<string> show)
        {
            var o = new List<Deed>(); void Add(string icon, string name, string what, Action a, string keys = "") => o.Add(new Deed { Icon = icon, Name = name, What = what, Do = a, Keys = keys });
            if (room != null && net != null)
            {
                void Tool(string k) { show("plan"); if (Plan.Layer != "") GoLayer(""); Plan.Tool = k; Plan.SelMark = null; Tools(); Side(); Plan.Focus(); } void Lamp(string k) { GoLayer("top"); Plan.Tool = k; Tools(); Side(); Plan.Focus(); }
                foreach (var (k, icon, keys) in new[] { ("Розетка", "sock", "поставити S"), ("Вимикач", "sw", "поставити клавіша B"), ("Світильник", "light", "поставити лампа світло C") }) Add(icon, k, "поставити на план", () => Tool(k), keys); foreach (var (title, names) in Kind.Parts) foreach (var k in names) Add(Kind.Of(k).Icon, k, "поставити на план, " + title.ToLower(), () => Tool(k)); foreach (var f in Fixture.All) Add("light", f.Name, "поставити на стелю", () => Lamp("f:" + f.Id), "світло світильник лампа");
                foreach (var (id, name) in new[] { ("", "План поверху"), ("top", "План стелі"), ("floor", "План підлоги, тепла підлога"), ("3d", "Об'ємний вигляд, 3D") }) Add("plan", name, "відкрити", () => { show("plan"); GoLayer(id); });
                foreach (var r in new[] { room }.Concat(mates).OrderBy(r => r.Floor).ThenBy(r => r.Title)) { var q = r; Add("room", r.Title, "кімната, " + Ink.One(r.Area) + " м²", () => { Open(q.Folder); show("plan"); }); } foreach (var l in net.Lines) { string key = l.Key; Add("load", l.No + ". " + l.Name, "група, " + Net.Kw(l.Pc), () => { show("load"); Chart.Sel = net.Lines.FirstOrDefault(x => x.Key == key); Plan.SelLine = Chart.Sel; Chart.Invalidate(); Side(); }, "лінія автомат кабель"); } foreach (var n in net.Nodes) { int id = n.Id; Add("board", n.Name, "відкрити щит", () => { show("board"); ShowPanel(id); }); }
                foreach (var d in DocList()) { string id = d.Id; if (Sets.Values.Any(v => v.Contains(id))) Add("docs", d.Name, d.What, () => { show("docs"); GoDoc(id); }, "документ аркуш"); }
                foreach (var t in Assist.Types) { string id = t.id; Add("plus", "Розставити: " + t.name.ToLower(), "розетки, світло й вимикачі за нормами", () => { show("plan"); Arrange(id); }, "автоматично помічник"); } if (net.Suggest(room).Count > 0) Add("plus", "Розставити коробки", "розподільчі коробки цієї кімнати", () => { show("plan"); PutBoxes(); });
                Add("docs", "Увесь проєкт у PDF", "зберегти файл", () => Behind("Проєкт.pdf", "PDF|*.pdf", q => q.ProjectPdf()), "друк"); Add("docs", "Таблиці в Excel", "кошторис, специфікація, журнали одним файлом", () => Behind("Таблиці.xlsx", "Excel|*.xlsx", q => q.ExcelAll())); foreach (var (id, name) in DocsView.Packs) { string pk = id; Add("docs", $"Пакет «{name}» у PDF", "зберегти файл", () => { Pack = pk; Behind(name + ".pdf", "PDF|*.pdf", q => q.PackPdf()); }); Add("docs", $"Пакет «{name}» у Word", "зберегти файл", () => { Pack = pk; Behind(name + ".docx", "Word|*.docx", q => q.WordOf(q.PackOf(q.Pack).Where(q.On).ToList())); }); }
                Add("docs", "Дані клієнта й фірми", "адреса, замовник, номер проєкту", AskClient, "реквізити"); Add("docs", "Ціни й свої роботи", "для кошторису", AskPrices, "прайс розцінки"); int bad = net.Problems.Count; Add("load", "Перевірка проєкту", bad == 0 ? "зауважень немає" : "зауважень: " + bad, () => { show("plan"); checks = true; Side(); }, "помилки норми"); if (set.Plan != null) Add("room", "Забрати меблі й плитку з Blender", "розетки й розміри лишаться", GearFromBlender, "оновити тумби шафи кухня"); Add("plan", "Відкрити у Blender", "готова сцена з приладами", () => ToBlend(true), "3d експорт");
            }
            foreach (var p in projects) { string k = p.Key; Add("home", p.Title, "проєкт", () => { show("home"); GoProject(k); }); } Add("more", "Усі клавіші", "F1", Keys0, "довідка допомога"); return o;
        }
    }
}
