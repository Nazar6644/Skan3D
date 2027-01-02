using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Skan3D
{
    /// Документ у списку. Text – текстовий, його можна відкрити у Word; Sheets – креслення.
    class Doc { public string Id, Group, Name, What; public Func<Pages> Text; public Func<List<Bitmap>> Sheets; public bool Measured; }

    /// Сторінка «Документи»: ліворуч перелік із галочками, праворуч вибраний документ.
    class DocsView : Control
    {
        public List<Doc> All = new List<Doc>(); public HashSet<string> On = new HashSet<string>(); public string Sel = "title"; public event Action Changed; public event Action<string> Tick; public Func<Doc, List<Bitmap>> Make; List<Bitmap> pages; string made; float listY, pageY, listH, pageH; readonly List<(RectangleF r, string id, bool tick)> hits = new List<(RectangleF, string, bool)>();
        public DocsView() { DoubleBuffered = true; ResizeRedraw = true; SetStyle(ControlStyles.Selectable, true); TabStop = true; }
        public Doc Now => All.FirstOrDefault(d => d.Id == Sel) ?? All.FirstOrDefault(); float U => DeviceDpi / 96f; float ListW => Math.Min(330 * U * Ink.Scale, Width * 0.42f);
        public void Stale() { if (pages != null) foreach (var p in pages) p.Dispose(); pages = null; made = null; Invalidate(); }
        protected override void Dispose(bool d) { if (d && pages != null) foreach (var p in pages) p.Dispose(); base.Dispose(d); }
        protected override void OnMouseWheel(MouseEventArgs e) { if (e.X < ListW) listY = Math.Max(0, Math.Min(Math.Max(0, listH - Height + 20 * U), listY - e.Delta * 0.6f)); else pageY = Math.Max(0, Math.Min(Math.Max(0, pageH - Height + 20 * U), pageY - e.Delta * 0.9f)); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); var h = hits.LastOrDefault(x => x.r.Contains(e.Location)); if (h.id == null) return; if (h.tick) Tick?.Invoke(h.id); else Go(h.id); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Cursor = hits.Any(x => x.r.Contains(e.Location)) ? Cursors.Hand : Cursors.Default; }
        protected override bool IsInputKey(Keys k) => k == Keys.Up || k == Keys.Down || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); int i = All.FindIndex(d => d.Id == Sel), d0 = e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.Up ? -1 : 0; if (d0 != 0 && All.Count > 0) Go(All[Math.Max(0, Math.Min(All.Count - 1, i + d0))].Id); else if (e.KeyCode == Keys.Space) Tick?.Invoke(Sel); }
        public void Go(string id) { Sel = id; pageY = 0; Stale(); Changed?.Invoke(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; g.Clear(Ink.Paper); hits.Clear(); float u = U, w = ListW, y = 12 * u - listY;
            using (var bold = new Font("Segoe UI Semibold", Font.Size)) using (var t = new SolidBrush(Ink.Text)) using (var soft = new SolidBrush(Ink.Soft)) using (var cut = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap, LineAlignment = StringAlignment.Center })
            {
                string group = null; float h = Font.Height * 1.75f; foreach (var d in All)
                {
                    if (d.Group != group) { group = d.Group; y += group == All[0].Group ? 0 : 10 * u; g.DrawString(group, bold, soft, 14 * u, y); y += Font.Height * 1.5f; }
                    var r = new RectangleF(10 * u, y, w - 14 * u, h); bool sel = d == Now; if (sel) using (var p = Ink.Round(r, 7 * u)) using (var b = new SolidBrush(Ink.Petrol)) g.FillPath(b, p); hits.Add((r, d.Id, false)); float s = 15 * u * Ink.Scale; var box = new RectangleF(r.X + 7 * u, y + (h - s) / 2, s, s); hits.Add((RectangleF.Inflate(box, 6 * u, 6 * u), d.Id, true));
                    using (var p = Ink.Round(box, 3 * u)) { using (var b = new SolidBrush(Ink.Field)) g.FillPath(b, p); using (var pen = new Pen(sel ? Ink.OnPetrol : Ink.Soft, 1.2f * u)) g.DrawPath(pen, p); } if (On.Contains(d.Id)) using (var pen = new Pen(Ink.Petrol, 2.2f * u) { LineJoin = LineJoin.Round }) g.DrawLines(pen, new[] { new PointF(box.X + s * 0.2f, box.Y + s * 0.52f), new PointF(box.X + s * 0.42f, box.Y + s * 0.74f), new PointF(box.X + s * 0.82f, box.Y + s * 0.26f) });
                    using (var c = new SolidBrush(sel ? Ink.OnPetrol : Ink.Text)) g.DrawString(d.Name, Font, c, new RectangleF(box.Right + 9 * u, y, r.Right - box.Right - 14 * u, h), cut); y += h;
                }
                listH = y + listY; if (Now == null) return; if (made != Now.Id) { pages = Make?.Invoke(Now) ?? new List<Bitmap>(); made = Now.Id; }
                float x = w + 12 * u, pw = Width - x - 16 * u, py = 12 * u - pageY; g.SetClip(new RectangleF(x - 4 * u, 0, pw + 12 * u, Height)); if (pages.Count == 0) using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("Для цього документа ще немає даних.\nПостав на плані розетки, світло й щит.", Font, soft, new RectangleF(x, 0, pw, Height), mid); g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                foreach (var p in pages) { float k = Math.Min(pw / p.Width, p.Height > p.Width ? 1f * u : 9), a = p.Width * k, b = p.Height * k; var r = new RectangleF(x + (pw - a) / 2, py, a, b); if (r.Bottom > 0 && r.Y < Height) { Ink.Card(g, r, 3 * u, Color.White, u); g.DrawImage(p, r); } py += b + 16 * u; }
                pageH = py + pageY; g.ResetClip();
            }
        }
    }

    partial class RoomPage
    {
        public readonly DocsView Docs = new DocsView { Dock = DockStyle.Fill, Visible = false };
        static readonly string[] Common = { "title", "list", "notes", "plans", "light", "heat", "loads", "boards", "cables", "spec" };
        Deal Deal0 => set.Deal ?? (set.Deal = new Deal()); string Place => set.Address != "" ? set.Address : Cur?.Title ?? room?.Title ?? ""; string Client0 => set.Client != "" ? set.Client : ""; string Today => DateTime.Now.ToString("dd.MM.yyyy"); string DocDate => Deal0.Date != "" ? Deal0.Date : "«___» ____________ 20__ р.";
        string Brand => Cords.Of(set.Brand).Id == "cu" ? "мідний" : Cords.Of(set.Brand).Name; static string Mark0(Line l) => l.Cord.Id == "cu" ? "мідний" : l.Cord.Name; static string N1(double v) => Ink.One(v); static string Blank => "";
        static string Laid(Line l) => l.LayText;
        string Whither(Line l) => l.Feeder ? l.Feeds.Name : l.Dots.Count == 1 ? l.Dots[0].Title + ", " + l.Dots[0].R.Title : string.Join(", ", l.Dots.Select(d => d.R.Title).Distinct());

        /// Роботи, пораховані з плану.
        public List<(string name, double count, string unit)> Works()
        {
            var o = new List<(string, double, string)>(); void W(string n, double c, string u) { if (c > 0) o.Add((n, c, u)); } int P(Func<Dot, bool> f) => net.Dots.Where(f).Sum(d => d.Light ? 1 : d.M.Places);
            W("Монтаж розетки", P(d => d.Socket), "шт."); W("Монтаж вимикача", P(d => d.M.Kind == "Вимикач"), "шт."); W("Монтаж світильника або виводу світла", P(d => d.Light), "шт."); W("Монтаж слабкострумової точки", net.Low.Count, "шт."); W("Прокладання силового кабелю", Math.Ceiling(net.Lines.Sum(l => l.Length)), "м"); W("Прокладання слабкострумового кабелю", Math.Ceiling(net.Low.Sum(l => l.Length)), "м"); W("З'єднання жил у коробці", net.Lines.Sum(l => l.Boxes) + net.Boxes.Count(b => b.Cables.Count > 0), "шт.");
            var live = net.Nodes.Where(n => n.Shell > 0).ToList(); W("Установлення корпусу щита", live.Count, "шт."); W("Складання щита, за модуль", live.Sum(n => n.Modules), "мод."); if (net.Backed?.Inv == true) W("Монтаж і налаштування інвертора з батареєю", 1, "компл."); if (net.Backed?.Gen == true) W(net.Backed.Station ? "Підключення зарядної станції" : "Підключення генератора", 1, "компл."); if (net.Lines.Count > 0) W("Перевірка й пусконалагодження", 1, "компл."); return o;
        }
        public (double work, double stuff, double sum, int empty) Money()
        {
            var f = Firm.Me; double w = Works().Sum(x => x.count * f.Price(x.name)) + (set.Extras ?? new List<Extra>()).Sum(x => x.Count * x.Price), m = net.Bill().Sum(x => Count(x.count) * f.Price(x.name)); double all = (w + m) * (1 - Deal0.Off / 100); if (f.Vat) all *= 1.2; return (w, m, all, Works().Count(x => f.Price(x.name) == 0) + net.Bill().Count(x => f.Price(x.name) == 0));
        }
        static double Count(string s) => Ink.Number(s) ?? 0;

        // MARK: перелік

        List<Doc> DocList()
        {
            var o = new List<Doc>(); string g = ""; void T(string id, string name, string what, Func<Pages> t, bool measured = false) => o.Add(new Doc { Id = id, Group = g, Name = name, What = what, Text = t, Measured = measured }); void S(string id, string name, string what, Func<List<Bitmap>> s) => o.Add(new Doc { Id = id, Group = g, Name = name, What = what, Sheets = s });
            g = "Проєкт"; T("title", "Титульний аркуш", "Об'єкт, замовник, виконавець.", DocTitle); T("list", "Відомість документів", "Що входить у пакет. Номери аркушів з'являються у збереженому PDF.", () => DocIndex(null)); T("notes", "Загальні вказівки", "Вихідні дані, прийняті рішення, норми.", DocNotes);
            S("plans", "Плани", "Кожна кімната: розміри, а тоді електрика.", () => { var p = new List<Bitmap>(); if (net.Rooms.Count > 1) p.AddRange(Storeys.Select(s => LayerImage("", s))); foreach (var r in net.Rooms) { p.Add(PlanImage(false, r)); if (r.Marks.Count > 0) p.Add(PlanImage(true, r)); } return p; }); if (net.Rooms.Any(r => r.Marks.Any(Ceiling.IsLight))) { S("light", "План світла", "Світильники, клавіші вимикачів, короби й карнизи.", () => Storeys.Where(s => s.Count > 1).Select(s => LayerImage("top", s)).Concat(net.Rooms.Where(r => r.Marks.Any(m => m.Wall < 0 && Ceiling.IsLight(m))).Select(r => LayerImage("top", new List<Room> { r }))).ToList()); T("lamps", "Відомість світильників", "Світильники, вимикачі, що чим вмикається, освітленість.", DocLight); } if (net.Rooms.Any(r => r.Down.Any(q => q.Kind == "heat"))) { S("heat", "План теплої підлоги", "Зони, розкладка, колектор і термостати.", () => Storeys.Where(s => s.Any(r => r.Down.Any(q => q.Kind == "heat"))).Select(s => LayerImage("floor", s)).ToList()); T("heats", "Розрахунок теплої підлоги", "Площі, контури, труба або потужність і опір.", DocHeat); } T("loads", "Розрахунок навантажень", "Потужність, струм, автомат, кабель і втрата напруги кожної групи.", DocLoads);
            S("boards", "Щити й однолінійні схеми", "Дерево щитів, розташування модулів із проводами та схема кожного щита.", BoardSheets); T("joints", "Таблиця з'єднань", "Усі проводи щитів із номерами клем: збирати можна рядок за рядком.", DocJoints); T("cables", "Кабельний журнал", "Звідки, куди, марка, переріз і довжина кожного кабелю.", DocCables); T("faults", "Струми замикання", "Петля, найменший струм у кінці кожної лінії, вибірковість і нагрів щита.", DocFaults); if (net.Boxes.Any(b => b.Cables.Count > 0)) T("boxes", "Розподільчі коробки", "Номер, місце, розмір і які жили з'єднати в кожній.", DocBoxes); if (net.Backed != null) T("reserve", "Резервне живлення", "Інвертор, батарея, генератор: навантаження й вибір.", DocReserve); T("spec", "Специфікація обладнання", "За формою ДСТУ Б А.2.4-10: обладнання, вироби й матеріали.", DocSpec); S("legend", "Умовні позначення", "Значки й кольори, які є на планах.", LegendSheet);
            g = "Монтаж і здача"; T("hidden", "Акт огляду прихованих робіт", "Кабелі, які закриють штукатуркою чи підлогою. Підписують до закриття.", DocHidden); T("passport", "Паспорт щита", "Для кожного щита: дані, склад, перевірка.", DocPassport); S("labels", "Наліпки й маркери 1:1", "Смужки на модулі та маркери на проводи. Друкувати без масштабування.", LabelSheets); T("insul", "Протокол опору ізоляції", "Лінії вже вписано, виміряні числа вносить лабораторія.", DocInsul, true); T("loop", "Протокол петлі «фаза – нуль»", "Для кожного автомата пораховано найбільший допустимий опір.", DocLoop, true); T("rcd", "Протокол перевірки ПЗВ", "Струм і час вимикання кожного ПЗВ та дифавтомата.", DocRcd, true); T("earth", "Протокол заземлення", "Опір заземлювача й цілісність захисних провідників.", DocEarth, true); T("handover", "Перелік виконавчої документації", "Що передають замовнику й оператору мереж.", DocHandover);
            g = "Для клієнта"; T("offer", "Комерційна пропозиція", "Коротко: що зробимо, строк і ціна.", DocOffer); T("estimate", "Кошторис", "Роботи й матеріали з твоїми цінами.", DocEstimate); T("contract", "Договір", "Зразок договору підряду. Відкрий у Word, щоб змінити умови.", DocContract); T("done", "Акт приймання робіт", "Виконані роботи й сума.", DocDone); T("memo", "Пам'ятка власнику", "Як користуватися щитом і що перевіряти.", DocMemo); return o;
        }
        string Foot(Doc d) => J(Cur?.Title ?? room?.Title, d.Name, Today, "VOLTUM"); static string J(params string[] a) => string.Join(". ", a.Where(x => !string.IsNullOrEmpty(x)));
        List<Bitmap> Render(Doc d) => net == null || net.Lines.Count == 0 && net.Low.Count == 0 && d.Id != "title" && d.Id != "plans" && d.Id != "contract" ? new List<Bitmap>() : d.Text != null ? Papers.Draw(d.Text(), Foot(d)) : d.Sheets();
        List<Bitmap> BoardSheets()
        {
            var pages = new List<Bitmap>(); var was = net.Cur; if (net.Nodes.Count > 1) pages.Add(Sheet("Усі щити", "Хто від кого живиться: кабель, довжина й автомат. " + Draft, (g, box) => { using (var v = new BoardView { Room = room, Net = net, Whole = true, Boost = 2f, Size = new Size((int)box.Width + 120, (int)box.Height + 40) }) v.Draw(g); }));
            foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Board.Spec.Mods.Count > 0)) { net.Cur = n; var b0 = n.Board.Spec; string many = net.Nodes.Count > 1 ? n.Name + ". " : ""; foreach (bool scheme in new[] { false, true }) pages.Add(Sheet(many + (scheme ? n.Low ? "Схема щита" : "Однолінійна схема щита" : "Щит, з'єднання"), $"{(b0.Mount == "in" ? "Вбудований" : "Накладний")}, {b0.Width * 1000:0} × {b0.High * 1000:0} × {b0.Depth} мм, {b0.Rails} × {b0.Per} модулів, зайнято {n.Modules}. {Draft}", (g, box) => { using (var v = new BoardView { Room = room, Net = net, Scheme = scheme, Boost = 2f, Size = new Size((int)box.Width + 120, (int)box.Height + 40) }) v.Draw(g); })); }
            net.Cur = was; return pages;
        }

        // MARK: проєкт

        Pages DocTitle()
        {
            var f = Firm.Me; var p = new Pages().Logo(); if (f.Name != "") p.Text(J(f.Name, f.Address, f.Phone, f.Mail)); for (int i = 0; i < 8; i++) p.Gap(); p.Title("Електропостачання й електроосвітлення", set.Type == "house" ? "Будинок" : "Квартира").Title(Cur?.Title ?? room.Title); for (int i = 0; i < 4; i++) p.Gap();
            p.Field("Адреса", Place).Field("Замовник", Client0).Field("Виконавець", f.Name).Field("Стадія", "Робочий проєкт (РП)").Field("Площа", Ink.One(net.Rooms.Where(r => !r.Yard).Sum(r => r.Area)) + " м²").Field("Мережа", set.Phases == 3 ? "400/230 В, 50 Гц, три фази" : "230 В, 50 Гц, одна фаза").Field("Дозволена потужність", $"{set.Limit:0.#} кВт".Replace('.', ',')).Field("Розрахункова потужність", Net.Kw(net.Demand)).Field("Дата", Today); p.Gap(); p.Sign($"{f.Post}\n{(f.Person != "" ? f.Person : "")}", "Інженер-проєктувальник\nсертифікат № ____________"); return p;
        }
        Pages DocIndex(List<(string name, int sheet, int count)> at)
        {
            var on = at ?? DocList().Where(d => Docs.On.Contains(d.Id)).Select(d => (name: d.Name, sheet: 0, count: 0)).ToList(); int i = 0; return new Pages().Title("Відомість документів", Cur?.Title ?? room.Title).Table(new[] { "№", "Назва", "Аркуш", "Аркушів", "Примітка" }, new[] { 7.0, 52, 11, 12, 18 }, on.Select(d => new[] { (++i).ToString(), d.name, d.sheet > 0 ? d.sheet.ToString() : "", d.count > 0 ? d.count.ToString() : "", "" }));
        }
        Pages DocNotes()
        {
            var p = new Pages().Title("Загальні вказівки", Cur?.Title ?? room.Title); p.Head("Вихідні дані"); p.Item($"Живлення: {(set.Phases == 3 ? "трифазне, 400/230 В" : "однофазне, 230 В")}, 50 Гц. Дозволена потужність {set.Limit.ToString("0.#").Replace('.', ',')} кВт."); p.Item($"Встановлена потужність {Net.Kw(net.Installed)}, розрахункова {Net.Kw(net.Demand)}, розрахунковий струм {Net.Am(net.Current)}."); p.Item($"Ввідний автомат {net.Main} А. Захисний провідник прокладається окремою жилою від щита до кожного приладу.");
            p.Head("Кабелі й прокладання"); p.Item($"Кабель {Brand}, жили мідні: до розеток не тонший за 2,5 мм², до світла – 1,5 мм²."); p.Item($"Траси: {(set.Way == "ceil" ? "під стелею, спуски до приладів прямовисні" : set.Way == "wall" ? "уздовж стін, спуски прямовисні" : "по підлозі в трубі, підйоми прямовисні")}. Навскіс кабель не ведуть."); p.Item($"Жили в коробках з'єднують так: {(Catalog.Joints.FirstOrDefault(j => j.id == set.Joint).name ?? "конектори").ToLower()}. До коробок має лишатися доступ."); p.Item("Довжини кабелю пораховано із запасом 10%. Перед нарізанням їх перевіряють за місцем.");
            p.Head("Захист"); int rcds = net.Nodes.SelectMany(n => n.Board.Spec.Mods).Count(m => m.K.Rcd); p.Item($"Розетки захищено ПЗВ або дифавтоматами зі струмом витоку не більше 30 мА, апаратів – {rcds}. {(net.Lines.Any(l => l.Wet) ? " Лінії вологих приміщень мають кожна свій дифавтомат." : "")}"); foreach (var n in net.Nodes) { var spec = n.Board.Spec; if (n.Parent == null) { if (spec.Mods.Any(m => m.Kind.StartsWith("volt"))) p.Item("Реле напруги вимикає живлення, коли напруга виходить за межі."); if (spec.Mods.Any(m => m.Kind.StartsWith("spd"))) p.Item("Від імпульсних перенапруг установлено УЗІП."); } if (spec.Mat == "metal") p.Item($"{n.Name}: металевий корпус і дверцята з'єднуються із шиною PE."); }
            if (net.Backed is Reserve r) { p.Head("Резерв"); p.Item(r.Kind + ". Мережа й резерв розділено перемикачем: одночасно подати обидва джерела неможливо."); if (r.Inv) p.Item("Під час роботи від батареї нуль із землею з'єднує сам інвертор. Це перевіряють за його інструкцією."); }
            p.Head("Норми"); foreach (var q in Norm.All.Where(q => q.Seen)) p.Item($"{q.What}: {q.Value}. {q.Source}."); var guess = Norm.All.Where(q => !q.Seen).ToList(); if (guess.Count > 0) p.Item("Прийнято в розрахунку, проєктувальник має звірити: " + string.Join("; ", guess.Select(q => char.ToLower(q.What[0]) + q.What.Substring(1) + " – " + q.Value)) + "."); p.Item("Склад і вигляд робочих креслень: ДСТУ Б А.2.4-4, ДСТУ Б А.2.4-21, ДСТУ Б А.2.4-24, специфікація – ДСТУ Б А.2.4-10.");
            p.Head("До початку монтажу"); p.Text("Розрахунок виконано програмою за спрощеною методикою: мідні жили, без поправок на нагрівання й прокладання в пучку, без розрахунку струмів короткого замикання. Проєкт перевіряє й підписує інженер-проєктувальник із чинним сертифікатом. Вимірювання після монтажу виконує електролабораторія."); return p;
        }
        Pages DocLoads()
        {
            var p = new Pages().Title("Розрахунок навантажень", Cur?.Title ?? room.Title).Text($"Розрахункова потужність групи: для світла – сума потужностей, для розеток – найбільший прилад або 0,7 від суми, що більше. Струм I = P / (230 В × cos φ). Одночасність груп розеток {set.Together:0}%. Втрата напруги рахується від вводу до найдальшої точки, питомий опір міді 0,0225 Ом·мм²/м.");
            foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Lines.Count > 0))
            {
                p.Head(n.Name); p.Table(new[] { "№", "Група", "Рвст, кВт", "Кп", "Ррозр, кВт", "cos φ", "I, А", "Фаза", "Автомат", "Кабель", "Iдоп, А", "ΔU, %" }, new[] { 5.0, 20, 9, 6, 9, 7, 7, 6, 8, 11, 7, 5 }, n.Lines.Select(l => new[] { l.No.ToString(), l.Name, N2(l.P / 1000), l.P > 0 ? N2(l.Pc / l.P) : "", N2(l.Pc / 1000), N2(l.Cos), N1(l.I), "L" + (l.Ph + 1), l.Curve, l.Cable, BoardNet.Ampacity(l).ToString("0"), N1(l.Fall) }).Concat(new[] { new[] { "∑", "Разом по щиту", N2(n.Installed / 1000), "", N2(n.Demand / 1000), "", N1(n.Current), "", "Ввід " + n.Main, "", "", "" } }));
                if (n.Phased == 3) p.Text($"Навантаження фаз: L1 – {Net.Kw(n.Phases[0])}, L2 – {Net.Kw(n.Phases[1])}, L3 – {Net.Kw(n.Phases[2])}."); if (n.Extra > 0) p.Text(n.Low ? $"Прилади щита споживають до {Net.Kw(n.Extra)}." : $"Враховано заряд батареї {Net.Kw(n.Extra)}.");
            }
            p.Text($"Розрахункова потужність об'єкта {Net.Kw(net.Demand)} {(net.Demand > set.Limit * 1000 ? "більша за дозволені" : "не перевищує дозволених")} {set.Limit.ToString("0.#").Replace('.', ',')} кВт."); return p;
        }
        static string N2(double v) => v.ToString("0.00").Replace('.', ',');
        Pages DocJoints() { var p = new Pages().Title("Таблиця з'єднань", "Число після двокрапки – клема модуля або отвір шини"); foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Board.Spec.Mods.Count > 0)) p.Head(n.Name).Table(Table.JointCols.Select(c => c.Head).ToArray(), new[] { 6.0, 27, 27, 11, 12, 17 }, Table.Joints(n).Select(r => r.Cells)); return p; }
        Pages DocCables()
        {
            var p = new Pages().Title("Кабельний журнал", Cur?.Title ?? room.Title); var rows = new List<string[]>(); foreach (var l in net.Lines) { rows.Add(new[] { l.No.ToString(), l.Home.Name, Whither(l), Mark0(l), "3×" + Net.Mm(l.Section).Replace(" мм²", ""), N1(l.Length - l.LenThin), Laid(l) }); if (l.Mix && l.LenThin > 0) rows.Add(new[] { l.No + "а", l.Join == "term" ? l.Home.Name : "Коробка", Whither(l) + ", світло", Mark0(l), "3×" + Net.Mm(l.Thin).Replace(" мм²", ""), N1(l.LenThin), Laid(l) }); }
            p.Head("Силові кабелі").Table(new[] { "№", "Звідки", "Куди", "Марка", "Жили", "Довжина, м", "Прокладання" }, new[] { 5.0, 18, 27, 12, 9, 12, 21 }, rows.Concat(new[] { new[] { "∑", "Разом", "", "", "", N1(net.Lines.Sum(l => l.Length)), "" } }));
            if (net.Low.Count > 0) { int i = 0; string from = net.Nodes.FirstOrDefault(n => n.Low)?.Name ?? "Слабкострумова шафа"; p.Head("Слабкострумові кабелі").Table(new[] { "№", "Звідки", "Куди", "Кабель", "Довжина, м" }, new[] { 8.0, 26, 38, 15, 13 }, net.Low.Select(l => { i++; return new[] { l.Tag != "" ? l.Tag : "С" + i, from, l.D.M.Kind + ", " + l.D.R.Title, l.Cord.Name, N1(l.Length) }; }).Concat(new[] { new[] { "∑", "Разом", "", "", N1(net.Low.Sum(l => l.Length)) } })); }
            if (net.Backed?.Inv == true) p.Text($"Батарея – інвертор: 2 × {Net.Mm(net.Backed.Section)}, по {N1(net.Backed.Len)} м, запобіжник {net.Backed.Fuse} А біля батареї."); p.Text("Довжини вказано із запасом 10%."); return p;
        }
        /// Замикання, вибірковість і нагрів: усе, що програма рахує сама.
        Pages DocFaults()
        {
            var p = new Pages().Title("Струми короткого замикання", Cur?.Title ?? room.Title); p.Text($"Опір петлі на вводі: {N2(Faults.Zin(set))} Ом, {(set.Loop > 0 ? "виміряно" : "прийнято, до монтажу його треба виміряти")}. Найменший струм – у кінці лінії за напруги 0,95 від номінальної та нагрітого кабелю, найбільший – на шинах щита.");
            foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Lines.Count > 0)) { var heat = Faults.Heat(net, n); double max = Faults.Max(net, n); p.Head(n.Name).Field("Найбільший струм на шинах", $"{max:0} А, досить апаратів на {(max <= 4500 ? "4,5" : max <= 6000 ? "6" : "10")} кА").Field("Втрати в щиті, нагрів", $"{heat.w:0} Вт, приблизно +{heat.rise:0} °C"); p.Table(new[] { "№", "Лінія", "Автомат", "Петля, Ом", "Iкз у кінці, А", "Треба, А", "Вибірково до, А", "Висновок" }, new[] { 5.0, 27, 10, 10, 12, 10, 12, 14 }, n.Lines.Select(l => { var f = Faults.Of(net, l); return new[] { l.No.ToString(), l.Name, f.curve + f.a, N2(Faults.Z(net, l)), f.ik.ToString("0"), f.need.ToString("0"), f.upto > 0 ? f.upto.ToString("0") : "", f.ik >= f.need ? "вимкне миттєво" : "перевірити" }; })); }
            p.Text("«Вибірково до» – до якого струму вимкнеться лише автомат лінії, а ввідний лишиться. За більшого струму можуть вимкнутися обидва: для житла це звично. Розрахунок спрощений: лише активний опір міді чи алюмінію."); return p;
        }
        Pages DocBoxes()
        {
            var p = new Pages().Title("Розподільчі коробки", J(Cur?.Title, set.Address)); var all = net.Boxes.Where(b => b.Cables.Count > 0).ToList();
            p.Table(new[] { "№", "Де", "Висота", "Розмір", "Кабелів", "Конекторів" }, new[] { 8.0, 34, 14, 20, 11, 13 }, all.Select(b => new[] { "К" + b.No, b.Dot.R.Title + (b.Dot.M.Wall < 0 ? ", стеля" : ", стіна " + b.Dot.R.No(b.Dot.R.Walls[b.Dot.M.Wall])), b.Dot.M.Wall < 0 ? "" : Ink.M(b.Dot.H) + " м", JointBox.NameOf(b.Size) + ", IP" + b.Dot.M.Ip, b.Cables.Count.ToString(), b.Clips.ToString() }));
            foreach (var b in all) { p.Head(b.Title + ", " + b.Dot.R.Title); p.Table(new[] { "Лінія", "Кабель", "Куди" }, new[] { 36.0, 32, 32 }, b.Cables.Select(c => new[] { c.line.No + ". " + c.line.Name, c.thin ? "3×" + Net.Mm(c.line.Thin) : c.line.Cord.Id == "cu" ? "3×" + Net.Mm(c.line.Section) : c.line.Cord.Name + " 3×" + Net.Mm(c.line.Section), c.what })); p.Table(new[] { "З'єднати", "Жил разом", "Лінія" }, new[] { 40.0, 20, 40 }, b.Joints.Select(q => new[] { q.Wire, q.Ways.ToString(), q.Line.No + ". " + q.Line.Name })); }
            p.Text("До кожної коробки має лишатися доступ: замуровувати її не можна. Жили різних ліній між собою не з'єднують. Розмір коробки – орієнтир за кількістю кабелів."); return p;
        }
        /// «00–04, 08–12» з маски годин.
        static IEnumerable<string> Spans(string m) { for (int i = 0; i < 24; i++) if (m[i] == '1') { int a = i; while (i < 24 && m[i] == '1') i++; yield return $"{a:00}–{i:00}"; } }
        /// Усі таблиці проєкту однією книгою.
        byte[] ExcelAll() => Xlsx.Make(DocList().Where(d => d.Text != null && new[] { "spec", "cables", "loads", "faults", "joints", "boxes", "reserve", "estimate" }.Contains(d.Id)).Select(d => (d.Name.Replace("Розрахунок навантажень", "Навантаження"), d.Text())).Where(d => d.Item2.Any(b => b.Kind == "table")));
        Pages DocReserve()
        {
            var r = net.Backed; var p = new Pages().Title("Резервне живлення", r.Kind).Head("Що працює без мережі").Table(new[] { "Прилад", "Де", "Потужність", "Пуск" }, new[] { 34.0, 32, 17, 17 }, r.Dots.Select(d => new[] { d.Title, d.R.Title, Net.Kw(d.W), Reserve.KickOf(d) > 1 ? "× " + Reserve.KickOf(d) : "" })); p.Head("Розрахунок"); foreach (var q in r.Rows(set)) p.Field(q.what, q.value); foreach (var t in r.Notes(set)) p.Item(t);
            var en = new Energy(net); if (en.Dark > 0) { p.Head("Графік відключень"); p.Field("Без світла", string.Join(", ", Spans(Energy.Mask(set)))); foreach (var q in en.Rows(net).Skip(3)) p.Field(q.what, q.value); }
            p.Head("Як рахували"); p.Item("Одночасно: усе світло й 0,7 від решти, але не менше за найбільший прилад."); if (r.Inv) { p.Item("Інвертор: одночасна потужність із запасом 25%, пуск покриває коротке подвійне перевантаження."); p.Item($"Батарея: середнє навантаження 40% упродовж {set.Hours.ToString("0.#").Replace('.', ',')} год, втрати інвертора 15%, віддача {r.Deep * 100:0}% ємності."); p.Item("Запобіжник: струм батареї із запасом 25%. Кабель витримує його й губить не більше 1% напруги (ПУЕ, табл. 1.3.4)."); } if (r.Engine) p.Item("Генератор: " + (r.Inv ? "навантаження разом із зарядом батареї, запас 25%." : "навантаження із запасом 25%, але не менше за пуск."));
            p.Head("Безпека"); p.Item("Мережа й резерв з'єднуються лише через перемикач, що розриває фазу й нуль."); if (r.Inv) p.Item("Батарею ставлять у сухому місці з провітрюванням, далеко від вогню, на негорючій основі."); if (r.Engine) p.Item("Генератор працює лише надворі: вихлоп містить чадний газ."); return p;
        }
        Pages DocSpec() { int i = 0; return new Pages().Title("Специфікація обладнання, виробів і матеріалів", Cur?.Title ?? room.Title).Table(new[] { "Поз.", "Найменування й технічна характеристика", "Тип, марка", "Код", "Завод-виробник", "Од.", "К-сть", "Маса, кг", "Примітка" }, new[] { 6.0, 32, 10, 7, 12, 6, 7, 9, 12 }, net.Bill().Select(b => new[] { (++i).ToString(), b.name, "", "", "", b.unit, b.count, "", "" })); }

        // MARK: монтаж і здача

        Pages DocHidden()
        {
            var f = Firm.Me; var p = new Pages().Title("Акт огляду прихованих робіт", $"№ ______ від {DocDate}"); p.Field("Об'єкт", J(Cur?.Title, set.Address)).Field("Замовник", Client0).Field("Виконавець", f.Name).Field("Представник виконавця", J(f.Post, f.Person)).Field("Технічний нагляд, якщо є", "");
            p.Head("Що оглянуто"); p.Text("Приховане прокладання кабелів до закриття їх штукатуркою, стяжкою або обшивкою:"); p.Table(new[] { "№", "Лінія", "Кабель", "Довжина, м", "Де прокладено" }, new[] { 7.0, 38, 19, 13, 23 }, net.Lines.Where(l => l.Length > 0).Select(l => new[] { l.No.ToString(), l.Name, Mark0(l) + " " + l.Cable, N1(l.Length), Laid(l) }).Concat(net.Low.GroupBy(l => l.Cord.Name).Select(g => new[] { "", "Слабкострумові лінії, кількість: " + g.Count(), g.Key, N1(g.Sum(l => l.Length)), "приховано" })));
            p.Field("Роботи виконано за", $"робочим проєктом «{Cur?.Title ?? room.Title}»").Field("Матеріали, сертифікати", "").Field("Відхилення від проєкту", "").Field("Дата початку робіт", Deal0.Start).Field("Дата закінчення робіт", Deal0.End); p.Head("Рішення"); p.Text("Роботи виконано відповідно до проєкту й чинних норм. Дозволяється закривати кабелі та виконувати наступні роботи. Фото трас до закриття додаються: так / ні."); p.Sign("Виконавець\n" + J(f.Post, f.Person), "Замовник\n" + Client0).Sign("Технічний нагляд", "Авторський нагляд"); return p;
        }
        Pages DocPassport()
        {
            var p = new Pages(); bool first = true; foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Board.Spec.Mods.Count > 0))
            {
                if (!first) p.Break(); first = false; var b = n.Board.Spec; p.Title("Паспорт щита", n.Name).Field("Об'єкт", J(Cur?.Title, set.Address)).Field("Виготовлювач", Firm.Me.Name).Field("Заводський номер", "").Field("Дата складання", "").Field("Номінальна напруга", n.Phased == 3 ? "400/230 В, 50 Гц" : "230 В, 50 Гц").Field("Ввідний апарат", (n.Low ? 10 : n.Main) + " А").Field("Корпус", $"{(b.Mount == "in" ? "вбудований" : "накладний")}, {(b.Mat == "metal" ? "метал" : "пластик")}, IP{b.Ip}").Field("Розміри", $"{b.Width * 1000:0} × {b.High * 1000:0} × {b.Depth} мм").Field("Місць", $"{b.Rails * b.Per}, зайнято {n.Modules}");
                p.Head("Склад").Table(new[] { "Апарат", "Номінал", "Лінія", "К-сть" }, new[] { 38.0, 18, 32, 12 }, b.Mods.GroupBy(m => (m.K.Name, m.A, m.Line)).Select(g => new[] { g.Key.Name, g.Key.A > 0 ? $"{g.Key.A} {g.First().K.Unit}" : "", net.Lines.FirstOrDefault(l => l.Key == g.Key.Line)?.Name ?? g.First().Note ?? "", g.Count().ToString() }));
                p.Head("Перевірка перед увімкненням").Table(new[] { "Що перевірено", "Результат" }, new[] { 70.0, 30 }, new[] { "Затягування клем", "Відповідність схемі й таблиці з'єднань", "Опір ізоляції, МОм (не менше 0,5)", "Робота кнопок «Тест» усіх ПЗВ", "Заземлення корпусу й дверцят", "Підписи ліній на дверцятах" }.Select(t => new[] { t, "" })); p.Sign("Склав\n" + Firm.Me.Person, "Перевірив");
            }
            return p;
        }
        Pages Lab(string t, string norm) => new Pages().Title(t, $"№ ______ від «___» ____________ 20__ р.").Field("Об'єкт", J(Cur?.Title, set.Address)).Field("Замовник", Client0).Field("Електролабораторія", "").Field("Свідоцтво лабораторії", "").Field("Прилад, заводський номер, повірка", "").Field("Температура й вологість", "").Text(norm);
        Pages EndLab(Pages p) => p.Field("Висновок", "").Sign("Вимірювання виконав", "Керівник лабораторії");
        Pages DocInsul() => EndLab(Lab("Протокол вимірювання опору ізоляції", "Опір ізоляції між кожними двома провідниками має бути не менший за 0,5 МОм. Вимірюють на знеструмленій лінії, прилади й лампи від'єднано.").Table(new[] { "№", "Лінія", "Кабель", "L–N, МОм", "L–PE, МОм", "N–PE, МОм", "Висновок" }, new[] { 6.0, 30, 17, 12, 12, 12, 13 }, net.Lines.Select(l => new[] { l.No.ToString(), l.Name, l.Cable, "", "", "", "" })));
        Pages DocLoop()
        {
            string Zs(Line l) { var m = l.Home.Board.Spec.Mods.FirstOrDefault(x => x.Line == l.Key && x.K.Breaks); string c = m?.Curve ?? (l.Lit ? "B" : "C"); double k = c == "B" ? 5 : c == "D" ? 20 : 10; return N2(230 / (k * (m?.A ?? l.Breaker))); }
            return EndLab(Lab("Протокол вимірювання петлі «фаза – нуль»", "Опір петлі має бути таким, щоб автомат вимкнув коротке замикання миттєво. Найбільший допустимий опір пораховано як 230 В поділити на струм миттєвого вимикання: 5, 10 або 20 номіналів для характеристик B, C і D.").Table(new[] { "№", "Лінія", "Автомат", "Найбільше, Ом", "За розрахунком, Ом", "Виміряно, Ом", "Струм КЗ, А", "Висновок" }, new[] { 6.0, 27, 11, 13, 13, 12, 9, 9 }, net.Lines.Select(l => new[] { l.No.ToString(), l.Name, l.Curve, Zs(l), N2(Faults.Z(net, l)), "", "", "" })));
        }
        Pages DocRcd() { var rows = new List<string[]>(); foreach (var n in net.Nodes.OrderBy(Order)) foreach (var m in n.Board.Spec.Mods.Where(m => m.K.Rcd)) rows.Add(new[] { n.Board.NameOf(m), n.Name, $"{m.A} А", (m.Leak > 0 ? m.Leak : 30) + " мА", "", "", "" }); return EndLab(Lab("Протокол перевірки пристроїв захисного вимкнення", "ПЗВ має спрацювати за струму від половини до повного номінального струму витоку. Час вимикання за номінального струму витоку – не більше 300 мс, для типу S – до 500 мс.").Table(new[] { "Апарат", "Щит", "Номінал", "Витік", "Струм, мА", "Час, мс", "Кнопка «Тест»" }, new[] { 32.0, 20, 10, 10, 10, 8, 10 }, rows)); }
        Pages DocEarth() => EndLab(Lab("Протокол перевірки заземлення", "Допустимий опір заземлювача береться з проєкту й технічних умов. Захисний провідник має бути цілим від шини PE до кожної розетки та корпусу.").Head("Заземлювач").Table(new[] { "Місце вимірювання", "Ґрунт", "Допустимо, Ом", "Виміряно, Ом", "Висновок" }, new[] { 32.0, 18, 17, 17, 16 }, new[] { new[] { "Головна заземлювальна шина", "", "", "", "" }, new[] { "", "", "", "", "" } }).Head("Захисні провідники").Table(new[] { "№", "Що перевірено", "Перехідний опір, Ом", "Висновок" }, new[] { 7.0, 55, 20, 18 }, net.Nodes.SelectMany(n => n.Board.Spec.EarthKeys.Select(e => new[] { "", n.Name + ": " + BoardSpec.Earthing.First(q => q.id == e).name.ToLower(), "", "" })).Concat(net.Lines.Select(l => new[] { l.No.ToString(), l.Name, "", "" }))));
        Pages DocHandover()
        {
            var p = new Pages().Title("Перелік виконавчої документації", J(Cur?.Title, set.Address)); p.Table(new[] { "№", "Документ", "Хто готує", "Є" }, new[] { 7.0, 56, 28, 9 }, new[] { ("Технічні умови або договір з оператором мереж", "замовник"), ("Робочий проєкт, підписаний сертифікованим проєктувальником", "проєктувальник"), ("Виконавчі схеми щитів і траси кабелів", "виконавець"), ("Кабельний журнал і специфікація", "виконавець"), ("Акти огляду прихованих робіт із фото", "виконавець, замовник"), ("Паспорти щитів", "виконавець"), ("Паспорти й сертифікати на кабель і обладнання", "виконавець"), ("Протокол опору ізоляції", "електролабораторія"), ("Протокол петлі «фаза – нуль»", "електролабораторія"), ("Протокол перевірки ПЗВ", "електролабораторія"), ("Протокол заземлення", "електролабораторія"), ("Акт приймання робіт", "виконавець, замовник"), ("Гарантія й пам'ятка власнику", "виконавець") }.Select((d, i) => new[] { (i + 1).ToString(), d.Item1, d.Item2, "" })); p.Text("Точний перелік для підключення дає оператор мереж: у різних областях він може відрізнятися. Уточни його до початку робіт."); p.Sign("Передав\n" + Firm.Me.Person, "Прийняв\n" + Client0); return p;
        }

        // MARK: клієнтові

        static string Cash(double v) => v > 0 ? Papers.Uah(v) : ""; string Period => Deal0.Days != "" ? Deal0.Days + " робочих днів" : "";
        Pages DocOffer()
        {
            var f = Firm.Me; var m = Money(); var p = new Pages().Logo().Title("Комерційна пропозиція", J(Client0, Today)); p.Text($"Пропонуємо виконати електромонтажні роботи на об'єкті «{Cur?.Title ?? room.Title}»{(set.Address != "" ? $", {set.Address}" : "")}. До ціни входить усе від проєкту до перевірки.");
            p.Head("Що зробимо"); foreach (var w in Works().Where(w => w.unit != "мод.")) p.Item($"{w.name}: {w.count:0.#} {w.unit}"); if (net.Problems.Count == 0) p.Item("Розрахунок навантажень і захисту, схеми та підписані лінії у щиті"); p.Head("Ціна"); if (m.work > 0) p.Field("Роботи", Papers.Uah(m.work) + " грн"); if (m.stuff > 0) p.Field("Матеріали", Papers.Uah(m.stuff) + " грн"); if (Deal0.Off > 0) p.Field("Знижка", $"{Deal0.Off:0.#}%"); p.Field(f.Vat ? "Разом із ПДВ 20%" : "Разом", m.sum > 0 ? Papers.Uah(m.sum) + " грн" : ""); p.Field("Строк", Period).Field("Передоплата", $"{Deal0.Ahead:0}%").Field("Гарантія на роботи", $"{Deal0.Guard:0} місяців"); p.Gap(); p.Text("Пропозиція чинна 14 днів від дати складання."); p.Sign(J(f.Post, f.Person) + "\n" + J(f.Phone, f.Mail), ""); return p;
        }
        Pages EstimateTables(Pages p)
        {
            var f = Firm.Me; var m = Money(); int i = 0; string[] cols = { "№", "Назва", "К-сть", "Од.", "Ціна, грн", "Сума, грн" }; double[] w = { 6, 46, 10, 8, 14, 16 }; string[] R(string n, double c, string u, double price) => new[] { (++i).ToString(), n, c.ToString("0.##").Replace('.', ','), u, Cash(price), Cash(price * c) };
            p.Head("Роботи").Table(cols, w, Works().Select(x => R(x.name, x.count, x.unit, f.Price(x.name))).Concat((set.Extras ?? new List<Extra>()).Select(x => R(x.Name, x.Count, x.Unit, x.Price))).Concat(new[] { new[] { "∑", "Разом роботи", "", "", "", Cash(m.work) } })); i = 0; p.Head("Матеріали й обладнання").Table(cols, w, net.Bill().Select(x => R(x.name, Count(x.count), x.unit, f.Price(x.name))).Concat(new[] { new[] { "∑", "Разом матеріали", "", "", "", Cash(m.stuff) } }));
            if (Deal0.Off > 0) p.Field("Знижка", $"{Deal0.Off:0.#}%"); if (f.Vat) p.Field("У тому числі ПДВ 20%", Papers.Uah(m.sum / 6) + " грн"); p.Field("Разом", m.sum > 0 ? Papers.Uah(m.sum) + " грн" : ""); if (m.sum > 0) p.Field("Словами", Papers.Words(m.sum)); return p;
        }
        Pages DocEstimate() { var p = EstimateTables(new Pages().Title("Кошторис", J(Cur?.Title ?? room.Title, set.Address, Today))); p.Sign("Виконавець\n" + J(Firm.Me.Post, Firm.Me.Person), "Замовник\n" + Client0); return p; }
        Pages DocContract()
        {
            var f = Firm.Me; var d = Deal0; var m = Money(); string sum = m.sum > 0 ? $"{Papers.Uah(m.sum)} грн ({Papers.Words(m.sum).ToLower()})" : "______________ грн", days = d.Days != "" ? d.Days : "____"; var p = new Pages().Title($"Договір підряду № {(d.No != "" ? d.No : "____")}", "на виконання електромонтажних робіт"); p.Field("Дата", DocDate).Field("Місце", ""); p.Text($"{(f.Name != "" ? f.Name : "____________________________")}, код {(f.Code != "" ? f.Code : "____________")}, далі «Виконавець», {(f.Person != "" ? $"в особі: {f.Post.ToLower()} {f.Person}, " : "")}з одного боку, і {(Client0 != "" ? Client0 : "____________________________")}, далі «Замовник», з іншого, уклали цей договір про таке.");
            p.Head("1. Предмет"); p.Text($"1.1. Виконавець виконує електромонтажні роботи на об'єкті: {(Place != "" ? Place : "____________________________")}, а Замовник приймає їх і оплачує.\n1.2. Склад робіт і матеріалів визначає кошторис (додаток 1) і робочий проєкт (додаток 2)."); p.Head("2. Ціна й оплата"); p.Text($"2.1. Ціна договору: {sum}{(f.Vat ? ", у тому числі ПДВ 20%" : f.Tax != "" ? ", " + f.Tax : "")}.\n2.2. Замовник сплачує {d.Ahead:0}% до початку робіт, решту – протягом трьох банківських днів після підписання акта приймання.\n2.3. Додаткові роботи оплачуються окремо після письмового погодження обсягу й ціни."); p.Head("3. Строки"); p.Text($"3.1. Роботи тривають {days} робочих днів{(d.Start != "" ? $", початок {d.Start}" : " від дня передоплати й доступу до об'єкта")}.\n3.2. Строк продовжується на час, коли роботи зупинено не з вини Виконавця: немає доступу, матеріалів Замовника або електроенергії.");
            p.Head("4. Обов'язки сторін"); p.Text("4.1. Виконавець дотримується проєкту, чинних норм і правил безпеки, прибирає за собою та передає виконавчу документацію.\n4.2. До закриття кабелів Виконавець запрошує Замовника на огляд. Сторони підписують акт огляду прихованих робіт.\n4.3. Замовник дає доступ, місце для зберігання й погоджує місця розеток, вимикачів, світла та щитів.\n4.4. Після підписання проєкту зміни вносяться за згодою обох сторін."); p.Head("5. Приймання"); p.Text("5.1. Замовник приймає роботи протягом п'яти робочих днів після повідомлення про готовність і підписує акт або дає письмовий перелік недоліків.\n5.2. Виконавець усуває обґрунтовані недоліки власним коштом у погоджений строк."); p.Head("6. Гарантія"); p.Text($"6.1. Гарантія на роботи – {d.Guard:0} місяців від дня підписання акта. На обладнання діє гарантія виробника.\n6.2. Гарантія не поширюється на пошкодження через втручання інших осіб, перевантаження, залиття чи аварію в зовнішній мережі.");
            p.Head("7. Відповідальність"); p.Text("7.1. За прострочення винна сторона сплачує пеню 0,1% від простроченої суми або вартості невиконаних робіт за кожен день, але не більше подвійної облікової ставки НБУ для грошових зобов'язань.\n7.2. Сторони звільняються від відповідальності за дії непереборної сили, зокрема воєнні дії, якщо повідомили про них протягом десяти днів."); p.Head("8. Інше"); p.Text("8.1. Договір діє з дня підписання до повного виконання зобов'язань. Зміни оформлюються письмово.\n8.2. Спори сторони вирішують переговорами, а якщо згоди немає – у суді за законом України.\n8.3. Договір складено у двох примірниках однакової сили."); p.Head("9. Реквізити й підписи"); p.Sign("Виконавець\n" + Lines0(f.Name, f.Code != "" ? "Код: " + f.Code : "", f.Address, f.Iban != "" ? "IBAN: " + f.Iban : "", f.Bank, f.Phone, f.Mail, J(f.Post, f.Person)), "Замовник\n" + Lines0(Client0, d.Code != "" ? "Код: " + d.Code : "", set.Address, d.Phone)); return p;
        }
        static string Lines0(params string[] a) => string.Join("\n", a.Where(x => !string.IsNullOrEmpty(x)));
        Pages DocDone() { var p = new Pages().Title("Акт приймання виконаних робіт", $"до договору № {(Deal0.No != "" ? Deal0.No : "____")} від {DocDate}"); p.Text($"Виконавець {Firm.Me.Title} передав, а Замовник {(Client0 != "" ? Client0 : "____________________________")} прийняв роботи на об'єкті: {Place}."); EstimateTables(p); p.Text("Роботи виконано в повному обсязі й належної якості. Сторони претензій одна до одної не мають. Замовник отримав виконавчу документацію й пам'ятку."); p.Field("Зауваження", ""); p.Sign("Здав\n" + J(Firm.Me.Post, Firm.Me.Person), "Прийняв\n" + Client0); return p; }
        Pages DocMemo()
        {
            var p = new Pages().Title("Пам'ятка власнику", Cur?.Title ?? room.Title); p.Head("Що де вимикається"); foreach (var n in net.Nodes.OrderBy(Order).Where(n => n.Lines.Count > 0)) p.Text(n.Name + (n.Dot != null && !n.Name.Contains(n.Dot.R.Title) ? ", " + n.Dot.R.Title : "")).Table(new[] { "№", "Лінія", "Автомат", "Де" }, new[] { 8.0, 42, 14, 36 }, n.Lines.Select(l => new[] { l.No.ToString(), l.Name, l.Curve, Whither(l) }));
            p.Head("Раз на місяць"); p.Item("Натисни кнопку «Тест» на кожному ПЗВ і дифавтоматі. Світло на цій лінії має зникнути, тоді ввімкни апарат знову. Якщо не зникло – виклич електрика."); p.Head("Якщо щось вимкнулося"); p.Item("Від'єднай прилади цієї лінії, увімкни автомат. Вимикається знову без приладів – не вмикай, виклич електрика."); p.Item("Запах горілого, іскри, гаряча розетка: вимкни ввідний автомат і виклич електрика. Вогонь – телефонуй 101."); if (net.Nodes.Any(n => n.Board.Spec.Mods.Any(m => m.Kind.StartsWith("volt")))) p.Item("Реле напруги саме вимикає дім, коли напруга небезпечна, і вмикає, коли вона повернулася."); if (net.Backed is Reserve r) { p.Head("Резерв"); if (r.Inv) p.Item($"Без мережі батареї вистачить приблизно на {N1(r.Hold)} год звичайного користування."); if (r.Station) p.Item("Зарядна станція: увімкни її, переведи перемикач із «I» через «0» на «II». Коли світло повернулося – назад."); if (r.Engine) p.Item(r.Auto ? "АВР перемикає на генератор сам. Генератор має стояти лише надворі." : "Генератор: заведи надворі, переведи перемикач із «I» через «0» на «II». Коли світло повернулося – назад."); p.Item("Потужні прилади від резерву не вмикай: він розрахований лише на позначені."); }
            p.Head("Чого не робити"); p.Item("Не став автомат більшого номіналу: кабель у стіні може загорітися."); p.Item("Не свердли стіну над і під розетками, вимикачами й щитом: там ідуть кабелі."); if (Firm.Me.Name != "") p.Field("Виконавець", J(Firm.Me.Name, Firm.Me.Phone)); return p;
        }

        // MARK: збереження

        void FillDocs() { Docs.All = net == null ? new List<Doc>() : DocList(); Docs.On = new HashSet<string>((IEnumerable<string>)set.Docs ?? Common); Docs.Stale(); }
        class Leaf { public byte[] Jpg; public int W, H; }
        static Leaf Press(Bitmap b, string mark) { using (b) { if (mark != null) using (var g = Graphics.FromImage(b)) using (var f = new Font("Segoe UI", 23, GraphicsUnit.Pixel)) using (var s = new StringFormat { Alignment = StringAlignment.Far }) { g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.DrawString(mark, f, Brushes.DimGray, b.Width - (b.Width > b.Height ? 60 : 110), b.Height - 50, s); } using (var m = new MemoryStream()) using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L); b.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); return new Leaf { Jpg = m.ToArray(), W = b.Width, H = b.Height }; } } }
        /// Вибрані документи одним файлом із наскрізною нумерацією аркушів.
        public byte[] PackPdf(IEnumerable<string> ids = null)
        {
            var on = new HashSet<string>(ids ?? (IEnumerable<string>)set.Docs ?? Common); var docs = DocList().Where(d => on.Contains(d.Id)).ToList(); int sheet = 0, listAt = -1; var parts = new List<(Doc d, List<Leaf> p)>(); var at = new List<(string, int, int)>();
            // Відомість знає номери аркушів, лише коли решту вже складено, тому її місце лишаємо й заповнюємо в кінці.
            foreach (var d in docs) { if (d.Id == "list") { listAt = parts.Count; int n = Math.Max(1, (int)Math.Ceiling(docs.Count / 40.0)); at.Add((d.Name, sheet + 1, n)); sheet += n; parts.Add((d, null)); continue; } var p = new List<Leaf>(); int from = sheet + 1; foreach (var b in Render(d)) p.Add(Press(b, "Аркуш " + ++sheet)); if (p.Count == 0) continue; parts.Add((d, p)); at.Add((d.Name, from, p.Count)); }
            if (listAt >= 0) { int s0 = at[listAt].Item2; parts[listAt] = (parts[listAt].d, Papers.Draw(DocIndex(at), Foot(parts[listAt].d)).Select((b, i) => Press(b, "Аркуш " + (s0 + i))).ToList()); } return PdfOf(parts.SelectMany(x => x.p).ToList());
        }
        public byte[] OnePdf(Doc d) => PdfOf(Render(d).Select(b => Press(b, null)).ToList());
        static byte[] PdfOf(List<Leaf> pages)
        {
            var o = new MemoryStream(); var at = new List<long>(); void S(string s) { var x = Encoding.ASCII.GetBytes(s); o.Write(x, 0, x.Length); } void Obj(string s) { at.Add(o.Position); S($"{at.Count} 0 obj\n{s}\nendobj\n"); }
            S("%PDF-1.4\n"); Obj("<</Type/Catalog/Pages 2 0 R>>"); Obj($"<</Type/Pages/Kids[{string.Join(" ", pages.Select((p, i) => $"{3 + i * 3} 0 R"))}]/Count {pages.Count}>>");
            for (int i = 0; i < pages.Count; i++) { var p = pages[i]; int n = 3 + i * 3, w = p.W > p.H ? 842 : 595, h = p.W > p.H ? 595 : 842; string d = $"q {w} 0 0 {h} 0 0 cm /P Do Q"; Obj($"<</Type/Page/Parent 2 0 R/MediaBox[0 0 {w} {h}]/Resources<</XObject<</P {n + 1} 0 R>>>>/Contents {n + 2} 0 R>>"); at.Add(o.Position); S($"{n + 1} 0 obj\n<</Type/XObject/Subtype/Image/Width {p.W}/Height {p.H}/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length {p.Jpg.Length}>>\nstream\n"); o.Write(p.Jpg, 0, p.Jpg.Length); S("\nendstream\nendobj\n"); Obj($"<</Length {d.Length}>>\nstream\n{d}\nendstream"); }
            long x0 = o.Position; S($"xref\n0 {at.Count + 1}\n0000000000 65535 f \n"); foreach (var p in at) S($"{p:0000000000} 00000 n \n"); S($"trailer\n<</Size {at.Count + 1}/Root 1 0 R>>\nstartxref\n{x0}\n%%EOF\n"); return o.ToArray();
        }

        // MARK: для знімків і перевірки

        public void Try0(Action<NetSettings> a) => Settings(() => a(set));
        public void ShowKind(string kind) { var n = net.Nodes.FirstOrDefault(x => x.Def?.Kind == kind); if (n != null) ShowPanel(n.Id); }
        /// Три кімнати й двір для знімка.
        public void Sketch()
        {
            Draw.Edit(d => { DraftRoom R(string n, double x0, double y0, double x1, double y1, bool yard = false) { var r = new DraftRoom { Id = d.Next(), Name = n, Yard = yard, H = yard ? 2 : 2.7, Pts = { x0, y0, x1, y0, x1, y1, x0, y1 }, At = "2027-01-02T10:00:00" }; r.Dir = "Креслення 2027-01-02 10-00-0" + r.Id; d.Rooms.Add(r); return r; } void H(DraftRoom r, int e, double x, double w, string kind) => r.Holes.Add(new DraftHole { Id = d.Next(), Edge = e, X = x, W = w, H = kind == "windows" ? 1.4 : 2.05, Bottom = kind == "windows" ? 0.9 : 0, Kind = kind });
                var a = R("Вітальня", 0, 0, 5.2, 3.9); var b = R("Кухня", 5.32, 0, 8.6, 3.9); var c = R("Коридор", 0, 4.02, 8.6, 5.6); var y = R("Двір", 8.84, 0, 14, 5.6, true); H(a, 0, 1.6, 2, "windows"); H(b, 0, 0.9, 1.4, "windows"); H(a, 2, 2, 0.9, "doors"); H(b, 2, 1, 0.9, "doors"); H(c, 1, 0.3, 1, "doors"); });
            Draw.Whole(); Draw.SelRoom = Draw.D.Rooms[0].Id; Draw.SelEdge = 1; Side();
        }

        // MARK: реквізити й ціни

        Form Dialog(string title) { var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Font = Font, BackColor = Ink.Paper, ForeColor = Ink.Text }; Ink.Title(f); return f; }
        void AskFirm()
        {
            using (var f = Dialog("Реквізити виконавця"))
            {
                var me = Firm.Me; int w = LogicalToDeviceUnits(300); var p = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(16) }; var get = new List<Action>(); void E(string t, string v, Action<string> put) { var box = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Margin = new Padding(0, 0, 14, 4) }; box.Controls.Add(new Label { Text = t, AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(3, 4, 3, 1) }); var e = new Entry(v, Font) { Width = w }; box.Controls.Add(e); p.Controls.Add(box); get.Add(() => put(e.Box.Text.Trim())); }
                E("Назва фірми або ФОП", me.Name, v => me.Name = v); E("Код ЄДРПОУ або РНОКПП", me.Code, v => me.Code = v); E("Адреса", me.Address, v => me.Address = v); E("Телефон", me.Phone, v => me.Phone = v); E("Пошта", me.Mail, v => me.Mail = v); E("Банк", me.Bank, v => me.Bank = v); E("IBAN", me.Iban, v => me.Iban = v); E("Хто підписує", me.Person, v => me.Person = v); E("Посада", me.Post, v => me.Post = v); E("Податковий статус для договору", me.Tax, v => me.Tax = v);
                var vat = new CheckBox { Text = "Платник ПДВ: додавати 20%", Checked = me.Vat, AutoSize = true, ForeColor = Ink.Text, Margin = new Padding(3, 10, 3, 6) }; p.Controls.Add(vat); string logo = me.Logo; var lb = Btn(logo != "" ? "Логотип: змінити…" : "Логотип…", () => { using (var d = new OpenFileDialog { Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp" }) if (d.ShowDialog(f) == DialogResult.OK) logo = d.FileName; }); p.Controls.Add(lb);
                var note = new Label { Text = "Реквізити зберігаються лише на цьому комп'ютері й потрапляють тільки в документи.", AutoSize = true, MaximumSize = new Size(2 * w, 0), ForeColor = Ink.Soft, Margin = new Padding(3, 8, 3, 8) }; p.Controls.Add(note); p.SetColumnSpan(note, 2); var end = new FlowLayoutPanel { AutoSize = true }; var ok = Btn("Зберегти", () => f.DialogResult = DialogResult.OK, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); p.Controls.Add(end); f.Controls.Add(p); f.AcceptButton = ok; f.CancelButton = no; if (f.ShowDialog(FindForm()) != DialogResult.OK) return;
                foreach (var a in get) a(); me.Vat = vat.Checked; Try(() => { if (logo != me.Logo && Firm.Home != null) { Directory.CreateDirectory(Firm.Home); var to = Path.Combine(Firm.Home, "logo" + Path.GetExtension(logo)); File.Copy(logo, to, true); logo = to; } me.Logo = logo; me.Save(); }); Docs.Stale(); Side();
            }
        }
        /// Таблиця цін: роботи, матеріали й власні рядки цього проєкту.
        void AskPrices()
        {
            using (var f = Dialog("Ціни для кошторису"))
            {
                f.AutoSize = false; f.FormBorderStyle = FormBorderStyle.Sizable; f.ClientSize = new Size(LogicalToDeviceUnits(820), LogicalToDeviceUnits(560)); var g = new DataGridView { Dock = DockStyle.Fill, AllowUserToDeleteRows = true, AllowUserToAddRows = true, RowHeadersVisible = false, BackgroundColor = Ink.Field, GridColor = Ink.Line, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, EditMode = DataGridViewEditMode.EditOnEnter, SelectionMode = DataGridViewSelectionMode.CellSelect };
                g.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Ink.Field, ForeColor = Ink.Text, SelectionBackColor = Ink.Petrol, SelectionForeColor = Ink.OnPetrol, WrapMode = DataGridViewTriState.True }; g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Ink.Panel, ForeColor = Ink.Text, SelectionBackColor = Ink.Panel }; foreach (var (t, w, ro) in new[] { ("Назва", 46, false), ("К-сть", 11, false), ("Од.", 9, false), ("Ціна, грн", 15, false), ("Сума, грн", 19, true) }) { int i = g.Columns.Add(t, t); g.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; g.Columns[i].FillWeight = w; g.Columns[i].ReadOnly = ro; g.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable; if (i == 1 || i > 2) g.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; }
                string S(double v) => v.ToString("0.##").Replace('.', ','); void Add(string n, double c, string u, double price, string kind) { int i = g.Rows.Add(n, S(c), u, price > 0 ? S(price) : "", price > 0 ? Papers.Uah(price * c) : ""); g.Rows[i].Tag = kind; if (kind != "own") for (int z = 0; z < 3; z++) { g.Rows[i].Cells[z].ReadOnly = true; g.Rows[i].Cells[z].Style.ForeColor = z == 0 ? Ink.Text : Ink.Soft; } }
                foreach (var x in Works()) Add(x.name, x.count, x.unit, Firm.Me.Price(x.name), "book"); foreach (var x in net.Bill()) Add(x.name, Count(x.count), x.unit, Firm.Me.Price(x.name), "book"); foreach (var x in set.Extras ?? new List<Extra>()) Add(x.Name, x.Count, x.Unit, x.Price, "own"); string V(DataGridViewRow r, int c) => (r.Cells[c].Value as string ?? "").Trim();
                g.CellEndEdit += (s, e) => { var r = g.Rows[e.RowIndex]; double? c = Ink.Number(V(r, 1)), q = Ink.Number(V(r, 3)); r.Cells[4].Value = c != null && q != null ? Papers.Uah(c.Value * q.Value) : ""; }; var end = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10) }; var ok = Btn("Зберегти", () => f.DialogResult = DialogResult.OK, true); var no = Btn("Скасувати", () => f.DialogResult = DialogResult.Cancel); end.Controls.Add(ok); end.Controls.Add(no); end.Controls.Add(new Label { Text = "Ціни запам'ятовуються для наступних проєктів. Свої роботи додай у порожньому рядку внизу.", AutoSize = true, ForeColor = Ink.Soft, Margin = new Padding(12, 9, 0, 0) }); f.Controls.Add(g); f.Controls.Add(end); f.CancelButton = no; if (f.ShowDialog(FindForm()) != DialogResult.OK) return;
                g.EndEdit(); var own = new List<Extra>(); foreach (DataGridViewRow r in g.Rows) { if (r.IsNewRow || V(r, 0) == "") continue; double price = Ink.Number(V(r, 3)) ?? 0; if ((string)r.Tag == "book") { if (price > 0) Firm.Me.Prices[V(r, 0)] = price; else Firm.Me.Prices.Remove(V(r, 0)); } else own.Add(new Extra { Name = V(r, 0), Count = Ink.Number(V(r, 1)) ?? 1, Unit = V(r, 2) == "" ? "шт." : V(r, 2), Price = price }); } Try(() => Firm.Me.Save()); Settings(() => set.Extras = own); Docs.Stale(); Side();
            }
        }
    }
}
