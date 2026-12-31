using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Skan3D
{
    class NotPaired : Exception { }

    class Received { public string Scan, File, Path; public long Size; }

    /// Розмова з телефоном. З'єднання завжди починає ноутбук, тому брандмауер не заважає.
    class Client
    {
        public const string Cable = "usb";
        /// "usb" або "адреса:порт".
        public string Address, Folder;
        public byte[] Key;
        readonly string statePath;
        readonly Dictionary<string, string> done = new Dictionary<string, string>();

        public Client(string statePath)
        {
            this.statePath = statePath;
            if (File.Exists(statePath))
                foreach (var line in File.ReadAllLines(statePath))
                {
                    var p = line.Split('\t');
                    if (p.Length == 2) done[p[0]] = p[1];
                }
        }

        static async Task<Tunnel> Open(string address, int ms = 3000)
        {
            if (address == Cable) return new Tunnel(await Usb.Connect(8080));
            var p = address.Split(':');
            var c = new TcpClient();
            var t = c.ConnectAsync(p[0], int.Parse(p[1]));
            if (await Task.WhenAny(t, Task.Delay(ms)) != t || t.IsFaulted)
            {
                _ = t.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
                c.Close();
                throw new IOException("Телефон не відповідає");
            }
            return new Tunnel(c);
        }

        /// Сіль для коду, або null, якщо це не наш додаток.
        static async Task<byte[]> Hello(string address, int ms)
        {
            try
            {
                using (var t = await Open(address, ms))
                {
                    var ask = t.Raw(Encoding.ASCII.GetBytes("S3H1")).ContinueWith(x => { x.GetAwaiter().GetResult(); return t.Exact(21); }).Unwrap();
                    if (await Task.WhenAny(ask, Task.Delay(4000)) != ask)
                    {
                        _ = ask.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
                        return null;
                    }
                    var r = await ask;
                    return Encoding.ASCII.GetString(r, 0, 4) == "S3H1" ? r.Skip(4).Take(16).ToArray() : null;
                }
            }
            catch { return null; }
        }
        public static async Task<bool> IsPhone(string address, int ms = 1500) => await Hello(address, ms) != null;

        /// Спершу кабель, потім остання адреса, потім усі мережі ноутбука, разом із точкою доступу.
        public static async Task<string> Find(string last)
        {
            if (await IsPhone(Cable)) return Cable;
            if (!string.IsNullOrEmpty(last) && last != Cable && await IsPhone(last)) return last;
            var hosts = new HashSet<string>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in n.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                {
                    var b = a.Address.GetAddressBytes();
                    // Лише приватні мережі: 10.x, 172.16–31.x, 192.168.x.
                    if (!(b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 192 && b[1] == 168)) continue;
                    for (int i = 1; i < 255; i++) if (i != b[3]) hosts.Add($"{b[0]}.{b[1]}.{b[2]}.{i}:8080");
                }
            }
            using (var gate = new SemaphoreSlim(64))
            {
                var found = await Task.WhenAll(hosts.Select(async h =>
                {
                    await gate.WaitAsync();
                    try { return await IsPhone(h, 600) ? h : null; } finally { gate.Release(); }
                }));
                return found.FirstOrDefault(u => u != null);
            }
        }

        public async Task Pair(string code)
        {
            var salt = await Hello(Address, 3000) ?? throw new IOException();
            var key = await Task.Run(() => Tunnel.KeyFrom(code, salt));
            using (var r = await Ask("GET", "/scans", null, 0, key)) await r.Text();
            Key = key;
        }

        class Reply : IDisposable
        {
            public Tunnel T; public int Status; public long Size; public byte[] Rest;
            public void Dispose() => T.Dispose();
            public async Task Copy(Stream to)
            {
                long left = Size;
                var part = Rest;
                while (true)
                {
                    int n = (int)Math.Min(left, part.Length);
                    await to.WriteAsync(part, 0, n);
                    left -= n;
                    if (left == 0) return;
                    part = await T.Receive();
                }
            }
            public async Task<string> Text() { using (var m = new MemoryStream()) { await Copy(m); return Encoding.UTF8.GetString(m.ToArray()); } }
        }

        async Task<Reply> Ask(string method, string path, Stream body = null, long size = 0, byte[] key = null)
        {
            key = key ?? Key ?? throw new NotPaired();
            var t = await Open(Address);
            try
            {
                var nonce = Tunnel.Random(32);
                await t.Raw(Encoding.ASCII.GetBytes("S3T1"), Tunnel.Id(key), nonce);
                var h = await t.Exact(37);
                if (Encoding.ASCII.GetString(h, 0, 4) != "S3T1") throw new IOException();
                if (h[4] != 0) throw new NotPaired();
                t.Secure(key, nonce, h.Skip(5).ToArray(), false);
                var head = Encoding.ASCII.GetBytes($"{method} {path} HTTP/1.1\r\nContent-Length: {size}\r\n\r\n");
                await t.Send(head, head.Length);
                if (body != null)
                {
                    var buffer = new byte[262144];
                    int n;
                    while ((n = await body.ReadAsync(buffer, 0, buffer.Length)) > 0) await t.Send(buffer, n);
                }
                var got = new List<byte>();
                int end = -1;
                while (end < 0)
                {
                    got.AddRange(await t.Receive());
                    for (int i = 0; i + 3 < got.Count && end < 0; i++)
                        if (got[i] == 13 && got[i + 1] == 10 && got[i + 2] == 13 && got[i + 3] == 10) end = i;
                    if (end < 0 && got.Count > 65536) throw new IOException();
                }
                var lines = Encoding.UTF8.GetString(got.GetRange(0, end).ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
                var len = lines.First(l => l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase));
                var r = new Reply { T = t, Status = int.Parse(lines[0].Split(' ')[1]), Size = long.Parse(len.Substring(15)), Rest = got.Skip(end + 4).ToArray() };
                if (r.Status != 200) throw new IOException("Телефон відповів: " + r.Status);
                return r;
            }
            catch { t.Dispose(); throw; }
        }

        /// Ім'я від телефона стає лише ім'ям файлу, без шляхів.
        public static string Safe(string name)
        {
            const string bad = "<>:\"/\\|?*";
            var s = new string(name.Select(c => c < 32 || bad.IndexOf(c) >= 0 ? '_' : c).ToArray()).Trim().TrimEnd('.');
            return s.Length == 0 ? "_" : s;
        }

        /// Завантажує все, чого ще не було. Видалене на ноутбуці вдруге не качає.
        public async Task<List<Received>> Sync(Action<string> progress)
        {
            var got = new List<Received>();
            string text;
            using (var r = await Ask("GET", "/scans")) text = await r.Text();
            foreach (var line in text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = line.Split('\t');
                string scan = Uri.UnescapeDataString(p[0]), file = Uri.UnescapeDataString(p[1]), key = p[0] + "/" + p[1], mark = p[2] + "|" + p[3];
                if (done.TryGetValue(key, out var old) && old == mark) continue;
                progress($"{scan}: {file}");
                var dir = Path.Combine(Folder, Safe(scan));
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, Safe(file)), part = path + ".part";
                using (var r = await Ask("GET", "/file/" + p[0] + "/" + p[1]))
                using (var to = File.Create(part)) await r.Copy(to);
                if (File.Exists(path)) File.Delete(path);
                File.Move(part, path);
                done[key] = mark;
                File.WriteAllLines(statePath, done.Select(d => d.Key + "\t" + d.Value));
                got.Add(new Received { Scan = scan, File = file, Path = path, Size = new FileInfo(path).Length });
            }
            return got;
        }

        public async Task Upload(string file)
        {
            using (var stream = File.OpenRead(file))
            using (await Ask("PUT", "/upload/" + Uri.EscapeDataString(Path.GetFileName(file)), stream, stream.Length)) { }
        }
    }
}
