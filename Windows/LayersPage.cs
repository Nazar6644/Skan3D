using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Поля бічної панелі, якими користуються вигляди «Стеля» й «Підлога».
    class Fields { public Action<string, bool, Color?> Text; public Action<string, string> Row; public Action<string, double, double, double, Action<double>, string> Num; public Action<string, (string id, string name)[], string, Action<string>> Pick; public Action<string, string, Func<string, bool>> Field; public Action<string, bool, Action<bool>> Tick; public Action<Control> Add; }

    partial class RoomPage
    {
        static readonly (string id, string name)[] Ips = { ("20", "IP20"), ("44", "IP44"), ("54", "IP54"), ("65", "IP65"), ("67", "IP67") }, Temps = { ("0", "Не вказано"), ("2700", "2700 К, теплий"), ("3000", "3000 К, теплий"), ("4000", "4000 К, нейтральний"), ("5000", "5000 К, холодний"), ("1", "Змінний") };
        public void GoLayer(string layer) { Plan.Tool = null; Plan.SelPiece = null; Plan.Sel = null; if (Plan.Layer != layer) { Plan.SelMark = null; Plan.Many.Clear(); } Plan.Layer = layer; if (!plan) WantPlan?.Invoke(); Space0(); Plan.Invalidate(); Tools(); Side(); }
        /// Кнопки виглядів: план, стеля, підлога.
        static readonly (string id, string name, string tip)[] LayerNames = { ("", "План", "Розетки, світло, кабелі"), ("top", "Стеля", "Світильники, короби, карнизи й що чим вмикається"), ("floor", "Підлога", "Тепла підлога, колектор, люки"), ("3d", "3D", "Об'ємний вигляд: покрутити, зрізати стіни, показати одну групу") };
        void Layers0() => tools.Controls.Add(new Segments(LayerNames, plan ? Plan.Layer : null, GoLayer, Font));

        List<Tip> LayerKit(Action<string> take)
        {
            string now = Plan.Tool; Tip T(string icon, string text, string k, bool gap = false) => new Tip { Icon = icon, Text = text, On = now == k, Gap = gap, Do = () => take(k) }; var o = new List<Tip> { T("arrow", "Вибрати", null) };
            Tip Many(string icon, string text, bool gap, IEnumerable<(string id, string name)> list) { var l = list.ToList(); var cur = l.FirstOrDefault(q => q.id == now); bool on = now != null && cur.name != null; string t = on ? cur.name.Split(',')[0] : text; if (t.Length > 16) t = t.Substring(0, 15).TrimEnd() + "…"; return new Tip { Icon = icon, Text = t, On = on, Gap = gap, Do = () => { var m = MenuColors.Make(Font); foreach (var q in l) Item(m, q.name, true, () => take(q.id), now == q.id); var z = Plan.Spot(t); MenuColors.Open(m, Plan, z.X, z.Y - m.PreferredSize.Height, z); } }; }
            if (Plan.Layer == "top")
            {
                o.Add(T("light", "Спот", "f:spot", true)); o.Add(T("light", "Люстра", "f:chand")); o.Add(T("ruler", "Стрічка", "f:strip")); o.Add(Many("more", "Світильники", false, Fixture.All.Where(f => f.Id != "spot" && f.Id != "chand" && f.Id != "strip").Select(f => ("f:" + f.Id, f.Name)))); o.Add(T("sw", "Вимикач", "Вимикач", true));
                o.Add(Many("room", "Короби, карнизи", true, Piece.Ups.Select(p => ("p:" + p.id, p.name)))); o.Add(Many("smoke", "Датчики, інше", false, new[] { "Датчик диму", "Датчик газу", "Датчик руху", "Точка Wi-Fi", "Камера", "Динамік" }.Select(k => (k, k))));
            }
            else { o.Add(T("a-floor", "Тепла підлога", "p:heat", true)); o.Add(T("under", "Без підігріву", "p:off")); o.Add(T("board", "Плитка", "p:tile")); o.Add(T("room", "Люк", "p:hatch")); o.Add(T("mani", "Колектор", "Колектор", true)); o.Add(T("temp", "Термостат", "Термостат")); o.Add(T("leak", "Протікання", "Датчик протікання")); }
            return o;
        }
        List<Tip> PieceKit() { var p = Plan.SelPiece; return new List<Tip> { new Tip { Icon = "copy", Text = "Ще одна", Do = () => EditPiece(p, null, true) }, new Tip { Icon = "del", Text = "Видалити", Do = () => EditPiece(p, null) } }; }
        List<Piece> Pieces0 => Plan.Layer == "top" ? room.Up : room.Down;
        /// Міняє ділянку; do0 == null – видаляє або, з twin, подвоює.
        void EditPiece(Piece p, Action<Piece> do0, bool twin = false)
        {
            int i = Pieces0.IndexOf(p); if (i < 0) return; Change(() =>
            {
                var l = Pieces0; if (twin) { var b = room.Box(); var c = p.Copy(); c.Id = l.Max(q => q.Id) + 1; c.Stat = 0; c.X = c.X + 2 * c.W <= b.size.X ? c.X + c.W : Math.Max(0, c.X - c.W); l.Add(c); Plan.SelPiece = c; }
                else if (do0 == null) { l.RemoveAt(i); if (p.Stat != 0 && !l.Any(q => q.Stat == p.Stat)) room.Marks.RemoveAll(m => m.Id == p.Stat && (m.Kind == "Термостат" || m.Load == "floor")); Plan.SelPiece = null; } else do0(l[i]); if (Plan.Layer == "floor") Heat.Sync(room);
            }); Later();
        }
        static string Dec(double v, string f = "0.#") => v.ToString(f).Replace('.', ',');

        /// Панель стелі й підлоги. Повертає false, якщо показувати звичайну.
        bool LayerSide(Fields f, Mark mark)
        {
            if (!plan || Plan.Layer == "" || room == null) return false; if (Solid3) { f.Text("Об'ємний вигляд", true, null); f.Text("Так це виглядатиме в кімнатах: стіни, меблі, прилади й кабелі під стелею. Клацни прилад, щоб відкрити його на плані.", false, null); f.Row("Кімнат", net.Rooms.Count.ToString()); f.Row("Приладів", net.Dots.Count.ToString()); f.Add(Btn("Відкрити у Blender…", () => ToBlend(true))); return true; } var p = Plan.SelPiece; if (p != null && !Pieces0.Contains(p)) p = Plan.SelPiece = null;
            if (Plan.Tool != null && mark == null) { string t = Plan.Tool; bool piece = t.StartsWith("p:"); f.Text(piece ? Piece.Title(t.Substring(2)) : t.StartsWith("f:") ? Fixture.All.First(q => q.Id == t.Substring(2)).Name : t, true, null); f.Text(t == "p:heat" ? "Клацни в кімнаті, щоб закрити всю підлогу, або розтягни прямокутник. Під меблями труб і кабелю не буде." : piece ? "Розтягни прямокутник або клацни, щоб поставити звичайний розмір." : "Клацни в кімнаті. Сусідні світильники самі стають в один ряд. Esc завершує.", false, null); return true; }
            if (p != null) { PieceSide(f, p); return true; } if (mark != null || Plan.Many.Count > 1) return false; if (Plan.Layer == "top") CeilSide(f); else FloorSide(f); return true;
        }

        void PieceSide(Fields f, Piece p)
        {
            f.Text(Piece.Title(p.Kind), true, null); f.Num("Ширина, см", p.W * 100, 2, 2000, v => EditPiece(p, q => q.W = v / 100), "0.#"); f.Num("Довжина, см", p.D * 100, 2, 2000, v => EditPiece(p, q => q.D = v / 100), "0.#"); f.Num("Від лівої стіни, см", p.X * 100, 0, 2000, v => EditPiece(p, q => q.X = v / 100), "0.#"); f.Num("Від верхньої стіни, см", p.Y * 100, 0, 2000, v => EditPiece(p, q => q.Y = v / 100), "0.#");
            if (p.Kind == "level" || p.Kind == "beam") f.Num("Нижче стелі на, см", p.H, 0, 100, v => EditPiece(p, q => q.H = v), "0.#"); if (p.Kind != "heat") { f.Text(p.Kind == "level" ? "Врізні світильники в коробі не потребують місця над самою стелею." : p.Kind == "tile" ? "Ділянка плитки серед іншого покриття. Тепла підлога під нею рахується як завжди." : p.Kind == "off" ? "Тут не буде труб і кабелю: під шафою чи ванною підлога перегрівається." : p.Kind == "joint" ? "На стику плит не свердлять. Програма попередить, якщо світильник потрапить сюди." : p.Kind == "hatch" ? "Доступ до коробок, блоків живлення, клапанів." : "Програма попередить, якщо світильник потрапить сюди.", false, null); return; }
            var h = new Heat(room, p, net.Rooms); f.Field("Назва зони", p.Name, v => { EditPiece(p, q => q.Name = v.Trim()); return true; }); f.Pick("Що гріє", Heat.Ways.Select(w => (w.id, w.name)).ToArray(), p.Way == "" ? "water" : p.Way, v => { Plan.HeatWay = v; EditPiece(p, q => { q.Way = v; q.Power = 0; q.Step = 0; }); });
            f.Num("Вт на м²", p.Power > 0 ? p.Power : Heat.Ways.First(w => w.id == (h.Water ? "water" : p.Way)).w, 20, 250, v => EditPiece(p, q => q.Power = v), "0"); if (h.Water) f.Num("Крок труби, см", h.Step * 100, 10, 30, v => EditPiece(p, q => q.Step = v / 100), "0.#");
            if (h.Ps.Count > 1) { f.Row("Ця ділянка", Dec(Heat.AreaOf(room, p)) + " м²"); f.Text($"Разом із сусідніми, ділянок {h.Ps.Count}:", false, null); } f.Row("Площа обігріву", Dec(h.Area) + " м²"); if (h.Water) { f.Row("Тепло, приблизно", Dec(h.W, "0") + " Вт"); f.Row("Контурів", h.Loops.ToString()); f.Row("Труби разом", $"{h.Len:0} м"); f.Row("Один контур", $"{h.Len / h.Loops:0} м"); f.Row("До колектора", Dec(h.Lead) + " м"); f.Row("Витрата води", Dec(h.Flow) + " л/хв"); f.Text("Контур не робимо довшим за 90 м. Тепло пораховано за звичних умов: вода близько 40 °C, плитка.", false, null); }
            else { f.Row("Потужність", Net.Kw(h.W)); f.Row("Струм", Net.Am(h.Amp)); f.Row("Опір, має бути", Dec(h.Ohm) + " Ом"); if (p.Way == "cable") { f.Row("Кабелю", $"{h.Len:0} м"); f.Row("Крок", Dec(h.Step * 100) + " см"); } else f.Row(p.Way == "film" ? "Плівки 50 см завширшки" : "Мата 50 см завширшки", Dec(h.Len) + " м"); f.Text("Терморегулятор поставлено біля дверей, його лінія вже є в розрахунку. Опір поміряй до й після заливання та порівняй.", false, null); }
            if (h.Ps.Count > 1) f.Add(Btn("Окремий термостат для ділянки", () => EditPiece(p, q => q.Stat = -1))); var all = Heat.All(net.Rooms).ToList(); if (all.Count > 1) { f.Add(Btn(h.Water ? "Усі зони зробити електричними" : "Усі зони зробити водяними", () => AllHeat(h.Water ? "mat" : "water"))); }
        }
        /// Переводить усі зони проєкту на воду або струм.
        void AllHeat(string way) { Plan.HeatWay = way; foreach (var r in net.Rooms.Where(r => r.Down.Any(p => p.Kind == "heat")).ToList()) r.Edit(() => { foreach (var p in r.Down.Where(p => p.Kind == "heat")) { p.Way = way; p.Power = p.Step = 0; } Heat.Sync(r); }); Manifold(); Fresh(); Tools(); Later(); }

        /// Водяна підлога потребує колектора: ставимо біля котла або дверей, далі його можна перетягнути будь-куди.
        bool Manifold()
        {
            if (net.Rooms.Any(r => r.Marks.Any(m => m.Kind == "Колектор")) || !Heat.All(net.Rooms).Any(h => h.Water)) return false; var at = net.Rooms.SelectMany(r => r.Marks.Where(m => m.Load == "gas" && m.Wall >= 0).Select(m => (r, m))).FirstOrDefault(); var home = at.r ?? Heat.All(net.Rooms).First(h => h.Water).R; home.Edit(() => Heat.PutHome(home, at.m == null ? home.Door() : home.Spot(at.m), at.m?.Group ?? 0)); return true;
        }
        void CeilSide(Fields f)
        {
            f.Text("Стеля, " + room.Title, true, null); f.Pick("З чого", Ceiling.Kinds.Select(k => (k.id, k.name)).ToArray(), room.Ceil, v => { Change(() => { room.Ceil = v; room.Drop = Ceiling.Kinds.First(k => k.id == v).drop; }); Later(); }); if (room.Ceil != "conc") f.Num("Від плити, см", room.Drop, 0, 100, v => Change(() => room.Drop = v), "0.#"); f.Row("Площа", Dec(room.Area) + " м²"); f.Row("Висота", Ink.M(room.Height) + " м");
            double lux = Ceiling.Lux(room), need = Ceiling.Need(room); var l = room.Marks.Where(m => Ceiling.IsLight(m) && !Fixture.Of(m).Dark).ToList(); f.Text("Світло", true, null); f.Row("Світильників", l.Count.ToString()); f.Row("Потужність", Dec(l.Sum(Dot.Watts), "0") + " Вт"); f.Row("Освітленість, приблизно", $"{lux:0} лк"); f.Row("Бажано", $"{need:0} лк");
            if (lux < need * 0.85) { double lack = (need - lux) * room.Area * Ceiling.Reserve / Ceiling.Use; f.Text(l.Count == 0 ? "Світла ще немає." : $"Світла замало. Бракує приблизно {lack:0} лм, це {Math.Ceiling(lack / 630):0} спотів по 7 Вт.", false, Ink.Alert); } else if (lux > need * 3 && l.Count > 1) f.Text("Світла з великим запасом. Поділи його на кілька клавіш або став димер.", false, null);
            f.Add(Btn("Розставити споти", () => SpotGrid(), l.Count == 0)); var (psuW, strips) = (l.Where(m => Fixture.Of(m).Id == "strip").Sum(Dot.Watts), l.Where(m => Fixture.Of(m).Id == "strip").ToList()); if (strips.Count > 0) { f.Text("LED-стрічка", true, null); var (psu, amp, mm) = Ceiling.Strip(psuW, 5); f.Row("Метрів", Dec(strips.Sum(m => m.Metres))); f.Row("Блок живлення", psu > 0 ? $"24 В, {psu:0} Вт" : "більше одного"); f.Row("Струм за 24 В", Dec(amp) + " А"); f.Row("Кабель до неї, 5 м", mm > 0 ? $"2×{Dec(mm, "0.##")} мм²" : "поділи на частини"); f.Text("Блок живлення має лишатися доступним: люк, ніша або шафа.", false, null); }
            var sw = room.Marks.Where(m => m.Kind == "Вимикач").ToList(); var used = l.SelectMany(Control0.Of).Concat(sw.SelectMany(Control0.Of)).Where(k => k != "").Distinct().OrderBy(k => k).ToList(); f.Text("Що чим вмикається", true, null); foreach (var k in used) { var on = l.Where(m => Control0.Of(m).Contains(k)).ToList(); var by = net.Rooms.SelectMany(r => r.Marks.Where(m => m.Kind == "Вимикач" && Control0.Of(m).Contains(k)).Select(m => r)).ToList(); f.Row(k, on.Count == 0 ? "світло в іншій кімнаті" : string.Join(", ", on.GroupBy(m => Fixture.Of(m).Name).Select(q => q.Key.ToLower() + (q.Count() > 1 ? " ×" + q.Count() : ""))) + (by.Count == 0 ? " – без вимикача" : by.Count > 1 ? $" – з {by.Count} місць" : by[0] != room ? " – вимикач: " + by[0].Title : "")); }
            if (l.Any(m => Control0.Of(m).Length == 0)) { if (used.Count == 0) f.Text("Клавіші ще не розподілено.", false, null); f.Add(Btn("Розподілити клавіші", () => { int n = 0; Change(() => n = Control0.Auto(room, net.Rooms)); Say?.Invoke(n > 0 ? $"Призначено клавіші: {n}. Змінити можна у вимикача або світильника" : "У кімнаті немає вільної клавіші. Постав вимикач"); Plan.Invalidate(); Later(); })); }
            f.Text("Освітленість рахуємо спрощено: половина світла доходить до столу, запас 1,2. Для точного розрахунку потрібні дані виробника.", false, null);
        }
        void SpotGrid()
        {
            var at = Ceiling.Grid(room, 7 * 90); if (at.Count == 0) return; string key = room.Marks.Where(m => m.Kind == "Вимикач").SelectMany(Control0.Of).FirstOrDefault(k => k != "") ?? ""; bool deep = room.Ceil != "conc"; Change(() => { foreach (var q in at) { var m = new Mark { Kind = "Світильник", Fit = deep ? "spot" : "down", Lamp = "led", Watts = 7, Temp = 4000, Ip = room.IsWet ? 44 : 20 }; room.Put(m, q); room.Marks.Add(m); } Control0.Auto(room, net.Rooms); });
            Say?.Invoke($"Поставлено: {at.Count}. {(deep ? "" : "Стеля бетонна, тому споти накладні. ")}Ctrl+Z скасовує"); Later();
        }

        void FloorSide(Fields f)
        {
            f.Text("Підлога, " + room.Title, true, null); f.Pick("Покриття", new[] { ("", "Не вказано"), ("tile", "Плитка"), ("lam", "Ламінат"), ("vinyl", "Вініл"), ("wood", "Паркет, дошка"), ("carpet", "Килим"), ("conc", "Наливна, бетон") }, room.Cover, v => { Change(() => room.Cover = v); Later(); }); f.Row("Площа", Dec(room.Area) + " м²"); double tl = room.Tiled ? 0 : room.Down.Where(q => q.Kind == "tile").Sum(q => q.Area); if (tl > 0) f.Row("З неї плитка", Dec(Math.Min(tl, room.Area)) + " м²"); var all = Heat.All(net.Rooms).ToList(); var mine = all.Where(h => h.R == room).ToList();
            if (mine.Count == 0) f.Text("Підігріву тут немає. Вибери внизу «Тепла підлога» і клацни в кімнаті.", false, null); foreach (var h in mine) { var p = h.P; f.Add(Btn($"{h.Title}: {Dec(h.Area)} м², {(h.Water ? h.Loops + " конт." : Net.Kw(h.W))}", () => { Plan.SelPiece = p; Plan.Invalidate(); Side(); })); }
            if (mine.Count > 0 && (room.Cover == "wood" || room.Cover == "carpet")) f.Text(room.Cover == "wood" ? "Паркет зазвичай не можна гріти понад 27 °C. Перевір, чи виробник дозволяє підігрів." : "Килим погано пропускає тепло: підлога грітиме слабко.", false, Ink.Alert);
            if (all.Count > 0)
            {
                f.Text("По всьому проєкту", true, null); var w = all.Where(h => h.Water).ToList(); var e = all.Where(h => !h.Water).ToList(); if (w.Count > 0) { f.Row("Водяна", Dec(w.Sum(h => h.Area)) + " м²"); f.Row("Контурів на колекторі", w.Sum(h => h.Loops).ToString()); f.Row("Труби 16×2", $"{w.Sum(h => h.Len) * 1.05:0} м"); f.Row("Тепло", Dec(w.Sum(h => h.W) / 1000) + " кВт"); f.Row("Приводів", w.Sum(h => h.Loops).ToString()); f.Row("Витрата", Dec(w.Sum(h => h.Flow)) + " л/хв"); } if (e.Count > 0) { f.Row("Електрична", Dec(e.Sum(h => h.Area)) + " м²"); f.Row("Потужність", Net.Kw(e.Sum(h => h.W))); }
                if (w.Count > 0 && !net.Rooms.Any(r => r.Marks.Any(m => m.Kind == "Колектор"))) { f.Text("Колектор ще не поставлено: довжини приблизні.", false, Ink.Alert); f.Add(Btn("Поставити колектор", () => { Manifold(); Fresh(); Plan.Invalidate(); Later(); }, true)); } else if (w.Count > 0) f.Text("Колектор можна перетягнути на плані: труби перерахуються.", false, null); f.Add(Btn(w.Count > 0 ? "Порахувати як електричну" : "Порахувати як водяну", () => AllHeat(w.Count > 0 ? "mat" : "water")));
            }
            f.Text("Розетки живлення й термостати рахуються у щиті самі.", false, null);
        }

        /// Світильник: виріб, лампи, колір світла, чим вмикається, місце на стелі.
        void LampSide(Fields f, Mark m)
        {
            var x = Fixture.Of(m); f.Pick("Світильник", new[] { ("", "За лампою") }.Concat(Fixture.All.Select(a => (a.Id, a.Name))).ToArray(), m.Fit, v => { Change(() => { m.Fit = v; if (v == "") return; var n = Fixture.Of(m); m.Watts = null; if (n.Lamp != "") m.Lamp = n.Lamp; if (n.Long && m.Len <= 0) m.Len = 2; if (!n.Long) m.Len = 0; }); Later(); }); if (!x.Dark) f.Pick("Лампа", Lamp.All.Select(a => (a.Id, a.Name)).ToArray(), m.Lamp, v => Change(() => { m.Lamp = v; if (m.Fit == "") m.Watts = null; }));
            f.Num(x.Long ? "Вт на метр" : x.Dark ? "Потужність, Вт" : "Вт на лампу", Dot.Watts(m) / Math.Max(0.01, m.Units), 0, 2000, v => Change(() => m.Watts = v), "0.#"); if (x.Long) { f.Num("Довжина, м", m.Metres, 0.1, 50, v => Change(() => m.Len = v), "0.##"); f.Tick("Уздовж вертикалі плану", m.Turn, v => Change(() => m.Turn = v)); } else if (!x.Dark) f.Num("Скільки ламп", m.Count, 1, 100, v => Change(() => m.Count = (int)Math.Round(v)), "0");
            if (!x.Dark) { f.Num("Люменів " + (x.Long ? "на метр" : "на лампу") + ", якщо відомо", m.Lumen, 0, 20000, v => Change(() => m.Lumen = v), "0"); f.Pick("Світло", Temps, m.Temp.ToString(), v => Change(() => m.Temp = int.Parse(v))); } f.Pick("Захист", Ips, m.Ip.ToString(), v => Change(() => m.Ip = int.Parse(v)));
            var keys = Control0.All(net.Rooms); string now = Control0.Of(m).FirstOrDefault() ?? "", fresh = Control0.Fresh(net.Rooms); f.Pick("Клавіша", new[] { ("", "Не призначено") }.Concat(keys.Select(k => (k, k + Whose(k)))).Concat(new[] { ("+", "Нова: " + fresh) }).ToArray(), now, v => { Change(() => m.Ctl = v == "+" ? fresh : v); Later(); });
            if (m.Wall >= 0) return; var b = room.Box(); f.Text("Місце на стелі:", false, null); var gaps = PlanView.Gaps(room, m, true); foreach (var (d, _) in gaps) { var u = d.Unit; string side = u.X < -0.5 ? "лівої" : u.X > 0.5 ? "правої" : u.Y < -0.5 ? "верхньої" : "нижньої"; if (side == "правої" || side == "нижньої") { f.Row("До " + side + " стіни", Ink.M(d.Length) + " м"); continue; } f.Num("Від " + side + " стіни, см", d.Length * 100, 1, 3000, v => Change(() => room.Put(m, room.Spot(m) + d - u * (v / 100))), "0.#"); }
        }
        string Whose(string key) { foreach (var r in net.Rooms) if (r.Marks.Any(m => m.Kind == "Вимикач" && Control0.Of(m).Contains(key))) return ", " + r.Title; return ""; }
        /// Вимикач: яка клавіша що вмикає.
        void SwitchSide(Fields f, Mark m)
        {
            var k = Control0.Of(m); var keys = Control0.All(net.Rooms); string fresh = Control0.Fresh(net.Rooms); int n = k.Where(s => s != "").Select(s => int.TryParse(new string(s.TakeWhile(char.IsDigit).ToArray()), out int q) ? q : 0).DefaultIfEmpty(0).Max(); for (int i = 0; i < k.Length; i++) { int j = i; string next = n > 0 ? "абвгде".Select(c => n + c.ToString()).FirstOrDefault(s => !keys.Contains(s)) ?? fresh : fresh; f.Pick(k.Length == 1 ? "Вмикає" : $"Клавіша {i + 1}", new[] { ("", "Не призначено") }.Concat(keys.Select(q => (q, q + What(q)))).Concat(new[] { ("+", "Нова: " + next) }).ToArray(), k[i], v => { var z = Control0.Of(m); z[j] = v == "+" ? next : v; Change(() => m.Ctl = string.Join(";", z)); Later(); }); }
            if (k.Where(s => s != "").Any(s => net.Rooms.SelectMany(r => r.Marks).Count(q => q.Kind == "Вимикач" && Control0.Of(q).Contains(s)) > 1) && m.Switch != "p" && m.Switch != "p2" && m.Switch != "x") f.Text("Це саме світло вмикає ще один вимикач. Тоді обидва мають бути прохідні.", false, Ink.Alert);
        }
        string What(string key) { var l = net.Rooms.SelectMany(r => r.Marks.Where(m => Ceiling.IsLight(m) && Control0.Of(m).Contains(key)).Select(m => (r, m))).ToList(); return l.Count == 0 ? "" : ", " + Fixture.Of(l[0].m).Name.ToLower() + (l.Count > 1 ? " ×" + l.Count : "") + (l[0].r != room ? ", " + l[0].r.Title : ""); }

        /// План світла й план підлоги для друку.
        public Bitmap LayerImage(string layer, List<Room> on)
        {
            string t = layer == "top" ? "План світла" : layer == "floor" ? "План теплої підлоги" : "Загальний план електрики"; if (on.Count == 1 && net.Rooms.Count > 1) t += ", " + on[0].Title; string note = layer == "" ? $"Площа {Dec(on.Where(r => !r.Yard).Sum(r => r.Area))} м². Колір лінії – своя група, цифра біля розетки – її номер. " + Draft : layer == "top" ? "Підпис біля світильника – клавіша вимикача. " + (on.Count == 1 ? "Розміри в метрах, від стін і між рядами. " : "") + Draft : "Труби й кабелі показано умовно, розкладку виконують за кроком із таблиці. " + Draft;
            return Sheet(t + (on.Count > 1 && net.Rooms.Any(r => r.Storey != on[0].Storey) ? ", " + Room.FloorName(on[0].Floor).ToLower() : ""), note, (g, box) => { using (var v = new PlanView { Room = on[0], Net = net, Size = new Size((int)box.Width + 120, (int)box.Height + 40), Boost = 2.2f, Layer = layer, ShowDims = layer == "top" && on.Count == 1 }) { v.Around = on.Skip(1).ToList(); v.Places = Spread(on); v.Band = Plan.Band; v.Deep = Plan.Deep; v.Paper = true; v.Draw(g); } }, on.Count == 1 ? null : layer == "" ? (Action<Graphics, RectangleF>)Groups0 : layer == "top" ? Keys0 : (Action<Graphics, RectangleF>)null);
        }
        /// Праворуч від плану: групи з автоматами або клавіші з тим, що вони вмикають.
        void Groups0(Graphics g, RectangleF r) => Legend0(g, r, "Групи", net.Lines.Where(l => !l.Feeder).Select(l => (l.No.ToString(), l.Name, l.Curve, Ink.Of(l))).ToList(), "суцільна й довгий пунктир – розетки; короткий пунктир – світло; крапки – слабкий струм");
        void Keys0(Graphics g, RectangleF r) => Legend0(g, r, "Що чим вмикається", Control0.All(net.Rooms).Select(k => (k, What(k).TrimStart(',', ' '), "", Color.FromArgb(150, 100, 0))).Where(q => q.Item2 != "").ToList(), "кружок із крапкою – спот, хрестик – підвісний або бра, промені – люстра, пунктир – LED-стрічка");
        void Legend0(Graphics g, RectangleF r, string title, List<(string no, string name, string right, Color c)> rows, string note)
        {
            using (var head = new Font("Segoe UI Semibold", 26, GraphicsUnit.Pixel)) using (var line = new Pen(Color.FromArgb(195, 206, 202), 1.5f)) using (var ink = new SolidBrush(Color.FromArgb(29, 43, 43))) using (var soft = new SolidBrush(Color.FromArgb(93, 109, 106))) using (var far = new StringFormat { Alignment = StringAlignment.Far })
            {
                float size = Math.Min(21, Math.Max(12, (r.Height - 210) / Math.Max(1, rows.Count) / 1.75f)); using (var f = new Font("Segoe UI", size, GraphicsUnit.Pixel)) using (var b = new Font("Segoe UI Semibold", size, GraphicsUnit.Pixel)) { g.DrawString(title, head, ink, r.X, r.Y); float y = r.Y + 46, nw = Math.Max(44, rows.Select(q => g.MeasureString(q.no, b).Width).DefaultIfEmpty(0).Max() + 8), rw = rows.Any(q => q.right != "") ? 62 : 0; foreach (var q in rows) { var z = g.MeasureString(q.name, f, (int)(r.Width - nw - rw)); float h = Math.Max(size * 1.7f, z.Height + 6); if (y + h > r.Bottom - 120) { g.DrawString("решта – у таблиці навантажень", f, soft, r.X, y + 3); break; } using (var c = new SolidBrush(q.c)) g.DrawString(q.no, b, c, r.X, y + 3); g.DrawString(q.name, f, ink, new RectangleF(r.X + nw, y + 3, r.Width - nw - rw, z.Height + 4)); g.DrawString(q.right, f, ink, new RectangleF(r.X, y + 3, r.Width, z.Height + 4), far); y += h; g.DrawLine(line, r.X, y, r.Right, y); } using (var s = new Font("Segoe UI", 18, GraphicsUnit.Pixel)) g.DrawString(note, s, soft, new RectangleF(r.X, y + 16, r.Width, 110)); }
            }
        }
        /// Кімнати кожного поверху.
        IEnumerable<List<Room>> Storeys => net.Rooms.Where(r => r.Walls.Any(w => w.Real)).GroupBy(r => r.Storey).OrderBy(g => g.Key).Select(g => g.OrderBy(r => r.Folder).ToList());
        Pages DocLight()
        {
            var p = new Pages().Title("Відомість світильників і керування", Cur?.Title ?? room.Title); var all = net.Rooms.SelectMany(r => r.Marks.Where(Ceiling.IsLight).Select(m => (r, m, x: Fixture.Of(m)))).ToList(); p.Head("Світильники").Table(new[] { "Приміщення", "Світильник", "К-сть", "Вт", "Світло", "Захист", "Клавіша" }, new[] { 20.0, 28, 9, 9, 12, 9, 13 }, all.GroupBy(q => (q.r, n: q.m.Fit != "" ? q.x.Name : Lamp.Of(q.m.Lamp).Name, q.x.Long, q.m.Temp, q.m.Ip, c: string.Join(", ", Control0.Of(q.m)))).Select(q => new[] { q.Key.r.Title, q.Key.n, Dec(q.Sum(z => z.m.Units)) + (q.Key.Long ? " м" : ""), Dec(q.Sum(z => Dot.Watts(z.m)), "0"), q.Key.Temp > 1 ? q.Key.Temp + " К" : q.Key.Temp == 1 ? "змінне" : "", "IP" + q.Key.Ip, q.Key.c }));
            p.Head("Вимикачі").Table(new[] { "Приміщення", "Вимикач", "Клавіші", "Що вмикає" }, new[] { 22.0, 22, 16, 40 }, net.Rooms.SelectMany(r => r.Marks.Where(m => m.Kind == "Вимикач").Select(m => new[] { r.Title, Mounts.Switch(m.Switch), string.Join(", ", Control0.Of(m).Where(k => k != "")), string.Join("; ", Control0.Of(m).Where(k => k != "").Select(k => k + What(k))) })));
            p.Head("Освітленість").Table(new[] { "Приміщення", "Площа, м²", "Потік, лм", "Буде, лк", "Бажано, лк" }, new[] { 32.0, 17, 17, 17, 17 }, net.Rooms.Where(r => r.Area > 0 && r.Marks.Any(Ceiling.IsLight)).Select(r => new[] { r.Title, Dec(r.Area), $"{r.Marks.Where(Ceiling.IsLight).Sum(Ceiling.Lumen):0}", $"{Ceiling.Lux(r):0}", $"{Ceiling.Need(r):0}" })); return p.Text("Освітленість пораховано спрощено: корисна половина потоку, запас 1,2. Перед закупівлею світильників перевір їхні дані.");
        }
        Pages DocHeat()
        {
            var p = new Pages().Title("Тепла підлога", Cur?.Title ?? room.Title); var all = Heat.All(net.Rooms).ToList(); var w = all.Where(h => h.Water).ToList(); var e = all.Where(h => !h.Water).ToList();
            if (w.Count > 0) { p.Head("Водяна").Table(new[] { "Приміщення", "Зона", "Площа, м²", "Крок, см", "Контурів", "Труби, м", "Тепло, Вт" }, new[] { 22.0, 18, 12, 11, 12, 12, 13 }, w.Select(h => new[] { h.R.Title, h.Title, Dec(h.Area), Dec(h.Step * 100), h.Loops.ToString(), $"{h.Len:0}", $"{h.W:0}" }).Concat(new[] { new[] { "Разом", "", Dec(w.Sum(h => h.Area)), "", w.Sum(h => h.Loops).ToString(), $"{w.Sum(h => h.Len):0}", $"{w.Sum(h => h.W):0}" } })); p.Item($"Колектор на {w.Sum(h => h.Loops)} контурів із витратомірами, насосом і приводами."); p.Item("Контур не довший за 90 м. Перед стяжкою – опресування, під час заливання тиск тримають."); p.Item("Теплова потужність орієнтовна: вода близько 40 °C. Якщо підлога має бути єдиним опаленням, потрібен розрахунок тепловтрат."); }
            if (e.Count > 0) { p.Head("Електрична").Table(new[] { "Приміщення", "Зона", "Вид", "Площа, м²", "Потужність", "Струм", "Опір, Ом", "Виміряно, Ом" }, new[] { 17.0, 14, 21, 10, 11, 8, 9, 10 }, e.Select(h => new[] { h.R.Title, h.Title, Heat.Name(h.P.Way), Dec(h.Area), Net.Kw(h.W), Net.Am(h.Amp), Dec(h.Ohm), "" })); p.Item("Опір вимірюють до укладання, після укладання й після стяжки або плитки. Відхилення понад 10% – зупинити роботу."); p.Item("Лінія має ПЗВ на 30 мА, екран мата з'єднано із захисним провідником."); p.Item("Датчик температури – у трубці, посередині між витками, щоб його можна було замінити."); } return p;
        }
    }

    partial class RoomPage
    {
        /// Чи показувати на плані весь поверх.
        public bool WholePlan = true;
        /// Кімнати одного креслення чи одного обходу стоять на своїх місцях, решта лягає поруч у ряд.
        public static Dictionary<Room, P2> Spread(IEnumerable<Room> rooms)
        {
            var at = new Dictionary<Room, P2>(); double? next = null, top = null; foreach (var g in rooms.Where(r => r.Walls.Count > 0 || r.Drawn).GroupBy(r => r.Group == " " ? " " : r.Walk != "" ? "w" + r.Walk : "x" + r.Folder).OrderBy(g => g.Key == " " ? 0 : g.Key[0] == 'w' ? 1 : 2).ThenBy(g => g.Min(r => r.Folder), StringComparer.Ordinal))
            {
                var p = g.SelectMany(r => r.Walls.SelectMany(w => new[] { w.A, w.B }).Select(q => r.Fixed ? r.Back(q) : q)).ToList(); if (p.Count == 0) { foreach (var r in g) at[r] = new P2(); continue; } double x0 = p.Min(q => q.X), y0 = p.Min(q => q.Y); bool stay = g.Key == " " || next == null && g.Key[0] == 'w'; var by = stay ? new P2() : new P2((next ?? 0) - x0, (top ?? 0) - y0);
                foreach (var r in g) at[r] = by; next = p.Max(q => q.X) + by.X + (stay ? 1.2 : 0.8); if (top == null) top = y0 + by.Y;
            }
            return at;
        }
        List<Room> Storey0 => room == null ? new List<Room>() : mates.Where(r => r.Storey == room.Storey && r.Walls.Any(w => w.Real)).OrderBy(r => r.Folder).ToList();
        DraftRoom Plan0(Room r) => r.Drawn ? set.Plan?.Rooms.FirstOrDefault(d => d.Dir == Path.GetFileName(r.Folder)) : null;
        void Around0()
        {
            Plan.Around = WholePlan ? Storey0 : new List<Room>(); Plan.Places = Spread(room == null ? new Room[0] : Plan.Around.Concat(new[] { room })); var wide = new Dictionary<Room, double>(); Plan.Band = r => { if (wide.TryGetValue(r, out var b)) return b; var d = Plan0(r); return wide[r] = d == null ? 0.12 : set.Plan.Band(d); };
            Plan.Deep = (r, w, h) => { var d = Plan0(r); if (d == null) return 0.12; P2 a = r.Back(w.A + (w.B - w.A).Unit * (h.X * w.K)), b = r.Back(w.A + (w.B - w.A).Unit * ((h.X + h.W) * w.K)); var m = (a + b) * 0.5; int e = Enumerable.Range(0, d.N).OrderBy(i => { var v = m - d.P(i); double x = v.Dot(d.U(i)); return x < -0.05 || x > d.Len(i) + 0.05 ? 99 : Math.Abs(v.Cross(d.U(i))); }).FirstOrDefault(); double x0 = (a - d.P(e)).Dot(d.U(e)), x1 = (b - d.P(e)).Dot(d.U(e)); return set.Plan.Deep(d, e, Math.Min(x0, x1), Math.Max(x0, x1)); };
        }
        /// Робоча кімната міняється без перечитування з диска: лінії й вибір лишаються.
        bool Swap(Room r)
        {
            if (r == null || r == room || !mates.Contains(r)) return false; foreach (var p in photos.Values) p.Image.Dispose(); photos.Clear(); var old = room; mates.Remove(r); mates.Add(old); room = r; Plan.Leave(old); Plan.Room = Wall.Room = Board.Room = r; Plan.Sel = null; Plan.SelMark = null; Plan.SelPiece = null; Plan.Many.Clear(); Wall.Photo = null; Wall.Sel = null; Wall.Spot = Wall.From = Wall.To = null; Wall.Wall = r.Walls.FirstOrDefault(w => w.Real); Around0(); List(); return true;
        }
    }
}
