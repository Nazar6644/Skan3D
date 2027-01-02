using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Skan3D
{
    /// Проєкт: одна адреса, її кімнати, щити й документи. Кімната без проєкту – сама собі проєкт.
    class Project
    {
        /// Name порожня, коли це одна кімната, яку ще нікуди не віднесли.
        public string Key, Name = ""; public List<Room> Rooms = new List<Room>(); public NetSettings Set; public DateTime Changed;
        public string Title => Name != "" ? Name : Rooms.Count > 0 ? Rooms[0].Title : "Без назви";
        public double Area => Rooms.Sum(r => r.Area);
        public static string KeyOf(Room r) => string.IsNullOrEmpty(r.Object) ? "r:" + r.Folder : "o:" + Client.Safe(r.Object).ToLowerInvariant();
        public static readonly (string id, string name)[] Types = { ("flat", "Квартира"), ("house", "Будинок") };
        public static string TypeName(string t) => Types.FirstOrDefault(x => x.id == t).name ?? "Квартира";
        string FileIn(string root) => Name != "" ? Net.FileOf(root, Name) : Path.Combine(Rooms[0].Folder, "elektryka.json");
        public void Save(string root) => Put(FileIn(root), Set);
        static void Put(string file, NetSettings s) { var t = file + ".part"; File.WriteAllText(t, Net.Text(s), System.Text.Encoding.UTF8); if (File.Exists(file)) File.Delete(file); File.Move(t, file); }

        /// Усі проєкти теки: за назвою об'єкта в кімнатах і за збереженими порожніми проєктами.
        public static List<Project> All(string root, IEnumerable<Room> rooms)
        {
            var o = new Dictionary<string, Project>(); DateTime At(string f) { try { return File.Exists(f) ? File.GetLastWriteTime(f) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } }
            foreach (var r in rooms)
            {
                var k = KeyOf(r); if (!o.TryGetValue(k, out var p)) o[k] = p = new Project { Key = k, Name = r.Object ?? "" }; p.Rooms.Add(r);
                foreach (var t in new[] { r.Created, At(Path.Combine(r.Folder, "pravky.json")) }) if (t > p.Changed) p.Changed = t;
            }
            if (Directory.Exists(root)) foreach (var f in Directory.GetFiles(root, "elektryka *.json"))
                {
                    string name = Path.GetFileNameWithoutExtension(f).Substring(10), k = "o:" + name.ToLowerInvariant(); if (o.ContainsKey(k)) continue; var s = Net.Read(f); if (s != null && s.Title != "") o[k] = new Project { Key = k, Name = s.Title, Set = s, Changed = At(f) };
                }
            foreach (var p in o.Values) { var f = p.FileIn(root); if (p.Set == null) p.Set = Net.Read(f) ?? new NetSettings(); var t = At(f); if (t > p.Changed) p.Changed = t; p.Rooms = p.Rooms.OrderBy(r => r.Floor).ThenBy(r => r.Created).ToList(); }
            return o.Values.ToList();
        }

        /// Створює порожній проєкт; null – така назва вже є.
        public static Project New(string root, string name, string type, string client, string address)
        {
            name = name.Trim(); if (name == "" || File.Exists(Net.FileOf(root, name))) return null; Directory.CreateDirectory(root);
            var p = new Project { Key = "o:" + Client.Safe(name).ToLowerInvariant(), Name = name, Set = new NetSettings { Title = name, Type = type, Client = client.Trim(), Address = address.Trim() }, Changed = DateTime.Now }; p.Save(root); return p;
        }

        /// Нова назва: переїжджають і кімнати, і розрахунок. false – назву вже зайнято.
        public bool Rename(string root, string name)
        {
            name = name.Trim(); if (name == "") return false; if (name == Name) return true; string was = Rooms.Count > 0 || Name != "" ? FileIn(root) : null, now = Net.FileOf(root, name);
            bool same = string.Equals(was, now, StringComparison.OrdinalIgnoreCase); if (!same && File.Exists(now)) return false;
            Set.Title = name; Put(now, Set); foreach (var r in Rooms) r.Edit(() => r.Object = name); if (!same && Name != "" && File.Exists(was)) { File.Delete(was); if (File.Exists(Whole.Of(was))) { if (File.Exists(Whole.Of(now))) File.Delete(Whole.Of(now)); File.Move(Whole.Of(was), Whole.Of(now)); } Work.Rename(root, Name, name); } Name = name; Key = "o:" + Client.Safe(name).ToLowerInvariant(); return true;
        }

        /// Переносить кімнату в інший проєкт разом із її групами, назвами й зібраним щитом. to = null – зробити окремим проєктом.
        public static void Move(string root, Room r, Project from, Project to)
        {
            if (to != null && to.Key == from.Key) return; bool solo = from.Rooms.Count <= 1;
            var was0 = new Project { Key = from.Key, Name = from.Name, Rooms = from.Rooms.ToList(), Set = from.Set }; var now0 = new Project { Name = to?.Name ?? "", Rooms = new List<Room> { r }, Set = to?.Set }; // Ключі ліній мають бути нового зразка, інакше щит втратить проводи.
            if (!from.Set.Keyed) new Net(from.Rooms, from.Set); if (to != null && to.Rooms.Count > 0 && !to.Set.Keyed) new Net(to.Rooms, to.Set);
            var src = Net.Parse(Net.Text(from.Set)); var dst = to?.Set ?? new NetSettings { Type = from.Set.Type, Phases = src.Phases, Limit = src.Limit, Together = src.Together, Way = src.Way, Topo = src.Topo }; dst.Keyed = true;
            bool blank = dst.Groups.Count == 0 && dst.Names.Count == 0 && dst.Panels.Count == 0 && !dst.Board.Manual && (to == null || to.Rooms.Count == 0);
            if (solo && blank) { src.Title = dst.Title; src.Type = to == null ? src.Type : dst.Type; src.Client = dst.Client; src.Address = dst.Address; r.Edit(() => r.Object = to?.Name ?? ""); Finish(src); Work.Carry(root, was0, now0, Path.GetFileName(r.Folder), k => k); return; }
            string dir = Path.GetFileName(r.Folder); var groups = new Dictionary<int, int>(); int top = dst.Groups.Select(g => g.Id).Concat((to?.Rooms ?? new List<Room>()).SelectMany(x => x.Marks).Select(m => m.Group)).DefaultIfEmpty(0).Max();
            foreach (int id in r.Marks.Select(m => m.Group).Where(g => g > 0).Distinct()) { var d = src.Groups.FirstOrDefault(g => g.Id == id); if (d == null) continue; groups[id] = ++top; dst.Groups.Add(new GroupDef { Id = top, Name = d.Name, Color = d.Color, Breaker = d.Breaker, Join = d.Join, Light = d.Light }); dst.Named = true; }
            // Щити йдуть за кімнатою, лише коли вона була в проєкті сама: інакше вони спільні.
            var panels = new Dictionary<int, int>(); if (solo) { int p = Math.Max(0, dst.Panels.Select(x => x.Id).DefaultIfEmpty(0).Max()); bool any = r.Marks.Any(m => m.Kind == "Щит"), taken = to != null && (to.Set.Board.Manual || to.Rooms.Any(x => x.Marks.Any(m => m.Kind == "Щит"))); if (any || src.Board.Manual) panels[0] = taken ? ++p : 0; foreach (var x in src.Panels) panels[x.Id] = ++p; }
            string Key(string k)
            {
                int n; if (k.StartsWith("g") && int.TryParse(k.Substring(1), out n) && groups.TryGetValue(n, out var g)) return "g" + g; if (k.StartsWith("p") && int.TryParse(k.Substring(1), out n) && panels.TryGetValue(n, out var p)) return "p" + p; if (k.StartsWith("light|") && int.TryParse(k.Substring(6), out n) && panels.TryGetValue(n, out p)) return "light|" + p; return k;
            }
            foreach (var n in src.Names) if (n.Key.Contains("|" + dir + "|") || solo && Key(n.Key) != n.Key) dst.Names[Key(n.Key)] = n.Value;
            if (solo)
            {
                foreach (var b in src.Boards) NetSettings.Rekey(b, Key); foreach (var w in src.Where) if (panels.TryGetValue(w.Value, out var at)) dst.Where[Key(w.Key)] = at;
                if (panels.TryGetValue(0, out var m0)) { if (m0 == 0) { dst.Board = src.Board; dst.Main = src.Main; } else dst.Panels.Add(new PanelDef { Id = m0, Name = "Щит, " + r.Title, Board = src.Board, Plan = r.Marks.Any(m => m.Kind == "Щит") }); }
                foreach (var x in src.Panels.Where(x => x.Kind == "" || !dst.Panels.Any(q => q.Kind == x.Kind)).ToList()) { x.Id = panels[x.Id]; x.Parent = panels.TryGetValue(x.Parent, out var up) ? up : 0; dst.Panels.Add(x); }
            }
            // Накреслена кімната забирає з собою і своє місце на кресленні.
            var drawn = from.Set.Plan?.Rooms.FirstOrDefault(x => x.Dir == dir); if (drawn != null) { from.Set.Plan.Rooms.Remove(drawn); if (dst.Plan == null) dst.Plan = new Draft { Thick = from.Set.Plan.Thick, H = from.Set.Plan.H }; drawn.Id = dst.Plan.Next(); foreach (var h in drawn.Holes) h.Id = dst.Plan.Next(); dst.Plan.Rooms.Add(drawn); }
            foreach (var w in src.Ways.Where(w => w.Key.StartsWith(dir + "|"))) dst.Ways[w.Key] = w.Value; foreach (var w in src.Heights.Where(w => w.Key.StartsWith(dir + "|"))) dst.Heights[w.Key] = w.Value;
            r.Edit(() => { r.Object = to?.Name ?? ""; foreach (var m in r.Marks) { m.Group = groups.TryGetValue(m.Group, out var g) ? g : 0; if (m.Kind == "Щит") m.Panel = panels.TryGetValue(Math.Max(0, m.Panel), out var p) ? p : -1; } }); Finish(dst); Work.Carry(root, was0, now0, dir, Key);
            void Finish(NetSettings s) { if (to != null) { to.Set = s; to.Set.Title = to.Name; to.Rooms.Add(r); to.Save(root); } else Put(Path.Combine(r.Folder, "elektryka.json"), s); from.Rooms.RemoveAll(x => x.Folder == r.Folder); if (from.Name != "") { from.Set.Title = from.Name; from.Save(root); } }
        }
    }
}
