using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Клема модуля: де стоїть, що на ній і який у неї напис.
    class Term { public string Id, Pole, Label; public double X; public bool Top; }

    /// Що можна поставити на рейку. Розташування клем – типове, у виробників буває інакше.
    class ModKind
    {
        public string Id, Name, Short; public int W, A; public bool Breaks, Rcd; public Term[] Terms; public string Face = "", Unit = "А", What = ""; public int[] Rates; public (string a, string b)[] Links;
        static Term T(string id, double x, bool top, string pole, string label) => new Term { Id = id, X = x, Top = top, Pole = pole, Label = label };
        static readonly Term[] Two = { T("1", 0.25, true, "L", "1"), T("N", 0.75, true, "N", "N"), T("2", 0.25, false, "L", "2"), T("N2", 0.75, false, "N", "N") };
        static readonly Term[] Four = { T("1", 0.125, true, "L", "1"), T("3", 0.375, true, "L", "3"), T("5", 0.625, true, "L", "5"), T("N", 0.875, true, "N", "N"), T("2", 0.125, false, "L", "2"), T("4", 0.375, false, "L", "4"), T("6", 0.625, false, "L", "6"), T("N2", 0.875, false, "N", "N") };
        static readonly (string, string)[] L2 = { ("1", "2"), ("N", "N2") }, L4 = { ("1", "2"), ("3", "4"), ("5", "6"), ("N", "N2") };
        public static readonly ModKind[] All = {
            new ModKind { Id = "main", Name = "Ввідний автомат", Short = "Ввід", W = 2, A = 40, Breaks = true, Terms = Two, Links = L2 },
            new ModKind { Id = "main4", Name = "Ввідний автомат, 3 фази", Short = "Ввід", W = 4, A = 40, Breaks = true, Terms = Four, Links = L4 },
            new ModKind { Id = "volt", Name = "Реле напруги", Short = "Реле напруги", W = 3, A = 63, Terms = new[] { T("1", 0.2, true, "L", "L вхід"), T("N", 0.8, true, "N", "N"), T("2", 0.2, false, "L", "L вихід") }, Links = new[] { ("1", "2") } },
            new ModKind { Id = "volt4", Name = "Реле напруги, 3 фази", Short = "Реле напруги", W = 6, A = 63, Terms = new[] { T("1", 0.12, true, "L", "L1"), T("3", 0.37, true, "L", "L2"), T("5", 0.62, true, "L", "L3"), T("N", 0.88, true, "N", "N"), T("2", 0.12, false, "L", "L1′"), T("4", 0.37, false, "L", "L2′"), T("6", 0.62, false, "L", "L3′") }, Links = new[] { ("1", "2"), ("3", "4"), ("5", "6") } },
            new ModKind { Id = "spd", Name = "Захист від грози (УЗІП)", Short = "УЗІП", W = 2, Terms = new[] { T("1", 0.25, true, "L", "L"), T("N", 0.75, true, "N", "N"), T("PE", 0.5, false, "PE", "PE") }, Links = new (string, string)[0] },
            new ModKind { Id = "spd4", Name = "Захист від грози, 3 фази", Short = "УЗІП", W = 4, Terms = new[] { T("1", 0.125, true, "L", "L1"), T("3", 0.375, true, "L", "L2"), T("5", 0.625, true, "L", "L3"), T("N", 0.875, true, "N", "N"), T("PE", 0.5, false, "PE", "PE") }, Links = new (string, string)[0] },
            new ModKind { Id = "rcd", Name = "ПЗВ 30 мА", Short = "ПЗВ", W = 2, A = 40, Rcd = true, Terms = Two, Links = L2 },
            new ModKind { Id = "cb", Name = "Автомат", Short = "Автомат", W = 1, A = 16, Breaks = true, Terms = new[] { T("1", 0.5, true, "L", "1"), T("2", 0.5, false, "L", "2") }, Links = new[] { ("1", "2") } },
            new ModKind { Id = "rcbo", Name = "Дифавтомат 30 мА", Short = "Дифавтомат", W = 2, A = 16, Breaks = true, Rcd = true, Terms = Two, Links = L2 },
            new ModKind { Id = "meter", Name = "Лічильник", Short = "Лічильник", W = 5, A = 60, Terms = new[] { T("1", 0.15, false, "L", "1 L"), T("2", 0.38, false, "L", "2 L′"), T("N", 0.62, false, "N", "3 N"), T("N2", 0.85, false, "N", "4 N′") }, Links = new[] { ("1", "2"), ("N", "N2") } },
            new ModKind { Id = "cont", Name = "Контактор", Short = "Контактор", W = 2, A = 25, Terms = new[] { T("A1", 0.25, true, "L", "A1"), T("1", 0.75, true, "L", "1"), T("A2", 0.25, false, "N", "A2"), T("2", 0.75, false, "L", "2") }, Links = new[] { ("1", "2") } },
            new ModKind { Id = "blk", Name = "Розподільчий блок фази", Short = "Блок фази", W = 3, A = 80, Terms = new[] { T("1", 0.5, true, "L", "ввід"), T("2", 0.14, false, "L", "1"), T("3", 0.38, false, "L", "2"), T("4", 0.62, false, "L", "3"), T("5", 0.86, false, "L", "4") }, Links = new[] { ("1", "2"), ("1", "3"), ("1", "4"), ("1", "5") } },
            new ModKind { Id = "sock", Name = "Розетка на рейку", Short = "Розетка", W = 3, A = 16, Terms = new[] { T("1", 0.2, false, "L", "L"), T("PE", 0.5, false, "PE", "PE"), T("N", 0.8, false, "N", "N") }, Links = new (string, string)[0] } };
        /// Шини на рейку: нульова bn і заземлення bp, число – довжина в модулях. Усі отвори з'єднані між собою.
        static readonly ModKind[] Bars = new[] { 2, 4, 6, 8 }.SelectMany(w => new[] { ("bn", "N", "Шина нульова на рейку", "Шина N"), ("bp", "PE", "Шина заземлення на рейку", "Шина PE") }.Select(b => new ModKind { Id = b.Item1 + w, Name = b.Item3, Short = b.Item4, W = w, Terms = Enumerable.Range(0, 2 * w).Select(i => T((i + 1).ToString(), (i % w + 0.5) / w, i < w, b.Item2, (i + 1).ToString())).ToArray(), Links = Enumerable.Range(2, 2 * w - 1).Select(i => ("1", i.ToString())).ToArray() })).ToArray();
        /// Апарат, на який садять лінію.
        public bool Serves => Breaks && !Id.StartsWith("main") && Id != "fuse"; public bool Selects => Id.StartsWith("sel") || Id.StartsWith("avr"); public bool Psu => Id.StartsWith("psu") || Id == "trans" || Id == "dcups";
        /// Чи клема мусить бути під'єднана, щоб модуль працював.
        public bool Must(Term t) => !Spread && (Face == "bars" || Id == "fusedc" ? false : Face == "port" ? t.Pole == "V+" || t.Pole == "V-" : Face == "smart" || Face == "psu" ? t.Id == "L" || t.Id == "N" || t.Id == "+" || t.Id == "-" : t.Id != "16" && t.Id != "S" && !(Id == "phase" && !t.Top));
        public bool Bar => Id.StartsWith("bn") || Id.StartsWith("bp"); public bool Spread => Bar || Id == "blk";
        public static ModKind Of(string id) => All.FirstOrDefault(k => k.Id == id) ?? Bars.FirstOrDefault(k => k.Id == id) ?? Catalog.More.FirstOrDefault(k => k.Id == id) ?? All.First(k => k.Id == "cb");
    }

    class Mod { /// Curve – характеристика, Leak – струм витоку в мА, Type – тип ПЗВ, Volt – напруга блока живлення, Note – підпис людини.
        public string Curve, Type, Note; public int Leak, Volt;
        public int Id, A, Rail, Pos, Phase; public string Kind = "cb", Line = ""; internal ModKind K => ModKind.Of(Kind); }
    /// Провід між двома вузлами. Вузол: m5:1 – клема модуля, b:N0:3 – отвір шини, c:ключ:L – жила кабелю лінії, in:L – ввід.
    /// Comb – ланка гребінки між сусідніми модулями; Bar – номер трифазної гребінки: вона з'єднує кожен третій автомат. Via – прокладено вручну: пари x, y поворотів у координатах щита.
    class Wire { public int Id, Bar; public string A = "", B = "", Pole = "L"; public double S = 6; public bool Flex = true, Comb; public List<double> Via; public bool Has(string n) => A == n || B == n; public string Other(string n) => A == n ? B : A; }

    /// Де кабель заходить у щит: зверху чи знизу, X – місце від 0 до 1 зліва направо.
    class Exit { public bool Top; public double X; }

    class BoardSpec
    {
        /// Ключ: in – ввід, c:лінія – кабель лінії, d:лінія – кабель до світла.
        public Dictionary<string, Exit> Exits = new Dictionary<string, Exit>();
        /// Заземлення, що виходить за межі щита. null – як заведено: металевий корпус і його дверцята, у пластикового нічого.
        public List<string> Earths; internal List<string> EarthKeys => Earths ?? (Mat == "metal" ? new List<string> { "body", "door" } : new List<string>());
        public static readonly (string id, string name, string brief)[] Earthing = { ("body", "Корпус щита", "Корпус"), ("door", "Дверцята щита", "Дверцята"), ("loop", "Контур заземлення", "Контур"), ("bond", "Зрівнювання потенціалів", "Зрівн.") };
        public static double EarthSize(string key, double main) => key == "door" ? Math.Max(4, Math.Min(6, main)) : key == "bond" ? main > 10 ? 10 : 6 : main;
        /// Додає або прибирає вихід заземлення; у ручному щиті одразу веде провід від шини PE.
        public void Earth(string key, bool on, double main)
        {
            var l = EarthKeys.Where(k => k != key).ToList(); if (on) l.Add(key); Earths = Earthing.Select(e => e.id).Where(l.Contains).ToList(); string n = $"e:{key}:PE"; if (!on) { Wires.RemoveAll(w => w.Has(n)); return; } if (!Manual || Wires.Any(w => w.Has(n))) return;
            int h = 0; while (Wires.Any(w => w.Has("b:PE:" + h))) h++; Wires.Add(new Wire { Id = NextId, A = "b:PE:" + h, B = n, Pole = "PE", S = EarthSize(key, main), Flex = key != "loop" });
        }
        /// Скільки отворів має кожна шина: N0, N1…, PE. Немає запису – найменша, у якій лишається два вільні.
        public Dictionary<string, int> Holes = new Dictionary<string, int>(); public static readonly int[] BusSizes = { 6, 8, 12, 16, 20, 24, 30, 36 };
        public int UsedHoles(string bus) => Wires.SelectMany(w => new[] { w.A, w.B }).Where(n => n.StartsWith("b:" + bus + ":")).Select(n => int.Parse(n.Substring(n.LastIndexOf(':') + 1)) + 1).DefaultIfEmpty(0).Max();
        static int Fit0(int n) => BusSizes.Where(s => s >= n).DefaultIfEmpty(BusSizes.Last()).First();
        public int HolesOf(string bus) { int used = UsedHoles(bus); return Holes != null && Holes.TryGetValue(bus, out var h) ? Math.Max(h, used) : Math.Max(used, Fit0(Math.Max(bus == "PE" ? 12 : 6, used + 2))); }
        /// Ручний щит пам'ятає розміри своїх шин: далі вони самі не ростуть.
        public void Freeze(int buses) { if (Holes == null) Holes = new Dictionary<string, int>(); foreach (var b in Enumerable.Range(0, buses).Select(i => "N" + i).Concat(new[] { "PE" })) if (!Holes.ContainsKey(b)) Holes[b] = HolesOf(b); }
        /// Скільки рейок вище за ряд нульових шин і за шину заземлення; -1 – під усіма рейками. PeFirst – в одному місці спершу земля.
        public int NAt = -1, PeAt = -1; public bool PeFirst;
        /// Ряди щита згори вниз: номер рейки, -1 – нульові шини, -2 – заземлення.
        public List<int> Rows() { int n = NAt < 0 ? Rails : Math.Min(NAt, Rails), p = PeAt < 0 ? Rails : Math.Min(PeAt, Rails); var o = new List<int>(); for (int i = 0; i <= Rails; i++) { foreach (int k in PeFirst ? new[] { -2, -1 } : new[] { -1, -2 }) if ((k == -1 ? n : p) == i) o.Add(k); if (i < Rails) o.Add(i); } return o; }
        /// Ставить шину на нове місце. Ручні шляхи проводів лишаються біля тих самих рядів.
        public void PutBus(int bus, int at, bool first)
        {
            var was = Rows(); if (at >= Rails) at = -1; if (bus == -1) { NAt = at; PeFirst = !first; } else { PeAt = at; PeFirst = first; } var now = Rows(); if (was.SequenceEqual(now)) return;
            foreach (var w in Wires.Where(w => w.Via != null)) for (int i = 1; i < w.Via.Count; i += 2) { int z = (int)w.Via[i], r = z / 2; if (r < was.Count) w.Via[i] = Math.Round(2 * now.IndexOf(was[r]) + z % 2 + w.Via[i] - z, 4); }
        }
        public bool OnTop(string key) => Exits != null && Exits.TryGetValue(key, out var e) && e.Top;
        public bool Manual; public string Mount = "in", Mat = "plastic"; public int Rails, Per = 12, Depth = 110, WallT = 150, Ip = 40;
        public List<Mod> Mods = new List<Mod>(); public List<Wire> Wires = new List<Wire>();
        public int NextId => Mods.Select(m => m.Id).Concat(Wires.Select(w => w.Id)).DefaultIfEmpty(0).Max() + 1;
        public double Width => (Per * 17.5 + 110) / 1000;
        public double High => (Math.Max(1, Rails) * 125 + 130) / 1000.0;
        /// Скільки місць на клемі зайнято: зубець гребінки рахується як один провід.
        /// Переносить кінець проводу на іншу клему. Зайняте місце міняється проводами, якщо swap. null – вдалося, інакше причина.
        public string Rewire(int id, bool a, string to, bool swap)
        {
            var w = Wires.First(x => x.Id == id); string was = a ? w.A : w.B, far = a ? w.B : w.A; if (to == was) return null; if (BoardNet.PoleOf(this, to) != w.Pole) return "Це клема для іншої жили";
            if (to == far || BoardNet.ModOf(to) != 0 && BoardNet.ModOf(to) == BoardNet.ModOf(far)) return "Обидва кінці були б на одному модулі"; if (Wires.Any(x => x != w && x.Has(to) && x.Has(far))) return "Ці клеми вже з'єднано";
            Wire other = null; if (Load(to) >= Limit(to)) { if (!swap) return "Клема зайнята"; other = Wires.FirstOrDefault(x => x != w && !x.Comb && x.Has(to)); if (other == null) return "Клема зайнята гребінкою"; var f2 = other.Other(to); if (f2 == was || BoardNet.ModOf(was) != 0 && BoardNet.ModOf(f2) == BoardNet.ModOf(was) || Wires.Any(x => x != other && x != w && x.Has(was) && x.Has(f2))) return "Ці проводи не можна поміняти місцями"; }
            void End(Wire x, string from, string t) { if (x.A == from) x.A = t; else x.B = t; if (Site(from) != Site(t)) x.Via = null; } End(w, was, to); if (other != null) End(other, to, was); return null;
        }
        /// Модуль, шина чи кабель, якому належить клема.
        public static string Site(string n) => n.Substring(0, n.LastIndexOf(':'));
        public int Load(string n) => Wires.Count(w => !w.Comb && w.Has(n)) + (Wires.Any(w => w.Comb && w.Has(n)) ? 1 : 0);
        /// Скільки проводів вміщує клема: у шини на один отвір один провід.
        public int Limit(string n) => At(n)?.K.Spread == true ? 1 : BoardNet.Limit(n);
        static bool Beside(Mod a, Mod b) => a != null && b != null && a.Rail == b.Rail && (a.Pos + a.K.W == b.Pos || b.Pos + b.K.W == a.Pos);
        Mod At(string n) => Mods.FirstOrDefault(m => m.Id == BoardNet.ModOf(n));
        /// Модуль від'їхав від сусіда – гребінка там стає звичайною перемичкою.
        public void Mend() { foreach (var w in Wires.Where(w => w.Comb && !(w.Bar > 0 ? Third(At(w.A), At(w.B)) : Beside(At(w.A), At(w.B))))) { w.Comb = false; w.Bar = 0; } }
        bool Third(Mod a, Mod b) => a != null && b != null && a.Rail == b.Rail && Math.Abs(a.Pos - b.Pos) == 3 && Enumerable.Range(Math.Min(a.Pos, b.Pos) + 1, 2).All(p => Mods.Any(m => m.Kind == "cb" && m.Rail == a.Rail && m.Pos == p));
        /// Усі ланки тієї самої гребінки; у двополюсної – обидва полюси.
        public List<Wire> CombOf(Wire w)
        {
            if (w.Bar > 0) return Wires.Where(x => x.Comb && x.Bar == w.Bar).ToList();
            var ids = new HashSet<int> { BoardNet.ModOf(w.A) }; bool more = true; while (more) { more = false; foreach (var x in Wires.Where(x => x.Comb && x.Bar == 0)) { int a = BoardNet.ModOf(x.A), b = BoardNet.ModOf(x.B); if (ids.Contains(a) != ids.Contains(b)) { ids.Add(a); ids.Add(b); more = true; } } }
            return Wires.Where(x => x.Comb && x.Bar == 0 && ids.Contains(BoardNet.ModOf(x.A))).ToList();
        }
        public List<List<Wire>> Combs() { var o = new List<List<Wire>>(); foreach (var w in Wires.Where(w => w.Comb)) if (!o.Any(g => g.Contains(w))) o.Add(CombOf(w)); return o; }
        /// Сусідні модулі, які можна з'єднати гребінкою: живляться з однієї точки або ще не під'єднані.
        public List<Mod> Row(Mod m)
        {
            bool One(Mod x) => x.Kind == "cb" || x.Kind == "fuse"; bool Two(Mod x) => x.K.W <= 2 && (x.K.Rcd || x.Kind == "cb2" || x.Kind == "cbn" || x.Kind == "afdd"); var o = new List<Mod>(); if (!One(m) && !Two(m)) return o; var poles = One(m) ? new[] { ("L", "1") } : new[] { ("L", "1"), ("N", "N") };
            HashSet<string> Same(string n, string pole) { var h = new HashSet<string> { n }; bool more = true; while (more) { more = false; foreach (var w in Wires.Where(w => w.Pole == pole)) { string a = BoardNet.Strip(w.A), b = BoardNet.Strip(w.B); if (h.Contains(a) != h.Contains(b)) { h.Add(a); h.Add(b); more = true; } } } return h; }
            o.Add(m); var nets = poles.Select(p => Same($"m{m.Id}:{p.Item2}", p.Item1)).ToArray();
            foreach (int dir in new[] { -1, 1 })
                for (var x = m; ;)
                {
                    var y = Mods.FirstOrDefault(z => z.Rail == x.Rail && (One(m) ? One(z) : Two(z)) && (dir < 0 ? z.Pos + z.K.W == x.Pos : x.Pos + x.K.W == z.Pos)); if (y == null) break; bool ok = true;
                    for (int i = 0; i < poles.Length && ok; i++) { string n = $"m{y.Id}:{poles[i].Item2}"; if (nets[i].Contains(n)) continue; var own = Same(n, poles[i].Item1); if (nets[i].Count > 1 && own.Count > 1) ok = false; else nets[i].UnionWith(own); }
                    if (!ok) break; o.Add(y); x = y;
                }
            return o.OrderBy(z => z.Pos).ToList();
        }
        /// Ставить гребінку на ряд: зайві перемички й повторні живлення зникають.
        public bool Comb(Mod m) => Comb(m, Row(m));
        /// Модулі під гребінкою, зліва направо.
        public List<Mod> Under(Wire w) => CombOf(w).SelectMany(x => new[] { At(x.A), At(x.B) }).Distinct().OrderBy(x => x.Pos).ToList();
        /// Автомати впритул один до одного.
        public List<Mod> Solid(Mod m) { var o = new List<Mod>(); if (m.Kind != "cb") return o; int a = m.Pos, b = m.Pos; Mod P(int p) => Mods.FirstOrDefault(x => x.Kind == "cb" && x.Rail == m.Rail && x.Pos == p); while (P(a - 1) != null) a--; while (P(b + 1) != null) b++; for (int p = a; p <= b; p++) o.Add(P(p)); return o; }
        /// Трифазна гребінка: фази чергуються L1, L2, L3. Потрібно щонайменше чотири автомати підряд і не більше одного живлення на кожну фазу.
        public bool Comb3(List<Mod> row)
        {
            if (row.Count < 4) return false; var tops = row.Select(x => $"m{x.Id}:1").ToList(); var own = Wires.Where(w => tops.Contains(w.A) && tops.Contains(w.B)).ToList(); var outer = Wires.Where(w => w.Pole == "L" && tops.Contains(w.A) != tops.Contains(w.B)).ToList(); string To(Wire w) => tops.Contains(w.A) ? w.A : w.B;
            if (outer.GroupBy(w => tops.IndexOf(To(w)) % 3).Any(g => g.Select(w => w.Other(To(w))).Distinct().Count() > 1)) return false;
            foreach (var g in outer.GroupBy(w => tops.IndexOf(To(w)) % 3)) foreach (var w in g.Skip(1)) Wires.Remove(w); foreach (var w in own) Wires.Remove(w); int bar = NextId;
            for (int i = 3; i < row.Count; i++) Wires.Add(new Wire { Id = NextId, Bar = bar, A = tops[i - 3], B = tops[i], S = 10, Comb = true }); return true;
        }
        /// Нова довжина гребінки: від першого до останнього модуля. false – там інше живлення або замало модулів.
        public bool Resize(Wire w, int first, int last)
        {
            var old = CombOf(w); var under = Under(w); int bar = w.Bar; var m = under[0]; var all = bar > 0 ? Solid(m) : Row(m); int a = all.FindIndex(x => x.Id == first), b = all.FindIndex(x => x.Id == last); if (a < 0 || b < 0 || b - a < (bar > 0 ? 3 : 1)) return false;
            foreach (var x in old) Wires.Remove(x); var row = all.GetRange(a, b - a + 1); if (bar > 0 ? Comb3(row) : Comb(row[0], row)) return true; Wires.AddRange(old); return false;
        }
        bool Comb(Mod m, List<Mod> row)
        {
            if (row.Count < 2) return false;
            foreach (var (pole, t) in m.Kind == "cb" || m.Kind == "fuse" ? new[] { ("L", "1") } : new[] { ("L", "1"), ("N", "N") })
            {
                var tops = new HashSet<string>(row.Select(x => $"m{x.Id}:{t}")); Wires.RemoveAll(w => tops.Contains(w.A) && tops.Contains(w.B)); var seen = new HashSet<string>();
                foreach (var w in Wires.Where(w => w.Pole == pole && (tops.Contains(w.A) || tops.Contains(w.B))).ToList()) if (!seen.Add(BoardNet.Strip(tops.Contains(w.A) ? w.B : w.A))) Wires.Remove(w);
                for (int i = 1; i < row.Count; i++) Wires.Add(new Wire { Id = NextId, A = $"m{row[i - 1].Id}:{t}", B = $"m{row[i].Id}:{t}", Pole = pole, S = 10, Comb = true });
            }
            return true;
        }
        /// Перше вільне місце; шукає від заданого найближче.
        public (int rail, int pos)? Free(int w, int rail = -1, int pos = 0, int skip = 0)
        {
            bool Ok(int r, int p) => p >= 0 && p + w <= Per && !Mods.Any(m => m.Id != skip && m.Rail == r && p < m.Pos + m.K.W && m.Pos < p + w);
            for (int r = rail < 0 ? 0 : rail; r < (rail < 0 ? Rails : rail + 1); r++) for (int d = 0; d <= Per; d++) { if (Ok(r, pos - d)) return (r, pos - d); if (Ok(r, pos + d)) return (r, pos + d); }
            return null;
        }
    }

    /// Чим живиться лінія за проводами у щиті.
    class Feed { public bool L, N, PE; public int Phase = -1; public Mod Breaker; public int Rcd, NRcd; }

    /// Щит: готує початковий варіант і перевіряє з'єднання.
    partial class BoardNet
    {
        public readonly BoardSpec Spec; readonly Net net; readonly PanelNode node; public readonly Dictionary<string, Feed> Feeds = new Dictionary<string, Feed>();
        /// Зауваження; what: m5 – модуль, w7 – провід, k:ключ – лінія.
        public readonly List<(string text, string what)> Problems = new List<(string, string)>();
        public BoardNet(PanelNode n, Net all) { net = all; node = n; Spec = n.Source.Manual ? n.Source : n.Low ? AutoLow(n) : Auto(n, all.Backed); }

        public static string Strip(string n) { if (!n.StartsWith("b:")) return n; int i = n.LastIndexOf(':'); return n.Substring(0, i); }
        public static int ModOf(string n) => n.StartsWith("m") && n.IndexOf(':') is int i && i > 0 && int.TryParse(n.Substring(1, i - 1), out var v) ? v : 0;
        public static string TermOf(string n) => n.Substring(n.IndexOf(':') + 1);
        public static string PoleOf(BoardSpec s, string n)
        {
            if (n.StartsWith("m")) return s.Mods.FirstOrDefault(m => m.Id == ModOf(n))?.K.Terms.FirstOrDefault(t => t.Id == TermOf(n))?.Pole ?? "L";
            if (n.StartsWith("b:")) return n.StartsWith("b:PE") ? "PE" : "N"; var e = n.Substring(n.LastIndexOf(':') + 1); return e.StartsWith("L") ? "L" : e;
        }
        public static double Ampacity(double s) => Norm.Copper.Where(c => c.s <= s + 0.01).Select(c => c.iz).DefaultIfEmpty(0).Max(); public static double Ampacity(Line l) => Cords.Table(l.Cord).Where(c => c.s <= l.Section + 0.01).Select(c => c.iz).DefaultIfEmpty(0).Max();
        public static double Section(int a) { var c = Norm.Copper.FirstOrDefault(x => x.iz >= a && x.s >= 4); return c.s > 0 ? c.s : 95; }
        public static int Limit(string node) => node.StartsWith("m") ? 2 : 1;
        public int Buses => node.Low ? 0 : Math.Max(1, Spec.Mods.Count(m => m.Kind == "rcd")) + 1;

        // MARK: початковий варіант

        static BoardSpec Shell(BoardSpec was) => new BoardSpec { Exits = was.Exits ?? new Dictionary<string, Exit>(), NAt = was.NAt, PeAt = was.PeAt, PeFirst = was.PeFirst, Holes = new Dictionary<string, int>(was.Holes ?? new Dictionary<string, int>()), Earths = was.Earths, Mount = was.Mount, Mat = was.Mat, Per = was.Per, Depth = was.Depth, WallT = was.WallT, Ip = was.Ip };
        static BoardSpec Auto(PanelNode n, Reserve res)
        {
            var was = n.Source; bool sub = n.Parent != null; var s = Shell(was); if (n.Lines.Count == 0) { s.Rails = Math.Max(1, was.Rails); return s; }
            bool three = n.Phased == 3; int id = 1, rail = 0, pos = 0;
            Mod Put(string kind, int a, Line l = null, int phase = 0) { var k = ModKind.Of(kind); if (pos + k.W > s.Per) { rail++; pos = 0; } var m = new Mod { Id = id++, Kind = kind, A = a, Line = l?.Key ?? "", Phase = phase, Rail = rail, Pos = pos }; pos += k.W; s.Mods.Add(m); return m; }
            var hole = new Dictionary<string, int>(); string Hole(string bus) { hole.TryGetValue(bus, out var h); hole[bus] = h + 1; return $"b:{bus}:{h}"; }
            double big = Section(n.Main); int wid = 1000; void Row0(int w) { if (pos + w > s.Per && w <= s.Per) { rail++; pos = 0; } } bool Near(Mod a, Mod b) => a != null && a.Rail == b.Rail && a.Pos + a.K.W == b.Pos; void C(Mod a, Mod b, string t, string pole) => s.Wires.Add(new Wire { Id = wid++, A = $"m{a.Id}:{t}", B = $"m{b.Id}:{t}", Pole = pole, S = 10, Comb = true }); void W(string a, string b, string pole, double sec) => s.Wires.Add(new Wire { Id = wid++, A = a, B = b, Pole = pole, S = sec });
            string[] ins = three ? new[] { "1", "3", "5" } : new[] { "1" }, outs = three ? new[] { "2", "4", "6" } : new[] { "2" };
            var main = Put(three ? "main4" : "main", n.Main); var volt = sub ? null : Put(three ? "volt4" : "volt", Math.Max(63, n.Main)); var spd = sub ? null : Put(three ? "spd4" : "spd", 0);
            // Реле напруги й захист від грози стоять у головному щиті; другому досить ввідного автомата.
            for (int i = 0; i < ins.Length; i++) { W("in:L" + (three ? (i + 1).ToString() : ""), $"m{main.Id}:{ins[i]}", "L", big); if (sub) continue; W($"m{main.Id}:{outs[i]}", $"m{volt.Id}:{ins[i]}", "L", big); W($"m{main.Id}:{outs[i]}", $"m{spd.Id}:{ins[i]}", "L", big); }
            W("in:N", $"m{main.Id}:N", "N", big); string srcL = null, srcN = $"m{main.Id}:N2"; if (n.Res && res != null)
            {
                // Резерв: мережа або генератор, далі інвертор і його обхід. Фаза й нуль перемикаються разом.
                srcL = $"m{main.Id}:2"; Mod Named(Mod m, string t) { m.Note = t; return m; } void Pair(string l, string nn, string to, string t1, string t2) { W(l, to + t1, "L", big); W(nn, to + t2, "N", big); }
                if (res.Gen) { var gb = Named(Put("cb2", Reserve.Breaker(res.GenW)), res.Station ? "Станція" : "Генератор"); var sg = Named(Put(res.Auto ? "avr2" : "sel2", 63), res.Station ? "Мережа / станція" : "Мережа / генератор"); string q = $"m{sg.Id}:"; Pair(srcL, srcN, q, "1", "3"); Pair("x:gen:L", "x:gen:N", $"m{gb.Id}:", "1", "N"); Pair($"m{gb.Id}:2", $"m{gb.Id}:N2", q, "5", "7"); W("x:gen:PE", Hole("PE"), "PE", big); srcL = q + "2"; srcN = q + "4"; if (!res.Inv) { var vr = Put("volt", 63); W(srcL, $"m{vr.Id}:1", "L", big); W(Hole("N0"), $"m{vr.Id}:N", "N", 2.5); srcL = $"m{vr.Id}:2"; } }
                if (res.Inv) { var ob = Named(Put("cb2", Reserve.Breaker(res.InvW)), "Вихід інвертора"); var sb = Named(Put("sel2", 63), "Інвертор / напряму"); string q = $"m{sb.Id}:"; Pair("x:inv:L", "x:inv:N", "", srcL, srcN); W("x:inv:PE", Hole("PE"), "PE", big); Pair("x:out:L", "x:out:N", $"m{ob.Id}:", "1", "N"); W("x:out:PE", Hole("PE"), "PE", big); Pair($"m{ob.Id}:2", $"m{ob.Id}:N2", q, "1", "3"); Pair(srcL, srcN, q, "5", "7"); srcL = q + "2"; srcN = q + "4"; }
            }
            W(srcN, Hole("N0"), "N", big); if (!sub) { W(Hole("N0"), $"m{volt.Id}:N", "N", 2.5); W(Hole("N0"), $"m{spd.Id}:N", "N", big); } W("in:PE", Hole("PE"), "PE", big); foreach (var e in s.EarthKeys) W(Hole("PE"), $"e:{e}:PE", "PE", BoardSpec.EarthSize(e, big)); if (!sub) W($"m{spd.Id}:PE", Hole("PE"), "PE", big);
            int rcd = n.Main <= 40 ? 40 : n.Main <= 63 ? 63 : 80, bus = 0;
            for (int f = 0; f < 3; f++)
            {
                // ПЗВ і дифавтомати стоять поруч під однією гребінкою, за ними автомати – своя гребінка після кожного ПЗВ.
                string from = srcL ?? (f < outs.Length ? $"m{(sub ? main : volt).Id}:{outs[f]}" : null); var feeds = n.Lines.Where(l => l.Phase == f && l.Feeder).ToList(); var dry = n.Lines.Where(l => l.Phase == f && !l.Wet && !l.Feeder).ToList();
                var wet = n.Lines.Where(l => l.Phase == f && l.Wet).ToList(); Mod prev = null;
                // Інші щити живляться повз ПЗВ цього щита: у них свої.
                foreach (var l in feeds) { var m = Put("cb", l.Breaker, l, f); if (Near(prev, m)) C(prev, m, "1", "L"); else W(from, $"m{m.Id}:1", "L", big); from = $"m{m.Id}:1"; prev = m; Cable(l, $"m{m.Id}:2", () => Hole("N0")); }
                int groups = (dry.Count + 3) / 4; if (groups + wet.Count == 0) continue; Row0(2 * (groups + wet.Count));
                var heads = Enumerable.Range(0, groups).Select(i => Put("rcd", rcd, null, f)).ToList(); var diffs = wet.Select(l => Put(Net.Bath(l) ? "arc" : "rcbo", l.Breaker, l, f)).ToList(); prev = null;
                foreach (var m in heads.Concat(diffs)) { if (Near(prev, m)) { C(prev, m, "1", "L"); C(prev, m, "N", "N"); } else { W(from, $"m{m.Id}:1", "L", big); W(Hole("N0"), $"m{m.Id}:N", "N", big); } from = $"m{m.Id}:1"; prev = m; }
                for (int i = 0; i < wet.Count; i++) { string nn = $"m{diffs[i].Id}:N2"; Cable(wet[i], $"m{diffs[i].Id}:2", () => nn); }
                for (int i = 0; i < groups; i++)
                {
                    var r = heads[i]; string nb = "N" + ++bus, chain = $"m{r.Id}:2"; W($"m{r.Id}:N2", Hole(nb), "N", big); var mine = dry.Skip(4 * i).Take(4).ToList(); Row0(mine.Count); prev = null;
                    foreach (var l in mine) { var m = Put("cb", l.Breaker, l, f); if (Near(prev, m)) C(prev, m, "1", "L"); else W(chain, $"m{m.Id}:1", "L", big); chain = $"m{m.Id}:1"; prev = m; Cable(l, $"m{m.Id}:2", () => Hole(nb)); }
                }
            }
            void Cable(Line l, string to, Func<string> zero) { foreach (var c in Cables(l)) { W(c + ":L", to, "L", c[0] == 'd' ? l.Thin : l.Section); W(c + ":N", zero(), "N", c[0] == 'd' ? l.Thin : l.Section); W(c + ":PE", Hole("PE"), "PE", c[0] == 'd' ? l.Thin : l.Section); } }
            foreach (var w in s.Wires.Where(w => w.A.StartsWith("c:") || w.A.StartsWith("d:") || w.A.StartsWith("in:") || w.A.StartsWith("x:") || w.B == "e:loop:PE")) w.Flex = false;
            int used = s.Mods.Sum(m => m.K.W); s.Rails = Math.Max(was.Rails, Math.Max(rail + 1, (int)Math.Ceiling(used * 1.2 / s.Per))); return s;
        }
        /// Кабелі лінії, що заходять у щит: зазвичай один, у спільній групі можуть бути два.
        public static IEnumerable<string> Cables(Line l) { yield return "c:" + l.Key; if (l.Mix && l.Join == "term") yield return "d:" + l.Key; }

        // MARK: хто чим живиться

        Dictionary<string, List<(string to, int mod)>> Graph(string pole, bool apart = false)
        {
            var g = new Dictionary<string, List<(string, int)>>(); void E(string a, string b, int m) { if (!g.TryGetValue(a, out var l)) g[a] = l = new List<(string, int)>(); l.Add((b, m)); }
            foreach (var w in Spec.Wires.Where(w => w.Pole == pole)) { string a = Strip(w.A), b = Strip(w.B); E(a, b, 0); E(b, a, 0); }
            foreach (var m in Spec.Mods.Where(m => !apart || !m.K.Selects)) foreach (var (a, b) in m.K.Links) if (m.K.Terms.First(t => t.Id == a).Pole == pole) { E($"m{m.Id}:{a}", $"m{m.Id}:{b}", m.Id); E($"m{m.Id}:{b}", $"m{m.Id}:{a}", m.Id); }
            return g;
        }
        /// Шлях від вузла до вводу: модулі, які пройдено; null – живлення немає.
        static List<int> Path(Dictionary<string, List<(string to, int mod)>> g, string from, string goal, out string end)
        {
            end = null; var prev = new Dictionary<string, (string n, int m)> { [from] = (null, 0) }; var q = new Queue<string>(); q.Enqueue(from);
            while (q.Count > 0)
            {
                var a = q.Dequeue(); if (a.StartsWith(goal)) { end = a; var o = new List<int>(); for (var x = a; prev[x].n != null; x = prev[x].n) if (prev[x].m != 0) o.Add(prev[x].m); o.Reverse(); return o; }
                if (g.TryGetValue(a, out var l)) foreach (var (to, m) in l) if (!prev.ContainsKey(to)) { prev[to] = (a, m); q.Enqueue(to); }
            }
            return null;
        }
        Mod M(int id) => Spec.Mods.FirstOrDefault(m => m.Id == id);

        public void Trace()
        {
            var gl = Graph("L"); var gn = Graph("N"); var gp = Graph("PE"); Feeds.Clear();
            foreach (var l in node.Lines)
            {
                var f = new Feed { L = true, N = true, PE = true }; Feeds[l.Key] = f;
                foreach (var c in Cables(l))
                {
                    var p = Path(gl, c + ":L", "in:L", out var e); if (p == null) f.L = false; else { f.Phase = e.Length > 4 ? e[4] - '1' : 0; f.Breaker = p.Select(M).FirstOrDefault(m => m != null && m.K.Breaks && !m.Kind.StartsWith("main")); f.Rcd = p.Select(M).FirstOrDefault(m => m?.K.Rcd == true)?.Id ?? 0; }
                    var n = Path(gn, c + ":N", "in:N", out _); if (n == null) f.N = false; else { int r = n.Select(M).FirstOrDefault(m => m?.K.Rcd == true)?.Id ?? 0; f.NRcd = f.NRcd != 0 && f.NRcd != r ? -1 : r; }
                    if (Path(gp, c + ":PE", "in:PE", out _) == null) f.PE = false;
                }
            }
        }

        /// Який автомат стоїть перед кожною клемою: за ним звіряємо переріз проводів.
        Dictionary<string, int> Guards()
        {
            var g = Graph("L"); var o = new Dictionary<string, int>(); var q = new Queue<string>(); foreach (var s in g.Keys.Where(k => k.StartsWith("in:")).ToList()) { o[s] = 0; q.Enqueue(s); }
            while (q.Count > 0) { var a = q.Dequeue(); foreach (var (to, m) in g[a]) if (!o.ContainsKey(to)) { var mod = M(m); o[to] = mod != null && mod.K.Breaks ? mod.A : o[a]; q.Enqueue(to); } }
            return o;
        }
        public string NameOf(Mod m)
        {
            var l = node.Lines.FirstOrDefault(x => x.Key == m.Line); if (l != null) return $"{m.K.Name} «{l.Name}»"; var same = Spec.Mods.Where(x => x.Kind == m.Kind && !node.Lines.Any(q => q.Key == x.Line)).OrderBy(x => x.Id).ToList();
            return m.Kind == "rcd" ? "ПЗВ " + (same.IndexOf(m) + 1) : same.Count > 1 ? $"{m.K.Name} {same.IndexOf(m) + 1}" : m.K.Name;
        }
        int? No(string key) => node.Lines.FirstOrDefault(x => x.Key == key)?.No;
        public string Code(string n) => node.Ports.FirstOrDefault(p => n.StartsWith(p.Key + ":")) is Port p0 ? p0.Name + (p0.Cores.Length > 1 ? ":" + n.Substring(n.LastIndexOf(':') + 1) : "") : Code(Spec, No, n);
        /// Коротка назва модуля: «Автомат № 4», «ПЗВ 1», «Реле напруги».
        public static string Short(BoardSpec s, Func<string, int?> no, Mod m)
        {
            if (no(m.Line) is int l) return $"{m.K.Short} № {l}"; var same = s.Mods.Where(x => x.Kind == m.Kind && no(x.Line) == null).OrderBy(x => x.Id).ToList(); int k = same.FindIndex(x => x.Id == m.Id) + 1; return m.Kind == "rcd" || same.Count > 1 ? m.K.Short + " " + k : m.K.Short;
        }
        /// Коротка адреса клеми для списків і документів: «N:3», «ПЗВ 1:2», «Автомат № 4:2», «Кабель 4:L».
        public static string Code(BoardSpec s, Func<string, int?> no, string n)
        {
            if (ModOf(n) != 0) { var m = s.Mods.FirstOrDefault(q => q.Id == ModOf(n)); return m == null ? n : Short(s, no, m) + ":" + TermName(m, TermOf(n)); }
            int i = n.LastIndexOf(':'); string e = n.Substring(i + 1); if (n.StartsWith("b:")) { var b = n.Substring(2, i - 2); return (b == "N0" ? "N" : b) + ":" + (int.Parse(e) + 1); }
            if (n.StartsWith("e:")) return BoardSpec.Earthing.FirstOrDefault(q => q.id == n.Substring(2, i - 2)).name ?? "Заземлення";
            if (n.StartsWith("x:")) return (n.StartsWith("x:gen") ? "Генератор" : n.StartsWith("x:inv") ? "До інвертора" : n.StartsWith("x:out") ? "Від інвертора" : n.StartsWith("x:tv") ? "Телебачення" : "Інтернет") + ":" + e; if (n.StartsWith("s:")) return "Слабкострумовий кабель:" + e;
            return n.StartsWith("in:") ? "Ввід:" + e : $"Кабель {no(n.Substring(2, i - 2))}{(n[0] == 'd' ? " до світла" : "")}:{e}";
        }
        /// Напис на клемі; коли однакові зверху й знизу – ще й бік.
        public static string TermName(Mod m, string term) { var t = m.K.Terms.FirstOrDefault(q => q.Id == term); return t == null ? term : m.K.Terms.Count(q => q.Label == t.Label) > 1 ? t.Label + (t.Top ? " вгорі" : " внизу") : t.Label; }

        public void Check()
        {
            Problems.Clear(); void P(string t, string what = null) => Problems.Add((t, what)); if (node.Res && net.Backed != null) foreach (var t in net.Backed.Notes(net.Set)) P(t); if (node.Lines.Count == 0 && !node.Low) return; if (node.Res) CheckReserve((t, w) => P(t, w)); if (node.Low) CheckLow((t, w) => P(t, w));
            foreach (var l in node.Lines)
            {
                var f = Feeds[l.Key]; string k = "k:" + l.Key; var miss = new[] { f.L ? null : "фаза", f.N ? null : "нуль", f.PE ? null : "земля" }.Where(x => x != null).ToArray();
                if (miss.Length > 0) P($"{l.Name}: не під'єднано: {string.Join(", ", miss)}.", k);
                if (f.L && f.Breaker == null) P($"{l.Name}: лінія йде без свого автомата.", k);
                if (f.Breaker != null) { if (l.I > f.Breaker.A + 0.01) P($"{l.Name}: струм {Net.Am(l.I)} більший за автомат {f.Breaker.A} А.", "m" + f.Breaker.Id); if (Ampacity(l) < f.Breaker.A) P($"{l.Name}: кабель {Net.Mm(l.Section)} затонкий для автомата {f.Breaker.A} А.", "m" + f.Breaker.Id); }
                if (f.L && f.Rcd == 0 && !l.Lit && !l.Feeder) P($"{l.Name}: розетки без ПЗВ, захисту від ураження струмом немає.", k);
                if (f.L && f.Breaker != null && Net.Bath(l) && f.Breaker.Kind != "arc" && f.Breaker.Kind != "afdd") P($"{l.Name}: розетка у ванній, а захисту від дугового пробою немає ({Norm.Dbn}, п. 7.25). Постав «АВДТ+ПВДП».", k);
                if (f.L && f.N && f.Rcd != f.NRcd) P($"{l.Name}: нуль сидить не на шині свого ПЗВ. Воно вимикатиметься без причини.", k);
            }
            foreach (var q in Enumerable.Range(0, Buses).Select(i => "N" + i).Concat(new[] { "PE" })) { int have = Spec.HolesOf(q), taken = Spec.Wires.SelectMany(w => new[] { w.A, w.B }).Count(n => n.StartsWith("b:" + q + ":")); if (taken >= have && node.Lines.Any(l => Feeds.TryGetValue(l.Key, out var f) && (q == "PE" ? !f.PE : !f.N))) P($"Шина {(q == "N0" ? "N" : q)} заповнена: усі {have} отворів зайнято. Візьми довшу."); }
            var main = Spec.Mods.FirstOrDefault(m => m.Kind.StartsWith("main")); if (node.Low) { } else if (main == null) P("У щиті немає ввідного автомата.");
            else foreach (var m in Spec.Mods.Where(m => m.Kind == "rcd" || m.Kind == "rcd4" || m.Kind.StartsWith("volt") || m.K.Selects)) if (m.A < main.A) P($"{NameOf(m)} на {m.A} А слабше за ввідний автомат {main.A} А.", "m" + m.Id);
            var used = new HashSet<string>(Spec.Wires.SelectMany(w => new[] { w.A, w.B }));
            foreach (var m in Spec.Mods.Where(m => !(m.K.Serves && m.Line == "") && !m.K.Spread)) { var e = m.K.Terms.Where(t => m.K.Must(t) && !used.Contains($"m{m.Id}:{t.Id}")).Select(t => t.Label).ToArray(); if (e.Length > 0) P($"{NameOf(m)}: порожні клеми {string.Join(", ", e)}.", "m" + m.Id); }
            foreach (var n in Spec.Wires.SelectMany(w => new[] { w.A, w.B }).Distinct().Where(n => ModOf(n) != 0 && Spec.Load(n) > Spec.Limit(n))) { var m = M(ModOf(n)); if (m != null) P($"{NameOf(m)}: на клемі {m.K.Terms.First(t => t.Id == TermOf(n)).Label} більше проводів, ніж вона вміщує.", "m" + m.Id); }
            var gd = Guards(); foreach (var w in Spec.Wires.Where(w => !w.Comb && w.Pole == "L" && !w.A.StartsWith("in:") && !w.B.StartsWith("in:") && ModOf(w.A) != 0 && ModOf(w.B) != 0)) { int a = Math.Min(gd.TryGetValue(w.A, out var x) ? x : 0, gd.TryGetValue(w.B, out var y) ? y : 0); if (a > Ampacity(w.S)) P($"Провід {Net.Mm(w.S)} у щиті затонкий: перед ним автомат {a} А.", "w" + w.Id); }
            var earth = Graph("PE"); foreach (var e in Spec.EarthKeys) if (Path(earth, $"e:{e}:PE", "in:PE", out _) == null) P($"{BoardSpec.Earthing.First(q => q.id == e).name}: немає проводу до шини PE{(e == "body" && Spec.Mat == "metal" ? ". Металевий корпус має бути заземлений" : "")}."); if (Spec.Mat == "metal" && !Spec.EarthKeys.Contains("body")) P("Металевий корпус щита не заземлено.");
            if (Spec.Depth < 95) P($"Глибина щита {Spec.Depth} мм замала: модулям і проводам треба близько 95 мм."); if (Spec.Mount == "in" && Spec.Depth > Spec.WallT - 20) P($"Вбудований щит {Spec.Depth} мм не ввійде в стіну {Spec.WallT} мм.");
            int busy = Spec.Mods.Sum(m => m.K.W), all = Spec.Rails * Spec.Per; if (busy > all * 0.85) P($"Запасу майже немає: зайнято {busy} з {all} модулів.");
        }
    }
}
