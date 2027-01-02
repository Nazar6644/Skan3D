using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Skan3D
{
    /// Проєкт, складений для телефона: опис і картинки планів. Ім'я картинки містить підпис вмісту, тож однакове не передається двічі.
    class Parcel { public string Uid, Key, Title, Hash; public byte[] Text; public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>(); }

    /// Обмін із додатком VOLTUM: проєкти – на телефон, журнал робіт – в обидва боки, фото й нові обходи – звідти.
    class Courier
    {
        public readonly Client C; readonly RoomPage page; readonly Dictionary<string, (string phone, string own)> seen = new Dictionary<string, (string, string)>(); string list; public string Phone = ""; public DateTime? Last; public string What = "";
        public Courier(Client c, RoomPage page) { C = c; this.page = page; c.Shelf = page.ShelfOf; }
        static string S(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) ? v as string ?? "" : ""; static IEnumerable<object> L(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) && v is System.Collections.IEnumerable e && !(v is string) ? e.Cast<object>() : new object[0];

        /// Один обхід. Повертає отримані файли.
        public async Task<List<Received>> Round(Action<string> say, Action<Received> ready)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; var st = js.Deserialize<Dictionary<string, object>>(await C.Get("/v/state")); Phone = S(st, "name"); var there = L(st, "projects").OfType<Dictionary<string, object>>().ToDictionary(p => S(p, "uid")); var sum = new List<string>();
            var ours = page.Parcels(); var names = js.Serialize(ours.Select(p => new Dictionary<string, object> { ["uid"] = p.Uid, ["title"] = p.Title }).ToList()); if (names != list && page.Packed) { await C.Put("/v/list", Encoding.UTF8.GetBytes(names)); list = names; }
            foreach (var p in ours.Where(p => p.Text != null))
            {
                there.TryGetValue(p.Uid, out var t); if (t != null && t.TryGetValue("skip", out var sk) && sk is bool b && b) continue; if (t != null && S(t, "pack") == p.Hash) continue; say("Передаю проєкт «" + p.Title + "»"); var have = new HashSet<string>(t == null ? new string[0] : L(t, "files").OfType<string>());
                foreach (var f in p.Files.Where(f => !have.Contains(f.Key))) await C.Put("/v/" + p.Uid + "/file/" + Uri.EscapeDataString(f.Key), f.Value); await C.Put("/v/" + p.Uid + "/pack", p.Text); sum.Add(p.Title);
            }
            foreach (var t in there.Values)
            {
                string uid = S(t, "uid"), hash = S(t, "work"); var own = page.WorkBy(uid); if (own == null) continue; seen.TryGetValue(uid, out var was); if (hash != "" && was.phone == hash && was.own == own.Sign()) { } else
                {
                    var w = hash == "" ? new Work { uid = uid } : Work.Parse(await C.Get("/v/" + uid + "/work")); string his = w.Sign(); own = page.TakeWork(uid, w); string mine = own.Sign(); if (mine != his) { await C.Put("/v/" + uid + "/work", Encoding.UTF8.GetBytes(own.Text())); seen[uid] = ("", mine); } else seen[uid] = (hash, mine);
                }
                foreach (var id in L(t, "ask").OfType<string>()) { say("Складаю документ для телефона"); var b = await page.DocFor(uid, id); if (b != null) await C.Put("/v/" + uid + "/file/" + Uri.EscapeDataString("doc-" + id + ".pdf"), b); }
            }
            var got = await C.Sync(say, ready); if (got.Count > 0 || sum.Count > 0) { Last = DateTime.Now; What = string.Join(", ", new[] { sum.Count > 0 ? "на телефон: " + string.Join(", ", sum) : "", got.Count > 0 ? "з телефона файлів: " + got.Count : "" }.Where(x => x != "")); } return got;
        }
    }

    partial class RoomPage
    {
        readonly Dictionary<string, Work> works = new Dictionary<string, Work>(); readonly Dictionary<string, (string sign, Parcel p)> parcels = new Dictionary<string, (string, Parcel)>(); int packTurn; bool packing; DateTime packedAt; int packSeen = -1;
        /// Чи всі проєкти вже складено для телефона хоч раз.
        public bool Packed { get; private set; } public event Action WorkChanged; /// Помилка складання: для перевірок.
        public static Exception PackError;
        void Moved() => packTurn++;

        // MARK: журнал робіт

        public Work WorkOf(Project p)
        {
            if (p == null || p.Name == "" && p.Rooms.Count == 0) return null; if (works.TryGetValue(p.Key, out var w)) return w; string f = Work.FileOf(Folder, p); w = Work.Load(f); if (w == null || w.uid == "") { w = w ?? new Work(); w.uid = Work.NewId(); } return works[p.Key] = w;
        }
        Work Work0 => WorkOf(Cur); Project ByUid(string uid) => projects.FirstOrDefault(p => WorkOf(p)?.uid == uid); public Work WorkBy(string uid) => WorkOf(ByUid(uid));
        void KeepWork(Project p) { var w = WorkOf(p); if (w == null) return; Try(() => w.Save(Work.FileOf(Folder, p))); if (p.Key == Cur?.Key) { WorkView.Show0(w, net, Work.DirOf(Folder, p)); Plan.Pins = PinsOf(w); Plan.Invalidate(); if (tab == "work") Side(); } WorkChanged?.Invoke(); }
        /// Тека для фото з об'єкта: телефон називає її «~номер».
        public string ShelfOf(string scan) { if (!scan.StartsWith("~")) return null; var p = ByUid(scan.Substring(1)); if (p == null) return Path.Combine(Folder, Client.Safe(scan)); return Work.DirOf(Folder, p); }

        /// Приймає журнал із телефона й застосовує те, що стосується плану.
        public Work TakeWork(string uid, Work from) { var p = ByUid(uid); var w = WorkOf(p); string was = w.Sign(); w.Merge(from); Moves(p, w); if (w.Sign() != was) KeepWork(p); return w; }

        /// Точка в проєкті за номером «тека|позначка».
        (Room r, Mark m) Point(Project p, string id) { int i = id.LastIndexOf('|'); if (i < 0 || !int.TryParse(id.Substring(i + 1), out var no)) return (null, null); string dir = id.Substring(0, i); var r = p.Key == Cur?.Key ? Of(dir) : p.Rooms.FirstOrDefault(q => Path.GetFileName(q.Folder) == dir); return (r, r?.Marks.FirstOrDefault(m => m.Id == no)); }
        static (double x, double h) Where0(Room r, Mark m) => (m.Wall < 0 ? 0 : m.X * r.Walls[m.Wall].K, r.HeightOf(m));
        /// Рухи, де комп'ютер змінив ту саму точку: вирішує людина.
        public List<(string id, WorkMove m, Room r, Mark k)> Clashes() { var p = Cur; var w = Work0; if (w == null) return new List<(string, WorkMove, Room, Mark)>(); return w.Waiting.Select(q => { var (r, k) = Point(p, q.Key); return (q.Key, q.Value, r, k); }).Where(q => q.k != null).ToList(); }
        void Moves(Project p, Work w)
        {
            int done = 0; foreach (var q in w.Waiting)
            {
                var (r, k) = Point(p, q.Key); var m = q.Value; if (k == null || k.Wall < 0 || k.Wall >= r.Walls.Count) { w.stop[q.Key] = m.t; continue; } var (x, h) = Where0(r, k);
                if (Math.Abs(x - m.x) < 0.002 && Math.Abs(h - m.h) < 0.002) { w.stop[q.Key] = m.t; continue; } if (Math.Abs(x - m.bx) > 0.003 || Math.Abs(h - m.bh) > 0.003) continue; Put0(r, k, m); w.stop[q.Key] = m.t; done++;
            }
            if (done > 0) { Moved(); if (p.Key == Cur?.Key) Fresh(); Say?.Invoke(done == 1 ? "З об'єкта прийшло нове місце точки: план оновлено" : $"З об'єкта прийшли нові місця точок: {done}"); }
        }
        static void Put0(Room r, Mark k, WorkMove m) { var wl = r.Walls[k.Wall]; r.Edit(() => { k.X = Math.Round(Math.Max(0, Math.Min(wl.Length, m.x)) / wl.K, 4); k.Y = Math.Round(Math.Max(0, Math.Min(r.Height, m.h)) / r.Hk, 4); }); }
        /// phone – лишити місце з телефона, інакше – як на комп'ютері.
        public void Settle(string id, bool phone) { var w = Work0; if (w == null || !w.moves.TryGetValue(id, out var m)) return; var (r, k) = Point(Cur, id); if (phone && k != null) { Put0(r, k, m); Fresh(); } w.stop[id] = m.t; KeepWork(Cur); Say?.Invoke(phone ? "Взято місце з телефона" : "Лишилося місце з комп'ютера"); }

        /// Кімната з обходу: стає в проєкт, з якого її знімали, або створює новий.
        public void Welcome(string folder)
        {
            Room r; try { r = Room.Load(folder); } catch (Exception e) when (!(e is OutOfMemoryException)) { return; } if (r.Site == "") return; var p = ByUid(r.Site); string name;
            if (p != null) { if (p.Name == "") { string n0 = Free(p.Title); foreach (var q in p.Rooms) q.Edit(() => q.Object = n0); var w0 = WorkOf(p); string a = Work.FileOf(Folder, p), b = Work.DirOf(Folder, p); Try(() => { var np = new Project { Name = n0, Set = p.Set }; np.Set.Title = n0; np.Save(Folder); if (File.Exists(a)) File.Move(a, Work.FileOf(Folder, n0)); if (Directory.Exists(b)) Directory.Move(b, Work.DirOf(Folder, n0)); }); works.Remove(p.Key); name = n0; } else name = p.Name; }
            else { name = Free(string.IsNullOrWhiteSpace(r.Object) ? "Новий об'єкт" : r.Object); var np = Project.New(Folder, name, "flat", "", ""); if (np == null) return; var w = new Work { uid = r.Site }; Try(() => { w.Save(Work.FileOf(Folder, np)); var lost = Path.Combine(Folder, "~" + r.Site); if (Directory.Exists(lost) && !Directory.Exists(Work.DirOf(Folder, name))) Directory.Move(lost, Work.DirOf(Folder, name)); }); }
            if (r.Object != name) r.Edit(() => r.Object = name); Moved(); Reload();
        }
        string Free(string name) { name = name.Trim(); string n = name; for (int i = 2; File.Exists(Net.FileOf(Folder, n)) || projects.Any(p => string.Equals(p.Name, n, StringComparison.OrdinalIgnoreCase)); i++) n = name + " " + i; return n; }

        // MARK: пакунки для телефона

        /// Те, що вже складено; застаріле складається у фоні, вікно не чекає.
        public List<Parcel> Parcels()
        {
            if (packing || Folder == null || !IsHandleCreated) return Ready(); if (packSeen == packTurn && (DateTime.Now - packedAt).TotalSeconds < 60 && Packed) return Ready(); int turn = packTurn;
            foreach (var p in projects.OrderBy(p => p.Key == Cur?.Key ? 0 : 1))
            {
                if (p.Rooms.Count == 0 && p.Name == "") continue; var w = WorkOf(p); if (w == null) continue; var f0 = Work.FileOf(Folder, p); if (!File.Exists(f0) && !Try(() => w.Save(f0))) continue; var s = ShotOf(p); var model = p.Name == "" ? "" : Whole.FileOf(Folder, p.Name); string stamp = File.Exists(model) ? File.GetLastWriteTimeUtc(model).Ticks + "|" + Whole.Key(p.Key == Cur?.Key ? set.Plan : p.Set.Plan) : ""; string sign = Pocket.Hash(Encoding.UTF8.GetBytes((s?.Key ?? p.Key) + "|" + p.Title + "|" + stamp)); if (parcels.TryGetValue(p.Key, out var had) && had.sign == sign) continue;
                string uid = w.uid, title = p.Title, key = p.Key; var draft = (p.Key == Cur?.Key ? set.Plan : p.Set.Plan)?.Copy(); if (s == null) { parcels[key] = (sign, new Parcel { Uid = uid, Key = key, Title = title }); continue; }
                packing = true; Backstage.Do(() => { Parcel o = null; try { o = Wrap(s, uid, key, title, stamp == "" ? null : model, stamp, draft); } catch (Exception e) when (!(e is OutOfMemoryException)) { PackError = e; } try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => { packing = false; if (IsDisposed) return; if (o != null) parcels[key] = (sign, o); else parcels[key] = (sign, new Parcel { Uid = uid, Key = key, Title = title }); Parcels(); })); } catch (InvalidOperationException) { } }); return Ready();
            }
            foreach (var k in parcels.Keys.Where(k => !projects.Any(p => p.Key == k)).ToList()) parcels.Remove(k); packSeen = turn; packedAt = DateTime.Now; Packed = true; return Ready();
        }
        List<Parcel> Ready() => parcels.Values.Select(v => v.p).ToList();
        Shot ShotOf(Project p) { if (p.Key == Cur?.Key && room != null) { var c = Snap(); c.Panel = 0; c.Pack = "work"; return c; } var l = p.Rooms.Where(r => r.Walls.Any(w => w.Real)).Select(r => (r.Folder, r.State())).ToList(); return l.Count == 0 ? null : new Shot { Folder = Folder, Pack = "work", Set = Net.Text(p.Set), Rooms = l, All = projects.ToList(), Work = WorkOf(p)?.Text() ?? "" }; }

        static string topsKey = ""; static Dictionary<int, (string file, byte[] jpg, RectangleF at)> topsOf = new Dictionary<int, (string, byte[], RectangleF)>();
        static Parcel Wrap(Shot s, string uid, string key, string title, string model, string stamp, Draft plan)
        {
            var o = new Parcel { Uid = uid, Key = key, Title = title }; var at = new Dictionary<int, (string, RectangleF)>();
            if (model != null) { if (topsKey != model + stamp) { topsOf = new Dictionary<int, (string, byte[], RectangleF)>(); var live = Whole.Load(model).Of(plan); if (live.Seen.Count > 0) foreach (int k in live.S.Select(x => x.Floor).Distinct()) { var (b, r) = Whole.Top(live.S, k, 0, 110, 4); if (b == null) continue; using (b) { var jpg = Jpeg(b, 82); topsOf[k] = ($"plan{k}-{Pocket.Hash(jpg)}.jpg", jpg, r); } } topsKey = model + stamp; } foreach (var t in topsOf) { at[t.Key] = (t.Value.file, t.Value.at); o.Files[t.Value.file] = t.Value.jpg; } }
            using (var q = new RoomPage(s)) { var w = q.net; o.Text = Encoding.UTF8.GetBytes(Pocket.Make(w.Rooms, w.Set, w, title, uid, at, w.Dots.Count == 0 ? new List<Doc>() : q.DocList().Where(d => d.Id != "labels" && d.Id != "list"))); } o.Hash = Pocket.Hash(o.Text); return o;
        }
        static byte[] Jpeg(Bitmap b, long quality) { using (var w = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb)) using (var m = new MemoryStream()) { using (var g = System.Drawing.Graphics.FromImage(w)) { g.Clear(Color.FromArgb(0xdf, 0xe7, 0xe1)); g.DrawImage(b, 0, 0, b.Width, b.Height); } var p = new EncoderParameters(1); p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality); w.Save(m, ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg"), p); return m.ToArray(); } }

        /// Документ, який попросив телефон, у PDF.
        public Task<byte[]> DocFor(string uid, string id)
        {
            var p = ByUid(uid); var s = p == null ? null : ShotOf(p); var t = new TaskCompletionSource<byte[]>(); if (s == null) { t.SetResult(null); return t.Task; } s.Pack = Sets.Where(q => q.Value.Contains(id)).Select(q => q.Key).DefaultIfEmpty("work").First();
            Backstage.Do(() => { byte[] b = null; try { using (var q = new RoomPage(s)) b = q.PackPdf(new[] { id }); } catch (Exception e) when (!(e is OutOfMemoryException)) { PackError = e; } t.TrySetResult(b); }); return t.Task;
        }
    }
}
