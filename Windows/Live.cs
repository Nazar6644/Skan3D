using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Струми короткого замикання, селективність і нагрівання щита. Оцінка для житла: лише активний опір, без опору дуги.
    static class Faults
    {
        const double U = 230;
        /// Опір петлі на вводі. Поки його не виміряно, береться 0,3 Ом.
        public static double Zin(NetSettings s) => s.Loop > 0 ? s.Loop : 0.3;
        public static double Zpanel(Net n, PanelNode p) { double z = Zin(n.Set); for (var x = p; x?.Feeder != null; x = x.Parent) z += 2 * Cords.Rho(x.Feeder.Cord) * x.Feeder.Far / x.Feeder.Section; return z; }
        public static double Z(Net n, Line l) => Zpanel(n, l.Home) + 2 * Cords.Rho(l.Cord) * l.Far / Math.Max(0.5, l.Mix && l.LenThin > 0 ? Math.Min(l.Thin, l.Section) : l.Section);
        /// Найменший струм у кінці лінії та найбільший на шинах щита.
        public static double Min(Net n, Line l) => 0.95 * U / Z(n, l); public static double Max(Net n, PanelNode p) => 1.05 * U / (Zpanel(n, p) * 0.85);
        /// Межі миттєвого вимикання в номіналах: нижче нижньої автомат не клацне, вище верхньої клацне точно.
        public static (double lo, double hi) Jump(string curve) => curve == "B" ? (3, 5) : curve == "D" ? (10, 20) : (5, 10);
        public static string CurveOf(Net n, PanelNode p, Mod m) => !string.IsNullOrEmpty(m.Curve) ? m.Curve : p.Lines.FirstOrDefault(l => l.Key == m.Line)?.Lit == true ? "B" : "C";
        /// Автомат лінії та ввідний над ним: до якого струму вимкнеться лише лінія.
        public static (string curve, int a, double need, double ik, double upto) Of(Net n, Line l)
        {
            var b = l.Home.Board.Feeds.TryGetValue(l.Key, out var f) ? f.Breaker : null; string c = b == null ? l.Curve.Substring(0, 1) : CurveOf(n, l.Home, b); int a = b?.A ?? l.Breaker; var top = l.Home.Board.Spec.Mods.FirstOrDefault(m => m.Kind.StartsWith("main")); double upto = top == null ? 0 : Jump(CurveOf(n, l.Home, top)).lo * top.A;
            return (c, a, Jump(c).hi * a, Min(n, l), upto);
        }
        /// Втрати на полюс за повного струму, Вт: межа IEC 60898-1; типові модулі гріються приблизно на третину менше.
        static double Loss(int a) => a <= 10 ? 3 : a <= 16 ? 3.5 : a <= 25 ? 4.5 : a <= 32 ? 6 : a <= 40 ? 7.5 : a <= 50 ? 9 : a <= 63 ? 13 : 15;
        public static (double w, double rise) Heat(Net n, PanelNode p)
        {
            double w = 0; foreach (var m in p.Board.Spec.Mods) { if (m.A <= 0 || m.K.Psu) { if (m.K.Psu) w += 5; continue; } var l = p.Lines.FirstOrDefault(x => x.Key == m.Line); double i = l != null ? l.I : p.Current; int poles = m.K.Terms.Count(t => t.Top && (t.Pole == "L" || t.Pole == "N")); if (!m.K.Breaks && !m.K.Rcd && !m.K.Selects && !m.Kind.StartsWith("volt")) continue; if (m.K.Rcd && l == null) i = p.Current * 0.7; w += 0.65 * Loss(m.A) * Math.Pow(Math.Min(1.2, i / m.A), 2) * Math.Max(1, poles); }
            var s = p.Board.Spec; double d = s.Depth / 1000.0, front = s.Width * s.High, side = 2 * s.High * d + 2 * s.Width * d, area = front + (s.Mount == "in" ? 0.25 : 0.9) * side; return (w, area > 0 ? w / (5.5 * area) : 0);
        }
    }

    partial class Net
    {
        /// Зони ванної: 1 – над ванною чи душем, 2 – ще 0,6 м навколо; обидві до 2,25 м.
        public static IEnumerable<Thing> BathsOf(Room r) => r.Things.Where(t => t.Name == "Ванна" || t.Name == "Душ");
        public static int Zone(Room r, P2 at, double h) { if (h > 2.25) return 9; double d = BathsOf(r).Select(t => r.Placed(t).Near(at)).DefaultIfEmpty(9).Min(); return d < 0.06 ? 1 : d < 0.6 ? 2 : 9; }
        void CheckFaults(Action<string, Dot, Line> say)
        {
            foreach (var l in Lines.Where(l => l.Length > 0 && !l.Feeder)) { var f = Faults.Of(this, l); if (f.ik < f.need) say($"{l.Name}: струм замикання в кінці лінії {f.ik:0} А, а {f.curve}{f.a} миттєво вимикається лише від {f.need:0} А. {(f.curve == "B" ? "Візьми товстіший кабель або ближчий щит." : "Постав характеристику B або товстіший кабель.")}{(Set.Loop > 0 ? "" : " Опір вводу прийнято, виміряй його.")}", null, l); }
            foreach (var n in Nodes.Where(n => n.Lines.Count > 0)) { var h = Faults.Heat(this, n); if (h.rise > 30) say($"{n.Name}: за повного навантаження всередині буде приблизно на {h.rise:0} °C тепліше, ніж у кімнаті. Візьми більший корпус або лиши вільні місця між модулями.", n.Dot, null); }
            foreach (var d in Dots.Where(d => d.Light || d.M.Kind == "Вимикач" || d.M.Kind == BoxKind || d.M.Kind == "Щит"))
            {
                if (!BathsOf(d.R).Any()) continue; int z = Zone(d.R, d.R.Spot(d.M), d.H); if (z > 2) continue; string at = $"{d.Title}, {d.R.Title}: зона {z} біля ванни чи душу. ";
                if (d.Light) { if (d.M.Ip < 44) say(at + "Світильник тут – лише IP44 і вище.", d, null); } else say(at + $"{(d.M.Kind == "Щит" ? "Щит" : d.M.Kind == "Вимикач" ? "Вимикач" : "Коробку")} відсунь: має бути далі ніж 60 см від краю або вище за 2,25 м.", d, null);
            }
        }
    }

    /// Живий щит: що під напругою, який струм іде, що й чому вимкнулося. Нічого в проєкті не міняє.
    class Live
    {
        public class Event { public string Title = "", Why = ""; public bool Bad; }
        public class Flow { public bool L, N; public string From = ""; public double W, I, U = 230; public List<(PanelNode n, Mod m)> Chain = new List<(PanelNode, Mod)>(); public bool On => L && N; }
        public Net Net { get; private set; } public readonly HashSet<string> Off = new HashSet<string>(), Hit = new HashSet<string>(), Second = new HashSet<string>(); public readonly Dictionary<string, bool> Plug = new Dictionary<string, bool>(); public readonly Dictionary<string, double> Heavy = new Dictionary<string, double>(); public readonly List<Event> Log = new List<Event>();
        /// Напруга мережі; 0 – світла немає. Torn – відгорів нуль на вводі.
        public double Volt = 230; public bool Torn, Gen, Flat;
        public readonly Dictionary<string, Flow> Flows = new Dictionary<string, Flow>(); public readonly Dictionary<string, double> Amps = new Dictionary<string, double>(); readonly Dictionary<int, HashSet<string>> wet = new Dictionary<int, HashSet<string>>(); public double[] Phases = { 230, 230, 230 };
        public Live(Net n) { Attach(n); }
        /// Після правки щита чи плану стан лишається, зникле прибирається.
        public void Attach(Net n) { Net = n; var all = new HashSet<string>(n.Nodes.SelectMany(p => p.Board.Spec.Mods.Select(m => Id(p, m)))); Off.RemoveWhere(k => !all.Contains(k)); Hit.RemoveWhere(k => !all.Contains(k)); Second.RemoveWhere(k => !all.Contains(k)); Solve(); }
        public static string Id(PanelNode n, Mod m) => n.Id + ":" + m.Id; static string Key(Dot d) => Net.WayKey(d);
        public bool IsOn(Dot d) => Plug.TryGetValue(Key(d), out var v) ? v : d.Light || d.Socket && d.M.Load != "gen" && d.W <= 600; public void Turn(IEnumerable<Dot> ds, bool on) { foreach (var d in ds) Plug[Key(d)] = on; Solve(); }
        static bool Relay(Mod m) => m.Kind.StartsWith("volt"); double PhaseU(int ph) => Phases[Math.Max(0, Math.Min(2, ph))];
        public bool Closed(PanelNode n, Mod m) { if (Off.Contains(Id(n, m))) return false; if (!Relay(m) || n.Res && Gen) return true; return n.Phased == 3 && m.K.W > 3 ? Phases.All(Good) : Good(PhaseU(0)); }
        static bool Good(double u) => u >= 180 && u <= 250; void Say(string t, string why, bool bad = true) => Log.Insert(0, new Event { Title = t, Why = why, Bad = bad });
        public bool Lit(PanelNode n, string node) => wet.TryGetValue(n.Id, out var s) && s.Contains(BoardNet.Strip(node)); public double In(PanelNode n, Mod m) => new[] { 0, 1, 2 }.Max(p => Amps.TryGetValue(Id(n, m) + "/" + p, out var a) ? a : 0);

        /// Хто під напругою: від вводу, генератора й інвертора через замкнені модулі.
        public int Turns; public void Solve()
        {
            Turns++;             Flows.Clear(); Amps.Clear(); wet.Clear(); Spread(); Phases = Torn && Net.Set.Phases == 3 ? Skew() : new[] { Volt, Volt, Volt }; foreach (var n in Net.Nodes.OrderBy(n => n.Depth)) Walk(n);
            foreach (var n in Net.Nodes) foreach (var l in n.Lines) { var f = Flows[l.Key]; f.U = f.From == "мережа" ? PhaseU(l.Ph) : 230; if (!f.On || l.Feeder) continue; f.W = l.Dots.Where(IsOn).Sum(d => d.W) + (Heavy.TryGetValue(l.Key, out var h) ? h : 0); f.I = (l.Dots.Where(IsOn).Sum(d => d.Va) + (Heavy.TryGetValue(l.Key, out h) ? h : 0)) / 230; foreach (var (p, m) in f.Chain) { string k = Id(p, m) + "/" + l.Ph; Amps[k] = (Amps.TryGetValue(k, out var a) ? a : 0) + f.I; } }
            foreach (var n in Net.Nodes) foreach (var l in n.Lines.Where(l => l.Feeder)) { var f = Flows[l.Key]; f.I = Flows.Values.Where(x => x.Chain.Any(c => c.n == l.Feeds)).Select(x => x.I).DefaultIfEmpty(0).Sum(); f.W = f.I * 230; }
        }
        Dictionary<int, double> loads; void Spread() { loads = new Dictionary<int, double>(); foreach (var l in Net.Lines.Where(l => !l.Feeder)) { loads.TryGetValue(l.Ph, out var w); loads[l.Ph] = w + l.Dots.Where(IsOn).Sum(d => d.W) + (Heavy.TryGetValue(l.Key, out var h) ? h : 0); } }
        /// Без нуля фази ділять напругу за навантаженням: де воно менше, там напруга росте.
        double[] Skew()
        {
            var y = Enumerable.Range(0, 3).Select(i => Math.Max(20, loads.TryGetValue(i, out var w) ? w : 0)).ToArray(); double sum = y.Sum(), x = 0, z = 0; for (int i = 0; i < 3; i++) { x += y[i] * Volt * Math.Cos(-2 * Math.PI * i / 3) / sum; z += y[i] * Volt * Math.Sin(-2 * Math.PI * i / 3) / sum; } return Enumerable.Range(0, 3).Select(i => Math.Sqrt(Math.Pow(Volt * Math.Cos(-2 * Math.PI * i / 3) - x, 2) + Math.Pow(Volt * Math.Sin(-2 * Math.PI * i / 3) - z, 2))).ToArray();
        }
        void Walk(PanelNode n)
        {
            var spec = n.Board.Spec; var near = new Dictionary<string, List<(string to, Mod m)>>(); void E(string a, string b, Mod m) { if (!near.TryGetValue(a, out var l)) near[a] = l = new List<(string, Mod)>(); l.Add((b, m)); }
            foreach (var w in spec.Wires.Where(w => w.Pole == "L" || w.Pole == "N")) { string a = BoardNet.Strip(w.A), b = BoardNet.Strip(w.B); E(a, b, null); E(b, a, null); }
            foreach (var m in spec.Mods.Where(m => Closed(n, m))) { var links = m.K.Links.ToList(); if (m.K.Selects) { bool two = m.Kind.StartsWith("avr") ? Volt < 180 || Torn : Second.Contains(Id(n, m)); links = links.GroupBy(q => q.b).SelectMany(q => q.Skip(two ? 1 : 0).Take(1)).ToList(); } foreach (var (a, b) in links) { E($"m{m.Id}:{a}", $"m{m.Id}:{b}", m); E($"m{m.Id}:{b}", $"m{m.Id}:{a}", m); } }
            var seen = new Dictionary<string, (string prev, Mod m, string from)>(); void Flood(IEnumerable<string> roots, string from) { var q = new Queue<string>(); foreach (var r in roots) if (near.ContainsKey(r) && !seen.ContainsKey(r)) { seen[r] = (null, null, from); q.Enqueue(r); } while (q.Count > 0) { var a = q.Dequeue(); if (near.TryGetValue(a, out var l)) foreach (var (to, m) in l) if (!seen.ContainsKey(to)) { seen[to] = (a, m, from); q.Enqueue(to); } } }
            var up = n.Parent == null ? null : Flows.TryGetValue(n.Feeder.Key, out var uf) ? uf : new Flow(); bool live = up == null ? Volt > 0 : up.L, zero = up == null ? !Torn : up.N; string src = up?.From ?? "мережа"; var ins = near.Keys.Where(k => k.StartsWith("in:")).ToList();
            if (live) Flood(ins.Where(k => k.StartsWith("in:L")), src); if (zero) Flood(ins.Where(k => k == "in:N"), src); if (Gen) Flood(near.Keys.Where(k => k.StartsWith("x:gen:")).ToList(), Net.Backed?.Station == true ? "станція" : "генератор");
            if (near.Keys.Any(k => k.StartsWith("x:out:"))) { bool fed = seen.ContainsKey("x:inv:L") && seen.ContainsKey("x:inv:N") && (seen["x:inv:L"].from != "мережа" || Good(PhaseU(0))); if (fed || !Flat) Flood(near.Keys.Where(k => k.StartsWith("x:out:")).ToList(), fed ? seen["x:inv:L"].from : "батарея"); }
            wet[n.Id] = new HashSet<string>(seen.Keys.Where(k => BoardNet.PoleOf(spec, k.StartsWith("b:") ? k + ":0" : k) == "L" || k.Contains(":L")));
            foreach (var l in n.Lines)
            {
                var f = new Flow { L = true, N = true }; Flows[l.Key] = f; foreach (var c in BoardNet.Cables(l)) { if (!seen.TryGetValue(c + ":N", out _)) f.N = false; if (!seen.TryGetValue(c + ":L", out var s)) { f.L = false; continue; } f.From = s.from; for (string k = c + ":L"; k != null; k = seen[k].prev) if (seen[k].m is Mod m && !f.Chain.Any(q => q.m == m && q.n == n)) f.Chain.Add((n, m)); }
                if (up != null && f.From == src) f.Chain.AddRange(up.Chain); if (!f.L) f.Chain.Clear();
            }
        }

        // MARK: дії

        public string NameOf(PanelNode n, Mod m) => (Net.Nodes.Count > 1 ? n.Name + ": " : "") + n.Board.NameOf(m); void Trip(PanelNode n, Mod m) { Off.Add(Id(n, m)); Hit.Add(Id(n, m)); }
        /// Клацання по модулю: вимкнути, увімкнути, перекинути перемикач.
        public void Toggle(PanelNode n, Mod m)
        {
            string k = Id(n, m); if (m.K.Selects) { if (m.Kind.StartsWith("avr")) { Say(NameOf(n, m), "АВР перемикає сам: вимкни мережу, і він піде на резерв.", false); return; } if (!Second.Remove(k)) Second.Add(k); Solve(); Say(NameOf(n, m), Second.Contains(k) ? "Положення II." : "Положення I.", false); Settle(); return; }
            if (!(m.K.Breaks || m.K.Rcd || Relay(m) || m.K.Face == "lever" || m.Kind.StartsWith("cont") || m.Kind.StartsWith("imp"))) return; if (Off.Remove(k)) Hit.Remove(k); else Off.Add(k); Solve(); Settle();
        }
        static string Sec(double ratio) => ratio >= 2.55 ? "за кілька секунд" : ratio >= 1.45 ? "за хвилини, щонайбільше за годину" : "не раніше ніж за годину";
        /// Перевантаження: автомати самі вимикаються, найближчий до ліній перший.
        public void Settle()
        {
            for (int guard = 0; guard < 30; guard++)
            {
                var worst = Net.Nodes.OrderByDescending(n => n.Depth).SelectMany(n => n.Board.Spec.Mods.Where(m => m.K.Breaks && m.A > 0 && Closed(n, m)).Select(m => (n, m, i: In(n, m)))).Where(q => q.i > 1.45 * q.m.A).OrderByDescending(q => q.i / q.m.A).FirstOrDefault(); if (worst.m == null) break;
                Trip(worst.n, worst.m); Say(NameOf(worst.n, worst.m) + " вимкнувся", $"Перевантаження: {Net.Am(worst.i)} за номіналу {worst.m.A} А, це в {worst.i / worst.m.A:0.0} раза більше. Тепловий розчіплювач спрацює {Sec(worst.i / worst.m.A)}."); Solve();
            }
            foreach (var n in Net.Nodes.Where(n => n.Res && Net.Backed?.Inv == true)) { double w = n.Lines.Where(l => Flows[l.Key].From == "батарея").Sum(l => Flows[l.Key].W); if (w > Net.Backed.InvW) { Flat = true; Solve(); Say("Інвертор вимкнувся", $"На батареї {Net.Kw(w)}, а інвертор дає {Net.Kw(Net.Backed.InvW)}. Вимкни частину приладів і натисни «Скинути»."); } }
        }
        List<(PanelNode n, Mod m)> Guards(Flow f) => f.Chain.Where(q => q.m.K.Breaks && q.m.A > 0).ToList();
        double Strength(Line l, Flow f) => f.From == "батарея" ? 2 * (Net.Backed?.InvW ?? 1000) / 230 : f.From == "генератор" || f.From == "станція" ? 3 * (Net.Backed?.GenW ?? 3000) / 230 : Faults.Min(Net, l);
        bool Alive(Line l, out Flow f) { f = Flows[l.Key]; if (f.On) return true; Say(l.Name, "Лінія вимкнена: аварії не буде.", false); return false; }
        /// Замикання фази на нуль у кінці лінії.
        public void Short(Line l)
        {
            if (!Alive(l, out var f)) return; double ik = Strength(l, f); var g = Guards(f); if (g.Count == 0) { Say(l.Name + ": коротке замикання", $"Струм {ik:0} А, і жоден автомат його не вимкне. Кабель загориться."); return; }
            var (n, m) = g[0]; string c = Faults.CurveOf(Net, n, m); var j = Faults.Jump(c); string how = ik >= j.hi * m.A ? $"Він у {ik / m.A:0} разів більший за номінал {c}{m.A}: електромагнітний розчіплювач вимкнув його миттєво, за соті частки секунди." : ik >= j.lo * m.A ? $"{c}{m.A} вимикається миттєво десь між {j.lo * m.A:0} і {j.hi * m.A:0} А, тож це могло тривати довше." : $"Для миттєвого вимикання {c}{m.A} треба {j.hi * m.A:0} А. Спрацює лише тепловий розчіплювач, {Sec(ik / m.A)}: кабель устигне нагрітися.";
            if (f.From == "батарея") how += " Інвертор обмежує струм і зазвичай вимикається першим."; Trip(n, m); var also = g.Skip(1).Where(q => ik >= Faults.Jump(Faults.CurveOf(Net, q.n, q.m)).lo * q.m.A).Select(q => NameOf(q.n, q.m)).ToList(); if (also.Count > 0) how += $" Разом із ним може вимкнутися {string.Join(", ", also)}: за такого струму вибірковості немає.";
            Solve(); Say(NameOf(n, m) + " вимкнувся", $"Коротке замикання на лінії «{l.Name}», струм {ik:0} А. {how}");
        }
        /// Витік: людина торкнулася фази або прилад пробив на корпус. mA – струм на землю.
        public void Leak(Line l, double ma)
        {
            if (!Alive(l, out var f)) return; var r = f.Chain.Where(q => q.m.K.Rcd).ToList(); string what = ma > 1000 ? "Фаза торкнулася заземленого корпусу" : $"Витік {ma:0} мА: хтось торкнувся фази або прилад пробиває на корпус";
            foreach (var (n, m) in r) { int lim = m.Leak > 0 ? m.Leak : 30; if (ma < lim / 2.0) continue; Trip(n, m); Solve(); Say(NameOf(n, m) + " вимкнулося", $"{what}. Частина струму пішла повз нуль, апарат на {lim} мА це помітив і вимкнув лінію «{l.Name}» не пізніше ніж за 0,3 с."); return; }
            if (ma > 1000) { double ik = Strength(l, f); var g = Guards(f); if (g.Count > 0) { var (n, m) = g[0]; Trip(n, m); Solve(); Say(NameOf(n, m) + " вимкнувся", $"{what}. ПЗВ на лінії немає, тож спрацював лише автомат: струм {ik:0} А."); return; } }
            Say(l.Name + ": нічого не вимкнулося", $"{what}. {(r.Count > 0 ? "Для цього ПЗВ витік замалий." : "ПЗВ на лінії немає, а автомат такого струму не бачить. Людина лишається під напругою.")}");
        }
        /// Напруга мережі: 230 – звичайна, 0 – немає.
        public void Grid(double v) { Volt = v; Torn = false; Solve(); Tell(); Settle(); }
        public void Tear() { Torn = true; Volt = 230; Solve(); if (Net.Set.Phases == 3) Tell(); else Say("Відгорів нуль на вводі", "Одна фаза: прилади не працюють, але фаза через них приходить і на нуль розетки. Обидва отвори небезпечні, вимкни ввідний автомат."); Settle(); }
        void Tell()
        {
            if (Volt <= 0) { Say("Світла немає", Net.Lines.Any(l => Flows[l.Key].On) ? "Працює лише те, що живиться від резерву." : Net.Backed?.Gen == true && !Gen ? Net.Backed.Station ? "Увімкни станцію й переведи перемикач на неї." : "Увімкни генератор і переведи перемикач на нього." : "Усі лінії без напруги.", false); return; }
            string u = Torn ? "Напруга розбіглася: " + string.Join(", ", Phases.Select((p, i) => $"L{i + 1} {p:0} В")) + "." : $"Напруга {Volt:0} В."; if (Phases.All(Good)) { Say("Мережа", u + " Усе гаразд.", false); return; }
            bool relay = Net.Nodes.Any(n => n.Board.Spec.Mods.Any(Relay)); Say(Torn ? "Відгорів нуль на вводі" : Volt > 250 ? "Стрибок напруги" : "Напруга просіла", u + (relay ? " Реле напруги вимкнуло дім і ввімкне його саме, коли напруга повернеться." : Phases.Max() > 250 ? " Реле напруги у щиті немає: техніка згорить." : " Реле напруги у щиті немає: холодильник і насос можуть згоріти."));
        }
        public void Reset() { Off.Clear(); Hit.Clear(); Second.Clear(); Heavy.Clear(); Plug.Clear(); Volt = 230; Torn = Gen = Flat = false; Log.Clear(); Solve(); }
    }
}
