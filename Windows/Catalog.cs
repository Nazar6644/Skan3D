using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Каталог того, що ставлять на рейку. Ширина й клеми типові: у конкретного виробника вони можуть бути іншими.
    static class Catalog
    {
        public class Shelf { public string Id, Name; public string[] Kinds; public bool Low; }
        static Term T(string id, double x, bool top, string pole, string label = null) => new Term { Id = id, X = x, Top = top, Pole = pole, Label = label ?? id };
        static ModKind K(string id, string name, string shrt, int w, int a, Term[] terms, (string, string)[] links = null, bool breaks = false, bool rcd = false, string face = "box", int[] rate = null, string unit = "А", string what = "") =>
            new ModKind { Id = id, Name = name, Short = shrt, W = w, A = a, Terms = terms, Links = links ?? new (string, string)[0], Breaks = breaks, Rcd = rcd, Face = face, Rates = rate, Unit = unit, What = what };
        static readonly Term[] Slim = { T("1", 0.27, true, "L"), T("N", 0.73, true, "N"), T("2", 0.27, false, "L"), T("N2", 0.73, false, "N", "N") };
        static readonly (string, string)[] L2 = { ("1", "2"), ("N", "N2") }, L3 = { ("1", "2"), ("3", "4"), ("5", "6") }, L4 = { ("1", "2"), ("3", "4"), ("5", "6"), ("N", "N2") };
        static Term[] Two => ModKind.Of("rcd").Terms; static Term[] Four => ModKind.Of("main4").Terms;
        static Term[] Ports(int n, string pole, string power) { var o = new List<Term>(); if (power == "dc") { o.Add(T("+", 0.35 / (n + 1), true, "V+", "+")); o.Add(T("-", 1.15 / (n + 1), true, "V-", "–")); } for (int i = 1; i <= n; i++) o.Add(T(i.ToString(), (i - 0.5) / n, false, pole)); return o.ToArray(); }
        static readonly int[] Small = { 1, 2, 3, 4, 6, 8, 10, 13, 16, 20, 25, 32, 40, 50, 63 }, Big = { 16, 20, 25, 32, 40, 50, 63, 80, 100, 125 };

        static ModKind[] all;
        /// Додаткові модулі понад базові з ModKind.All.
        public static ModKind[] More => all ?? (all = Make());
        static ModKind[] Make()
        {
            Term[] psu(bool wide) => wide ? new[] { T("L", 0.15, true, "L"), T("N", 0.4, true, "N"), T("PE", 0.65, true, "PE"), T("+", 0.15, false, "V+", "+"), T("+2", 0.38, false, "V+", "+"), T("-", 0.62, false, "V-", "–"), T("-2", 0.85, false, "V-", "–") } : new[] { T("L", 0.27, true, "L"), T("N", 0.73, true, "N"), T("+", 0.27, false, "V+", "+"), T("-", 0.73, false, "V-", "–") }; var dc = new[] { ("+", "+2"), ("-", "-2") };
            Term[] timer() => new[] { T("L", 0.18, true, "L"), T("N", 0.5, true, "N"), T("15", 0.82, true, "L"), T("18", 0.35, false, "L"), T("16", 0.7, false, "L") };
            Term[] sel(bool four) => four ? new[] { T("1", 0.06, true, "L", "I L1"), T("3", 0.18, true, "L", "I L2"), T("5", 0.3, true, "L", "I L3"), T("7", 0.42, true, "N", "I N"), T("9", 0.58, true, "L", "II L1"), T("11", 0.7, true, "L", "II L2"), T("13", 0.82, true, "L", "II L3"), T("15", 0.94, true, "N", "II N"), T("2", 0.2, false, "L", "L1"), T("4", 0.4, false, "L", "L2"), T("6", 0.6, false, "L", "L3"), T("8", 0.8, false, "N", "N") } : new[] { T("1", 0.12, true, "L", "I L"), T("3", 0.37, true, "N", "I N"), T("5", 0.63, true, "L", "II L"), T("7", 0.88, true, "N", "II N"), T("2", 0.3, false, "L", "L"), T("4", 0.7, false, "N", "N") };
            var s2 = new[] { ("1", "2"), ("5", "2"), ("3", "4"), ("7", "4") }; var s4 = new[] { ("1", "2"), ("9", "2"), ("3", "4"), ("11", "4"), ("5", "6"), ("13", "6"), ("7", "8"), ("15", "8") };
            return new[] {
                // захист
                K("cb2", "Автомат 2P", "Автомат 2P", 2, 16, Two, L2, true, face: "lever", rate: Small, what: "Розриває і фазу, і нуль"),
                K("cb3", "Автомат 3P", "Автомат 3P", 3, 16, new[] { T("1", 0.166, true, "L"), T("3", 0.5, true, "L"), T("5", 0.834, true, "L"), T("2", 0.166, false, "L"), T("4", 0.5, false, "L"), T("6", 0.834, false, "L") }, L3, true, face: "lever", rate: Small, what: "Для трифазного споживача"),
                K("cbn", "Автомат 1P+N вузький", "Автомат 1P+N", 1, 16, Slim, L2, true, face: "lever", rate: new[] { 6, 10, 16, 20, 25, 32, 40 }, what: "Фаза й нуль в одному модулі"),
                K("rcd4", "ПЗВ 4P", "ПЗВ 4P", 4, 40, Four, L4, false, true, "lever", new[] { 25, 40, 63, 80, 100 }, what: "Захист від ураження на трьох фазах"),
                K("rcbon", "Дифавтомат вузький", "Дифавт. 1 мод.", 1, 16, Slim, L2, true, true, "lever", new[] { 6, 10, 16, 20, 25, 32 }, what: "Автомат і ПЗВ в одному модулі"),
                K("rcbo4", "Дифавтомат 4P", "Дифавтомат 4P", 4, 16, Four, L4, true, true, "lever", new[] { 16, 20, 25, 32, 40, 63 }, what: "Автомат і ПЗВ на три фази"),
                K("afdd", "Захист від іскріння", "AFDD", 2, 16, Two, L2, true, face: "lever", rate: new[] { 10, 13, 16, 20, 25 }, what: "Автомат, що помічає іскру в кабелі: проти пожежі"),
                K("arc", "Дифавтомат із захистом від дугового пробою", "АВДТ+ПВДП", 2, 16, Two, L2, true, true, "lever", new[] { 10, 13, 16, 20, 25, 32, 40 }, what: "Автомат, ПЗВ 30 мА і захист від іскріння в одному. Потрібен для розеток ванної"),
                K("fuse", "Запобіжник 10×38", "Запобіжник", 1, 16, new[] { T("1", 0.5, true, "L"), T("2", 0.5, false, "L") }, new[] { ("1", "2") }, true, face: "fuse", rate: new[] { 1, 2, 4, 6, 10, 16, 20, 25, 32 }, what: "Тримач із плавкою вставкою"),
                K("sw2", "Вимикач навантаження 2P", "Рубильник 2P", 2, 63, Two, L2, face: "lever", rate: Big, what: "Вимикає, але не захищає"),
                K("sw4", "Вимикач навантаження 4P", "Рубильник 4P", 4, 63, Four, L4, face: "lever", rate: Big, what: "Вимикає три фази, але не захищає"),
                K("phase", "Реле контролю фаз", "Контроль фаз", 2, 8, new[] { T("L1", 0.12, true, "L"), T("L2", 0.37, true, "L"), T("L3", 0.62, true, "L"), T("N", 0.88, true, "N"), T("11", 0.3, false, "L"), T("14", 0.7, false, "L") }, new[] { ("11", "14") }, face: "screen", what: "Стежить за обривом, перекосом і порядком фаз"),
                K("amp", "Реле обмеження потужності", "Обмежувач", 3, 63, ModKind.Of("volt").Terms, new[] { ("1", "2") }, face: "screen", rate: new[] { 32, 40, 50, 63, 80 }, what: "Вимикає зайве, коли перевищено дозволену потужність"),
                K("trip", "Незалежний розчіплювач", "Розчіплювач", 1, 0, new[] { T("C1", 0.5, true, "L"), T("C2", 0.5, false, "N") }, face: "box", what: "Вимикає сусідній автомат за командою, наприклад пожежної сигналізації"),
                // облік і керування
                K("meter3", "Лічильник трифазний", "Лічильник 3ф", 7, 80, new[] { T("1", 0.06, false, "L", "L1"), T("2", 0.18, false, "L", "L1′"), T("3", 0.31, false, "L", "L2"), T("4", 0.43, false, "L", "L2′"), T("5", 0.56, false, "L", "L3"), T("6", 0.68, false, "L", "L3′"), T("N", 0.81, false, "N"), T("N2", 0.94, false, "N", "N′") }, L4, face: "meter", rate: new[] { 60, 80, 100 }),
                K("meter1", "Лічильник технічний", "Лічильник", 1, 45, Slim, L2, face: "screen", rate: new[] { 32, 45 }, what: "Свій облік однієї лінії"),
                K("cont4", "Контактор 4P", "Контактор 4P", 4, 40, new[] { T("A1", 0.1, true, "L"), T("1", 0.3, true, "L"), T("3", 0.5, true, "L"), T("5", 0.7, true, "L"), T("7", 0.9, true, "L"), T("A2", 0.1, false, "N"), T("2", 0.3, false, "L"), T("4", 0.5, false, "L"), T("6", 0.7, false, "L"), T("8", 0.9, false, "L") }, new[] { ("1", "2"), ("3", "4"), ("5", "6"), ("7", "8") }, face: "box", rate: new[] { 25, 40, 63 }),
                K("imp", "Імпульсне реле", "Імпульсне", 1, 16, new[] { T("A1", 0.27, true, "L"), T("1", 0.73, true, "L"), T("A2", 0.27, false, "N"), T("2", 0.73, false, "L") }, new[] { ("1", "2") }, face: "box", what: "Світло з багатьох місць звичайними кнопками"),
                K("relay", "Проміжне реле", "Реле", 1, 10, new[] { T("A1", 0.27, true, "L"), T("11", 0.73, true, "L"), T("A2", 0.27, false, "N"), T("14", 0.73, false, "L") }, new[] { ("11", "14") }, face: "box"),
                K("timer", "Реле часу", "Реле часу", 2, 16, timer(), new[] { ("15", "18") }, face: "screen", what: "Вмикає за годинником"), K("photo", "Сутінкове реле", "Сутінкове", 2, 16, timer(), new[] { ("15", "18") }, face: "screen", what: "Вмикає, коли темніє"), K("therm", "Терморегулятор", "Термостат", 2, 16, timer(), new[] { ("15", "18") }, face: "screen", what: "Тримає температуру підлоги чи повітря"),
                K("dimm", "Димер на рейку", "Димер", 2, 2, new[] { T("L", 0.25, true, "L"), T("N", 0.75, true, "N"), T("S", 0.25, false, "L", "кнопка"), T("O", 0.75, false, "L", "вихід") }, new[] { ("L", "O") }, face: "box"),
                K("btn", "Кнопка", "Кнопка", 1, 16, new[] { T("1", 0.5, true, "L"), T("2", 0.5, false, "L") }, face: "button"), K("lamp", "Індикатор фази", "Індикатор", 1, 0, new[] { T("L", 0.5, true, "L"), T("N", 0.5, false, "N") }, face: "light"), K("lamp3", "Індикатор трьох фаз", "Індикатор 3ф", 1, 0, new[] { T("L1", 0.18, true, "L"), T("L2", 0.5, true, "L"), T("L3", 0.82, true, "L"), T("N", 0.5, false, "N") }, face: "light"),
                K("vm", "Вольтметр-амперметр", "Вольтметр", 2, 63, new[] { T("L", 0.3, true, "L"), T("N", 0.7, true, "N") }, face: "screen"), K("bell", "Дзвінок", "Дзвінок", 1, 0, new[] { T("L", 0.27, false, "L"), T("N", 0.73, false, "N") }, face: "box"),
                // розумний дім
                K("smart1", "Розумне реле, 1 канал", "Реле Wi-Fi", 1, 16, new[] { T("L", 0.27, true, "L"), T("N", 0.73, true, "N"), T("SW", 0.27, false, "L"), T("O", 0.73, false, "L", "вих.") }, new[] { ("L", "O") }, face: "smart", what: "Керування з телефона, облік"),
                K("smart2", "Розумне реле, 2 канали", "Реле Wi-Fi 2", 1, 16, new[] { T("L", 0.27, true, "L"), T("N", 0.73, true, "N"), T("O1", 0.27, false, "L"), T("O2", 0.73, false, "L") }, new[] { ("L", "O1"), ("L", "O2") }, face: "smart"),
                K("smart4", "Розумне реле, 4 канали", "Реле 4 канали", 3, 16, new[] { T("L", 0.15, true, "L"), T("N", 0.38, true, "N"), T("SW1", 0.6, true, "L"), T("SW2", 0.85, true, "L"), T("O1", 0.12, false, "L"), T("O2", 0.37, false, "L"), T("O3", 0.63, false, "L"), T("O4", 0.88, false, "L") }, new[] { ("L", "O1"), ("L", "O2"), ("L", "O3"), ("L", "O4") }, face: "smart"),
                K("gate", "Контролер розумного дому", "Контролер", 4, 0, new[] { T("+", 0.15, true, "V+", "+"), T("-", 0.35, true, "V-", "–"), T("LAN", 0.8, true, "D"), T("A", 0.3, false, "S", "шина A"), T("B", 0.6, false, "S", "шина B") }, face: "smart"),
                // живлення
                K("psu1", "Блок живлення 15 Вт", "БЖ 15 Вт", 1, 15, psu(false), face: "psu", unit: "Вт"), K("psu2", "Блок живлення 30 Вт", "БЖ 30 Вт", 2, 30, psu(false), face: "psu", unit: "Вт"), K("psu3", "Блок живлення 60 Вт", "БЖ 60 Вт", 3, 60, psu(true), dc, face: "psu", unit: "Вт"), K("psu4", "Блок живлення 100 Вт", "БЖ 100 Вт", 4, 100, psu(true), dc, face: "psu", unit: "Вт"), K("psu6", "Блок живлення 150 Вт", "БЖ 150 Вт", 6, 150, psu(true), dc, face: "psu", unit: "Вт"),
                K("trans", "Дзвінковий трансформатор", "Трансф. 12 В", 2, 8, psu(false), face: "psu", unit: "ВА"), K("dcups", "Безперебійник 12 В", "ДБЖ 12 В", 4, 60, new[] { T("L", 0.15, true, "L"), T("N", 0.4, true, "N"), T("PE", 0.65, true, "PE"), T("+", 0.2, false, "V+", "+"), T("-", 0.4, false, "V-", "–"), T("B+", 0.65, false, "V+", "АКБ +"), T("B-", 0.85, false, "V-", "АКБ –") }, face: "psu", unit: "Вт", what: "Інтернет і сигналізація працюють, коли зникло світло"),
                K("fusedc", "Розподіл 12/24 В із запобіжниками", "Розподіл =", 3, 10, new[] { T("+", 0.3, true, "V+", "+"), T("-", 0.7, true, "V-", "–"), T("1", 0.08, false, "V+", "+1"), T("2", 0.22, false, "V+", "+2"), T("3", 0.36, false, "V+", "+3"), T("4", 0.5, false, "V+", "+4"), T("5", 0.64, false, "V-", "–"), T("6", 0.78, false, "V-", "–"), T("7", 0.92, false, "V-", "–") }, new[] { ("+", "1"), ("+", "2"), ("+", "3"), ("+", "4"), ("-", "5"), ("-", "6"), ("-", "7") }, face: "fuse"),
                // резерв
                K("sel2", "Перемикач I-0-II, 2P", "I-0-II", 4, 63, sel(false), s2, face: "select", rate: Big, what: "Мережа, вимкнено або резерв: разом їх не з'єднати"), K("sel4", "Перемикач I-0-II, 4P", "I-0-II 4P", 8, 63, sel(true), s4, face: "select", rate: Big, what: "Те саме на три фази"),
                K("avr2", "АВР, 2P", "АВР", 6, 63, sel(false), s2, face: "select", rate: Big, what: "Сам перемикає на резерв і назад"), K("avr4", "АВР, 4P", "АВР 4P", 9, 63, sel(true), s4, face: "select", rate: Big, what: "Сам перемикає три фази"),
                // з'єднання
                K("blk4", "Кросблок 4P", "Кросблок", 7, 100, new[] { ("L", "L1", 0.1), ("L", "L2", 0.37), ("L", "L3", 0.63), ("N", "N", 0.9) }.SelectMany((q, i) => new[] { T(q.Item2, q.Item3, true, q.Item1) }.Concat(Enumerable.Range(1, 3).Select(z => T(q.Item2 + "." + z, q.Item3 + (z - 2) * 0.07, false, q.Item1, z.ToString())))).ToArray(), new[] { "L1", "L2", "L3", "N" }.SelectMany(q => Enumerable.Range(1, 3).Select(z => (q, q + "." + z))).ToArray(), face: "bars", rate: new[] { 80, 100, 125, 160 }),
                K("term", "Клеми прохідні L, N, PE", "Клеми", 2, 32, new[] { T("L", 0.2, true, "L"), T("N", 0.5, true, "N"), T("PE", 0.8, true, "PE"), T("L2", 0.2, false, "L", "L"), T("N2", 0.5, false, "N", "N"), T("PE2", 0.8, false, "PE", "PE") }, new[] { ("L", "L2"), ("N", "N2"), ("PE", "PE2") }, face: "bars"),
                K("termdc", "Клеми прохідні + і –", "Клеми =", 1, 10, new[] { T("+", 0.27, true, "V+", "+"), T("-", 0.73, true, "V-", "–"), T("+2", 0.27, false, "V+", "+"), T("-2", 0.73, false, "V-", "–") }, dc, face: "bars"),
                K("usb", "USB-зарядка на рейку", "USB", 2, 3, new[] { T("L", 0.27, true, "L"), T("N", 0.73, true, "N") }, face: "port"),
                // слабкострумові системи
                K("patch8", "Патч-панель, 8 портів", "Патч-панель", 6, 0, Enumerable.Range(1, 8).Select(i => T("i" + i, (i - 0.5) / 8, true, "D", i.ToString())).Concat(Enumerable.Range(1, 8).Select(i => T(i.ToString(), (i - 0.5) / 8, false, "D"))).ToArray(), Enumerable.Range(1, 8).Select(i => ("i" + i, i.ToString())).ToArray(), face: "port", what: "Сюди сходяться кабелі від розеток"),
                K("net5", "Комутатор, 5 портів", "Комутатор 5", 4, 10, Ports(5, "D", "dc"), Star(5), face: "port", unit: "Вт"), K("net8", "Комутатор, 8 портів", "Комутатор 8", 6, 15, Ports(8, "D", "dc"), Star(8), face: "port", unit: "Вт"), K("poe8", "Комутатор PoE, 8 портів", "Комутатор PoE", 8, 120, Ports(8, "D", "dc"), Star(8), face: "port", unit: "Вт", what: "Живить камери й точки доступу по тому ж кабелю"),
                K("router", "Маршрутизатор", "Роутер", 6, 15, Ports(5, "D", "dc"), Star(5), face: "port", unit: "Вт", what: "Порт 1 – інтернет, решта – у дім"), K("ont", "Оптичний термінал", "ONT", 5, 10, new[] { T("+", 0.15, true, "V+", "+"), T("-", 0.4, true, "V-", "–"), T("F", 0.8, true, "F", "оптика"), T("1", 0.5, false, "D", "LAN") }, face: "port", unit: "Вт"),
                K("nvr", "Відеореєстратор", "Реєстратор", 8, 25, new[] { T("+", 0.1, true, "V+", "+"), T("-", 0.25, true, "V-", "–"), T("1", 0.5, false, "D", "LAN") }, face: "port", unit: "Вт"), K("alarm", "Приймач сигналізації", "Сигналізація", 6, 10, new[] { T("+", 0.08, true, "V+", "+"), T("-", 0.22, true, "V-", "–"), T("LAN", 0.85, true, "D") }.Concat(Enumerable.Range(1, 8).Select(i => T(i.ToString(), (i - 0.5) / 8, false, "S", "z" + i))).ToArray(), face: "port", unit: "Вт"),
                K("tv4", "Дільник ТБ на 4", "Дільник ТБ", 3, 0, Ports(4, "C", "").Concat(new[] { T("in", 0.5, true, "C", "вхід") }).ToArray(), Enumerable.Range(1, 4).Select(i => ("in", i.ToString())).ToArray(), face: "port") };
        }
        static (string, string)[] Star(int n) => Enumerable.Range(2, n - 1).Select(i => ("1", i.ToString())).ToArray();

        /// Великі розділи каталогу. Low – лише для слабкострумового щита.
        public static readonly Shelf[] Shelves = {
            new Shelf { Id = "safe", Name = "Захист", Kinds = new[] { "main", "main4", "cb", "cb2", "cb3", "cbn", "rcd", "rcd4", "rcbo", "rcbon", "rcbo4", "arc", "afdd", "volt", "volt4", "spd", "spd4", "phase", "amp", "fuse", "sw2", "sw4", "trip" } },
            new Shelf { Id = "ctl", Name = "Облік і керування", Kinds = new[] { "meter", "meter3", "meter1", "cont", "cont4", "imp", "relay", "timer", "photo", "therm", "dimm", "btn", "lamp", "lamp3", "vm", "bell" } },
            new Shelf { Id = "bus", Name = "Шини й клеми", Kinds = new[] { "comb1", "comb2", "comb3", "blk", "blk4", "bn4", "bp4", "term", "termdc" } },
            new Shelf { Id = "res", Name = "Резерв", Kinds = new[] { "sel2", "sel4", "avr2", "avr4" } },
            new Shelf { Id = "pow", Name = "Живлення й розетки", Kinds = new[] { "psu1", "psu2", "psu3", "psu4", "psu6", "dcups", "trans", "fusedc", "sock", "usb" } },
            new Shelf { Id = "home", Name = "Розумний дім", Kinds = new[] { "smart1", "smart2", "smart4", "gate" } },
            new Shelf { Id = "low", Name = "Слабкострумові системи", Kinds = new[] { "patch8", "router", "ont", "net5", "net8", "poe8", "nvr", "alarm", "tv4" } } };
        public static bool ThreePhase(string k) => k == "main4" || k == "volt4" || k == "spd4" || k == "cb3" || k == "rcd4" || k == "rcbo4" || k == "sw4" || k == "phase" || k == "meter3" || k == "sel4" || k == "avr4" || k == "comb3" || k == "blk4" || k == "lamp3";

        /// Чим з'єднують жили в коробках.
        public static readonly (string id, string name, string bill)[] Joints = { ("lever", "Конектори з важелем", "Конектор із важелем, 3–5 жил"), ("push", "Безгвинтові конектори", "Конектор безгвинтовий, 3–5 жил"), ("crimp", "Гільзи під обтиск", "Гільза мідна ГМЛ з термоусадкою"), ("cap", "Ковпачки ЗІЗ", "Ковпачок ЗІЗ") };
    }
}
