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
            {
                // Коробки: місця пропонує програма, кабелі йдуть через них, жоден прилад не губиться.
                var copy = one; var keep = one[0].Marks.ToList(); var bs = new NetSettings { Topo = "box" }; var q0 = new Net(copy, bs); var put = q0.Suggest(copy[0]); Need(put.Count > 0 && put.All(m => m.Tap != "" && !copy[0].Walls[m.Wall].Holes.Any(h => m.X > h.X && m.X < h.X + h.W && m.Y < h.Bottom + h.H)), $"коробки: запропоновано {put.Count}, жодна не над отвором");
                int nid = 900; foreach (var m in put) m.Id = nid++; copy[0].Marks.AddRange(put); var q1 = new Net(copy, bs); Need(q1.Boxes.Count == put.Count && q1.Boxes.All(b => b.Cables.Count(c => c.what == "від щита") == 1 && b.Cables.Count > 1 && b.Joints.Any(j => j.Wire == "N") && b.Joints.All(j => j.Ways > 1)), "коробки: у кожну заходять кабелі, є що з'єднати"); Need(q1.Suggest(copy[0]).Count == 0, "коробки: вдруге не пропонує");
                Need(q1.Lines.All(l => l.Topo != "box" || l.Dots.All(d => l.Path.Any(p => p.to?.M == d.M))) && q1.Lines.Sum(l => l.Length) > 0 && q1.Bill().Any(b => b.name.StartsWith("Розподільча коробка ")), $"коробки: усі точки з'єднано, кабелю {q1.Lines.Sum(l => l.Length):0} м проти {q0.Lines.Sum(l => l.Length):0}");
                put[0].Sort = "r80"; for (int i = 0; i < 9; i++) copy[0].Marks.Add(new Mark { Kind = "Вимикач", Wall = put[0].Wall, X = 0.1 + i * 0.05, Y = 0.9 }); var far = new Net(copy, new NetSettings { Topo = "deep" }); Need(far.Boxes.All(b => b.Cables.Count == 0) && far.Bill().Any(b => b.name.StartsWith("Підрозетник глибокий")) && far.Lines.All(l => l.Topo == "deep") && far.Problems.Any(p => p.text.Contains("не йде жодна лінія")), "коробки: без них – глибокі підрозетники й попередження"); copy[0].Marks.Clear(); copy[0].Marks.AddRange(keep);
            }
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
            {
                // Живий щит: усе під напругою, аварії вимикають саме те, що треба.
                var hold = one[0].Marks.ToList(); one[0].Marks.Clear(); one[0].Marks.Add(M(W(3), 2, 1.6, "Щит")); for (int i = 0; i < 4; i++) one[0].Marks.Add(M(W(i % 4), 1 + i * 0.3, 0.3, "Розетка")); one[0].Marks[1].Load = "wash"; one[0].Marks[2].Load = "kettle"; one[0].Marks[3].Load = "iron"; int id0 = 1; foreach (var m in one[0].Marks) m.Id = id0++;
                var n9 = new Net(one, new NetSettings()); var v = new Live(n9); Need(n9.Lines.All(x => v.Flows[x.Key].On && v.Flows[x.Key].From == "мережа" && v.Flows[x.Key].Chain.Count >= 3), "живий щит: усі лінії під напругою");
                var so = n9.Lines.First(x => x.Key.StartsWith("sock")); var wa = n9.Lines.First(x => x.Own); double ik = Faults.Min(n9, so); Need(ik > 200 && ik < 800, $"струм замикання в кінці лінії {ik:0} А"); v.Short(so); Need(!v.Flows[so.Key].On && v.Flows[wa.Key].On && v.Log[0].Why.Contains("Коротке замикання"), "живий щит: замикання вимкнуло лише свою лінію");
                v.Reset(); v.Leak(wa, 30); Need(!v.Flows[wa.Key].On && v.Log[0].Title.Contains("вимкнулося") && n9.Lines.Where(x => x != wa).All(x => v.Flows[x.Key].On), "живий щит: витік вимкнув дифавтомат пральної"); v.Reset(); v.Turn(so.Dots, true); v.Settle(); Need(v.Flows[so.Key].On == (4600 / 230.0 <= 1.45 * 16), "живий щит: 20 А на C16 одразу не вимикає"); v.Heavy[so.Key] = 2000; v.Solve(); v.Settle(); Need(!v.Flows[so.Key].On && v.Log[0].Why.Contains("Перевантаження"), "живий щит: 6,6 кВт вимикають автомат");
                v.Reset(); v.Grid(280); Need(n9.Lines.All(x => !v.Flows[x.Key].On) && v.Log.Any(x => x.Title == "Стрибок напруги"), "живий щит: реле напруги рятує від 280 В"); v.Grid(230); Need(n9.Lines.All(x => v.Flows[x.Key].On), "живий щит: реле вмикає дім назад"); v.Grid(0); Need(n9.Lines.All(x => !v.Flows[x.Key].On), "живий щит: світла немає");
                var n3 = new Net(one, new NetSettings { Phases = 3, Limit = 20 }); var v3 = new Live(n3); v3.Turn(n3.Lines.SelectMany(x => x.Dots), true); v3.Tear(); Need(v3.Phases.Max() > 250 && n3.Lines.All(x => !v3.Flows[x.Key].On), $"живий щит: без нуля {string.Join(" / ", v3.Phases.Select(p => p.ToString("0")))} В, реле вимкнуло дім");
                foreach (var m in one[0].Marks) m.Backup = true; var nr = new Net(one, new NetSettings { Reserve = "both" }); var vr = new Live(nr); var bl = nr.Lines.First(x => !x.Feeder && x.Home.Res); Need(vr.Flows[bl.Key].From == "мережа", "живий щит: резервна лінія від мережі"); vr.Grid(0); Need(vr.Flows[bl.Key].On && vr.Flows[bl.Key].From == "батарея", "живий щит: без мережі – від батареї"); vr.Flat = true; vr.Solve(); Need(!vr.Flows[bl.Key].On, "живий щит: батарея сіла");
                { var lmp0 = new Mark { Kind = "Світильник", Backup = true, Id = 70 }; one[0].Put(lmp0, one[0].Door() + (one[0].Box().lo + one[0].Box().size * 0.5 - one[0].Door()) * 0.5); var sw00 = M(W(0), 0.6, 0.9, "Вимикач"); sw00.Id = 71; one[0].Marks.Add(lmp0); one[0].Marks.Add(sw00); var nl = new Net(one, new NetSettings { Reserve = "inv" }); Need(nl.Lines.Count(x => x.Lit) == 1 && nl.Lines.First(x => x.Lit).Home.Res, "вимикач резервного світла – у щиті резерву"); one[0].Marks.Remove(lmp0); one[0].Marks.Remove(sw00); }
                var ns = new Net(one, new NetSettings { Reserve = "sta", Outage = Energy.Plans[3].mask }); Need(ns.Backed.Station && ns.Backed.Kwh > 0.1 && ns.Bill().Any(b => b.name.StartsWith("Зарядна станція")), $"зарядна станція {ns.Backed.Kwh:0.0} кВт·год"); var vs = new Live(ns); var sl = ns.Lines.First(x => !x.Feeder && x.Home.Res); vs.Grid(0); Need(!vs.Flows[sl.Key].On, "станція: вручну, сама не вмикається"); vs.Gen = true; foreach (var m in ns.Nodes.First(q => q.Res).Board.Spec.Mods.Where(m => m.K.Selects)) vs.Second.Add(Live.Id(ns.Nodes.First(q => q.Res), m)); vs.Solve(); Need(vs.Flows[sl.Key].On && vs.Flows[sl.Key].From == "станція", "станція: перемикач на II живить резерв");
                var en = new Energy(ns); Need(en.Dark == 12 && en.Kwh > 1 && en.Soc.Max() <= 1.0001 && en.Soc.Min() >= 0 && en.Soc.Max() > en.Soc.Min(), $"графік 4 через 4: {en.Kwh:0.0} кВт·год за добу, заряд {en.Soc.Min() * 100:0}–{en.Soc.Max() * 100:0}%"); var eg = new Energy(new Net(one, new NetSettings { Reserve = "gen", Outage = Energy.Plans[3].mask })); Need(eg.FuelHours == 12 && eg.Fuel > 1 && eg.Fuel < 40, $"генератор 12 год, {eg.Fuel:0.0} л");
                foreach (var type in Assist.Types) { one[0].Marks.Clear(); var set0 = Assist.Make(one[0], type.id, true); int id1 = 1; foreach (var m in set0) m.Id = id1++; one[0].Marks.AddRange(set0); bool clean = set0.Where(m => m.Wall >= 0).All(m => { var w = one[0].Walls[m.Wall]; return m.X >= 0 && m.X <= w.Scan + 0.001 && !w.Holes.Any(h => m.X > h.X && m.X < h.X + h.W && m.Y > h.Bottom && m.Y < h.Bottom + h.H); }); Need(set0.Count >= 2 && set0.Any(m => m.Kind == "Світильник") && set0.Any(m => m.Kind == "Розетка") && clean && !Assist.Make(one[0], type.id, true).Any(m => m.Kind != "Розетка"), $"помічник, {type.name.ToLower()}: {string.Join(", ", set0.GroupBy(m => m.Kind).Select(g => g.Key.ToLower() + " " + g.Count()))}"); }
                var book = Xlsx.Make(new[] { ("Проба", new Pages().Title("т").Table(new[] { "№", "Назва", "К-сть", "Ціна, грн", "Сума, грн" }, new[] { 1.0, 1, 1, 1, 1 }, new[] { new[] { "1", "Кабель <3×2,5>", "12,5", "30", "375" }, new[] { "∑", "Разом", "", "", "375" } })) }); Need(book.Length > 1500 && book[0] == 'P' && book[1] == 'K', "файл Excel складається"); System.IO.File.WriteAllBytes(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "voltum-test.xlsx"), book);
                var heat = Faults.Heat(n9, n9.Root); Need(heat.w > 1 && heat.w < 80 && heat.rise > 0.5 && heat.rise < 60, $"нагрів щита {heat.w:0} Вт, +{heat.rise:0} °C"); one[0].Marks.Clear(); one[0].Marks.AddRange(hold);
            }
            // Резерв, слабкий струм, специфікація, збереження.
            lamp.Backup = true; lamp.Smart = true; r.Marks.Add(M(W(2), 1, 0.3, "Інтернет")); n = new Net(one, new NetSettings()); Need(n.Backup == 24 && n.Low.Count == 1 && n.Low[0].Length > 5, "резерв і слабкий струм");
            var bill = n.Bill(); Need(bill.Any(b => b.name.StartsWith("Кабель Cat 6") && b.unit == "м") && bill.Any(b => b.name == "Модуль розумного дому") && bill.Count(b => b.name.StartsWith("Кабель мідний")) == 2 && n.Csv().Contains("Світло"), $"специфікація, {bill.Count} рядків");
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
            Need(n.Problems.Any(p => p.text.Contains("7.72")), "вимикач на 2 м – зауваження за ДБН"); again.Edit(() => again.Marks.RemoveAt(1)); Need(again.Ref(again.Marks[0], false).id == "F", "зникла точка – міряємо від підлоги");
            // Автоматично зібраний щит має бути без зауважень до з'єднань.
            bool Wired(Net q) => q.Board.Feeds.Values.All(f => f.L && f.N && f.PE && f.Breaker != null && f.Rcd != 0 && f.Rcd == f.NRcd) && !q.Board.Problems.Any(p => p.text.Contains("порожні") || p.text.Contains("затонкий"));
            r.Feed = 6; r.Wet = false; foreach (int ph in new[] { 1, 3 }) { n = new Net(one, new NetSettings { Phases = ph }); Need(Wired(n), $"щит зібрано, фаз: {ph}, модулів: {n.Modules}{string.Concat(n.Board.Problems.Select(p => "; " + p.text))}"); Need(n.Board.Spec.Wires.SelectMany(w => new[] { w.A, w.B }).Distinct().All(x => n.Board.Spec.Load(x) <= BoardNet.Limit(x)), "на клемі не більше двох проводів, в отворі шини один"); }
            {
                // Гребінка: прибрали, від'єднали сусіда, поставили знову.
                var sg = new NetSettings(); var q = new Net(one, sg); sg.Board = q.Board.Spec; sg.Board.Manual = true; var bs = sg.Board; Need(bs.Combs().Count > 0 && q.Bill().Any(b => b.name.StartsWith("Гребінка")), $"гребінок: {bs.Combs().Count}");
                var c1 = bs.Combs().First(); int links = c1.Count; var first = bs.Mods.First(m => m.Id == BoardNet.ModOf(c1[0].A)); foreach (var w in c1) w.Comb = false; Need(Wired(new Net(one, sg)), "гребінку замінено перемичками"); Need(bs.Comb(first) && bs.CombOf(bs.Wires.First(w => w.Comb && w.Has($"m{first.Id}:1"))).Count == links && Wired(new Net(one, sg)), "гребінку поставлено наново");
                var rcd = bs.Mods.Where(m => m.Kind == "cb").GroupBy(m => m.Phase).First().First(); bs.Mods.First(m => m.Id == first.Id).Pos = 40; bs.Mend(); Need(!bs.Wires.Any(w => w.Comb && w.Has($"m{first.Id}:1")) && Wired(new Net(one, sg)), "модуль відсунули – лишилась перемичка");
            }
            {
                // Два поверхи, два щити: другий живиться від головного.
                var a1 = Box(dir, "Низ"); var b1 = Box(dir, "Верх"); b1.Floor = 2; a1.Marks.Add(M(W(0), 0, 1.6, "Щит")); a1.Marks.Add(M(W(0), 3, 0.3, "Розетка", "oven")); b1.Marks.Add(M(W(0), 0, 1.6, "Щит")); b1.Marks.Add(M(W(0), 3, 0.3, "Розетка", "heater")); b1.Marks.Add(M(W(1), 2, 0.3, "Розетка")); var lb = new Mark { Kind = "Світильник" }; b1.Put(lb, new P2(2, 2)); b1.Marks.Add(lb);
                var ss = new NetSettings(); var pair = new List<Room> { a1, b1 }; var q = new Net(pair, ss); var two = q.Nodes[1];
                Need(q.Nodes.Count == 2 && ss.Panels.Count == 1 && two.Parent == q.Root && two.Lines.Count == 2 && q.Root.Lines.Any(x => x.Feeds == two), $"другий щит зі своїми лініями: {string.Join("; ", q.Nodes.Select(n1 => n1.Name + " = " + string.Join(", ", n1.Lines.Select(x => x.Name))))}");
                Need(two.Feeder.Breaker >= two.Main && two.Lines.All(x => x.Breaker < two.Feeder.Breaker) && q.Root.Main > two.Feeder.Breaker && Eq(two.Up, two.Feeder.Drop) && two.Lines[0].Fall > two.Lines[0].Drop, $"живлення C{two.Feeder.Breaker}, {two.Feeder.Cable}, увід щита {two.Main} А, головний {q.Root.Main} А");
                Need(q.Nodes.All(n1 => n1.Board.Feeds.Values.All(f => f.L && f.N && f.PE && f.Breaker != null)) && q.Nodes.All(n1 => n1.Board.Problems.Count == 0), "обидва щити зібрано" + string.Concat(q.Nodes.SelectMany(n1 => n1.Board.Problems).Select(p => "; " + p.text)));
                Need(Eq(two.Feeder.Far, 6 + 1.2 + (2.7 + 0.3) + 0.95 + 2.5 + 3.05, 1.5), $"кабель між поверхами {two.Feeder.Far:0.0} м"); Need(new Net(new List<Room> { b1, a1 }, ss).Root.Dot.R == a1, "головний щит не залежить від відкритої кімнати");
                string kl = two.Lines.First(x => x.Lit).Key; ss.Where[kl] = 0; q = new Net(pair, ss); Need(q.Root.Lines.Any(x => x.Key == kl) && q.Nodes[1].Lines.Count == 1, "лінію віддано головному щиту"); ss.Where.Clear();
                ss.Panels.Add(new PanelDef { Id = 5, Name = "Гараж", Parent = 1 }); ss.Panels[0].Parent = 5; q = new Net(pair, ss); Need(q.Nodes.All(x => x.Under(q.Root)), "живлення по колу розірвано"); Need(q.Problems.Any(p => p.text.Contains("Гараж: не поставлено")), "щит без місця на плані");
                ss = Net.Parse(Net.Text(ss)); q = new Net(pair, ss); Need(q.Nodes.Count == 3 && q.Bill().Any(x => x.name.StartsWith("Щит вбуд")) && q.Csv().Contains("Гараж"), "щити зберігаються й потрапляють у специфікацію"); b1.Edit(() => { }); Need(Room.Load(b1.Folder).Floor == 2 && Room.Load(b1.Folder).Marks[0].Panel == 1, "поверх і номер щита на диску");
            }
            {
                // Щит, зібраний у 2.3, де ключем лінії була її назва: після оновлення й після нової кімнати проводи на місці.
                var o1 = Box(dir, "Стара"); o1.Marks.Add(M(W(0), 0, 1.6, "Щит")); o1.Marks.Add(M(W(0), 3, 0.3, "Розетка", "oven")); o1.Marks.Add(M(W(1), 2, 0.3, "Розетка")); o1.Edit(() => { }); var so = new NetSettings(); var q = new Net(new List<Room> { o1 }, so); so.Board = q.Board.Spec; so.Board.Manual = true;
                var early = q.Lines.ToDictionary(x => x.Key, x => x.Auto); NetSettings.Rekey(so.Board, k => early.TryGetValue(k, out var v) ? v : k); so.Keyed = false; so.Names["Духовка"] = "Моя духовка"; Need(so.Board.Mods.Any(m => m.Line == "Розетки"), "старий зразок");
                so = Net.Parse(Net.Text(so)); q = new Net(new List<Room> { o1 }, so); Need(q.Renewed && q.Board.Feeds.Values.All(f => f.L && f.N && f.PE && f.Breaker != null) && q.Lines.Any(x => x.Name == "Моя духовка"), "щит із 2.3 відкривається з усіма проводами");
                var o2 = Box(dir, "Ще одна"); o2.Marks.Add(M(W(0), 3, 0.3, "Розетка")); q = new Net(new List<Room> { o1, o2 }, so); Need(q.Lines.Where(x => x.Dots[0].R == o1).All(x => q.Board.Feeds[x.Key].L), "нова кімната не від'єднує старих ліній");
                // Шини: довжину гребінки можна змінити, трифазна чергує фази, у шини один отвір – один провід.
                var bs = new BoardSpec { Manual = true, Rails = 2, Per = 12 }; for (int i = 0; i < 8; i++) bs.Mods.Add(new Mod { Id = i + 1, Pos = i }); bs.Wires.Add(new Wire { Id = 50, A = "in:L1", B = "m1:1" });
                Need(bs.Comb(bs.Mods[0]) && bs.Under(bs.Wires.Last()).Count == 8, "гребінка на вісім"); Need(bs.Resize(bs.Wires.Last(), 1, 5) && bs.Under(bs.Wires.Last()).Count == 5 && bs.Resize(bs.Wires.Last(), 1, 7) && bs.Combs().Single().Count == 6, "гребінку вкорочено й подовжено");
                Need(bs.Comb3(bs.Solid(bs.Mods[0])) && bs.Combs().Count == 1 && bs.Combs()[0].Count == 5 && bs.Wires.Count(w => !w.Comb) == 1, "трифазна гребінка"); bs.Mend(); Need(bs.Combs().Count == 1, "гребінка лишається"); bs.Mods[3].Rail = 1; bs.Mend(); Need(bs.Combs().Count == 1 && bs.Combs()[0].Count == 1, "модуль від'їхав із-під трифазної");
                bs.Mods.Add(new Mod { Id = 20, Kind = "bn4", Rail = 1, Pos = 4 }); Need(bs.Limit("m20:3") == 1 && bs.Mods.Last().K.W == 4 && bs.Mods.Last().K.Terms.Length == 8 && ModKind.Of("bp6").W == 6, "шини на рейку");
            }
            {
                // Проєкти: кімната переходить із групами й щитом, перейменування нічого не губить.
                var root = Path.Combine(dir, "проєкти"); if (Directory.Exists(root)) Directory.Delete(root, true); var k1 = Box(root, "К1"); var k2 = Box(root, "К2"); foreach (var k in new[] { k1, k2 }) k.Edit(() => { k.Marks.Add(M(W(0), 0, 1.6, "Щит")); k.Marks.Add(M(W(0), 3, 0.3, "Розетка", "oven")); k.Marks.Add(M(W(1), 2, 0.3, "Розетка")); k.Marks[2].Group = 1; });
                foreach (var k in new[] { k1, k2 }) { var sk = new NetSettings(); sk.Groups.Add(new GroupDef { Id = 1, Name = "Група " + k.Name }); var qk = new Net(new List<Room> { k }, sk); sk.Board = qk.Board.Spec; sk.Board.Manual = true; Net.Save(root, k, sk); }
                List<Room> Load() => new[] { "К1", "К2" }.Select(x => Room.Load(Path.Combine(root, x))).ToList(); var all = Project.All(root, Load()); Need(all.Count == 2 && all.All(x => x.Name == ""), "окремі кімнати – окремі проєкти");
                var pr = Project.New(root, "Опришівці, 5", "house", "Іван", ""); Need(pr != null && Project.New(root, "Опришівці, 5", "flat", "", "") == null && Project.All(root, Load()).Count == 3, "порожній проєкт");
                foreach (var name in new[] { "К1", "К2" }) { all = Project.All(root, Load()); Project.Move(root, all.SelectMany(x => x.Rooms).First(x => x.Name == name), all.First(x => x.Rooms.Any(y => y.Name == name)), all.First(x => x.Name != "")); }
                all = Project.All(root, Load()); var qp = new Net(all[0].Rooms, all[0].Set); Need(all.Count == 1 && all[0].Rooms.Count == 2 && all[0].Set.Type == "house" && all[0].Set.Client == "Іван" && qp.Nodes.Count == 2, "обидві кімнати в проєкті");
                Need(all[0].Set.Groups.Count == 2 && qp.Lines.Count(x => x.Name.StartsWith("Група")) == 2 && qp.Nodes.All(x => x.Source.Manual && x.Lines.Where(y => !y.Feeder).All(y => x.Board.Feeds[y.Key].L && x.Board.Feeds[y.Key].N)), "групи й ручні щити на місці");
                Need(all[0].Rename(root, "Дім Івана"), "нова назва"); all = Project.All(root, Load()); Need(all.Count == 1 && all[0].Name == "Дім Івана" && all[0].Set.Groups.Count == 2 && Directory.GetFiles(root, "elektryka*").Length == 1, "перейменовано без втрат");
                Project.Move(root, all[0].Rooms[0], all[0], null); all = Project.All(root, Load()); Need(all.Count == 2 && all.All(x => x.Rooms.Count == 1 && x.Set.Groups.Count >= 1), "кімнату відокремлено");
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
            s4.Groups[0].Name = "Комора разом"; s4.Groups.Add(new GroupDef { Id = 2, Name = "Порожня" }); s4 = Net.Parse(Net.Text(s4)); n = new Net(g4, s4); Need(n.Lines.Single().Name == "Комора разом", "назва групи"); s4.Groups.Clear(); s4.Keyed = false; s4.Names["Розетки"] = "Робоча зона"; n = new Net(g4, s4); Need(n.Lines.Count == 2 && n.Lines.Any(x => x.Name == "Робоча зона" && x.Key.StartsWith("sock|")), "групу видалено – точки повертаються в авто");
            // Щит міряємо від краю: корпус 320 мм, 50 см від лівого кута – центр на 66 см.
            var p4 = r4.Marks[0]; r4.Edit(() => r4.Away(p4, true, 0.5)); Need(Eq(p4.X, 0.5 + r4.PanelSize.w / 2) && Eq(r4.Gap(p4, true), 0.5), $"щит від краю, корпус {r4.PanelSize.w * 1000:0} × {r4.PanelSize.h * 1000:0} мм");
            // Стіна нижча за кімнату: траса не вища за стіну.
            r4.Walls[W(0)].Height = 2.3; Need(Eq(new Net(g4, s4).Level(r4, r4.Walls[W(0)]), 2.15), "траса не виходить за стіну");
            // Резерв і слабкострумовий щит: збираються самі, без зауважень; міст повз перемикач – небезпека.
            var r5 = Box(dir, "Резерв"); r5.Marks.Add(M(W(0), 0.5, 1.6, "Щит")); r5.Marks.Add(M(W(0), 1.5, 1.6, "Слабкострумова шафа")); r5.Marks.Add(M(W(0), 3, 0.3, "Розетка", "fridge")); r5.Marks[2].Backup = true; r5.Marks.Add(M(W(1), 1, 0.3, "Розетка")); foreach (var k in new[] { "Інтернет", "ТВ", "Камера", "Датчик руху" }) r5.Marks.Add(M(W(1), 2, 0.5, k)); int id5 = 0; foreach (var m in r5.Marks) m.Id = ++id5;
            foreach (var kind in new[] { "inv", "gen", "both" }) { var s5 = new NetSettings { Reserve = kind }; n = new Net(new List<Room> { r5 }, s5); var res = n.Nodes.FirstOrDefault(x => x.Res); var low = n.Nodes.FirstOrDefault(x => x.Low); Need(res != null && low != null && res.Board.Problems.Count == 0 && low.Board.Problems.Count == 0 && res.Lines.Count == 1, $"резерв {kind}: {string.Join("; ", n.Nodes.SelectMany(x => x.Board.Problems).Select(p => p.text))}"); var b5 = Net.Parse(Net.Text(new NetSettings { Board = res.Board.Spec })).Board; b5.Manual = true; var sel = b5.Mods.First(m => m.K.Selects); b5.Wires.Add(new Wire { Id = 9999, A = $"m{sel.Id}:1", B = $"m{sel.Id}:5", Pole = "L" }); s5.Panels.First(p => p.Kind == "res").Board = b5; n = new Net(new List<Room> { r5 }, s5); Need(n.Nodes.First(x => x.Res).Board.Problems.Any(p => p.text.StartsWith("Небезпечно")), "міст повз перемикач помічено"); }
            // Креслення: довжина стіни, уступ, двері з обох боків, тека кімнати з тією самою площею.
            var root5 = Path.Combine(dir, "kresl"); if (Directory.Exists(root5)) Directory.Delete(root5, true); Directory.CreateDirectory(root5); var d5 = new Draft(); DraftRoom R5(double x) { var q = new DraftRoom { Id = d5.Next(), At = "2027-01-01T10:00:00", Pts = { x, 0, x + 4, 0, x + 4, 3, x, 3 } }; q.Dir = "k" + q.Id; d5.Rooms.Add(q); return q; } var ra = R5(0); R5(4.12); ra.Holes.Add(new DraftHole { Id = 9, Edge = 1, X = 1, W = 0.9, H = 2.05 }); d5.Pair(); Need(d5.Rooms[1].Holes.Count == 1 && d5.Rooms[1].Holes[0].Slave, "двері видно з обох боків");
            ra.Insert(2, new P2(2, 3)); ra.Push(3, -1); Need(ra.N == 6 && Eq(ra.Area, 14), $"уступ: кутів {ra.N}, {ra.Area:0.00} м²"); Draft.Sync(root5, "П", d5, new string[0]); var k5 = Room.Load(Path.Combine(root5, ra.Dir)); Need(k5.Drawn && k5.Loop == 6 && Eq(k5.Area, 14) && k5.Walls.Sum(w => w.Holes.Count) == 1 && k5.Object == "П", "кімната з креслення"); Draft.Sync(root5, "П", d5, new[] { ra.Dir }); Need(Directory.Exists(Path.Combine(root5, ra.Dir)), "прибране повертається");
            File.WriteAllText(Path.Combine(dir, "el.dxf"), r.Dxf());
        }
    }
}
