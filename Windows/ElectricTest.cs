using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Skan3D
{
    /// Перевірка розрахунку числами, порахованими вручну.
    static class ElectricTest
    {
        /// Прямокутна кімната 5 × 4 м, висота 2,7: стіна 0 вгорі, далі за годинниковою стрілкою.
        public static Room Box(string dir, string name)
        {
            var d = Path.Combine(dir, name); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d);
            string S(double x, double z, double ux, double uz, double w, double h, double y) => FormattableString.Invariant($"{{\"t\":[{ux},0,{uz},0,0,1,0,0,{-uz},0,{ux},0,{x},{y},{z},1],\"w\":{w},\"h\":{h}}}");
            File.WriteAllText(Path.Combine(d, "kimnata.json"), "{\"format\":\"skan3d-room\",\"version\":1,\"object\":\"\",\"name\":\"" + name + "\",\"created\":\"\",\"floorY\":0,\"walls\":[" + string.Join(",", S(2.5, 0, 1, 0, 5, 2.7, 1.35), S(5, 2, 0, 1, 4, 2.7, 1.35), S(2.5, 4, -1, 0, 5, 2.7, 1.35), S(0, 2, 0, -1, 4, 2.7, 1.35))
                + "],\"doors\":[" + S(2.5, 4, -1, 0, 0.9, 2, 1) + "],\"windows\":[],\"openings\":[],\"things\":[],\"photos\":[]}");
            return Room.Load(d);
        }
        static Mark M(int wall, double x, double y, string kind, string load = "gen") => new Mark { Wall = wall, X = x, Y = y, Kind = kind, Load = load };

        public static void Run(string dir, Action<string> log)
        {
            void Need(bool ok, string what) { log((ok ? "ok " : "FAIL ") + "електрика: " + what); if (!ok) throw new Exception(what); }
            bool Eq(double a, double b, double e = 0.01) => Math.Abs(a - b) < e;
            var r = Box(dir, "Кухня"); var one = new List<Room> { r };
            var top = r.Walls.First(w => w.A.Y < 0.01 && w.B.Y < 0.01).Id; int W(int i) => (top + i) % 4;
            Need(new Net(one, new NetSettings()).Lines.Count == 0, "порожня кімната нічого не ламає");
            // Щит у лівому верхньому куті, h 1,6; духовка на верхній стіні за 3 м, h 0,3.
            r.Marks.Add(M(W(0), 0, 1.6, "Щит")); r.Marks.Add(M(W(0), 3, 0.3, "Розетка", "oven"));
            var n = new Net(one, new NetSettings()); var l = n.Lines.Single();
            // Траса 150 мм від стелі, 2,55: спуск у щиті 0,95 + траса 3 + спуск 2,25 = 6,2 м; із запасом 10% 6,82 м. 3500/230 = 15,2 А.
            Need(Eq(l.Far, 6.2) && Eq(l.Length, 6.82) && l.Topo == "one", $"довжина духовки {l.Length:0.00} м");
            Need(Eq(l.I, 15.217) && l.Breaker == 16 && l.Section == 2.5, $"духовка {l.I:0.0} А, C16, 2,5 мм²");
            Need(Eq(l.Drop, 2 * 0.0225 * 6.2 * 15.217 / 2.5 / 230 * 100, 0.001), $"втрата напруги {l.Drop:0.00}%");
            // Варильна 7200 Вт = 31,3 А: 6 мм², C32, увід старший – C40.
            r.Marks.Add(M(W(1), 1, 0.3, "Розетка", "hob")); n = new Net(one, new NetSettings());
            l = n.Lines.First(x => x.Name == "Варильна поверхня"); Need(l.Breaker == 32 && l.Section == 6 && n.Main == 40, "варильна 6 мм², C32, увід C40");
            Need(n.Problems.Any(p => p.text.Contains("силова")), "попереджає про розетку 16 А");
            // Зарядка 7400 Вт = 32,2 А не вміщається в 32 А: 10 мм², C50, увід C63.
            r.Marks[2].Load = "ev"; n = new Net(one, new NetSettings()); l = n.Lines.First(x => x.Name == "Зарядка авто"); Need(l.Breaker == 50 && l.Section == 10 && n.Main == 63, "зарядка 10 мм², C50, увід C63");
            // Довга лінія: переріз росте через втрату напруги, автомат – ні.
            r.Marks.RemoveAll(m => m.Load == "ev" || m.Kind == "Щит"); r.Feed = 60; n = new Net(one, new NetSettings()); l = n.Lines.Single();
            Need(l.Breaker == 16 && l.Section > 2.5 && l.Drop <= 5 && n.Problems.Any(p => p.text.StartsWith("Щит")), $"60 м до щита: {l.Section} мм², втрата {l.Drop:0.0}%"); r.Feed = 6;
            // Дев'ять звичайних розеток: не більше 8 на лінію.
            r.Marks.Clear(); r.Marks.Add(M(W(3), 2, 1.6, "Щит")); for (int i = 0; i < 9; i++) r.Marks.Add(M(W(i % 4), 1 + i * 0.3, 0.3, "Розетка"));
            n = new Net(one, new NetSettings()); Need(n.Lines.Count == 2 && n.Lines.All(x => x.Dots.Count <= 8 && x.Pc <= 3500 && x.Breaker == 16), "розетки поділено на 2 лінії");
            double loop = new Net(one, new NetSettings { Topo = "loop" }).Lines.Sum(x => x.Length), box = new Net(one, new NetSettings { Topo = "box" }).Lines.Sum(x => x.Length), star = new Net(one, new NetSettings { Topo = "star" }).Lines.Sum(x => x.Length);
            Need(box < loop && loop < star, $"коробки {box:0} м < шлейф {loop:0} м < зірка {star:0} м");
            // Уздовж стін: з кута (0;0) у кут (5;4) – 9 м, повз два кути.
            var al = r.Along(new P2(1, 0), new P2(5, 3)); Need(Eq(al.d, 7) && al.path.Length == 5, "траса вздовж стін 4 + 3 м"); al = r.Along(new P2(0, 1), new P2(0.5, 0)); Need(Eq(al.d, 1.5), "траса через кут назад");
            {
                // Розетка під вікном: кабель обходить отвір, а не йде крізь нього.
                var okno = Box(dir, "Вікно"); var wo = okno.Walls[top]; var h0 = new Hole { Kind = "windows", X = 1, W = 1.5, Bottom = 0.9, H = 1.4 }; wo.Holes.Add(h0); okno.Marks.Add(M(top, 1.6, 0.3, "Розетка"));
                var qo = new Net(new List<Room> { okno }, new NetSettings()).Dots[0]; double ato = (qo.At - wo.A).Dot((wo.B - wo.A).Unit); Need(qo.Jog > 0.1 && (ato < h0.X * wo.K - 0.05 || ato > (h0.X + h0.W) * wo.K + 0.05), "кабель обходить вікно");
            }
            foreach (var way in new[] { "wall", "floor" }) Need(new Net(one, new NetSettings { Way = way }).Lines.All(x => x.Length > 0 && x.Path.Count == x.Dots.Count), "траса " + way);
            // Світло: 1,5 мм², B10; вологе приміщення – дифавтомат.
            r.Marks.Clear(); r.Marks.Add(M(W(0), 0, 1.6, "Щит")); var lamp = new Mark { Kind = "Світильник" }; r.Put(lamp, new P2(2.5, 2)); r.Marks.Add(lamp); r.Marks.Add(M(W(2), 3, 0.9, "Вимикач")); r.Marks.Add(M(W(1), 2, 1.1, "Розетка", "wash"));
            n = new Net(one, new NetSettings()); l = n.Lines.First(x => x.Lit); Need(l.Section == 1.5 && l.Curve == "B10" && l.Dots.Count == 2 && Eq(r.Spot(lamp).X, 2.5) && Eq(r.HeightOf(lamp), 2.7), "світло 1,5 мм², B10");
            Need(n.Board.Spec.Mods.Any(m => m.Kind == "rcbo" && m.A == 16) && n.Board.Spec.Mods.Count(m => m.Kind == "rcd") == 1 && n.Modules == 2 + 3 + 2 + 2 + 1 + 2 && n.Shell == 24, $"щит {n.Modules} модулів");
            // Три фази: навантаження розкладено, увід на найбільшу фазу.
            foreach (var x in new[] { "oven", "boiler", "dish", "ac" }) r.Marks.Add(M(W(1), 1, 0.3, "Розетка", x));
            var n1 = new Net(one, new NetSettings()); n = new Net(one, new NetSettings { Phases = 3 }); Need(n.Phases.All(p => p > 0) && n.Phases.Max() < n1.Phases.Max() && n.Main <= n1.Main && Eq(n.Installed, n1.Installed), $"3 фази: {string.Join(" / ", n.Phases.Select(Net.Kw))}");
            // Резерв, слабкий струм, специфікація, збереження.
            lamp.Backup = true; lamp.Smart = true; r.Marks.Add(M(W(2), 1, 0.3, "Інтернет")); n = new Net(one, new NetSettings()); Need(n.Backup == 24 && n.Low.Count == 1 && n.Low[0].Length > 5, "резерв і слабкий струм");
            var bill = n.Bill(); Need(bill.Any(b => b.name == "Кабель Cat 6" && b.unit == "м") && bill.Any(b => b.name == "Модуль розумного дому") && bill.Count(b => b.name.StartsWith("Кабель мідний")) == 2 && n.Csv().Contains("Світло"), $"специфікація, {bill.Count} рядків");
            r.Edit(() => { r.Marks[2].Watts = 77; r.Feed = 9; r.Wet = true; }); var back = Room.Load(r.Folder); Need(back.Marks.Count == r.Marks.Count && back.Marks[1].Wall == -1 && back.Marks[1].Backup && back.Marks[2].Watts == 77 && back.Marks[3].Load == "wash" && back.Feed == 9 && back.IsWet, "усе зберігається");
            Net.Save(dir, r, new NetSettings { Phases = 3, Limit = 15 }); Need(Net.Load(dir, r).Limit == 15 && Net.Load(dir, r).Phases == 3, "умови мережі зберігаються");
            // Дві кімнати: щит в одній, друга бере відстань із властивостей.
            var r2 = Box(dir, "Спальня"); r2.Marks.Add(M(W(0), 1, 0.3, "Розетка")); n = new Net(new List<Room> { r, r2 }, new NetSettings()); Need(n.Guessed.Single() == r2 && n.Lines.Any(x => x.Name == "Розетки, Спальня"), "дві кімнати об'єкта");
            // Меблі рухаються за виправленою стіною.
            r2.Things.Add(new Thing { Name = "Ванна", Corners = new[] { new P2(4, 1), new P2(5, 1), new P2(5, 2), new P2(4, 2) } }); r2.Edit(() => r2.Walls[W(0)].Tape = 5.2); var t = r2.Placed(r2.Things[0]);
            Need(Eq(t.Corners.Max(c => c.X), r2.Walls[W(1)].A.X, 0.02) && Eq(t.Near(new P2(4.5, 1.5)), 0) && t.Near(new P2(1, 1.5)) > 2, "меблі лишаються біля стіни");
            // Розмір від вибраної точки: двері 0,9 м посередині стіни 5 м, краї 2,05 і 2,95.
            var r3 = Box(dir, "Зал"); int bottom = W(2); var m3 = M(bottom, 1, 0.3, "Розетка"); var m4 = M(bottom, 4, 1.2, "Розетка", "tvs"); r3.Edit(() => { r3.Marks.Add(m3); r3.Marks.Add(m4); });
            Need(m3.Id > 0 && m4.Id > 0 && m3.Id != m4.Id && Eq(r3.Ref(m3, true).v, 0), "позначки мають номери");
            r3.Edit(() => { m3.Rx = "a0"; r3.Away(m3, true, 0.25); }); Need(Eq(m3.X, 1.8), $"25 см від краю дверей: {m3.X:0.00} м"); r3.Edit(() => r3.Away(m3, true, 3)); Need(Eq(m3.X, 5) || m3.X <= 5, "за стіну не виходить");
            r3.Edit(() => { m3.X = 1; m3.Rx = "R"; r3.Away(m3, true, 0.5); m3.Ry = "m" + m4.Id; r3.Away(m3, false, 0.2); }); Need(Eq(m3.X, 4.5) && Eq(m3.Y, 1.0), "від правого кута й від іншої розетки");
            r3.Edit(() => { m3.Mount = "gyp"; m3.Places = 3; m3.Ip = 44; m3.Load = "gen"; }); var l3 = new Mark { Kind = "Світильник", Lamp = "strip", Count = 4 }; r3.Put(l3, new P2(2, 2)); r3.Edit(() => r3.Marks.Add(l3)); var s3 = new Mark { Wall = bottom, X = 0.5, Y = 2, Kind = "Вимикач", Switch = "2" }; r3.Edit(() => r3.Marks.Add(s3));
            var again = Room.Load(r3.Folder); Need(again.Marks[0].Mount == "gyp" && again.Marks[0].Places == 3 && again.Marks[0].Ry == "m" + m4.Id && again.Marks[2].Lamp == "strip" && again.Marks[2].Count == 4 && again.Marks[3].Switch == "2", "монтаж, лампи й розміри зберігаються");
            n = new Net(new List<Room> { again }, new NetSettings()); bill = n.Bill(); Need(n.Dots.First(d => d.Light).W == 40 && bill.Any(b => b.name.Contains("гіпсокартон, IP44") && b.count == "3") && bill.Any(b => b.name == "Рамка на 3 місця") && bill.Any(b => b.name == "LED-стрічка 24 В" && b.count == "4" && b.unit == "м") && bill.Any(b => b.name.StartsWith("Блок живлення 24 В, від 50")), "монтаж і лампи у специфікації");
            Need(n.Problems.Any(p => p.text.Contains("4.68")), "вимикач на 2 м – зауваження за ДБН"); again.Edit(() => again.Marks.RemoveAt(1)); Need(again.Ref(again.Marks[0], false).id == "F", "зникла точка – міряємо від підлоги");
            // Автоматично зібраний щит має бути без зауважень до з'єднань.
            bool Wired(Net q) => q.Board.Feeds.Values.All(f => f.L && f.N && f.PE && f.Breaker != null && f.Rcd != 0 && f.Rcd == f.NRcd) && !q.Board.Problems.Any(p => p.text.Contains("порожні") || p.text.Contains("затонкий"));
            r.Feed = 6; r.Wet = false; foreach (int ph in new[] { 1, 3 }) { n = new Net(one, new NetSettings { Phases = ph }); Need(Wired(n), $"щит зібрано, фаз: {ph}, модулів: {n.Modules}{string.Concat(n.Board.Problems.Select(p => "; " + p.text))}"); Need(n.Board.Spec.Wires.SelectMany(w => new[] { w.A, w.B }).Distinct().All(x => n.Board.Spec.Load(x) <= BoardNet.Limit(x)), "на клемі не більше двох проводів, в отворі шини один"); }
            {
                // Гребінка: прибрали, від'єднали сусіда, поставили знову.
                var sg = new NetSettings(); var q = new Net(one, sg); sg.Board = q.Board.Spec; sg.Board.Manual = true; var bs = sg.Board; Need(bs.Combs().Count > 0 && q.Bill().Any(b => b.name.StartsWith("Гребінка")), $"гребінок: {bs.Combs().Count}");
                var c1 = bs.Combs().First(); int links = c1.Count; var first = bs.Mods.First(m => m.Id == BoardNet.ModOf(c1[0].A)); foreach (var w in c1) w.Comb = false; Need(Wired(new Net(one, sg)), "гребінку замінено перемичками"); Need(bs.Comb(first) && bs.CombOf(bs.Wires.First(w => w.Comb && w.Has($"m{first.Id}:1"))).Count == links && Wired(new Net(one, sg)), "гребінку поставлено наново");
                var rcd = bs.Mods.Where(m => m.Kind == "cb").GroupBy(m => m.Phase).First().First(); bs.Mods.First(m => m.Id == first.Id).Pos = 40; bs.Mend(); Need(!bs.Wires.Any(w => w.Comb && w.Has($"m{first.Id}:1")) && Wired(new Net(one, sg)), "модуль відсунули – лишилась перемичка");
            }
            // Ручний щит: прибрали провід – є зауваження; нуль не на своїй шині – теж.
            var st = new NetSettings(); n = new Net(one, st); st.Board = n.Board.Spec; st.Board.Manual = true; st = Net.Parse(Net.Text(st)); n = new Net(one, st); Need(Wired(n) && st.Board.Mods.Count == n.Board.Spec.Mods.Count, "ручний щит зберігається"); var key = n.Lines.First(x => !x.Wet && !x.Lit).Key;
            var wn = st.Board.Wires.First(w => w.A == $"c:{key}:N"); var was = wn.B; wn.B = "b:N0:30"; n = new Net(one, st); Need(n.Problems.Any(p => p.text.Contains("не на шині свого ПЗВ")), "нуль на чужій шині"); wn.B = was; st.Board.Wires.RemoveAll(w => w.A == $"c:{key}:L"); n = new Net(one, st); Need(n.Problems.Any(p => p.text.Contains("не під'єднано: фаза")), "від'єднана фаза");
            // Розетки й світло разом: 24 Вт + розетка 300 Вт – автомат 10 А, до світла 1,5 мм².
            var r4 = Box(dir, "Комора"); r4.Marks.Add(M(W(0), 0, 1.6, "Щит")); r4.Marks.Add(new Mark { Wall = W(0), X = 3, Y = 0.3, Kind = "Розетка", Group = 1 }); var l4 = new Mark { Kind = "Світильник", Group = 1 }; r4.Put(l4, new P2(3, 2)); r4.Marks.Add(l4); var s4 = new NetSettings(); var g4 = new List<Room> { r4 }; n = new Net(g4, s4); l = n.Lines.Single();
            // Розетка: 0,95 + 3 + 2,25 = 6,2 м. Світло з коробки над розеткою: 2 м по стелі + 0,15 м спуск = 2,15 м.
            Need(l.Mix && l.Name == "Своя 1" && l.Breaker == 10 && l.Section == 2.5 && l.Thin == 1.5 && Eq(l.LenThin, 2.15 * 1.1, 0.02) && Eq(l.Length, (6.2 + 2.15) * 1.1, 0.02), $"спільна група: C{l.Breaker}, {l.Cable}, до світла {l.LenThin:0.00} м");
            s4.Groups[0].Join = "term"; n = new Net(g4, s4); l = n.Lines.Single(); Need(l.LenThin > 4 && Wired(n) && n.Board.Spec.Wires.Count(w => w.Pole == "L" && w.B.EndsWith(":2") && (w.A.StartsWith("c:") || w.A.StartsWith("d:"))) == 2 && n.Bill().Any(b => b.name.StartsWith("Наконечник НШВІ подвійний")), $"два кабелі в один автомат, {l.LenThin:0.0} м, {n.Board.Spec.Wires.Count(w => w.B.EndsWith(":2"))}, {string.Join("; ", n.Board.Problems.Select(p => p.text))}");
            s4.Groups[0].Light = 1.5; s4.Groups[0].Breaker = 16; n = new Net(g4, s4); Need(n.Problems.Any(p => p.text.Contains("завеликий для 1,5")), "16 А на 1,5 мм² – зауваження"); s4.Groups[0].Light = 0; n = new Net(g4, s4); Need(n.Lines[0].Thin == 2.5 && !n.Problems.Any(p => p.text.Contains("завеликий для 1,5")), "16 А – до світла 2,5 мм²");
            s4.Groups[0].Name = "Комора разом"; s4.Groups.Add(new GroupDef { Id = 2, Name = "Порожня" }); s4 = Net.Parse(Net.Text(s4)); n = new Net(g4, s4); Need(n.Lines.Single().Name == "Комора разом", "назва групи"); s4.Groups.Clear(); s4.Names["Розетки"] = "Робоча зона"; n = new Net(g4, s4); Need(n.Lines.Count == 2 && n.Lines.Any(x => x.Name == "Робоча зона" && x.Key == "Розетки"), "групу видалено – точки повертаються в авто");
            // Щит міряємо від краю: корпус 320 мм, 50 см від лівого кута – центр на 66 см.
            var p4 = r4.Marks[0]; r4.Edit(() => r4.Away(p4, true, 0.5)); Need(Eq(p4.X, 0.5 + r4.PanelSize.w / 2) && Eq(r4.Gap(p4, true), 0.5), $"щит від краю, корпус {r4.PanelSize.w * 1000:0} × {r4.PanelSize.h * 1000:0} мм");
            // Стіна нижча за кімнату: траса не вища за стіну.
            r4.Walls[W(0)].Height = 2.3; Need(Eq(new Net(g4, s4).Level(r4, r4.Walls[W(0)]), 2.15), "траса не виходить за стіну");
            File.WriteAllText(Path.Combine(dir, "el.dxf"), r.Dxf());
        }
    }
}
