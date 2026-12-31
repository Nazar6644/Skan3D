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
            // Стеля 2,5: спуск у щиті 0,9 + траса 3 + спуск 2,2 = 6,1 м; із запасом 10% 6,71 м. 3500/230 = 15,2 А.
            Need(Eq(l.Far, 6.1) && Eq(l.Length, 6.71) && l.Topo == "one", $"довжина духовки {l.Length:0.00} м");
            Need(Eq(l.I, 15.217) && l.Breaker == 16 && l.Section == 2.5, $"духовка {l.I:0.0} А, C16, 2,5 мм²");
            Need(Eq(l.Drop, 2 * 0.0225 * 6.1 * 15.217 / 2.5 / 230 * 100, 0.001), $"втрата напруги {l.Drop:0.00}%");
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
            foreach (var way in new[] { "wall", "floor" }) Need(new Net(one, new NetSettings { Way = way }).Lines.All(x => x.Length > 0 && x.Path.Count == x.Dots.Count), "траса " + way);
            // Світло: 1,5 мм², B10; вологе приміщення – дифавтомат.
            r.Marks.Clear(); r.Marks.Add(M(W(0), 0, 1.6, "Щит")); var lamp = new Mark { Kind = "Світильник" }; r.Put(lamp, new P2(2.5, 2)); r.Marks.Add(lamp); r.Marks.Add(M(W(2), 3, 0.9, "Вимикач")); r.Marks.Add(M(W(1), 2, 1.1, "Розетка", "wash"));
            n = new Net(one, new NetSettings()); l = n.Lines.First(x => x.Lit); Need(l.Section == 1.5 && l.Curve == "B10" && l.Dots.Count == 2 && Eq(r.Spot(lamp).X, 2.5) && Eq(r.HeightOf(lamp), 2.7), "світло 1,5 мм², B10");
            Need(n.Board.Any(m => m.Rating == "Диф C16 30 мА") && n.Board.Count(m => m.What == "ПЗВ") == 1 && n.Modules == 2 + 3 + 2 + 2 + 1 + 2 && n.Shell == 24, $"щит {n.Modules} модулів");
            // Три фази: навантаження розкладено, увід на найбільшу фазу.
            foreach (var x in new[] { "oven", "boiler", "dish", "ac" }) r.Marks.Add(M(W(1), 1, 0.3, "Розетка", x));
            var n1 = new Net(one, new NetSettings()); n = new Net(one, new NetSettings { Phases = 3 }); Need(n.Phases.All(p => p > 0) && n.Phases.Max() < n1.Phases.Max() && n.Main <= n1.Main && Eq(n.Installed, n1.Installed), $"3 фази: {string.Join(" / ", n.Phases.Select(Net.Kw))}");
            // Резерв, слабкий струм, специфікація, збереження.
            lamp.Backup = true; lamp.Smart = true; r.Marks.Add(M(W(2), 1, 0.3, "Інтернет")); n = new Net(one, new NetSettings()); Need(n.Backup == 40 && n.Low.Count == 1 && n.Low[0].Length > 5, "резерв і слабкий струм");
            var bill = n.Bill(); Need(bill.Any(b => b.name == "Кабель Cat 6" && b.unit == "м") && bill.Any(b => b.name == "Модуль розумного дому") && bill.Count(b => b.name.StartsWith("Кабель мідний")) == 2 && n.Csv().Contains("Світло"), $"специфікація, {bill.Count} рядків");
            r.Edit(() => { r.Marks[2].Watts = 77; r.Feed = 9; r.Wet = true; }); var back = Room.Load(r.Folder); Need(back.Marks.Count == r.Marks.Count && back.Marks[1].Wall == -1 && back.Marks[1].Backup && back.Marks[2].Watts == 77 && back.Marks[3].Load == "wash" && back.Feed == 9 && back.IsWet, "усе зберігається");
            Net.Save(dir, r, new NetSettings { Phases = 3, Limit = 15 }); Need(Net.Load(dir, r).Limit == 15 && Net.Load(dir, r).Phases == 3, "умови мережі зберігаються");
            // Дві кімнати: щит в одній, друга бере відстань із властивостей.
            var r2 = Box(dir, "Спальня"); r2.Marks.Add(M(W(0), 1, 0.3, "Розетка")); n = new Net(new List<Room> { r, r2 }, new NetSettings()); Need(n.Guessed.Single() == r2 && n.Lines.Any(x => x.Name == "Розетки, Спальня"), "дві кімнати об'єкта");
            // Меблі рухаються за виправленою стіною.
            r2.Things.Add(new Thing { Name = "Ванна", Corners = new[] { new P2(4, 1), new P2(5, 1), new P2(5, 2), new P2(4, 2) } }); r2.Edit(() => r2.Walls[W(0)].Tape = 5.2); var t = r2.Placed(r2.Things[0]);
            Need(Eq(t.Corners.Max(c => c.X), r2.Walls[W(1)].A.X, 0.02) && Eq(t.Near(new P2(4.5, 1.5)), 0) && t.Near(new P2(1, 1.5)) > 2, "меблі лишаються біля стіни");
            File.WriteAllText(Path.Combine(dir, "el.dxf"), r.Dxf());
        }
    }
}
