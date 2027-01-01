using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Кабель або провід із каталогу. Where: i – приміщення, w – прихована проводка, o – надворі, g – земля, b – щит, t – шнур до приладу.
    class Cord
    {
        public string Id, Name, Group, What = "", Where = "iw"; public bool Al, Flex, Flat, Fire, Armor, Low, Own; public double[] Sizes; public double Dia;
        /// Зовнішній діаметр, мм: приблизний, за типовою товщиною ізоляції та оболонки.
        public double Outer(double s, int cores = 3)
        {
            if (Dia > 0) return Dia; double core = Math.Sqrt(4 * s / Math.PI) * (Flex ? 1.15 : s > 10 ? 1.1 : 1) + 2 * (s <= 2.5 ? 0.8 : s <= 6 ? 0.9 : s <= 16 ? 1.0 : 1.2), pack = cores <= 1 ? 1 : cores == 2 ? 2 : cores == 3 ? 2.15 : cores == 4 ? 2.41 : 2.7; return Flat ? core * cores + 2.6 : core * pack + 2 * (s <= 6 ? 1.5 : 1.8) + (Armor ? 3.5 : 0);
        }
        public bool Can(char c) => Where.IndexOf(c) >= 0;
    }

    /// Вибір людини для однієї лінії. S = 0 – переріз рахує програма.
    class LineCord { public string Id = "", Lay = "", Note = ""; public double S; }

    static class Cords
    {
        static readonly double[] Home = { 1.5, 2.5, 4, 6, 10, 16, 25, 35, 50, 70, 95 }, Thick = { 16, 25, 35, 50, 70, 95 }, Soft = { 0.5, 0.75, 1, 1.5, 2.5, 4, 6, 10, 16 }; static readonly double[] None = new double[0];
        static Cord C(string g, string id, string name, string where, string what, double[] s = null, bool al = false, bool flex = false, bool flat = false, bool fire = false, bool armor = false, bool low = false, double dia = 0) => new Cord { Group = g, Id = id, Name = name, Where = where, What = what, Sizes = s ?? Home, Al = al, Flex = flex, Flat = flat, Fire = fire, Armor = armor, Low = low, Dia = dia };
        const string A = "Силові для приміщень", F = "Вогнестійкі", G = "У землю й надворі", L = "Алюмінієві", X = "Гнучкі", B = "Проводи для щита", N = "Мережа", T = "ТВ, відео, звук", S = "Сигналізація й автоматика", R = "Резерв і сонячні панелі", H = "Тепла підлога";
        public static readonly Cord[] All = {
            C(A, "cu", "Мідний, без марки", "iwob", "Марку вибереш пізніше"), C(A, "vvgls", "ВВГнг-LS", "iwb", "Не поширює горіння, мало диму: звичайний вибір для житла"), C(A, "vvgng", "ВВГнг", "iwb", "Не поширює горіння"), C(A, "vvgp", "ВВГ-Пнг", "iw", "Плаский: зручний у неглибокій штробі", flat: true), C(A, "vvg", "ВВГ", "iw", "Поодинці; у пучках бери нг"), C(A, "vvghf", "ВВГнг-HF", "iwb", "Без галогенів: дим не їдкий"), C(A, "nym", "NYM", "iwb", "Круглий, із заповненням; не для землі й відкритого сонця"), C(A, "n2xh", "N2XH", "iwb", "Без галогенів, жила до 90 °C"), C(A, "ppv", "ППВ", "w", "Проводи під штукатурку без оболонки: краще взяти кабель", new[] { 1.5, 2.5, 4 }, flat: true),
            C(F, "vvgfr", "ВВГнг-FRLS", "iwb", "Працює під час пожежі: аварійне світло, насоси, сигналізація", fire: true), C(F, "nhxh", "NHXH FE180/E90", "iwb", "Без галогенів, 90 хвилин у вогні", fire: true), C(F, "jehfire", "JE-H(St)H FE180", "iw", "Кабель пожежної сигналізації", new[] { 0.5 }, fire: true, low: true, dia: 7.5),
            C(G, "vbb", "ВБбШв", "iog", "Броньований: у землю без труби", armor: true), C(G, "nyy", "NYY-J", "iowg", "Товста оболонка: земля, вулиця"), C(G, "nycwy", "NYCWY", "iog", "З мідним екраном: земля", Thick.Concat(new[] { 10.0 }).OrderBy(v => v).ToArray()), C(G, "vvgout", "ВВГнг у трубі", "iog", "Звичайний кабель надворі чи в землі лише в трубі"), C(G, "sip", "СІП-4", "o", "Повітряний увід від опори", new[] { 16.0, 25, 35, 50, 70, 95 }, al: true),
            C(L, "avvg", "АВВГ", "iwo", "Алюміній: увід і живлення щитів", new[] { 2.5, 4, 6, 10, 16, 25, 35, 50, 70, 95 }, al: true), C(L, "avbb", "АВБбШв", "iog", "Алюміній, броньований: у землю", Thick, al: true, armor: true), C(L, "navy", "NAYY", "iog", "Алюміній, земля", Thick, al: true),
            C(X, "pvs", "ПВС", "it", "Шнур до приладу. У стіну не можна", Soft, flex: true), C(X, "shvvp", "ШВВП", "it", "Тонкий шнур. Для проводки не можна", new[] { 0.5, 0.75 }, flex: true, flat: true), C(X, "h05", "H05VV-F", "it", "Шнур до побутового приладу", Soft, flex: true), C(X, "kg", "КГ", "iot", "Гумовий: зварка, подовжувачі", Soft.Where(v => v >= 0.75).Concat(new[] { 25.0, 35 }).ToArray(), flex: true), C(X, "h07rn", "H07RN-F", "iot", "Гумовий, надворі й у воді", Soft.Where(v => v >= 1).Concat(new[] { 25.0, 35 }).ToArray(), flex: true), C(X, "sihf", "SiHF", "it", "Силіконовий: сауна, піч, до 180 °C", Soft, flex: true),
            C(B, "pv1", "ПВ-1", "b", "Одна тверда жила", Home), C(B, "pv3", "ПВ-3", "b", "Гнучкий, з наконечниками", Soft.Concat(new[] { 25.0, 35, 50 }).ToArray(), flex: true), C(B, "h07vu", "H07V-U", "b", "Одна тверда жила", new[] { 1.5, 2.5, 4, 6, 10 }), C(B, "h07vk", "H07V-K", "b", "Гнучкий, з наконечниками", Soft.Concat(new[] { 25.0, 35, 50 }).ToArray(), flex: true),
            C(N, "cat5u", "Cat 5e UTP", "iw", "До 1 Гбіт/с", None, low: true, dia: 5.2), C(N, "cat5f", "Cat 5e FTP", "iw", "До 1 Гбіт/с, екран", None, low: true, dia: 6), C(N, "cat6u", "Cat 6 UTP", "iw", "1 Гбіт/с, до 55 м – 10 Гбіт/с", None, low: true, dia: 6.2), C(N, "cat6f", "Cat 6 F/UTP", "iw", "Те саме з екраном", None, low: true, dia: 7), C(N, "cat6a", "Cat 6A U/FTP", "iw", "10 Гбіт/с на 100 м", None, low: true, dia: 7.3), C(N, "cat7", "Cat 7 S/FTP", "iw", "10 Гбіт/с, кожна пара в екрані", None, low: true, dia: 7.8), C(N, "catout", "Cat 5e/6 зовнішній", "og", "Чорна оболонка, надворі", None, low: true, dia: 7), C(N, "fiber", "Оптика, 1–4 волокна", "iwo", "Одномодова, від провайдера", None, low: true, dia: 3),
            C(T, "rg6", "RG-6", "iw", "Телебачення, супутник, 75 Ом", None, low: true, dia: 6.9), C(T, "rg59", "RG-59", "iw", "Аналогове відео на коротку відстань", None, low: true, dia: 6.1), C(T, "kvk", "КВК-П 2×0,75", "iwo", "Відео разом із живленням камери", None, low: true, dia: 9), C(T, "audio", "Акустичний 2×1,5", "iw", "До колонок", None, low: true, dia: 6), C(T, "hdmi", "HDMI, готовий шнур", "iw", "Прокладай у гофрі: його доведеться міняти", None, low: true, dia: 8),
            C(S, "sig4", "Сигнальний 4×0,22", "iw", "Датчики", None, low: true, dia: 3.5), C(S, "sig6", "Сигнальний 6×0,22", "iw", "Датчики з контролем", None, low: true, dia: 4), C(S, "sig8", "Сигнальний 8×0,22", "iw", "Клавіатура, домофон", None, low: true, dia: 4.6), C(S, "sig12", "Сигнальний 12×0,22", "iw", "Кілька датчиків одним кабелем", None, low: true, dia: 5.6), C(S, "jysty", "JY(St)Y 2×2×0,8", "iw", "Екранований: домофон, автоматика", None, low: true, dia: 6.6), C(S, "knx", "KNX 2×2×0,8", "iw", "Шина розумного дому", None, low: true, dia: 6.6), C(S, "rs485", "RS-485 2×2×0,5", "iw", "Modbus, лічильники, інвертор", None, low: true, dia: 7),
            C(R, "bat", "Батарейний гнучкий", "i", "Між батареєю та інвертором", new[] { 6.0, 10, 16, 25, 35, 50, 70, 95, 120, 150, 185 }, flex: true), C(R, "pv", "Сонячний H1Z2Z2-K", "iog", "Постійний струм до 1500 В, сонце й дощ", new[] { 4.0, 6, 10 }, flex: true),
            C(H, "heat", "Нагрівальний кабель", "w", "Потужність – за паспортом", None, dia: 7), C(H, "mat", "Нагрівальний мат", "w", "Під плитку", None, dia: 4) };
        public static IEnumerable<Cord> Every => All.Concat(Firm.Me.Cords ?? new List<Cord>());
        public static Cord Of(string id) => string.IsNullOrEmpty(id) ? All[0] : Every.FirstOrDefault(c => c.Id == id) ?? Every.FirstOrDefault(c => c.Name == id) ?? All[0];

        /// Як лежить кабель. Pipe – чи потрібна гофра або труба відповідного діаметра.
        public static readonly (string id, string name, string brief, bool pipe, char need, string bill)[] Lays = { ("", "Приховано, у штробі", "у штробі", false, 'w', null), ("gofr", "У гофрі", "гофра", true, 'i', "Гофра ПВХ"), ("gofrw", "У гофрі в стіні", "гофра в стіні", true, 'w', "Гофра ПВХ"), ("tube", "У жорсткій трубі", "труба", true, 'i', "Труба ПВХ жорстка"), ("floor", "У підлозі, у трубі", "у підлозі", true, 'i', "Труба ПНД"), ("chan", "У кабель-каналі", "кабель-канал", false, 'i', "Кабель-канал"), ("tray", "На лотку", "лоток", false, 'i', "Лоток кабельний"), ("open", "Відкрито, на скобах", "відкрито", false, 'i', null), ("ceil", "За стелею, на скобах", "за стелею", false, 'i', null), ("ground", "У землі", "у землі", false, 'g', null), ("groundp", "У землі, у трубі", "у землі, труба", true, 'g', "Труба двостінна"), ("air", "Повітрям", "повітрям", false, 'o', null) };
        public static (string id, string name, string brief, bool pipe, char need, string bill) Lay(string id) => Lays.FirstOrDefault(l => l.id == (id ?? "")) is var l && l.name != null ? l : Lays[0];
        /// Зовнішній діаметр гофри за діаметром кабелю: кабель займає не більше 40% місця.
        static readonly (int d, double inner)[] Pipes = { (16, 10.7), (20, 14.1), (25, 18.3), (32, 24.3), (40, 31.2), (50, 39.6), (63, 50.6), (75, 61), (90, 75), (110, 92) };
        public static int Pipe(double cable, int count = 1) { double need = cable * Math.Sqrt(count / (count == 1 ? 0.54 : 0.4)); foreach (var p in Pipes) if (p.inner >= need) return p.d; return 110; }

        /// ПУЕ, табл. 1.3.4 і 1.3.5, колонка «один трижильний»: переріз, струм, автомат.
        public static (double s, double iz, int b)[] Table(Cord c) => c.Al ? Norm.Aluminium : Norm.Copper; public static double Rho(Cord c) => c.Al ? 0.036 : 0.0225;
        /// Що не так із вибором; null – усе гаразд.
        public static string Fault(Cord c, string lay, double s, bool feeder)
        {
            var l = Lay(lay); if (c.Where == "b") return $"{c.Name} – провід для щита, у проводку він не йде."; if (c.Can('t') && !c.Can('w')) { if (l.need == 'w') return $"{c.Name} – гнучкий шнур, у стіну його ховати не можна."; if (!c.Can('o') || l.need == 'i') return $"{c.Name} – шнур до приладу, а не для стаціонарної проводки."; }
            if (l.need == 'g' && !c.Can('g')) return $"{c.Name} не для землі{(l.pipe ? "" : ", без труби він там довго не проживе")}."; if (l.need == 'g' && c.Id == "vvgout" && !l.pipe) return "У землю без труби треба броньований кабель або NYY."; if (l.need == 'o' && !c.Can('o')) return $"{c.Name} не для вулиці."; if (l.need == 'w' && !c.Can('w')) return $"{c.Name} не для прихованої проводки.";
            if (c.Al && !feeder) return "Алюміній у групових лініях житла не дозволено: там потрібна мідь."; if (c.Al && s < 16) return "Алюміній для вводу – не менше 16 мм²."; return null;
        }

        /// Меню вибору: розділи каталогу, у кожному – марки.
        public static void Menu(ContextMenuStrip m, string now, bool low, Action<string> pick, Action own)
        {
            foreach (var g in Every.Where(c => low ? c.Low : !c.Low && c.Group != B && c.Group != H).GroupBy(c => c.Own ? "Свої" : c.Group)) { var top = MenuColors.Item(m, g.Key, () => { }); top.DropDown = MenuColors.Make(m.Font); foreach (var c in g) { string id = c.Id; var i = MenuColors.Item((ContextMenuStrip)top.DropDown, c.Name, () => pick(id), true, id == now); i.ToolTipText = c.What; i.ShortcutKeyDisplayString = c.What.Length > 46 ? c.What.Substring(0, 44) + "…" : c.What; } }
            m.Items.Add(new ToolStripSeparator()); MenuColors.Item(m, "Свій кабель…", own);
        }
    }
}
