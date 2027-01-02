using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Кабель, що виходить зі щита не до лінії: до інвертора, генератора, провайдера чи слабкострумового приладу.
    class Port { public string Key, Name, Brief; public string[] Cores; public LowLine Low; }

    /// Розрахунок резерву: інвертор, акумулятор, генератор, кабелі постійного струму.
    class Reserve
    {
        /// У скільки разів більше за звичайне бере прилад у мить пуску. Типові значення, точне – в паспорті приладу.
        public static double KickOf(Dot d) => d.Socket ? Math.Max(1, d.A.Kick) : 1;
        /// ПУЕ, табл. 1.3.4: одножильні мідні проводи, прокладені відкрито.
        static readonly (double s, double iz)[] Open = { (6, 50), (10, 80), (16, 100), (25, 140), (35, 170), (50, 215), (70, 270), (95, 330), (120, 385), (150, 440), (185, 510) };
        static readonly int[] Fuses = { 40, 63, 80, 100, 125, 160, 200, 250, 315, 400, 500 };
        const double Work = 0.4, Loss = 0.85;

        public readonly bool Inv, Gen, Auto, Station; /// Gen – джерело заходить у щит через перемикач; Engine – справжній генератор, Station – зарядна станція.
        public bool Engine => Gen && !Station; public readonly List<Dot> Dots; public readonly double Load, Peak, Start, InvW, Kwh, Ah, V, Amps, Section, Len, ChargeA, ChargeW, ChargeH, GenW, Hold, Deep; public readonly int Fuse; public readonly string StartBy; public readonly bool Lfp, Heavy;
        /// Скільки треба, навіть якщо людина поставила своє.
        public readonly double NeedW, NeedKwh, NeedGen;
        public Reserve(NetSettings s, List<Dot> dots)
        {
            Dots = dots; Inv = s.Reserve == "inv" || s.Reserve == "both"; Station = s.Reserve == "sta"; Gen = s.Reserve == "gen" || s.Reserve == "both" || Station; Auto = s.AutoSwitch; Lfp = s.Chem != "agm"; Deep = Lfp ? 0.9 : 0.5; V = s.BatV; Len = s.DcLen;
            Load = dots.Sum(d => d.W); Peak = dots.Count == 0 ? 0 : Math.Max(dots.Max(d => d.W), dots.Where(d => d.Light).Sum(d => d.W) + dots.Where(d => !d.Light).Sum(d => d.W) * 0.7);
            var k = dots.OrderByDescending(d => d.W * (KickOf(d) - 1)).FirstOrDefault(); Start = Peak + (k == null ? 0 : k.W * (KickOf(k) - 1)); StartBy = k != null && KickOf(k) > 1 ? k.Title : "";
            // Більшість інверторів коротко тримають подвійну потужність.
            NeedW = Up(Math.Max(Peak * 1.25, Start / 2)); InvW = s.InvW > 0 ? s.InvW : NeedW; NeedKwh = Math.Ceiling(Load * Work * s.Hours / Loss / Deep / 100) / 10; Kwh = s.BatKwh > 0 ? s.BatKwh : NeedKwh; Ah = Kwh * 1000 / Math.Max(1, V); Hold = Load > 0 ? Kwh * 1000 * Deep * Loss / (Load * Work) : 0;
            Amps = InvW / Math.Max(1, V) / 0.9; Fuse = Fuses.FirstOrDefault(f => f >= Amps * 1.25); Heavy = Fuse == 0; if (Heavy) Fuse = Fuses.Last();
            // Кабель до батареї: тримає свій запобіжник і губить не більше 1% напруги.
            Section = Open.Where(o => o.iz >= Fuse && 2 * 0.0225 * Len * Amps / o.s / V <= 0.01).Select(o => o.s).FirstOrDefault(); if (Section == 0) { Section = Open.Last().s; Heavy = true; }
            ChargeA = s.ChargeA > 0 ? s.ChargeA : Math.Max(10, Math.Round(Ah * (Lfp ? 0.25 : 0.12) / 5) * 5); ChargeW = Inv ? ChargeA * V * (Lfp ? 1.1 : 1.15) / 0.9 : 0; ChargeH = ChargeA > 0 ? Ah * Deep / ChargeA * (Lfp ? 1.05 : 1.3) : 0;
            NeedGen = Up(Inv ? (Peak + ChargeW) * 1.25 : Math.Max(Peak * 1.25, Start)); GenW = s.GenW > 0 ? s.GenW : NeedGen; if (Station) { Deep = 0.95; NeedGen = Up(Math.Max(Peak * 1.1, Start / 2)); GenW = s.GenW > 0 ? s.GenW : NeedGen; NeedKwh = Math.Ceiling(Load * Work * s.Hours / Loss / Deep / 100) / 10; Kwh = s.BatKwh > 0 ? s.BatKwh : NeedKwh; Hold = Load > 0 ? Kwh * 1000 * Deep * Loss / (Load * Work) : 0; }
        }
        static double Up(double w) { foreach (var q in new[] { 300, 500, 800, 1000, 1500, 2000, 3000, 3500, 5000, 6000, 8000, 10000, 12000, 15000, 20000 }) if (w <= q) return q; return Math.Ceiling(w / 5000) * 5000; }
        public static int Breaker(double w) => new[] { 10, 16, 20, 25, 32, 40, 50, 63 }.FirstOrDefault(a => a >= w / 230) is int a0 && a0 > 0 ? a0 : 63;
        public string Kind => Inv && Gen ? "Інвертор з акумулятором і генератор" : Inv ? "Інвертор з акумулятором" : Station ? "Зарядна станція" : Gen ? "Генератор" : "Без резерву";
        public string Chem => Lfp ? "LiFePO₄" : "AGM/GEL";

        public IEnumerable<Port> Ports()
        {
            var c = new[] { "L", "N", "PE" }; if (Gen) yield return new Port { Key = "x:gen", Name = Station ? "Зарядна станція" : "Генератор", Brief = Station ? "Станц." : "Генер.", Cores = c };
            if (Inv) { yield return new Port { Key = "x:inv", Name = "До інвертора", Brief = "Інв.\nвхід", Cores = c }; yield return new Port { Key = "x:out", Name = "Від інвертора", Brief = "Інв.\nвихід", Cores = c }; }
        }
        /// Рядки для сторінки й документа. Третє – чи це тривога.
        public IEnumerable<(string what, string value, bool bad)> Rows(NetSettings s)
        {
            yield return ("Приладів на резерві", Dots.Count.ToString(), Dots.Count == 0); yield return ("Їхня потужність", Net.Kw(Load), false); yield return ("Одночасно", Net.Kw(Peak), false); yield return ("У мить пуску", Net.Kw(Start) + (StartBy != "" ? $" ({StartBy})" : ""), false);
            if (Inv)
            {
                yield return ("Інвертор", Net.Kw(InvW), InvW < NeedW - 1); yield return ("Акумулятор", $"{Ink.One(Kwh)} кВт·год, {V:0} В, {Ah:0} А·год", Kwh < NeedKwh - 0.05); yield return ("Тип акумулятора", $"{Chem}, віддає {Deep * 100:0}%", false); yield return ("Вистачить на", Ink.One(Hold) + " год", Hold < s.Hours - 0.1); yield return ("Струм від батареї", Net.Am(Amps), Heavy); yield return ("Кабель до батареї", $"2 × {Net.Mm(Section)}, {Ink.One(Len)} м", false); yield return ("Запобіжник батареї", Fuse + " А, постійний струм", Heavy); yield return ("Струм заряду", $"{ChargeA:0} А, з мережі {Net.Kw(ChargeW)}", false); yield return ("Повний заряд", Ink.One(ChargeH) + " год", false);
            }
            if (Gen) { if (Station) { yield return ("Ємність станції", Ink.One(Kwh) + " кВт·год", Kwh < NeedKwh - 0.05); yield return ("Вистачить на", Ink.One(Hold) + " год", Hold < s.Hours - 0.1); } yield return (Station ? "Вихід станції" : "Генератор", Net.Kw(GenW), GenW < NeedGen - 1); yield return ("Перемикання", Auto ? "само, через АВР" : "вручну, I-0-II", false); }
        }
        public IEnumerable<string> Notes(NetSettings s)
        {
            if (Dots.Count == 0) yield return "Познач на плані, що має працювати без світла.";
            if (Inv && InvW < NeedW - 1) yield return $"Інвертор {Net.Kw(InvW)} замалий: для цих приладів треба від {Net.Kw(NeedW)}.";
            if (Inv && Kwh < NeedKwh - 0.05) yield return $"Акумулятора {Ink.One(Kwh)} кВт·год вистачить на {Ink.One(Hold)} год, а треба {s.Hours:0.#}. Потрібно від {Ink.One(NeedKwh)} кВт·год.";
            if (Gen && GenW < NeedGen - 1) { yield return $"{(Station ? "Станція" : "Генератор")} {Net.Kw(GenW)}: замало, треба від {Net.Kw(NeedGen)}."; } if (Station && Kwh < NeedKwh - 0.05) yield return $"Станції {Ink.One(Kwh)} кВт·год вистачить на {Ink.One(Hold)} год, а треба {s.Hours:0.#}. Потрібно від {Ink.One(NeedKwh)} кВт·год.";
            if (Inv && Heavy) yield return $"Струм від батареї {Net.Am(Amps)} завеликий для {V:0} В. Візьми батарею з вищою напругою.";
            foreach (var d in Dots.Where(d => d.W > 3000)) yield return $"{d.Title}, {Net.Kw(d.W)}: на резерві такий прилад швидко розрядить батарею.";
        }
    }

    partial class BoardNet
    {
        /// Чи з'єднано два вузли в обхід перемикачів: так мережа й резерв зустрічатися не мають.
        bool Meet(string a, string b, string pole)
        {
            var g = Graph(pole, true); var seen = new HashSet<string> { a }; var q = new Queue<string>(seen); while (q.Count > 0) { var x = q.Dequeue(); if (x.StartsWith(b)) return true; if (g.TryGetValue(x, out var l)) foreach (var (to, _) in l) if (seen.Add(to)) q.Enqueue(to); } return false;
        }
        void CheckReserve(Action<string, string> P)
        {
            var r = net.Backed; if (r == null) return; var src = new List<(string key, string name)> { ("in", "мережа") }; if (r.Gen) src.Add(("x:gen", "генератор")); if (r.Inv) src.Add(("x:out", "вихід інвертора"));
            for (int i = 0; i < src.Count; i++) for (int j = i + 1; j < src.Count; j++) if (Meet(src[i].key + ":L", src[j].key + ":L", "L")) P($"Небезпечно: {src[i].name} і {src[j].name} з'єднані напряму, без перемикача. Це може вбити електромонтера на лінії.", null);
            var gl = Graph("L"); var gn = Graph("N"); var gp = Graph("PE"); foreach (var p in node.Ports) { if (Path(gl, p.Key + ":L", p.Key == "x:inv" ? "in:L" : "c:", out _) == null) P($"{p.Name}: фаза не під'єднана.", null); if (Path(gn, p.Key + ":N", p.Key == "x:inv" ? "in:N" : "c:", out _) == null) P($"{p.Name}: нуль не під'єднано.", null); if (Path(gp, p.Key + ":PE", "in:PE", out _) == null) P($"{p.Name}: земля не під'єднана.", null); }
            string goal = r.Inv ? "x:out:L" : "x:gen:L"; foreach (var l in node.Lines) if (Feeds[l.Key].L && Path(gl, "c:" + l.Key + ":L", goal, out _) == null) P($"{l.Name}: живиться лише від мережі, резерв до неї не доходить.", "k:" + l.Key);
        }

        // MARK: слабкострумовий щит

        /// Споживання модулів, що живляться постійним струмом, Вт.
        public static double Watts(BoardSpec s) => s.Mods.Where(m => m.K.Face == "port" && m.K.Unit == "Вт").Sum(m => m.A);
        static string LowPole(Dot d) => d.K.Cable == "RG-6" ? "C" : d.K.Cable == "Cat 6" ? "D" : "S";
        public static IEnumerable<Port> LowPorts(Net net)
        {
            yield return new Port { Key = "x:wan", Name = "Інтернет від провайдера", Brief = "Інтернет", Cores = new[] { "F" } }; if (net.Low.Any(l => LowPole(l.D) == "C")) yield return new Port { Key = "x:tv", Name = "Телебачення", Brief = "ТВ", Cores = new[] { "C" } };
            var no = new Dictionary<string, int>(); foreach (var l in net.Low) { string s = l.D.K.Short; no.TryGetValue(s, out int k); no[s] = ++k; l.Tag = s + k; yield return new Port { Key = "s:" + Net.WayKey(l.D), Name = $"{l.D.M.Kind} {l.Tag}, {l.D.R.Title}", Brief = l.Tag, Cores = new[] { LowPole(l.D) }, Low = l }; }
        }
        static BoardSpec AutoLow(PanelNode n)
        {
            var s = Shell(n.Source); int id = 1, rail = 0, pos = 0, wid = 1000; var ports = n.Ports.Where(p => p.Low != null).ToList(); var data = ports.Where(p => p.Cores[0] == "D").ToList(); var tv = ports.Where(p => p.Cores[0] == "C").ToList(); var sig = ports.Where(p => p.Cores[0] == "S").ToList();
            Mod Put(string kind, int a = -1, int volt = 0) { var k = ModKind.Of(kind); if (pos + k.W > s.Per && pos > 0) { rail++; pos = 0; } var m = new Mod { Id = id++, Kind = kind, A = a < 0 ? k.A : a, Volt = volt, Rail = rail, Pos = pos }; pos += k.W; s.Mods.Add(m); return m; }
            void W(string a, string b, string pole, double sec) { bool cable = !a.StartsWith("m") && !a.StartsWith("b:"); s.Wires.Add(new Wire { Id = wid++, A = a, B = b, Pole = pole, S = sec, Flex = !cable && pole != "D" && pole != "C" && pole != "F" }); } void NewRail() { if (pos > 0) { rail++; pos = 0; } }
            bool poe(Port p) => p.Low.D.M.Kind == "Камера" || p.Low.D.M.Kind == "Точка Wi-Fi"; var fed = data.Where(poe).ToList(); var plain = data.Where(p => !poe(p)).ToList(); bool cams = data.Any(p => p.Low.D.M.Kind == "Камера");
            // Живлення: автомат, безперебійник 12 В, за потреби окремий блок 48 В для PoE.
            var cb = Put("cb2", 10); cb.Note = "Живлення"; W("in:L", $"m{cb.Id}:1", "L", 2.5); W("in:N", $"m{cb.Id}:N", "N", 2.5); W("in:PE", "b:PE:0", "PE", 2.5); int pe = 1; foreach (var e in s.EarthKeys) W($"b:PE:{pe++}", $"e:{e}:PE", "PE", 4);
            void Psu(Mod m) { W($"m{cb.Id}:2", $"m{m.Id}:L", "L", 1.5); W($"m{cb.Id}:N2", $"m{m.Id}:N", "N", 1.5); W($"m{m.Id}:PE", $"b:PE:{pe++}", "PE", 1.5); }
            var ups = Put("dcups", 60, 12); Psu(ups); var fuse = Put("fusedc"); W($"m{ups.Id}:+", $"m{fuse.Id}:+", "V+", 1.5); W($"m{ups.Id}:-", $"m{fuse.Id}:-", "V-", 1.5); int plus = 0, minus = 0; Mod big = fed.Count > 0 ? Put("psu6", 150, 48) : null; if (big != null) Psu(big);
            void Dc(Mod m) { W($"m{fuse.Id}:{1 + plus++ % 4}", $"m{m.Id}:+", "V+", 0.75); W($"m{fuse.Id}:{5 + minus++ % 3}", $"m{m.Id}:-", "V-", 0.75); }
            NewRail(); var ont = Put("ont"); Dc(ont); W("x:wan:F", $"m{ont.Id}:F", "F", 0.5); var router = Put("router"); Dc(router); W($"m{ont.Id}:1", $"m{router.Id}:1", "D", 0.5);
            var nvr = cams ? Put("nvr") : null; var alarm = sig.Count > 0 ? Put("alarm") : null; if (nvr != null) Dc(nvr); if (alarm != null) Dc(alarm);
            var free = new Queue<string>(Enumerable.Range(2, 4).Select(i => $"m{router.Id}:{i}")); int need = plain.Count + (nvr != null ? 1 : 0) + (alarm != null ? 1 : 0); var feed = new Queue<string>();
            for (int left = fed.Count; left > 0; left -= 7) { var sw = Put("poe8"); W($"m{big.Id}:{(left == fed.Count ? "+" : "+2")}", $"m{sw.Id}:+", "V+", 1.5); W($"m{big.Id}:{(left == fed.Count ? "-" : "-2")}", $"m{sw.Id}:-", "V-", 1.5); W(free.Dequeue(), $"m{sw.Id}:1", "D", 0.5); for (int i = 2; i <= 8; i++) feed.Enqueue($"m{sw.Id}:{i}"); if (free.Count == 0) break; }
            while (need > free.Count && free.Count > 0) { var sw = Put(need - free.Count + 1 > 4 ? "net8" : "net5"); Dc(sw); W(free.Dequeue(), $"m{sw.Id}:1", "D", 0.5); foreach (var t in sw.K.Terms.Where(t => t.Pole == "D" && t.Id != "1")) free.Enqueue($"m{sw.Id}:{t.Id}"); }
            if (nvr != null && free.Count > 0) W(free.Dequeue(), $"m{nvr.Id}:1", "D", 0.5); if (alarm != null && free.Count > 0) W(free.Dequeue(), $"m{alarm.Id}:LAN", "D", 0.5);
            // Кабелі від розеток – на патч-панель, звідти короткими шнурами до комутатора.
            NewRail(); Mod patch = null; int at = 8; foreach (var p in plain.Concat(fed)) { if (at == 8) { patch = Put("patch8"); at = 0; } at++; W($"m{patch.Id}:{at}", p.Key + ":D", "D", 0.5); var q = fed.Contains(p) ? feed : free; if (q.Count > 0) W(q.Dequeue(), $"m{patch.Id}:i{at}", "D", 0.5); }
            Mod split = null; at = 4; foreach (var p in tv) { if (at == 4) { var was = split; split = Put("tv4"); at = 0; if (was == null) W("x:tv:C", $"m{split.Id}:in", "C", 1); } at++; W($"m{split.Id}:{at}", p.Key + ":C", "C", 1); }
            int z = 1; foreach (var p in sig) { if (z > 8) break; W($"m{alarm.Id}:{z++}", p.Key + ":S", "S", 0.22); }
            foreach (var w in s.Wires.Where(w => !w.A.StartsWith("m") && !w.A.StartsWith("b:") || !w.B.StartsWith("m") && !w.B.StartsWith("b:") && !w.B.StartsWith("e:"))) w.Flex = false; double load = s.Mods.Where(m => m.K.Face == "port" && m.K.Unit == "Вт" && m.Kind != "poe8").Sum(m => m.A) * 1.2; ups.A = new[] { 60, 100, 150, 240 }.FirstOrDefault(w => w >= load); if (ups.A == 0) ups.A = 240; s.Rails = Math.Max(n.Source.Rails, rail + 1); return s;
        }
        void CheckLow(Action<string, string> P)
        {
            var poles = new[] { "L", "N", "V+", "V-", "D", "C", "S" }.ToDictionary(p => p, p => Graph(p)); HashSet<string> From(string n, string pole) { var g = poles[pole]; var h = new HashSet<string> { n }; var q = new Queue<string>(h); while (q.Count > 0) if (g.TryGetValue(q.Dequeue(), out var l)) foreach (var (to, _) in l) if (h.Add(to)) q.Enqueue(to); return h; }
            IEnumerable<Mod> Mods(HashSet<string> h) => h.Select(n => M(ModOf(n))).Where(m => m != null).Distinct(); bool Net0(Mod m) => m.Kind == "router" || m.Kind.StartsWith("net") || m.Kind == "poe8";
            foreach (var p in node.Ports.Where(p => p.Low != null))
            {
                string c = p.Cores[0]; if (!Spec.Wires.Any(w => w.Has(p.Key + ":" + c))) { P($"{p.Name}: кабель не під'єднано.", null); continue; } var h = From(p.Key + ":" + c, c);
                if (c == "D" && !Mods(h).Any(Net0)) P($"{p.Name}: кабель не доходить до маршрутизатора чи комутатора.", null); else if (c == "D" && (p.Low.D.M.Kind == "Камера" || p.Low.D.M.Kind == "Точка Wi-Fi") && !Mods(h).Any(m => m.Kind == "poe8")) P($"{p.Name}: потрібен комутатор PoE або окремий блок живлення.", null);
                if (c == "C" && !h.Contains("x:tv:C")) P($"{p.Name}: немає сигналу, кабель не доходить до вводу ТБ.", null); if (c == "S" && !Mods(h).Any(m => m.Kind == "alarm" || m.Kind == "gate")) P($"{p.Name}: датчик ні до чого не під'єднано.", null);
            }
            var load = new Dictionary<int, double>();
            foreach (var m in Spec.Mods.Where(m => m.K.Face == "port" && m.K.Unit == "Вт"))
            {
                var psu = Mods(From($"m{m.Id}:+", "V+")).FirstOrDefault(x => x.K.Psu); var back = Mods(From($"m{m.Id}:-", "V-")).FirstOrDefault(x => x.K.Psu); if (psu == null || back != psu) { P($"{NameOf(m)}: немає живлення.", "m" + m.Id); continue; }
                load.TryGetValue(psu.Id, out var w); load[psu.Id] = w + m.A; int v = psu.Volt > 0 ? psu.Volt : 12; if (m.Kind == "poe8" && v < 48) P($"{NameOf(m)}: для PoE треба 48 В, а блок живлення дає {v} В.", "m" + m.Id); if (m.Kind != "poe8" && v > 24) P($"{NameOf(m)}: {v} В забагато, цей прилад живиться від 12 В.", "m" + m.Id);
            }
            foreach (var q in load) { var m = M(q.Key); if (q.Value > m.A) P($"{NameOf(m)}: прилади беруть до {q.Value:0} Вт, а блок дає {m.A} Вт.", "m" + m.Id); }
            foreach (var m in Spec.Mods.Where(m => m.K.Psu)) if (!From($"m{m.Id}:L", "L").Any(n => n.StartsWith("in:")) || !From($"m{m.Id}:N", "N").Any(n => n.StartsWith("in:"))) P($"{NameOf(m)}: не під'єднано до 230 В.", "m" + m.Id);
            if (!Spec.Mods.Any(m => m.K.Breaks)) P("У слабкострумовому щиті немає автомата.", null);
        }
    }
}
