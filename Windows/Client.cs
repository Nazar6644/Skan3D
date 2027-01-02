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
    /// Телефон на зв'язку, але файл не записується на диск.
    class DiskError : Exception { public DiskError(string m) : base(m) { } }

    class Received { public string Scan, File, Path; public long Size; }

    /// Розмова з телефоном. З'єднання завжди починає ноутбук, тому брандмауер не заважає.
    class Client
    {
        public const string Cable = "usb";
        /// «Скан 3D» слухає порт 8080, VOLTUM – 8081: кожен додаток має свій код і свій ключ.
        public int Port = 8080; public string Service = "_skan3d", App = "Скан 3D"; public string Wire => Cable + ":" + Port; public bool ByCable => Address != null && Address.StartsWith(Cable);
        /// Куди класти скан з такою назвою; null – у теку сканів.
        public Func<string, string> Shelf;
        /// "usb:порт" або "адреса:порт".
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
            var p = address.Split(':');
            if (p[0] == Cable) return new Tunnel(await Usb.Connect(p.Length > 1 ? int.Parse(p[1]) : 8080));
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

        /// Мережі ноутбука, у яких може бути телефон.
        public static List<System.Net.IPAddress> Networks()
        {
            var o = new List<System.Net.IPAddress>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var a in n.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                {
                    var b = a.Address.GetAddressBytes();
                    // Лише приватні мережі: 10.x, 172.16–31.x, 192.168.x.
                    if (b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 192 && b[1] == 168) o.Add(a.Address);
                }
            }
            return o;
        }

        /// Телефон сам оголошує себе в мережі (Bonjour): питаємо, хто тут.
        static async Task<List<string>> Announced(List<System.Net.IPAddress> nets, int ms, int port, string service)
        {
            var ask = new byte[] { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 }.Concat(new[] { service, "_tcp", "local" }.SelectMany(p => new[] { (byte)p.Length }.Concat(Encoding.ASCII.GetBytes(p)))).Concat(new byte[] { 0, 0, 12, 0x80, 1 }).ToArray();
            var all = await Task.WhenAll(nets.Select(async net =>
            {
                var found = new List<string>();
                try
                {
                    using (var u = new UdpClient(new System.Net.IPEndPoint(net, 0)))
                    {
                        var to = new System.Net.IPEndPoint(System.Net.IPAddress.Parse("224.0.0.251"), 5353);
                        var end = DateTime.UtcNow.AddMilliseconds(ms);
                        await u.SendAsync(ask, ask.Length, to);
                        while (true)
                        {
                            int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                            if (left <= 0) break;
                            var get = u.ReceiveAsync();
                            if (await Task.WhenAny(get, Task.Delay(left)) != get) { _ = get.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); break; }
                            var r = await get;
                            if (Encoding.ASCII.GetString(r.Buffer).Contains(service)) { var a = r.RemoteEndPoint.Address + ":" + port; if (!found.Contains(a)) found.Add(a); break; }
                        }
                    }
                }
                catch (SocketException) { }
                return found;
            }));
            return all.SelectMany(x => x).ToList();
        }

        /// Перша адреса, що відповіла; решту не чекаємо.
        static async Task<string> First(IEnumerable<string> list, int ms, int parallel)
        {
            var gate = new SemaphoreSlim(parallel);
            bool stop = false;
            var run = list.Distinct().Select(async h =>
            {
                await gate.WaitAsync();
                try { return !stop && await IsPhone(h, ms) ? h : null; } finally { gate.Release(); }
            }).ToList();
            while (run.Count > 0)
            {
                var t = await Task.WhenAny(run);
                run.Remove(t);
                if (await t != null) { stop = true; return await t; }
            }
            return null;
        }

        /// Кабель, відомі адреси й оголошення телефона одночасно; перебір мережі лише наостанок.
        public static async Task<string> Find(IEnumerable<string> known, int port = 8080, string service = "_skan3d", bool sweep = true)
        {
            if (await IsPhone(Cable + ":" + port)) return Cable + ":" + port;
            var old = known.Where(k => !string.IsNullOrEmpty(k) && !k.StartsWith(Cable)).Select(k => k.EndsWith(":8080") || k.EndsWith(":8081") ? k.Split(':')[0] + ":" + port : k).ToList();
            var nets = Networks();
            var quick = First(old, 2500, 16);
            var told = Announced(nets, 1500, port, service);
            var hit = await First(await told, 2500, 16) ?? await quick;
            if (hit != null || !sweep) return hit;
            return await First(nets.SelectMany(n => { var b = n.GetAddressBytes(); return Enumerable.Range(1, 254).Where(i => i != b[3]).Select(i => $"{b[0]}.{b[1]}.{b[2]}.{i}:{port}"); }), 1200, 96);
        }

        /// Адреса, яку ввели руками: порт можна не писати.
        public static string Typed(string s)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"(\d{1,3}(?:\.\d{1,3}){3})(?::(\d{2,5}))?");
            return m.Success ? m.Groups[1].Value + ":" + (m.Groups[2].Success ? m.Groups[2].Value : "8080") : null;
        }

        /// Чому телефона не видно: конкретно, що зробити.
        public static async Task<string> Why()
        {
            var usb = await Usb.State();
            if (usb == Usb.Seen) return "Телефон видно через кабель, але додаток не відповідає. Розблокуй телефон і відкрий на ньому VOLTUM або «Скан 3D».";
            var nets = Networks();
            var cable = usb == Usb.NoService ? "Кабель: служба Apple не працює, відкрий iTunes." : "Кабель: телефон не під'єднано або на ньому не натиснуто «Довіряти».";
            return cable + "\r\n" + (nets.Count == 0 ? "Wi-Fi: ноутбук не в мережі." : "Wi-Fi: ноутбук у мережі " + string.Join(", ", nets.Select(n => string.Join(".", n.GetAddressBytes().Take(3)) + ".x")) + ". Телефон має бути в тій самій: порівняй із його адресою на вкладці «Ноутбук».");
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
            public Tunnel T; public int Status; public long Size, From; public byte[] Rest;
            public void Dispose() => T.Dispose();
            public async Task Copy(Stream to, Action<long> report = null)
            {
                long left = Size;
                var part = Rest;
                while (true)
                {
                    int n = (int)Math.Min(left, part.Length);
                    await to.WriteAsync(part, 0, n);
                    left -= n;
                    if (n > 0) report?.Invoke(Size - left);
                    if (left == 0) return;
                    part = await T.Receive();
                }
            }
            public async Task<string> Text() { using (var m = new MemoryStream()) { await Copy(m); return Encoding.UTF8.GetString(m.ToArray()); } }
        }

        async Task<Reply> Ask(string method, string path, Stream body = null, long size = 0, byte[] key = null, long from = 0)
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
                var head = Encoding.ASCII.GetBytes($"{method} {path} HTTP/1.1\r\nContent-Length: {size}\r\n{(from > 0 ? "X-From: " + from + "\r\n" : "")}\r\n");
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
                var at = lines.FirstOrDefault(l => l.StartsWith("X-From:", StringComparison.OrdinalIgnoreCase));
                if (at != null) r.From = long.Parse(at.Substring(7));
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

        /// Обрив зв'язку: пробуємо знову, перш ніж вирішити, що телефона немає.
        static async Task<T> Again<T>(Func<Task<T>> what)
        {
            for (int i = 0; ; i++)
                try { return await what(); }
                catch (Exception e) when (i < 2 && !(e is NotPaired) && !(e is DiskError)) { await Task.Delay(700 * (i + 1)); }
        }

        /// OneDrive чи антивірус можуть на мить зайняти файл: це не привід рвати зв'язок.
        static async Task Disk(Action a)
        {
            for (int i = 0; ; i++)
                try { a(); return; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (i >= 12) throw new DiskError(e.Message);
                    await Task.Delay(400);
                }
        }

        /// Недокачане лежить окремо від теки сканів, щоб хмара його не чіпала.
        string Part(string key, string mark)
        {
            var dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(statePath)), "part");
            Directory.CreateDirectory(dir);
            using (var h = System.Security.Cryptography.SHA256.Create()) return Path.Combine(dir, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key + "|" + mark)), 0, 12).Replace("-", ""));
        }

        /// Завантажує все, чого ще не було. Видалене на ноутбуці вдруге не качає. Обірваний файл продовжує.
        public async Task<List<Received>> Sync(Action<string> progress, Action<Received> ready = null)
        {
            var got = new List<Received>();
            var text = await Again(async () => { using (var r = await Ask("GET", "/scans")) return await r.Text(); });
            var list = text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')).ToList(); Renamed(list.Select(p => p[0]).Distinct().ToList());
            var todo = list.Where(p => !(done.TryGetValue(p[0] + "/" + p[1], out var old) && old == p[2] + "|" + p[3])).ToList();
            long all = todo.Sum(p => long.Parse(p[2])), before = 0;
            for (int k = 0; k < todo.Count; k++)
            {
                var p = todo[k];
                string scan = Uri.UnescapeDataString(p[0]), file = Uri.UnescapeDataString(p[1]), key = p[0] + "/" + p[1], mark = p[2] + "|" + p[3], part = Part(key, mark);
                long size = long.Parse(p[2]);
                await Again(async () =>
                {
                    long have = File.Exists(part) ? new FileInfo(part).Length : 0;
                    if (have > size) { File.Delete(part); have = 0; }
                    using (var r = await Ask("GET", "/file/" + p[0] + "/" + p[1], from: have))
                    using (var to = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write))
                    {
                        // Старий додаток не вміє продовжувати й шле все спочатку.
                        to.SetLength(r.From); to.Position = r.From;
                        var last = DateTime.MinValue;
                        await r.Copy(to, n =>
                        {
                            if ((DateTime.UtcNow - last).TotalMilliseconds < 250) return;
                            last = DateTime.UtcNow;
                            progress($"Файл {k + 1} з {todo.Count}, {(before + r.From + n) * 100 / Math.Max(1, all)}%. {scan}: {file}");
                        });
                    }
                    return 0;
                });
                before += size;
                var dir = Shelf?.Invoke(scan) ?? Path.Combine(Folder, Safe(scan)); var path = Path.Combine(dir, Safe(file));
                await Disk(() => { Directory.CreateDirectory(dir); File.Copy(part, path, true); });
                try { File.Delete(part); } catch (IOException) { }
                done[key] = mark;
                await Disk(() => File.WriteAllLines(statePath, done.Select(d => d.Key + "\t" + d.Value)));
                var g = new Received { Scan = scan, File = file, Path = path, Size = new FileInfo(path).Length };
                got.Add(g); ready?.Invoke(g);
            }
            return got;
        }

        /// Скан перейменували на телефоні: дата в назві та сама, тому перейменовуємо й теку тут, а не качаємо вдруге.
        void Renamed(List<string> now)
        {
            string Stamp(string n) { var m = System.Text.RegularExpressions.Regex.Match(Uri.UnescapeDataString(n), @" \d{4}-\d\d-\d\d \d\d-\d\d-\d\d$"); return m.Success ? m.Value : null; }
            var known = done.Keys.Select(k => k.Substring(0, k.IndexOf('/'))).Distinct().ToList(); bool any = false;
            foreach (var old in known.Where(k => !now.Contains(k) && Stamp(k) != null))
            {
                var same = now.Where(n => !known.Contains(n) && Stamp(n) == Stamp(old)).ToList(); if (same.Count != 1) continue; string a = Uri.UnescapeDataString(old), b = Uri.UnescapeDataString(same[0]); if (Shelf?.Invoke(a) != null || Shelf?.Invoke(b) != null) continue;
                string from = Path.Combine(Folder, Safe(a)), to = Path.Combine(Folder, Safe(b)); if (!Directory.Exists(from) || Directory.Exists(to)) continue; try { Directory.Move(from, to); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { continue; }
                foreach (var k in done.Keys.Where(k => k.StartsWith(old + "/")).ToList()) { done[same[0] + k.Substring(old.Length)] = done[k]; done.Remove(k); } any = true;
            }
            if (any) try { File.WriteAllLines(statePath, done.Select(d => d.Key + "\t" + d.Value)); } catch (IOException) { }
        }

        /// Коротка відповідь телефона цілою: стан об'єктів, журнал робіт.
        public async Task<string> Get(string path) { using (var r = await Ask("GET", path)) return await r.Text(); }
        public async Task Put(string path, byte[] body) { using (var m = new MemoryStream(body)) using (await Ask("PUT", path, m, body.Length)) { } }

        public async Task Upload(string file)
        {
            using (var stream = File.OpenRead(file))
            using (await Ask("PUT", "/upload/" + Uri.EscapeDataString(Path.GetFileName(file)), stream, stream.Length)) { }
        }
    }
}
