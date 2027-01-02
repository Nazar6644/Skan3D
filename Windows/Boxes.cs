using System;
using System.Collections.Generic;
using System.Linq;

namespace Skan3D
{
    /// Одне з'єднання в коробці: які жили й скільки їх.
    class Joint { public string Wire = ""; public int Ways; public Line Line; }

    /// Розподільча коробка на плані: що в неї заходить і що з'єднати.
    class JointBox
    {
        public int No; public Dot Dot; public List<(Line line, string what, Dot to, bool thin)> Cables = new List<(Line, string, Dot, bool)>(); public List<Joint> Joints = new List<Joint>();
        /// Орієнтир монтажника: скільки кабелів 3×2,5 зручно розвести в коробці з конекторами.
        public static readonly (string id, string name, int max)[] Sizes = { ("r80", "кругла Ø80×40", 4), ("s100", "100×100×50", 7), ("s150", "150×110×70", 12), ("s200", "200×140×75", 20) };
        public string Need => Sizes.Where(s => s.max >= Cables.Count).Select(s => s.id).FirstOrDefault() ?? "s200"; public string Size => string.IsNullOrEmpty(Dot.M.Sort) ? Need : Dot.M.Sort;
        public bool Full => Cables.Count > Sizes.First(s => s.id == Size).max; public static string NameOf(string id) => Sizes.Where(s => s.id == id).Select(s => s.name).FirstOrDefault() ?? Sizes[0].name;
        /// Один конектор бере до п'яти жил; більше – два з перемичкою.
        public int Clips => Joints.Sum(j => j.Ways <= 5 ? 1 : 1 + (int)Math.Ceiling((j.Ways - 5) / 3.0)); public string Title => "Коробка К" + No;
    }

    partial class Net
    {
        public const string BoxKind = "Розподільча коробка"; public List<JointBox> Boxes = new List<JointBox>(); public static bool Chained(Line l) => l.Topo == "loop" || l.Topo == "deep";
        public static bool Tapped(Line l) => l.Topo == "box" || l.Mix && l.Join == "box" && l.Topo != "deep";
        /// Коробки кімнати, через які може йти ця лінія: її власні або спільні.
        List<Dot> BoxesFor(Line l, Room r) { var all = Dots.Where(d => d.R == r && d.M.Kind == BoxKind).ToList(); var mine = all.Where(d => d.M.Tap == l.Key).ToList(); return mine.Count > 0 ? mine : all.Where(d => string.IsNullOrEmpty(d.M.Tap) || !Lines.Any(x => x.Key == d.M.Tap)).ToList(); }

        void Joining()
        {
            int no = 0; foreach (var d in Dots.Where(d => d.M.Kind == BoxKind))
            {
                var b = new JointBox { No = ++no, Dot = d }; Boxes.Add(b);
                foreach (var l in Lines)
                {
                    var inn = l.Path.Where(p => p.r == d.R && p.to?.M == d.M).ToList(); var outs = l.Path.Where(p => p.r == d.R && p.from == d.M.Id && p.to != null).ToList(); if (inn.Count + outs.Count == 0) continue;
                    foreach (var p in inn) b.Cables.Add((l, p.from == 0 ? "від щита" : "з попередньої точки", null, p.thin)); foreach (var p in outs) b.Cables.Add((l, p.to.M.Kind == BoxKind ? "до наступної коробки" : "до: " + p.to.Title.ToLower(), p.to, p.thin));
                    int all = inn.Count + outs.Count, sw = outs.Count(p => p.to.M.Kind == "Вимикач"), lamp = outs.Count(p => p.to.Light); void J(string w, int n) { if (n > 1) b.Joints.Add(new Joint { Line = l, Wire = w, Ways = n }); }
                    // Вимикач забирає фазу й повертає її на світильники; нуль і земля йдуть повз нього.
                    bool cut = sw > 0 && lamp > 0; J("L", all - (cut ? lamp : 0)); J("N", all - sw); J("PE", all); if (cut) foreach (var q in outs.Where(p => p.to.M.Kind == "Вимикач").Take(lamp)) J("L після вимикача", 1 + Math.Max(1, (int)Math.Ceiling(lamp / (double)Math.Min(sw, lamp))));
                }
            }
        }

        void CheckBoxes(Action<string, Dot, Line> say)
        {
            foreach (var b in Boxes)
            {
                var d = b.Dot; if (d.M.Wall >= 0) { var w = d.R.Walls[d.M.Wall]; double x = d.M.X * w.K; foreach (var h in w.Holes) if (x > h.X * w.K - 0.05 && x < (h.X + h.W) * w.K + 0.05 && d.H > h.Bottom * d.R.Hk - 0.05 && d.H < (h.Bottom + h.H) * d.R.Hk + 0.05) { say($"{b.Title}, {d.R.Title}: стоїть на {(h.Kind == "doors" ? "дверях" : h.Kind == "windows" ? "вікні" : "прорізі")}. Пересунь її.", d, null); break; } }
                if (b.Cables.Count == 0) say($"{b.Title}, {d.R.Title}: через неї не йде жодна лінія. Вибери лінію або прибери коробку.", d, null); else if (b.Full) say($"{b.Title}, {d.R.Title}: у коробці {JointBox.NameOf(b.Size)} тісно для {b.Cables.Count} кабелів. Візьми {JointBox.NameOf(b.Need)}.", d, null);
                if (d.R.IsWet && d.M.Ip < 44) say($"{b.Title}, {d.R.Title}: у вологому приміщенні коробка має бути не нижча за IP44. Краще винеси її в суху кімнату.", d, null);
            }
        }

        /// Де поставити коробки: під стелею, не над отвором, з найкоротшими кабелями. Лінії, що вже мають коробку в кімнаті, не чіпаємо.
        public List<Mark> Suggest(Room r)
        {
            var o = new List<Mark>(); if (r.Loop < 3) return o;
            foreach (var l in Lines.Where(Tapped))
            {
                var g = l.Dots.Where(d => d.R == r).ToList(); if (g.Count < 2 || BoxesFor(l, r).Count > 0) continue; var (from, _) = Origin(r, l.Home); Mark best = null; double cost = 1e9;
                foreach (var w in r.Walls.Where(w => w.Real && w.Length > 0.4))
                {
                    double high = Math.Min(r.Height, w.Height * r.Hk), y = high - 0.25; var u = (w.B - w.A).Unit;
                    for (double t = 0.2; t < w.Length - 0.15; t += 0.1)
                    {
                        if (w.Holes.Any(h => t > h.X * w.K - 0.12 && t < (h.X + h.W) * w.K + 0.12 && (h.Bottom + h.H) * r.Hk > y - 0.12)) continue;
                        if (r.Marks.Concat(o).Any(m => m.Wall == w.Id && Math.Abs(m.X * w.K - t) < (m.Kind == BoxKind ? 0.35 : 0.18) && Math.Abs(m.Y * r.Hk - y) < 0.25)) continue;
                        var p = w.A + u * t; double c = Go(r, from, p).d + g.Sum(d => Go(r, p, d.At).d); if (c < cost - 0.001) { cost = c; best = new Mark { Kind = BoxKind, Wall = w.Id, X = Math.Round(t / w.K, 3), Y = Math.Round(y / r.Hk, 3), Ry = "C", Tap = l.Key }; }
                    }
                }
                if (best != null) o.Add(best);
            }
            return o;
        }
    }
}
