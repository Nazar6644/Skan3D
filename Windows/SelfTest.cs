using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Skan3D
{
    /// Несправжній телефон і служба кабелю: перевіряють програму без заліза.
    static class SelfTest
    {
        const string Code = "1111222233334444";
        static readonly byte[] salt = Tunnel.Random(16), key = Tunnel.KeyFrom(Code, salt);
        static readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]> {
            { "Предмет 1\tmodel.stl", new byte[2000000] }, { "Предмет 1\trozmiry.txt", new byte[10] }, { "..\\..\\evil\t..\\bad.txt", new byte[5] } };
        static long uploaded;
        /// Скільки разів обірвати файл посередині: як у житті, коли телефон відійшов.
        static int breaks;
        static long resumed;

        static async Task Phone(TcpClient c)
        {
            using (var t = new Tunnel(c))
            {
                var magic = Encoding.ASCII.GetString(await t.Exact(4));
                if (magic == "S3H1") { await t.Raw(Encoding.ASCII.GetBytes("S3H1"), salt, new byte[] { 1 }); return; }
                var d = await t.Exact(48);
                var nonce = Tunnel.Random(32);
                bool ok = d.Take(16).SequenceEqual(Tunnel.Id(key));
                await t.Raw(Encoding.ASCII.GetBytes("S3T1"), new[] { (byte)(ok ? 0 : 1) }, nonce);
                if (!ok) return;
                t.Secure(key, d.Skip(16).ToArray(), nonce, true);
                var head = Encoding.UTF8.GetString(await t.Receive());
                var path = head.Split(' ')[1];
                byte[] body = new byte[0];
                if (path == "/scans") body = Encoding.UTF8.GetBytes(string.Concat(files.Select(f =>
                    string.Join("\t", f.Key.Split('\t').Select(Uri.EscapeDataString)) + "\t" + f.Value.Length + "\t1\n")));
                else if (path.StartsWith("/file/")) body = files[string.Join("\t", path.Substring(6).Split('/').Select(Uri.UnescapeDataString))];
                else
                {
                    long size = long.Parse(head.Split(new[] { "Content-Length: " }, StringSplitOptions.None)[1].Trim());
                    while (uploaded < size) uploaded += (await t.Receive()).Length;
                }
                int from = 0;
                foreach (var l in head.Split(new[] { "\r\n" }, StringSplitOptions.None)) if (l.StartsWith("X-From: ")) from = int.Parse(l.Substring(8));
                if (from > 0) resumed += from;
                body = body.Skip(from).ToArray();
                var h = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\nX-From: {from}\r\n\r\n");
                await t.Send(h, h.Length);
                for (int i = 0; i < body.Length; i += 262144) { var p = body.Skip(i).Take(262144).ToArray(); await t.Send(p, p.Length); if (breaks > 0 && i > 500000) { breaks--; await Task.Delay(200); return; } }
            }
        }

        static async Task Mux(TcpClient c)
        {
            var t = new Tunnel(c);
            var n = BitConverter.ToInt32(await t.Exact(16), 0) - 16;
            var ask = Encoding.UTF8.GetString(await t.Exact(n));
            bool list = ask.Contains("ListDevices");
            string D(int id, string kind) => $"<dict><key>DeviceID</key><integer>{id}</integer><key>MessageType</key><string>Attached</string><key>Properties</key><dict><key>ConnectionType</key><string>{kind}</string><key>DeviceID</key><integer>{id}</integer></dict></dict>";
            bool right = ask.Contains("<integer>7</integer>") && ask.Contains("<integer>36895</integer>");
            var xml = Encoding.UTF8.GetBytes(list
                ? "<plist><dict><key>DeviceList</key><array>" + D(5, "Network") + D(7, "USB") + "</array></dict></plist>"
                : $"<plist><dict><key>MessageType</key><string>Result</string><key>Number</key><integer>{(right ? 0 : 3)}</integer></dict></plist>");
            await t.Raw(BitConverter.GetBytes(16 + xml.Length), BitConverter.GetBytes(1), BitConverter.GetBytes(8), BitConverter.GetBytes(1), xml);
            if (list || !right) t.Dispose(); else await Phone(c);
        }

        static int Listen(Func<TcpClient, Task> serve)
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            Task.Run(async () => { while (true) { var c = await l.AcceptTcpClientAsync(); _ = Task.Run(async () => { try { await serve(c); } catch { c.Close(); } }); } });
            return ((IPEndPoint)l.LocalEndpoint).Port;
        }

        public static async Task Run(string dir, Action<string> log)
        {
            void Need(bool ok, string what) { log((ok ? "ok " : "FAIL ") + what); if (!ok) throw new Exception(what); }
            var address = "127.0.0.1:" + Listen(Phone);
            var state = Path.Combine(dir, "state.txt");
            var c = new Client(state) { Address = address, Folder = Path.Combine(dir, "scans") };
            Need(await Client.IsPhone(address), "телефон знайдено");
            try { await c.Pair("0000000000000000"); Need(false, "неправильний код"); } catch (NotPaired) { Need(true, "неправильний код відхилено"); }
            await c.Pair(Code);
            var got = await c.Sync(_ => { });
            Need(got.Count == 3 && got[0].Size == 2000000, "файли отримано: " + got.Count);
            Need(got.All(g => Path.GetFullPath(g.Path).StartsWith(Path.GetFullPath(c.Folder) + Path.DirectorySeparatorChar)), "усе в межах теки");
            Need((await c.Sync(_ => { })).Count == 0, "повторно нічого не качає");
            File.Delete(got[0].Path);
            Need((await new Client(state) { Address = address, Key = c.Key, Folder = c.Folder }.Sync(_ => { })).Count == 0, "пам'ятає після перезапуску");
            files["Предмет 2027-01-02 10-00-00\tmodel.stl"] = new byte[3000]; await c.Sync(_ => { }); files.Remove("Предмет 2027-01-02 10-00-00\tmodel.stl"); files["Кухоль 2027-01-02 10-00-00\tmodel.stl"] = new byte[3000];
            Need((await c.Sync(_ => { })).Count == 0 && File.Exists(Path.Combine(c.Folder, "Кухоль 2027-01-02 10-00-00", "model.stl")) && !Directory.Exists(Path.Combine(c.Folder, "Предмет 2027-01-02 10-00-00")), "перейменований скан не качається вдруге"); files.Remove("Кухоль 2027-01-02 10-00-00\tmodel.stl");
            var up = Path.Combine(dir, "Деталь №1.stl");
            File.WriteAllBytes(up, new byte[700000]);
            await c.Upload(up);
            Need(uploaded == 700000, "надіслано на телефон");
            // Два обриви посередині файлу й файл, який на мить зайняла інша програма.
            File.Delete(state); breaks = 2; resumed = 0;
            var flaky = new Client(state) { Address = address, Key = c.Key, Folder = c.Folder };
            var busy = Path.Combine(c.Folder, "Предмет 1", "rozmiry.txt");
            var hold = new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.None);
            _ = Task.Delay(1500).ContinueWith(_ => hold.Dispose());
            Need((await flaky.Sync(_ => { })).Count == 3 && breaks == 0 && resumed > 500000, $"обриви не заважають, продовжено з {resumed / 1024} КБ");
            Need(new FileInfo(Path.Combine(c.Folder, "Предмет 1", "model.stl")).Length == 2000000, "файл після обривів цілий");
            Need(Client.Typed(" 192.168.0.15 ") == "192.168.0.15:8080" && Client.Typed("абв") == null, "адреса руками");
            Need((await Client.Find(new[] { "127.0.0.1:1", address })) == address, "знайдено за відомою адресою");
            Usb.ServicePort = 1; Need((await Client.Why()).Contains("iTunes"), "пояснює, чому немає кабелю");
            Usb.ServicePort = Listen(Mux);
            Need(await Client.Find(new string[0]) == Client.Cable + ":8080", "телефон знайдено через кабель");
            c.Address = Client.Cable;
            File.Delete(state);
            Need((await new Client(state) { Address = Client.Cable, Key = c.Key, Folder = c.Folder }.Sync(_ => { })).Count == 3, "файли через кабель");
        }
    }
}
