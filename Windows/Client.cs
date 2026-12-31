using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Skan3D
{
    class NotPaired : Exception { }

    class Received { public string Scan, File, Path; public long Size; }

    /// Розмова з телефоном. З'єднання завжди починає ноутбук, тому брандмауер не заважає.
    class Client
    {
        public string Url, Token, Folder;
        readonly string statePath;
        readonly Dictionary<string, string> done = new Dictionary<string, string>();
        static readonly HttpClient http = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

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

        static async Task<string> Text(HttpRequestMessage r, int ms)
        {
            using (var stop = new CancellationTokenSource(ms))
            using (var a = await http.SendAsync(r, stop.Token))
            {
                if (a.StatusCode == HttpStatusCode.Unauthorized || a.StatusCode == HttpStatusCode.Forbidden) throw new NotPaired();
                a.EnsureSuccessStatusCode();
                return await a.Content.ReadAsStringAsync();
            }
        }

        static T Json<T>(string s) => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<T>(s);

        HttpRequestMessage Request(HttpMethod m, string path)
        {
            var r = new HttpRequestMessage(m, Url + path);
            r.Headers.Add("X-Token", Token ?? "");
            r.Headers.ExpectContinue = false;
            return r;
        }

        public static async Task<bool> IsPhone(string url, int ms = 1500)
        {
            try { return (await Text(new HttpRequestMessage(HttpMethod.Get, url + "/api/hello"), ms)).Contains("skan3d"); }
            catch { return false; }
        }

        /// Спершу остання адреса, потім уся домашня мережа.
        public static async Task<string> Find(string last)
        {
            if (!string.IsNullOrEmpty(last) && await IsPhone(last)) return last;
            var hosts = new HashSet<string>();
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var ip = n.GetIPProperties();
                if (!ip.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork)) continue;
                foreach (var a in ip.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork))
                {
                    var b = a.Address.GetAddressBytes();
                    for (int i = 1; i < 255; i++) if (i != b[3]) hosts.Add($"{b[0]}.{b[1]}.{b[2]}.{i}");
                }
            }
            using (var gate = new SemaphoreSlim(64))
            {
                var found = await Task.WhenAll(hosts.Select(async h =>
                {
                    await gate.WaitAsync();
                    try
                    {
                        using (var t = new TcpClient())
                        {
                            var c = t.ConnectAsync(h, 8080);
                            if (await Task.WhenAny(c, Task.Delay(600)) != c || c.IsFaulted)
                            {
                                _ = c.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
                                return null;
                            }
                        }
                        var url = $"http://{h}:8080";
                        return await IsPhone(url) ? url : null;
                    }
                    catch { return null; }
                    finally { gate.Release(); }
                }));
                return found.FirstOrDefault(u => u != null);
            }
        }

        public async Task Pair(string code)
        {
            var s = await Text(new HttpRequestMessage(HttpMethod.Get, Url + "/api/pair?code=" + Uri.EscapeDataString(code)), 5000);
            Token = Json<Dictionary<string, string>>(s)["token"];
        }

        /// Ім'я від телефона стає лише ім'ям файлу, без шляхів.
        public static string Safe(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var s = new string(name.Select(c => bad.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
            return s.Length == 0 ? "_" : s;
        }

        class ScanInfo { public string name { get; set; } public List<FileInfoJson> files { get; set; } }
        class FileInfoJson { public string name { get; set; } public long size { get; set; } public long time { get; set; } }

        /// Завантажує все, чого ще не було. Видалене на ноутбуці вдруге не качає.
        public async Task<List<Received>> Sync(Action<string> progress)
        {
            var got = new List<Received>();
            var scans = Json<List<ScanInfo>>(await Text(Request(HttpMethod.Get, "/api/scans"), 8000));
            foreach (var s in scans)
                foreach (var f in s.files)
                {
                    string key = s.name + "/" + f.name, mark = f.size + "|" + f.time;
                    if (done.TryGetValue(key, out var old) && old == mark) continue;
                    progress($"{s.name}: {f.name}");
                    var dir = Path.Combine(Folder, Safe(s.name));
                    Directory.CreateDirectory(dir);
                    string path = Path.Combine(dir, Safe(f.name)), part = path + ".part";
                    await Download("/api/file/" + Uri.EscapeDataString(s.name) + "/" + Uri.EscapeDataString(f.name), part, f.size);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(part, path);
                    done[key] = mark;
                    File.WriteAllLines(statePath, done.Select(d => d.Key + "\t" + d.Value));
                    got.Add(new Received { Scan = s.name, File = f.name, Path = path, Size = f.size });
                }
            return got;
        }

        async Task Download(string path, string target, long size)
        {
            using (var stop = new CancellationTokenSource(15000))
            using (var a = await http.SendAsync(Request(HttpMethod.Get, path), HttpCompletionOption.ResponseHeadersRead, stop.Token))
            {
                a.EnsureSuccessStatusCode();
                using (var from = await a.Content.ReadAsStreamAsync())
                using (var to = File.Create(target))
                {
                    var buffer = new byte[262144];
                    while (true)
                    {
                        var read = from.ReadAsync(buffer, 0, buffer.Length);
                        if (await Task.WhenAny(read, Task.Delay(15000)) != read)
                        {
                            _ = read.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);
                            throw new TimeoutException();
                        }
                        if (read.Result == 0) break;
                        await to.WriteAsync(buffer, 0, read.Result);
                    }
                }
            }
            if (new FileInfo(target).Length != size) { File.Delete(target); throw new IOException("Файл передано не повністю"); }
        }

        public async Task Upload(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                var r = Request(HttpMethod.Put, "/api/upload/" + Uri.EscapeDataString(Path.GetFileName(file)));
                r.Content = new StreamContent(stream);
                await Text(r, 600000);
            }
        }
    }
}
