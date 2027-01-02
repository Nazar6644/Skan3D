using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Skan3D
{
    /// Один фоновий потік для важкої роботи. Завдання йдуть по черзі, вікно тим часом вільне.
    static class Backstage
    {
        static BlockingCollection<Action> jobs;
        public static void Do(Action a) { if (jobs == null) { jobs = new BlockingCollection<Action>(); var t = new Thread(() => { Ink.Use(false); foreach (var j in jobs.GetConsumingEnumerable()) j(); }) { IsBackground = true, Name = "Документи", Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); } jobs.Add(a); }
    }

    /// Документи складає окрема копія сторінки зі своїм знімком проєкту: поки вона працює, план можна міняти далі.
    partial class RoomPage
    {
        /// Знімок проєкту текстом. Робиться миттєво, у потоці вікна.
        class Shot { /// Журнал робіт: потрібен документам, а на пакунок для телефона не впливає.
            public string Work = ""; public string Full => Key + "|" + Work; public string Folder, Pack, Set; public List<(string dir, string state)> Rooms; public int Panel; public List<Project> All; public string Key => Pack + Panel + "|" + Folder + "|" + Set + string.Concat(Rooms.Select(r => r.dir + r.state)); }
        Shot Snap() => new Shot { Folder = Folder, Pack = Pack, Set = Net.Text(set), Rooms = new[] { room }.Concat(mates).Select(r => (r.Folder, r.State())).ToList(), Panel = panelId, All = projects.ToList(), Work = Work0?.Text() ?? "" };
        RoomPage(Shot s)
        {
            Folder = s.Folder; Pack = s.Pack; set = Net.Parse(s.Set); panelId = s.Panel; projects = s.All; var l = s.Rooms.Select(r => Room.Twin(r.dir, r.state)).ToList(); room = l[0]; mates.AddRange(l.Skip(1)); net = new Net(l, set); net.Cur = net.Nodes.FirstOrDefault(n => n.Id == panelId) ?? net.Root; Plan.Net = net; Around0(); if (s.Work != "" && Cur != null) works[Cur.Key] = Work.Parse(s.Work);
        }
        static RoomPage twin; static string twinKey;
        static RoomPage Twin(Shot s) { string k = s.Full; if (twin != null && twinKey == k) return twin; twin?.Dispose(); twin = null; twin = new RoomPage(s); twinKey = k; return twin; }
        Doc DocOf(string id) => DocList().First(d => d.Id == id);
        /// Виконує роботу на копії й повертає відповідь у потік вікна. Помилка приходить як Exception.
        bool Behind0(Func<RoomPage, object> work, Action<object> done)
        {
            if (room == null || net == null || !IsHandleCreated) return false; var s = Snap(); Backstage.Do(() => { object o; try { o = work(Twin(s)); } catch (Exception e) when (!(e is OutOfMemoryException)) { o = e; twin?.Dispose(); twin = null; } try { if (!IsDisposed && IsHandleCreated) BeginInvoke(new Action(() => done(o))); } catch (InvalidOperationException) { } }); return true;
        }
        /// Остання помилка у фоні: для перевірок.
        public static Exception Broken;
        bool LaterDoc(string id, Func<List<Bitmap>, object> turn, Action<object> done) => Behind0(q => { Papers.Live = true; try { return turn(q.Render(q.DocOf(id))); } finally { Papers.Live = false; } }, o => { if (o is Exception e) Broken = e; done(o); });
        /// Зберігає файл: питає місце, складає у фоні, відкриває готове.
        void Behind(string name, string filter, Func<RoomPage, byte[]> make)
        {
            string path; using (var d = new SaveFileDialog { FileName = Client.Safe(room.Title) + " " + name, Filter = filter, InitialDirectory = room.Folder }) { if (d.ShowDialog(this) != DialogResult.OK) return; path = d.FileName; } string file = Path.GetFileName(path);
            void Put(byte[] b) { try { File.WriteAllBytes(path, b); Say?.Invoke("Збережено: " + file); Launch(path); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say?.Invoke("Не збережено: " + e.Message); } }
            if (Behind0(q => make(q), o => { if (o is byte[] b) Put(b); else { Broken = o as Exception; Say?.Invoke("Не збережено: " + Broken?.Message); } })) Say?.Invoke("Складаю " + file + ". Можна працювати далі"); else Put(make(this));
        }
    }
}
