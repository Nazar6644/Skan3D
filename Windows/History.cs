using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Один крок: що змінилося. Ключ частини: set – розрахунок і щити проєкту, інше – тека кімнати.
    class Step { public DateTime At; public string What, Glue; public Dictionary<string, string> Was = new Dictionary<string, string>(), Now = new Dictionary<string, string>(); }

    /// Спільна історія проєкту: план, стіни, групи й щити. Живе на диску, тож переживає перезапуск.
    class History
    {
        public const int Most = 200; public readonly List<Step> Steps = new List<Step>(); public int Pos; public Dictionary<string, string> Marks = new Dictionary<string, string>(); readonly string file; readonly object gate = new object();
        public History(string path) { file = path; }
        public bool CanUndo => Pos > 0; public bool CanRedo => Pos < Steps.Count;
        static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 };
        public static string Hash(string t) { using (var h = SHA1.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(t ?? ""))); }

        /// more – це продовження попередньої дії: одна дія людини часто міняє і кімнату, і розрахунок.
        public void Push(string key, string was, string now, string what, bool more, string glue = null)
        {
            if (was == now) return; if (Pos < Steps.Count) { Steps.RemoveRange(Pos, Steps.Count - Pos); more = false; } var last = Steps.LastOrDefault();
            if (last != null && (more || glue != null && last.Glue == glue && (DateTime.Now - last.At).TotalSeconds < 1.5)) { if (!last.Was.ContainsKey(key)) last.Was[key] = was; last.Now[key] = now; last.At = DateTime.Now; if (glue == null && last.What == "Зміна") last.What = what; return; }
            var s = new Step { At = DateTime.Now, What = what, Glue = glue }; s.Was[key] = was; s.Now[key] = now; Steps.Add(s); if (Steps.Count > Most) Steps.RemoveAt(0); Pos = Steps.Count;
        }

        // MARK: диск

        /// Однакові тексти пишуться раз: більшість кроків відрізняється від сусіднього кількома словами.
        public void Save(bool wait = false)
        {
            if (file == null) return; var texts = new List<string>(); var at = new Dictionary<string, int>(); int T(string t) { if (!at.TryGetValue(t, out var i)) { at[t] = i = texts.Count; texts.Add(t); } return i; } Dictionary<string, object> D(Dictionary<string, string> d) => d.ToDictionary(x => x.Key, x => (object)T(x.Value));
            var steps = Steps.Select(s => new Dictionary<string, object> { ["at"] = s.At.Ticks.ToString(), ["what"] = s.What, ["was"] = D(s.Was), ["now"] = D(s.Now) }).ToList(); var o = new Dictionary<string, object> { ["pos"] = Pos, ["marks"] = new Dictionary<string, string>(Marks), ["steps"] = steps, ["texts"] = texts };
            int mine = ++order; if (wait) Write(o, mine); else System.Threading.Tasks.Task.Run(() => Write(o, mine));
        }
        int order, done;
        void Write(Dictionary<string, object> o, int mine)
        {
            lock (gate) { if (mine < done) return; done = mine; try { Directory.CreateDirectory(Path.GetDirectoryName(file)); var t = file + ".part"; using (var f = File.Create(t)) using (var z = new GZipStream(f, CompressionLevel.Fastest)) { var b = Encoding.UTF8.GetBytes(Js().Serialize(o)); z.Write(b, 0, b.Length); } if (File.Exists(file)) File.Delete(file); File.Move(t, file); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        }
        /// live – нинішній стан частин. Якщо проєкт змінювали повз програму, стара історія зіпсувала б його, тож починаємо нову.
        public static History Load(string path, Dictionary<string, string> live)
        {
            var h = new History(path); if (path == null || !File.Exists(path)) return h;
            try
            {
                Dictionary<string, object> o; using (var f = File.OpenRead(path)) using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var r = new StreamReader(z, Encoding.UTF8)) o = Js().Deserialize<Dictionary<string, object>>(r.ReadToEnd());
                var texts = ((IEnumerable)o["texts"]).Cast<string>().ToList(); var marks = ((Dictionary<string, object>)o["marks"]).ToDictionary(x => x.Key, x => (string)x.Value); Dictionary<string, string> D(object d) => ((Dictionary<string, object>)d).ToDictionary(x => x.Key, x => texts[Convert.ToInt32(x.Value)]);
                foreach (Dictionary<string, object> s in (IEnumerable)o["steps"]) h.Steps.Add(new Step { At = new DateTime(long.Parse((string)s["at"])), What = (string)s["what"], Was = D(s["was"]), Now = D(s["now"]) }); h.Pos = Math.Max(0, Math.Min(h.Steps.Count, Convert.ToInt32(o["pos"])));
                foreach (var k in h.Steps.SelectMany(s => s.Was.Keys).Distinct()) if (live.TryGetValue(k, out var t) && (!marks.TryGetValue(k, out var m) || m != Hash(t))) return new History(path); h.Marks = marks;
            }
            catch (Exception e) when (!(e is OutOfMemoryException)) { return new History(path); }
            return h;
        }

        // MARK: назви кроків

        static string Say(List<string> all) => all.Count == 0 ? "Зміна" : all.Count == 1 ? all[0] : all.Count == 2 ? all[0] + "; " + char.ToLower(all[1][0]) + all[1].Substring(1) : $"{all[0]} і ще {all.Count - 1}";
        /// Різниця двох щитів словами. no – номер лінії за ключем.
        public static List<string> Board(BoardSpec a, BoardSpec b, Func<string, int?> no)
        {
            var o = new List<string>(); string M(BoardSpec s, Mod m) => BoardNet.Short(s, no, m); string C(BoardSpec s, string n) => BoardNet.Code(s, no, n); string W(BoardSpec s, Wire w) => $"{C(s, w.A)} – {C(s, w.B)}"; var am = a.Mods.ToDictionary(m => m.Id); var bm = b.Mods.ToDictionary(m => m.Id);
            foreach (var m in b.Mods.Where(m => !am.ContainsKey(m.Id))) o.Add("Додано: " + M(b, m)); foreach (var m in a.Mods.Where(m => !bm.ContainsKey(m.Id))) o.Add("Прибрано: " + M(a, m)); bool mods = o.Count > 0;
            foreach (var m in b.Mods.Where(m => am.ContainsKey(m.Id))) { var w = am[m.Id]; if (w.Kind != m.Kind || w.A != m.A) o.Add($"Змінено {M(b, m)}: {(w.A != m.A ? $"{w.A} → {m.A} А" : m.K.Name)}"); else if (w.Line != m.Line) o.Add("Інша лінія на автоматі: " + M(b, m)); else if (w.Rail != m.Rail || w.Pos != m.Pos) o.Add("Пересунуто: " + M(b, m)); }
            // Проводи прибраного модуля зникають разом із ним: окремо їх не згадуємо.
            var aw = a.Wires.Where(w => !w.Comb).ToDictionary(w => w.Id); var bw = b.Wires.Where(w => !w.Comb).ToDictionary(w => w.Id); int ca = a.Combs().Count, cb = b.Combs().Count, na = a.Wires.Count(w => w.Comb), nb = b.Wires.Count(w => w.Comb);
            if (!mods) { if (cb > ca) o.Add("Поставлено гребінку"); else if (cb < ca) o.Add("Прибрано гребінку"); else if (na != nb) o.Add("Змінено довжину гребінки"); else foreach (var w in bw.Values.Where(w => !aw.ContainsKey(w.Id))) o.Add("З'єднано " + W(b, w)); if (ca == cb && na == nb) foreach (var w in aw.Values.Where(w => !bw.ContainsKey(w.Id))) o.Add("Від'єднано " + W(a, w)); }
            var ends = bw.Values.Where(w => aw.ContainsKey(w.Id) && (aw[w.Id].A != w.A || aw[w.Id].B != w.B)).ToList(); if (ends.Count == 2) { string Was(Wire w) => aw[w.Id].A != w.A ? aw[w.Id].A : aw[w.Id].B; string Now(Wire w) => aw[w.Id].A != w.A ? w.A : w.B; if (Was(ends[0]) == Now(ends[1]) && Was(ends[1]) == Now(ends[0])) { o.Add($"Поміняно місцями проводи на {C(a, Was(ends[0]))} і {C(a, Now(ends[0]))}"); return o; } }
            foreach (var w in bw.Values.Where(w => aw.ContainsKey(w.Id)))
            {
                var q = aw[w.Id]; if (q.A != w.A || q.B != w.B) o.Add($"Перепідключено {C(a, q.A != w.A ? q.A : q.B)} → {C(b, q.A != w.A ? w.A : w.B)}"); else if (!Same(q.Via, w.Via)) o.Add((w.Via == null ? "Автоматичний шлях: " : "Прокладено провід ") + W(b, w)); else if (q.S != w.S || q.Flex != w.Flex) o.Add("Змінено провід " + W(b, w));
            }
            var xa = a.Exits ?? new Dictionary<string, Exit>(); var xb = b.Exits ?? new Dictionary<string, Exit>(); var side = xb.Keys.Where(k => a.OnTop(k) != b.OnTop(k)).ToList(); string Cab(string k) => k == "in" ? "Ввідний кабель" : "Кабель " + no(k.Substring(2)); if (side.Count == 1) o.Add($"{Cab(side[0])} заходить {(b.OnTop(side[0]) ? "зверху" : "знизу")}"); else if (side.Count > 1 || xa.Count != xb.Count || xb.Any(k => !xa.TryGetValue(k.Key, out var v) || v.X != k.Value.X)) o.Add("Переставлено кабелі щита");
            if (!a.EarthKeys.SequenceEqual(b.EarthKeys)) o.Add("Змінено виходи заземлення");
            foreach (var q in b.Holes ?? new Dictionary<string, int>()) if (a.Holes != null && a.Holes.TryGetValue(q.Key, out var was0) && was0 != q.Value) o.Add($"Шина {(q.Key == "N0" ? "N" : q.Key)}: {q.Value} отворів"); if (a.NAt != b.NAt || a.PeAt != b.PeAt || a.PeFirst != b.PeFirst) o.Add("Переставлено шини N і PE");
            if (a.Rails != b.Rails || a.Per != b.Per || a.Mount != b.Mount || a.Mat != b.Mat || a.Depth != b.Depth || a.WallT != b.WallT || a.Ip != b.Ip) o.Add("Змінено корпус щита"); return o;
        }
        static bool Same(List<double> a, List<double> b) => a == null || b == null ? a == b : a.SequenceEqual(b);
        public static string Settings(NetSettings a, NetSettings b, Func<string, int?> no)
        {
            var o = new List<string>(); foreach (var p in b.Panels.Where(p => !a.Panels.Any(q => q.Id == p.Id))) o.Add("Додано щит «" + p.Name + "»"); foreach (var p in a.Panels.Where(p => !b.Panels.Any(q => q.Id == p.Id))) o.Add("Прибрано щит «" + p.Name + "»");
            void One(BoardSpec x, BoardSpec y, string name) { if (x.Manual && !y.Manual) o.Add("Щит зібрано автоматично"); else if (!x.Manual && y.Manual) o.Add("Щит переведено в ручний"); else foreach (var t in Board(x, y, no)) o.Add(name == "" ? t : name + ". " + t); }
            One(a.Board, b.Board, b.Panels.Count > 0 ? b.Main : ""); foreach (var p in b.Panels) { var q = a.Panels.FirstOrDefault(z => z.Id == p.Id); if (q == null) continue; One(q.Board, p.Board, p.Name); if (q.Name != p.Name) o.Add($"Щит «{q.Name}» тепер «{p.Name}»"); if (q.Parent != p.Parent) o.Add($"Інше живлення щита «{p.Name}»"); if (q.Far != p.Far) o.Add("Змінено довжину кабелю до щита"); } if (a.Main != b.Main) o.Add($"Щит «{a.Main}» тепер «{b.Main}»");
            foreach (var g in b.Groups.Where(g => !a.Groups.Any(q => q.Id == g.Id))) o.Add("Нова група «" + g.Name + "»"); foreach (var g in a.Groups.Where(g => !b.Groups.Any(q => q.Id == g.Id))) o.Add("Прибрано групу «" + g.Name + "»"); var js = Js(); foreach (var g in b.Groups) { var q = a.Groups.FirstOrDefault(z => z.Id == g.Id); if (q != null && js.Serialize(q) != js.Serialize(g)) o.Add("Змінено групу «" + g.Name + "»"); }
            bool D<T>(Dictionary<string, T> x, Dictionary<string, T> y) => x.Count != y.Count || x.Any(k => !y.TryGetValue(k.Key, out var v) || !Equals(v, k.Value)); if (D(a.Names, b.Names)) o.Add("Перейменовано лінію"); if (D(a.Where, b.Where)) o.Add("Лінію передано іншому щиту");
            var jw = Js(); if (jw.Serialize(a.Ways) != jw.Serialize(b.Ways)) o.Add("Змінено трасу кабелю"); if (a.Brand != b.Brand || a.LayAll != b.LayAll || jw.Serialize(a.Cables) != jw.Serialize(b.Cables)) o.Add("Змінено кабель"); if (D(a.Heights, b.Heights)) o.Add("Змінено висоту траси на стіні");
            if (jw.Serialize(a.Plan) != jw.Serialize(b.Plan)) { var x = a.Plan?.Rooms ?? new List<DraftRoom>(); var y = b.Plan?.Rooms ?? new List<DraftRoom>(); var add = y.Where(r => !x.Any(q => q.Id == r.Id)).ToList(); var cut = x.Where(r => !y.Any(q => q.Id == r.Id)).ToList(); var other = y.Where(r => x.FirstOrDefault(q => q.Id == r.Id) is DraftRoom q0 && jw.Serialize(q0) != jw.Serialize(r)).ToList(); o.Add(add.Count > 0 ? "Накреслено: " + add[0].Title : cut.Count > 0 ? "Прибрано: " + cut[0].Title : other.Count == 1 ? "Креслення: " + other[0].Title : "Змінено креслення"); }
            if (a.Title != b.Title || a.Type != b.Type || a.Client != b.Client || a.Address != b.Address) o.Add("Змінено дані проєкту"); if (o.Count == 0) o.Add("Змінено умови мережі"); return Say(o);
        }
        /// Різниця двох станів кімнати.
        public static string RoomDiff(string was, string now, string room)
        {
            var a = Js().Deserialize<Dictionary<string, object>>(was); var b = Js().Deserialize<Dictionary<string, object>>(now); Dictionary<int, Dictionary<string, object>> L(Dictionary<string, object> j) { var d = new Dictionary<int, Dictionary<string, object>>(); foreach (Dictionary<string, object> m in (IEnumerable)j["marks"]) d[Convert.ToInt32(m["id"])] = m; return d; }
            var x = L(a); var y = L(b); string N(Dictionary<string, object> m) { var k = (string)m["kind"]; var l = m["load"] as string; return Kind.Of(k).Name == "Розетка" && !string.IsNullOrEmpty(l) && l != "gen" ? Appliance.Of(l).Name.ToLower() : k.ToLower(); } string Many(List<Dictionary<string, object>> q) => q.Count == 1 ? N(q[0]) : "точок – " + q.Count; var o = new List<string>();
            var add = y.Where(m => !x.ContainsKey(m.Key)).Select(m => m.Value).ToList(); var cut = x.Where(m => !y.ContainsKey(m.Key)).Select(m => m.Value).ToList(); if (add.Count > 0) o.Add("Додано: " + Many(add)); if (cut.Count > 0) o.Add("Прибрано: " + Many(cut));
            bool Diff(Dictionary<string, object> p, Dictionary<string, object> q, IEnumerable<string> keys) => keys.Any(k => !Equals(p.TryGetValue(k, out var u) ? u?.ToString() : null, q.TryGetValue(k, out var v) ? v?.ToString() : null)); var place = new[] { "x", "y", "wall" }; var both = y.Where(m => x.ContainsKey(m.Key)).ToList();
            var moved = both.Where(m => Diff(x[m.Key], m.Value, place)).Select(m => m.Value).ToList(); if (moved.Count > 0) o.Add("Пересунуто: " + Many(moved)); var group = both.Where(m => Diff(x[m.Key], m.Value, new[] { "group" })).Select(m => m.Value).ToList(); if (group.Count > 0) o.Add("Інша група: " + Many(group));
            var other = both.Where(m => Diff(x[m.Key], m.Value, m.Value.Keys.Except(place).Except(new[] { "group" }))).Select(m => m.Value).ToList(); if (other.Count > 0) o.Add("Змінено: " + Many(other));
            var js = Js(); bool Key(string k) => js.Serialize(a.TryGetValue(k, out var u) ? u : null) != js.Serialize(b.TryGetValue(k, out var v) ? v : null); if (Key("tape") || Key("height")) o.Add("Розмір за рулеткою"); if (Key("square")) o.Add("Прямі кути"); if (Key("name")) o.Add("Нова назва кімнати"); if (Key("floor")) o.Add("Інший поверх"); if (Key("feed") || Key("wet")) o.Add("Змінено умови кімнати"); return Say(o) + (room == "" ? "" : ", " + room);
        }
    }
}
