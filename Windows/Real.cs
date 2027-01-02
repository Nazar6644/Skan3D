using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Skan3D
{
    /// Модель із Blender у відкритому проєкті: читається у фоні, показується на плані й у 3D.
    partial class RoomPage
    {
        Whole model; Whole.Now live; string modelKey = "", liveKey = ""; int modelTurn; readonly Dictionary<int, (Bitmap b, RectangleF at)> tops = new Dictionary<int, (Bitmap, RectangleF)>(); public bool UseModel = true; public bool HasModel => model != null && live != null && live.Seen.Count > 0;
        void Real0(bool on) { UseModel = Plan.UsePhoto = Draw.UsePhoto = on; Space0(); Tools(); Plan.Invalidate(); Draw.Invalidate(); }
        void NoTops() { foreach (var t in tops.Values) t.b?.Dispose(); tops.Clear(); Plan.Photo = Draw.Photo = null; Plan.Covered = null; }
        /// Підхоплює модель відкритого проєкту, коли змінився проєкт, сам файл або креслення: посунута кімната забирає свої меблі з собою.
        void Real1()
        {
            var p = Cur; string f = p == null || p.Name == "" || Folder == null ? null : Whole.FileOf(Folder, p.Name), key = f != null && File.Exists(f) ? f + File.GetLastWriteTimeUtc(f).Ticks : "", plan = key == "" ? "" : Whole.Key(set.Plan); if (key == modelKey && plan == liveKey) return; var had = key == modelKey ? model : null; modelKey = key; liveKey = plan; int turn = ++modelTurn; if (had == null) { model = null; live = null; NoTops(); } if (key == "") return; var now0 = set.Plan?.Copy();
            (Whole w, Whole.Now n, Dictionary<int, (Bitmap, RectangleF)> t, string bad) Work() { try { var w = had ?? Whole.Load(f); var n = w.Of(now0); var t = new Dictionary<int, (Bitmap, RectangleF)>(); if (n.Seen.Count > 0) foreach (int k in n.S.Select(s => s.Floor).Distinct()) t[k] = Whole.Top(n.S, k, 0, 150); return (w, n, t, null); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException || e is ArgumentException || e is OutOfMemoryException) { return (null, null, null, e.Message); } }
            void Done((Whole w, Whole.Now n, Dictionary<int, (Bitmap, RectangleF)> t, string bad) q)
            {
                if (turn != modelTurn || IsDisposed) { if (q.t != null) foreach (var x in q.t.Values) x.Item1?.Dispose(); return; } if (q.w == null) { Say?.Invoke("Модель Blender не прочиталася: " + q.bad); return; } NoTops(); model = q.w; live = q.n; if (!HasModel) { Tools(); if (Solid3) Space0(); Plan.Invalidate(); return; }
                foreach (var x in q.t) tops[x.Key] = x.Value; Plan.Photo = Draw.Photo = n => tops.TryGetValue(n, out var v) ? v : (null, RectangleF.Empty); Plan.Covered = r => live != null && r.Folder != null && live.Seen.Contains(Path.GetFileName(r.Folder)); Plan.UsePhoto = Draw.UsePhoto = UseModel; if (Solid3) Space0(had == null); if (had == null) Tools(); Plan.Invalidate(); Draw.Invalidate();
            }
            if (Swift && IsHandleCreated) Task.Run(Work).ContinueWith(t => { if (!IsDisposed && IsHandleCreated) try { BeginInvoke(new Action(() => Done(t.Result))); } catch (InvalidOperationException) { } }); else Done(Work());
        }
        /// Кладе модель у проєкт. plan – креслення, на яке вона лягла; shift – куди його зсунуто відносно файлу.
        void Keep0(House h, string project, Draft plan, P2 shift) { if (h.Model == null || h.Model.S.Count == 0) return; if (shift.Length > 1e-6) { foreach (var s in h.Model.S) s.Map((x, y, z) => (x + shift.X, y, z + shift.Y)); h.Model.X += shift.X; h.Model.Z += shift.Y; } h.Model.Sign(plan); Try(() => h.Model.Save(Whole.FileOf(Folder, project))); }
        /// Сцена для показу: будинок і меблі з Blender такі, як тепер креслення, решта – з програми.
        List<Solid> Mixed(List<Room> rooms, double cut, bool ceiling)
        {
            var s = Model3.Make(rooms, set, net, cut); if (!HasModel || !UseModel && !ceiling) return s; var at = Model3.Levels(rooms); double Up(int floor) => at.TryGetValue(floor < 0 ? floor : floor - 1, out var q) ? q : 0; var floors = new HashSet<int>(rooms.Select(r => r.Floor));
            bool Mine(Solid x) { if (x.Note.StartsWith("{") || x.Name.StartsWith("Кабель ")) return true; if (x.Note.StartsWith("zone:")) return ceiling; if (!live.Seen.Contains(x.Dir)) return true; return live.Extra.Contains(x.Dir) && !x.Note.StartsWith("gear:"); }
            s = s.Where(Mine).ToList(); foreach (var x in s.Where(x => x.Note.StartsWith("floor:") && live.Seen.Contains(x.Dir))) x.Map((a, b, c) => (a, b - 0.006, c));
            // У файлі стіни й двері лежать у своїх колекціях: добудовані кладемо туди ж, щоб сцену можна було прийняти назад.
            if (ceiling) foreach (var x in s.Where(x => x.Dir != "")) if (x.Name.StartsWith("Стіна ")) x.Group = "Стіни"; else if (x.Note == "door" || x.Note == "window" || x.Name.EndsWith(", скло")) x.Group = "Вікна та двері"; else if (x.Note.StartsWith("floor:")) x.Group = "Підлога";
            s.AddRange(live.S.Where(x => (ceiling || x.Role != 2) && floors.Contains(x.Floor)).Select(x => { float d = (float)Up(x.Floor); if (d == 0) return x; var v = (float[])x.V.Clone(); for (int i = 1; i < v.Length; i += 3) v[i] += d; return new Solid { Name = x.Name, Group = x.Group, Note = x.Note, Color = x.Color, Tons = x.Tons, Skin = x.Skin, Role = x.Role, Floor = x.Floor, Lift = d, Model = true, V = v }; })); return s;
        }
    }
}
