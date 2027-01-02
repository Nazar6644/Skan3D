using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Skan3D
{
    /// Будинок іде в сцену й повертається тим самим: кімнати, отвори, меблі, точки електрики.
    static class SceneTest
    {
        /// Два поверхи, кімната з уступом, меблі й електрика.
        public static (List<Room> rooms, NetSettings set) House0(string dir)
        {
            var root = Path.Combine(dir, "scena"); if (Directory.Exists(root)) Directory.Delete(root, true); Directory.CreateDirectory(root); var d = new Draft(); int no = 0; DraftRoom R(string name, int floor, params double[] p) { var q = new DraftRoom { Id = d.Next(), Name = name, Floor = floor, H = 2.7, At = "2027-01-01T10:00:00", Dir = "s" + ++no, Pts = p.ToList() }; d.Rooms.Add(q); return q; } void Hole(DraftRoom r, int e, double x, double w, double b, double h, string kind) => r.Holes.Add(new DraftHole { Id = d.Next(), Edge = e, X = x, W = w, Bottom = b, H = h, Kind = kind });
            var a = R("Вітальня", 1, 0, 0, 5, 0, 5, 4, 3, 4, 3, 6, 0, 6); var k = R("Кухня", 1, 5.12, 0, 8, 0, 8, 4, 5.12, 4); var s = R("Спальня", 2, 0, 0, 5, 0, 5, 4, 0, 4); Hole(a, 1, 1, 0.9, 0, 2.05, "doors"); Hole(a, 0, 1, 1.5, 0.9, 1.4, "windows"); Hole(a, 5, 2, 1, 0, 2.1, "doors"); Hole(k, 1, 1, 1.2, 0.9, 1.4, "windows"); Hole(s, 0, 1, 1.5, 0.9, 1.4, "windows"); Hole(s, 3, 1, 0.9, 0, 2.05, "doors"); k.Things.Add(new DraftThing { Name = "Холодильник", X = 7.65, Y = 3.65, W = 0.7, D = 0.6, H = 1.9 }); s.Things.Add(new DraftThing { Name = "Ліжко", X = 2.5, Y = 2.5, W = 2, D = 1.6, H = 0.5, Ux = 0.8, Uy = 0.6 });
            d.Pair(); Draft.Sync(root, "Дім", d, new string[0]); var rooms = d.Rooms.Select(r => Room.Load(Path.Combine(root, r.Dir))).ToList(); int id = 1; foreach (var r in rooms) { var ws = r.Walls.Where(w => w.Real).ToList(); if (id == 1) r.Marks.Add(new Mark { Id = id++, Kind = "Щит", Wall = ws[0].Id, X = 0.4, Y = 1.6 }); foreach (var w in ws) r.Marks.Add(new Mark { Id = id++, Kind = "Розетка", Load = "kettle", Places = 2, Wall = w.Id, X = 0.5, Y = 0.3 }); r.Marks.Add(new Mark { Id = id++, Kind = "Світильник", Wall = -1, X = 0.3, Y = 0.3, Count = 2 }); r.Marks.Add(new Mark { Id = id++, Kind = "Вимикач", Wall = ws[1].Id, X = 0.25, Y = 1 }); } return (rooms, new NetSettings { Plan = d });
        }
        static string Sum(IEnumerable<(string name, int floor, double area, int n, int holes, int things)> l) => string.Join("; ", l.OrderBy(r => r.floor).ThenBy(r => r.name).Select(r => $"{r.name} {r.floor} {r.area:0.0} {r.n} {r.holes} {r.things}"));
        static void Same(NetSettings set, List<Room> rooms, House h, string what)
        {
            string was = Sum(set.Plan.Rooms.Select(r => (r.Title, r.Floor, r.Area, r.N, r.Holes.Count, r.Things.Count))), now = Sum(h.Plan.Rooms.Select(r => (r.Title, r.Floor, r.Area, r.N, r.Holes.Count, r.Things.Count))); if (was != now) throw new Exception($"{what}: було {was}; стало {now}"); int marks = rooms.Sum(r => r.Marks.Count); if (h.Marks.Count != marks) throw new Exception($"{what}: точок {h.Marks.Count} з {marks}"); if (h.Marks.Any(m => Model3.Read(m.note) == null)) throw new Exception(what + ": точку не прочитано"); if (h.Plan.Rooms.Any(r => Math.Abs(r.H - 2.7) > 0.01)) throw new Exception(what + ": висота " + h.Plan.Rooms.Max(r => r.H));
        }
        public static void Run(string dir, Action<string> log)
        {
            var (rooms, set) = House0(dir); var net = new Net(rooms, set); var sc = Model3.Make(rooms, set, net); var f = Path.Combine(dir, "dim.glb"); File.WriteAllBytes(f, Scene3.Glb(sc, "Дім")); var h = House.Find(Scene3.Open(f)); Same(set, rooms, h, "glb"); log($"ok: сцена .glb туди й назад, предметів {sc.Count}, дверей {h.Doors}, вікон {h.Windows}, точок {h.Marks.Count}");
            // Чужий файл: сантиметри, вісь Z угору, стіна з вікном одним увігнутим контуром.
            var t = new System.Text.StringBuilder(); int v = 0; void Box(string n, double x0, double y0, double z0, double x1, double y1, double z1) { t.AppendLine("o " + n); foreach (var z in new[] { z0, z1 }) foreach (var (x, y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) }) t.AppendLine(FormattableString.Invariant($"v {x} {y} {z}")); foreach (var q in new[] { "4 3 2 1", "5 6 7 8", "1 2 6 5", "2 3 7 6", "3 4 8 7", "4 1 5 8" }) t.AppendLine("f " + string.Join(" ", q.Split(' ').Select(i => int.Parse(i) + v))); v += 8; }
            Box("Wall_N", 0, 0, 0, 600, 20, 270); Box("Wall_S", 0, 380, 0, 600, 400, 270); Box("Wall_W", 0, 20, 0, 20, 380, 270); Box("Wall_E1", 580, 20, 0, 600, 150, 270); Box("Wall_E2", 580, 250, 0, 600, 380, 270); Box("Wall_E3", 580, 150, 0, 600, 250, 90); Box("Wall_E4", 580, 150, 230, 600, 250, 270); Box("Floor", 0, 0, -10, 600, 400, 0); Box("Bathtub", 20, 20, 0, 190, 90, 60); f = Path.Combine(dir, "dim.obj"); File.WriteAllText(f, t.ToString()); h = House.Find(Scene3.Open(f)); var o = h.Plan.Rooms; if (o.Count != 1 || o[0].N != 4 || Math.Abs(o[0].Area - 5.6 * 3.6) > 0.02 || h.Windows != 1 || o[0].Title != "Ванна кімната" || Math.Abs(h.Unit - 0.01) > 1e-9) throw new Exception($"obj: кімнат {o.Count}, {o[0].Area:0.00} м², вікон {h.Windows}, {o[0].Title}, одиниця {h.Unit}"); log("ok: чужий .obj у сантиметрах, вісь Z угору");
            try { File.WriteAllText(f, "o Chair\nv 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n"); House.Find(Scene3.Open(f)); throw new Exception("порожню сцену прийнято"); } catch (InvalidDataException) { log("ok: сцену без стін відхилено з поясненням"); } Shelled(log);
        }
        /// Модель лише зовні: суцільні об'єми, вікна наклеєно на фасад одним предметом, навколо паркан.
        public static House Shell0()
        {
            var o = new List<Solid>(); float[] Box(double x0, double y0, double z0, double x1, double y1, double z1) { var p = new[] { (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1) }; return new[] { 3, 2, 1, 3, 1, 0, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 }.SelectMany(i => new[] { (float)p[i].Item1, (float)p[i].Item3, -(float)p[i].Item2 }).ToArray(); } void Add(string n, params float[][] v) => o.Add(new Solid { Name = n, V = v.SelectMany(q => q).ToArray() });
            Add("Штукатурка", Box(0, 0, 0.3, 11, 10, 3), Box(7, -4.5, 0.3, 12, 0, 3.2)); Add("Сайдинг", Box(0, 0, 3, 11, 10, 5.7)); Add("ПВХ білий", Box(1.5, -0.06, 1.2, 2.9, 0, 2.6), Box(2.1, -0.09, 1.2, 2.2, 0, 2.6), Box(-0.06, 4, 1.2, 0, 5.4, 2.6), Box(11, 4, 3.9, 11.06, 5.4, 5.3)); Add("Двері", Box(5, -0.05, 0.4, 5.9, 0, 2.5)); Add("Паркан", Box(-6, -12, 0, -5.9, 16, 1.6)); Add("Газон", Box(-6, -12, -0.02, 16, 16, 0)); Add("Водостік", Box(-0.4, -0.6, 0, -0.3, -0.5, 3.7)); return House.Find(o);
        }
        static void Shelled(Action<string> log)
        {
            var h = Shell0(); var r = h.Plan.Rooms; if (!h.Shell || r.Count != 3 || h.Floors != 2 || h.Windows != 3 || h.Doors != 1 || Math.Abs(r[0].Area - 10.2 * 9.2) > 0.05) throw new Exception($"зовнішня модель: {h.Shell}, кімнат {r.Count}, поверхів {h.Floors}, вікон {h.Windows}, дверей {h.Doors}, {r[0].Area:0.00} м²"); var d = h.Plan; var a = r[0]; int e = Enumerable.Range(0, a.N).First(i => a.U(i).X > 0.9); int f = (e + 2) % a.N; double len = a.Len(e), area = a.Area; int holes = a.Holes.Count; var half = d.Part(a, e, a.P(e) + a.U(e) * 3, f, a.P(f) + a.U(f) * (len - 3)); if (half == null) throw new Exception("перегородка не стала"); var big = d.Rooms.First(q => q.Id == a.Id); if (Math.Abs(half.Area + big.Area + d.Thick * 9.2 - area) > 0.02 || half.Holes.Count + big.Holes.Count != holes) throw new Exception($"перегородка: {half.Area:0.00} + {big.Area:0.00} з {area:0.00}, отворів {half.Holes.Count} + {big.Holes.Count} з {holes}"); log("ok: зовнішня модель без кімнат і перегородка в ній");
        }
        /// Те саме через справжній Blender, якщо він є.
        public static string Blender(string dir)
        {
            var exe = Scene3.Exe(); if (exe == null) return "Blender не знайдено"; var (rooms, set) = House0(dir); var glb = Path.Combine(dir, "через blender.glb"); var blend = Path.Combine(dir, "Дім, проєкт.blend"); File.WriteAllBytes(glb, Scene3.Glb(Model3.Make(rooms, set, new Net(rooms, set)), "Дім")); var t = System.Diagnostics.Stopwatch.StartNew(); Scene3.Run(Scene3.Writer, glb, blend); long w = t.ElapsedMilliseconds; t.Restart(); var h = House.Find(Scene3.Open(blend)); Same(set, rooms, h, "blend"); return $"BLENDER OK {exe}: запис {w} мс, читання {t.ElapsedMilliseconds} мс, кімнат {h.Plan.Rooms.Count}, точок {h.Marks.Count}";
        }
    }
}
