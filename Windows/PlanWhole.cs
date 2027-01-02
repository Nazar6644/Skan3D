using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Skan3D
{
    /// Увесь поверх одним планом: кімнати на своїх місцях, стіни суцільні, електрика й кабелі разом. Кімната, у якій клацнули, стає робочою.
    partial class PlanView
    {
        /// Інші кімнати поверху; порожньо – видно лише робочу.
        public List<Room> Around = new List<Room>(); public Dictionary<Room, P2> Places = new Dictionary<Room, P2>();
        /// Півширина стін кімнати на плані, м, і глибина стіни на місці отвору.
        public Func<Room, double> Band; public Func<Room, Wall, Hole, double> Deep;
        public bool All => Around.Count > 0 && !Small; public Func<Room, bool> Enter;
        RectangleF? pinned; Room live0;
        public static P2 Out(Room r, P2 p, P2 at) => r.Drawn ? r.Back(p) : p + at;
        public static P2 Into(Room r, P2 q, P2 at) { if (!r.Drawn) return q - at; var x = r.Back(new P2(1, 0)); var y = r.Back(new P2(0, 1)); return new P2(q.Dot(x), q.Dot(y)); }
        P2 Place(Room r) => Places.TryGetValue(r, out var p) ? p : new P2(); P2 Carry(Room from, Room to, P2 p) => Into(to, Out(from, p, Place(from)), Place(to));
        IEnumerable<Room> Every => Around.Concat(new[] { Room });
        RectangleF Bounds0()
        {
            var me = Room; var p = Every.SelectMany(r => r.Walls.SelectMany(w => new[] { w.A, w.B }).Select(q => Carry(r, me, q))).ToList(); if (p.Count == 0) return new RectangleF(0, 0, 4, 3); float m = 0.75f, a = (float)p.Min(q => q.X) - m, b = (float)p.Min(q => q.Y) - m; return new RectangleF(a, b, (float)p.Max(q => q.X) + m - a, (float)p.Max(q => q.Y) + m - b);
        }
        /// Виконує дію так, ніби робоча кімната – r, а полотно стоїть на місці.
        void With(Graphics g, Room r, Action a)
        {
            if (r == Room) { a(); return; } var me = Room; var was = pinned; var w = World; P2 t = Carry(r, me, new P2()), x = Carry(r, me, new P2(1, 0)) - t; GraphicsState st = null; pinned = w; if (g != null) { st = g.Save(); var o = Px(0, 0); var q = Px(t.X, t.Y); g.TranslateTransform(q.X, q.Y); g.RotateTransform((float)(Math.Atan2(x.Y, x.X) * 180 / Math.PI)); g.TranslateTransform(-o.X, -o.Y); } Room = r; try { a(); } finally { Room = me; pinned = was; if (st != null) g.Restore(st); }
        }
        PointF Seen(Room r, PointF m) { var p = Carry(Room, r, new P2(m.X, m.Y)); return new PointF((float)p.X, (float)p.Y); }
        /// Чия це точка чи кімната під мишею; null – робоча або порожнє місце.
        Room Under(PointF m)
        {
            if (Near(m) != null) return null; Room hit = null; foreach (var r in Around) { var q = Seen(r, m); bool on = false; With(null, r, () => on = Near(q) != null); if (on) return r; if (hit == null && r.Loop > 2 && r.Inside(new P2(q.X, q.Y))) hit = r; } return hit != null && !(Room.Loop > 2 && Room.Inside(new P2(m.X, m.Y))) ? hit : null;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (All && Room != null && Wire == null && !spaceOn && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right) && !OnTip(e.Location) && Under(At(e.Location)) is Room r) Step(r); base.OnMouseDown(e);
        }
        /// Робить кімнату робочою, не рухаючи плану.
        public void Step(Room r) { var c = Carry(Room, r, new P2()); var was = At(new Point(Width / 2, H0 / 2)); float z = S; var tool = Tool; if (Enter?.Invoke(r) != true) return; Tool = tool; var now = Carry0(was, r, c); Zoom = Math.Max(1, z / Scale0); var p = Px(now.X, now.Y); Dx += Width / 2 - p.X; Dy += H0 / 2 - p.Y; if (Zoom <= 1.001f) { Zoom = 1; Dx = Dy = 0; } Invalidate(); }
        Room stepped; PointF Carry0(PointF m, Room r, P2 c) { var from = stepped; if (from == null) return m; var p = Into(r, Out(from, new P2(m.X, m.Y), Place(from)), Place(r)); return new PointF((float)p.X, (float)p.Y); }
        public void Leave(Room r) => stepped = r;

        float BandOf(Room r) => Math.Max(3.5f * U, (float)(Band?.Invoke(r) ?? 0.12) * S);
        void DrawAll(Graphics g)
        {
            PointF P(P2 p) => Px(p.X, p.Y); var me = Room; live0 = me; var all = Every.ToList(); PointF[] Loop() => Room.Walls.Take(Room.Loop).Select(w => P(w.A)).ToArray(); var hot = SelLine ?? Net?.Lines.FirstOrDefault(l => SelMark != null && l.Dots.Any(d => d.M == SelMark));
            foreach (bool shade in new[] { true, false }) foreach (var r in all) With(g, r, () => { var l = Loop(); float b = BandOf(r); if (shade && r.Yard) return; using (var pen = new Pen(shade ? Ink.Shadow : Ink.Wall, 2 * b) { LineJoin = LineJoin.Miter, MiterLimit = 4, StartCap = LineCap.Square, EndCap = LineCap.Square }) { var st = g.Save(); if (shade) g.TranslateTransform(4 * U, 6 * U); if (l.Length > 2) { if (!r.Yard) g.DrawPolygon(pen, l); } else foreach (var w in r.Walls.Where(w => w.Real)) g.DrawLine(pen, P(w.A), P(w.B)); g.Restore(st); } });
            using (var small = F(8.5f * Fine)) using (var name = F(10f * Fine, true))
            {
                foreach (var r in all) With(g, r, () => { var l = Loop(); if (l.Length > 2) Floor(g, l); if (ShowThings && Layer != "top") foreach (var t in r.Things.Select(r.Placed)) Furniture.Draw(g, r, t, P, U); if (Layer != "") Zones(g, r == me); if (ShowLight && l.Length > 2 && Layer != "floor" && !Paper) Glow(g, l); if (r.Yard && l.Length > 2) using (var p = new Pen(Ink.Edge, 1.5f * U) { DashStyle = DashStyle.Dash }) g.DrawPolygon(p, l); });
                foreach (var r in all) With(g, r, () => Openings(g, r, all));
                var loop = Loop(); if (loop.Length > 2 && !Paper) using (var p = new Pen(Ink.Petrol, 2.4f * U) { LineJoin = LineJoin.Miter }) g.DrawPolygon(p, loop); if (Sel != null && Room.Walls.Contains(Sel)) using (var p = new Pen(Ink.Tape, 5 * U)) g.DrawLine(p, P(Sel.A), P(Sel.B));
                var busy = new List<RectangleF>(); using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    if (ShowCables && Net != null) foreach (var r in all.Where(r => r != me)) With(g, r, () => Cables(g, hot)); foreach (var r in all.Where(r => r != me)) With(g, r, () => Marks0(g, hot)); if (ShowCables && Net != null) Cables(g, hot);
                    // Назва кімнати стоїть там, де менше приладів.
                    foreach (var r in all) { if (r.Loop < 3) continue; var box = r.Box(); string t = r.Title + "\n" + Ink.One(r.Area) + " м²"; var z = g.MeasureString(t, name); if (box.size.X * S < z.Width * 1.1f || box.size.Y * S < z.Height) { t = r.Title; z = g.MeasureString(t, small); } var marks = new List<PointF>(); With(null, r, () => marks.AddRange(r.Marks.Where(Shown).Select(Icon))); PointF best = PointF.Empty; double score = -999; var o = Px(0, 0); for (int i = 1; i < 10; i++) for (int j = 1; j < 10; j++) { var q = new P2(box.lo.X + box.size.X * i / 10, box.lo.Y + box.size.Y * j / 10); if (!r.Inside(q)) continue; PointF px = PointF.Empty; With(null, r, () => px = Px(q.X, q.Y)); double d = Math.Min(marks.Count == 0 ? 200 : marks.Min(m => Math.Max(Math.Abs(m.X - px.X) - z.Width / 2, Math.Abs(m.Y - px.Y) - z.Height / 2)), 30 * U) - 0.02 * (Math.Abs(i - 5) + Math.Abs(j - 5)) * U - (new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Count(k => !r.Inside(new P2(q.X + k.Item1 * z.Width / 2 / S, q.Y + k.Item2 * z.Height / 2 / S)))) * 14 * U; if (d > score || best.IsEmpty) { score = d; best = px; } } if (best.IsEmpty) continue; With(g, r, () => { var f = t.Contains("\n") ? name : small; var q = new RectangleF(best.X - z.Width / 2 - 3 * U, best.Y - z.Height / 2, z.Width + 6 * U, z.Height); using (var p = Ink.Round(q, 5 * U)) using (var b = new SolidBrush(Color.FromArgb(190, Ink.Field))) g.FillPath(b, p); using (var b = new SolidBrush(r == me && !Paper ? Ink.Petrol : Ink.Text)) g.DrawString(t, f, b, best.X, best.Y, mid); }); }
                }
                var dots = Room.Marks.Where(Shown).Select(Icon).ToList(); if (ShowDims) foreach (var w in Room.Walls.Where(w => w.Real && w.Length * S > 46 * U)) { var u = (w.B - w.A).Unit; var n = new P2(-u.Y, u.X); var c = P((w.A + w.B) * 0.5); var at = new PointF(c.X + (float)n.X * 11 * U, c.Y + (float)n.Y * 11 * U); var step = new PointF((float)u.X, (float)u.Y); float half = (float)w.Length * S / 2 - 24 * U; var spots = new[] { 0f, 0.3f, -0.3f, 0.6f, -0.6f, 0.9f, -0.9f }.Select(k => new PointF(at.X + step.X * k * half, at.Y + step.Y * k * half)).Where(q => !dots.Any(m => Math.Abs(m.X - q.X) < 26 * U && Math.Abs(m.Y - q.Y) < 24 * U)).ToList(); if (spots.Count == 0) continue; Label(g, Ink.M(w.Length), small, Ink.Petrol, spots[0], Math.Atan2(u.Y, u.X) * 180 / Math.PI, true); }
                Marks0(g, hot);
            }
        }
        /// Отвір на всю товщину стіни. Двері між кімнатами малюються раз, з боку першої.
        void Openings(Graphics g, Room r, List<Room> all)
        {
            PointF P(P2 p) => Px(p.X, p.Y); foreach (var w in r.Walls.Where(w => w.Real)) { var u = (w.B - w.A).Unit; var n = new P2(-u.Y, u.X); foreach (var h in w.Holes)
                {
                    double t = Math.Max(0.04, Deep?.Invoke(r, w, h) ?? 0.12); P2 a = w.A + u * (h.X * w.K), b = w.A + u * ((h.X + h.W) * w.K); bool glass = h.Kind == "windows"; bool second = all.TakeWhile(q => q != r).Any(q => q.Walls.Any(z => z.Holes.Any(o => o.Kind == h.Kind && (Carry(q, r, z.A + (z.B - z.A).Unit * ((o.X + o.W / 2) * z.K)) - (a + b) * 0.5).Length < t + 0.12))); if (second) continue; using (var br = new SolidBrush(glass ? Ink.Field : r.IsWet || Net.Kitchen(r) ? Ink.Tile : Ink.Wood)) g.FillPolygon(br, new[] { P(a), P(b), P(b - n * t), P(a - n * t) }); 
                    if (glass) using (var p = new Pen(Ink.Glass, 1.5f * U)) foreach (double k in new[] { 0.0, 0.35, 0.65, 1 }) g.DrawLine(p, P(a - n * (t * k)), P(b - n * (t * k)));
                    else if (h.Kind == "doors") { float len = (float)(h.W * w.K) * S; var c = P(a); using (var p = new Pen(Ink.Edge, 1.4f * U)) { g.DrawLine(p, c, P(a + n * (h.W * w.K))); g.DrawArc(p, c.X - len, c.Y - len, 2 * len, 2 * len, (float)(Math.Atan2(u.Y, u.X) * 180 / Math.PI), 90); } }
                } }
        }
    }

    partial class RoomPage
    {
        /// Чи показувати на плані весь поверх.
        public bool WholePlan = true;
        /// Кімнати без спільного креслення лягають поруч у ряд.
        public static Dictionary<Room, P2> Spread(IEnumerable<Room> rooms) { var l = rooms.ToList(); var at = new Dictionary<Room, P2>(); var drawn = l.Where(r => r.Drawn).ToList(); double next = drawn.Count > 0 ? drawn.SelectMany(r => r.Walls.Select(w => r.Back(w.A).X)).DefaultIfEmpty(0).Max() + 1.2 : 0; double top = drawn.Count > 0 ? drawn.SelectMany(r => r.Walls.Select(w => r.Back(w.A).Y)).DefaultIfEmpty(0).Min() : 0; foreach (var r in l.Where(r => !r.Drawn && r.Walls.Count > 0).OrderBy(r => r.Folder)) { var b = r.Box(); at[r] = new P2(next - b.lo.X, top - b.lo.Y); next += b.size.X + 0.8; } return at; }
        List<Room> Storey0 => room == null ? new List<Room>() : mates.Where(r => r.Storey == room.Storey && r.Walls.Any(w => w.Real)).OrderBy(r => r.Folder).ToList();
        DraftRoom Plan0(Room r) => r.Drawn ? set.Plan?.Rooms.FirstOrDefault(d => d.Dir == Path.GetFileName(r.Folder)) : null;
        void Around0()
        {
            Plan.Around = WholePlan ? Storey0 : new List<Room>(); Plan.Places = Spread(room == null ? new Room[0] : Plan.Around.Concat(new[] { room })); var wide = new Dictionary<Room, double>(); Plan.Band = r => { if (wide.TryGetValue(r, out var b)) return b; var d = Plan0(r); return wide[r] = d == null ? 0.12 : set.Plan.Band(d); };
            Plan.Deep = (r, w, h) => { var d = Plan0(r); if (d == null) return 0.12; P2 a = r.Back(w.A + (w.B - w.A).Unit * (h.X * w.K)), b = r.Back(w.A + (w.B - w.A).Unit * ((h.X + h.W) * w.K)); var m = (a + b) * 0.5; int e = Enumerable.Range(0, d.N).OrderBy(i => { var v = m - d.P(i); double x = v.Dot(d.U(i)); return x < -0.05 || x > d.Len(i) + 0.05 ? 99 : Math.Abs(v.Cross(d.U(i))); }).FirstOrDefault(); double x0 = (a - d.P(e)).Dot(d.U(e)), x1 = (b - d.P(e)).Dot(d.U(e)); return set.Plan.Deep(d, e, Math.Min(x0, x1), Math.Max(x0, x1)); };
        }
        /// Робоча кімната міняється без перечитування з диска: лінії й вибір лишаються.
        bool Swap(Room r)
        {
            if (r == null || r == room || !mates.Contains(r)) return false; foreach (var p in photos.Values) p.Image.Dispose(); photos.Clear(); var old = room; mates.Remove(r); mates.Add(old); room = r; Plan.Leave(old); Plan.Room = Wall.Room = Board.Room = r; Plan.Sel = null; Plan.SelMark = null; Plan.SelPiece = null; Plan.Many.Clear(); Wall.Photo = null; Wall.Sel = null; Wall.Spot = Wall.From = Wall.To = null; Wall.Wall = r.Walls.FirstOrDefault(w => w.Real); Around0(); List(); return true;
        }
    }
}
