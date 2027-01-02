using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Skan3D
{
    /// Повторний імпорт будинку: кімнати й меблі – з нового файлу, електрика – з проєкту, де вона вже є.
    partial class RoomPage
    {
        static P2 Mid0(DraftRoom r) => new P2(Enumerable.Range(0, r.N).Average(i => r.P(i).X), Enumerable.Range(0, r.N).Average(i => r.P(i).Y)); static bool Alike(DraftRoom a, DraftRoom b) => a.Floor == b.Floor && Math.Abs(a.Area - b.Area) <= 0.08 * b.Area + 0.1;
        /// Зсув, за якого найбільше кімнат одного плану лягає на кімнати іншого, і скільки їх.
        static (P2 shift, int same) Align(List<DraftRoom> a, List<DraftRoom> b)
        {
            var all = a.SelectMany(x => b.Where(y => Alike(x, y)).Select(y => Mid0(y) - Mid0(x))).ToList(); var best = new List<P2>(); foreach (var d in all) { var same = all.Where(q => (q - d).Length < 0.25).ToList(); if (same.Count > best.Count) best = same; } return best.Count == 0 ? (new P2(), 0) : (new P2(best.Average(q => q.X), best.Average(q => q.Y)), best.Count);
        }
        static bool Wired(Project p) => p.Rooms.Any(r => r.Marks.Any(m => m.Kind == "Щит" || Kind.Of(m.Kind).Name == "Розетка"));
        /// Проєкт із такими самими кімнатами, у якому вже є розетки чи щит; null – такого немає.
        public Project Twin0(House h) { if (h.Shell) return null; return projects.Where(p => p.Set?.Plan != null && Wired(p)).Select(p => (p, n: Align(h.Plan.Rooms, p.Set.Plan.Rooms).same)).Where(q => q.n >= 2 && q.n * 2 >= h.Plan.Rooms.Count).OrderByDescending(q => q.n).ThenByDescending(q => q.p.Changed).Select(q => q.p).FirstOrDefault(); }
        static string Wealth(Project p) { var m = p.Rooms.SelectMany(r => r.Marks).ToList(); int S(Func<Mark, bool> f) => m.Count(f); var o = new List<string>(); void A(string n, int k) { if (k > 0) o.Add(n + " – " + k); } A("розеток", S(x => Kind.Of(x.Kind).Name == "Розетка")); A("вимикачів", S(x => x.Kind == "Вимикач")); A("світильників", S(x => x.Kind == "Світильник" || x.Kind == "Вивід світла")); A("щитів", S(x => x.Kind == "Щит")); return string.Join(", ", o); }
        /// Чого з електрики немає у файлі: кажемо прямо, щоб порожній план не здавався помилкою.
        public static string Missing(House h) { bool Any(string k) => h.Marks.Any(m => m.note.Contains("\"" + k + "\"")); bool light = Any("Світильник") || Any("Вивід світла"); var no = new List<string>(); if (!Any("Розетка")) no.Add("розеток"); if (!Any("Щит")) no.Add("щита"); if (!Any("Вимикач")) no.Add("вимикачів"); return no.Count == 0 ? null : light ? "З електрики у файлі є світло, але немає " + string.Join(", ", no) + "." : "У файлі немає " + string.Join(", ", no) + "."; }

        /// Складає проєкт: геометрія й меблі з h, електрика з from. Повертає, скільки точок стало на місце і скільки не знайшло своєї стіни.
        public (int put, int lost) Build(string key, House h, Project from)
        {
            var old = from.Set.Plan.Copy(); var (shift, _) = Align(h.Plan.Rooms, old.Rooms); string text = Net.Text(from.Set); var back = new P2(-shift.X, -shift.Y); var pairs = new List<(DraftRoom now, DraftRoom was)>(); var free = old.Rooms.Where(r => r.Dir != "").ToList();
            foreach (var a in h.Plan.Rooms) { var b = free.Where(q => q.Floor == a.Floor && Math.Abs(q.Area - a.Area) < 0.3 * q.Area + 0.3 && (Mid0(a) + shift - Mid0(q)).Length < 0.6).OrderBy(q => (Mid0(a) + shift - Mid0(q)).Length).FirstOrDefault(); if (b == null) continue; free.Remove(b); pairs.Add((a, b)); if (b.Name != "") a.Name = b.Name; }
            // Кімнати, яких у файлі немає (балкон, домальоване приміщення), лишаються, якщо їхнє місце вільне.
            foreach (var b in free) { var c = Mid0(b) + back; if (h.Plan.Rooms.Any(a => a.Floor == b.Floor && a.Inside(c))) continue; var was = old.Rooms.First(q => q.Id == b.Id); string dir = b.Dir; var add = old.Copy().Rooms.First(q => q.Id == b.Id); add.Id = h.Plan.Next(); add.Source = 0; add.Pose = null; foreach (var e in add.Holes) e.Id = h.Plan.Next(); add.Move(back); h.Plan.Rooms.Add(add); pairs.Add((add, was)); } h.Plan.Pair();
            var src = pairs.ToDictionary(q => q.now.Id, q => from.Rooms.FirstOrDefault(r => Path.GetFileName(r.Folder) == q.was.Dir)); h.Marks.Clear(); if (src.Values.Any(r => r != null && r.Down.Any(d => d.Kind == "heat"))) h.Zoned.Clear();
            Build(key, h); int put = 0, lost = 0; var heights = new Dictionary<string, double>(); var dirs = new List<(string was, string now)>(); var olds = Net.Parse(text);
            foreach (var (now, _) in pairs)
            {
                var s = src[now.Id]; var folder = Path.Combine(Folder, now.Dir); if (s == null || !Directory.Exists(folder)) continue; var r = Room.Load(folder); string sd = Path.GetFileName(s.Folder); dirs.Add((sd, now.Dir)); P2 Over(P2 p) => Forth(r, s.Back(p) + back);
                var map = new Dictionary<int, (Wall w, bool good)>(); foreach (var w in s.Walls.Where(w => w.Real && w.Length > 0.01)) { P2 a = Over(w.A), b = Over(w.B), u = (b - a).Unit, c = (a + b) * 0.5; var t = r.Walls.Where(x => x.Real && x.Length > 0.01).Select(x => { var v = (x.B - x.A).Unit; double at = Math.Max(0, Math.Min(x.Length, (c - x.A).Dot(v))); return (x, d: (x.A + v * at - c).Length + (v.Dot(u) > 0.97 ? 0 : 5)); }).OrderBy(q => q.d).FirstOrDefault(); if (t.x == null) continue; map[w.Id] = (t.x, t.d < 0.35); if (t.d < 0.35) { t.x.Stuff = w.Stuff; t.x.Bearing = w.Bearing; t.x.Tile |= w.Tile; if (olds.Heights.TryGetValue(sd + "|" + w.Id, out var high)) heights[now.Dir + "|" + t.x.Id] = high; } }
                r.Marks.Clear(); var box = s.Box(); var to = r.Box(); foreach (var m0 in s.Marks)
                {
                    var m = m0.Copy(); m.Id = m0.Id; if (m.Wall < 0) { var p = Over(box.lo + new P2(m.X * box.size.X, m.Y * box.size.Y)); m.X = Math.Round(Math.Max(0, Math.Min(1, (p.X - to.lo.X) / to.size.X)), 4); m.Y = Math.Round(Math.Max(0, Math.Min(1, (p.Y - to.lo.Y) / to.size.Y)), 4); }
                    else { if (!map.TryGetValue(m.Wall, out var q)) { lost++; continue; } var w = s.Walls.First(x => x.Id == m.Wall); var p = Over(w.A + (w.B - w.A).Unit * (m.X * w.K)); double t = (p - q.w.A).Dot((q.w.B - q.w.A).Unit); if (!q.good || t < -0.3 || t > q.w.Length + 0.3) lost++; m.Wall = q.w.Id; m.X = Math.Round(Math.Max(0, Math.Min(q.w.Length, t)) / q.w.K, 4); m.Y = Math.Round(m.Y * s.Hk / r.Hk, 4); }
                    r.Marks.Add(m); put++;
                }
                r.Ceil = s.Ceil; r.Drop = s.Drop; r.Feed = s.Feed; r.Wet = s.Wet; if (r.Cover == "") r.Cover = s.Cover; var tiles = r.Down.Where(p => p.Kind == "tile").ToList(); var heat = r.Down.Where(p => p.Kind == "heat").ToList(); r.Up = s.Up.Select(p => p.Copy()).ToList(); r.Down = s.Down.Where(p => tiles.Count == 0 && r.Cover != "tile" || p.Kind != "tile").Select(p => p.Copy()).ToList(); int id = r.Down.Select(p => p.Id).DefaultIfEmpty(0).Max(); foreach (var p in tiles.Concat(r.Down.Any(d => d.Kind == "heat") ? new List<Piece>() : heat)) { p.Id = ++id; r.Down.Add(p); } r.Save();
            }
            // Умови мережі, щит, групи й траси посилаються на теки кімнат: міняємо старі на нові.
            for (int i = 0; i < dirs.Count; i++) text = Regex.Replace(text, Regex.Escape(dirs[i].was) + @"(?!\d)", "\u0001" + i + "\u0002"); for (int i = 0; i < dirs.Count; i++) text = text.Replace("\u0001" + i + "\u0002", dirs[i].now); var fresh = Net.Parse(text); fresh.Plan = set.Plan; fresh.Title = set.Title; fresh.Heights = heights; Settings(() => set = fresh); Reload0(Path.Combine(Folder, h.Plan.Rooms.OrderBy(r => r.Floor < 1 ? 99 : r.Floor).First().Dir)); GoProject(key); Recalc(); Remember(); if (h.Model != null) WantPlan?.Invoke(); else WantDraw?.Invoke();
            Say?.Invoke($"Будинок прийнято: кімнат {h.Plan.Rooms.Count}, меблів {h.Plan.Rooms.Sum(r => r.Things.Count)}. Електрика з проєкту «{from.Title}»: точок {put}, груп {net?.Lines.Count ?? 0}{(lost > 0 ? $". Перевір {lost}: їхніх стін у новому файлі немає" : "")}"); return (put, lost);
        }
    }
}
