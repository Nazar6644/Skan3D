using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using Skan3D;
Directory.CreateDirectory(args[2]);
var c = new Client(Path.Combine(args[2], "state.txt")) { Address = args[0], Folder = Path.Combine(args[2], "scans") };
void Need(bool ok, string what) { Console.WriteLine((ok ? "ok " : "FAIL ") + what); if (!ok) Environment.Exit(1); }
Need(await Client.IsPhone(args[0]), "interop: додаток відповідає");
try { await c.Pair("0000000000000000"); Need(false, "interop: чужий код"); } catch (NotPaired) { Need(true, "interop: чужий код відхилено"); }
await c.Pair(args[1]);
Need((await c.Sync(_ => { })).Any(g => g.File == "model.stl" && g.Size == 3000000), "interop: скан отримано");
{
    var part = Directory.CreateDirectory(Path.Combine(args[2], "part"));
    File.Delete(Path.Combine(args[2], "state.txt"));
    int calls = 0;
    var again = new Client(Path.Combine(args[2], "state.txt")) { Address = args[0], Key = c.Key, Folder = c.Folder };
    try { await again.Sync(_ => { if (++calls == 1) throw new DiskError("обрив"); }); } catch (DiskError) { }
    long left = part.GetFiles().Select(f => f.Length).DefaultIfEmpty(0).Max();
    Need(left > 0 && (await again.Sync(_ => { })).Any(g => g.File == "model.stl" && g.Size == 3000000), $"interop: продовження з {left} байтів");
}
var up = Path.Combine(args[2], "up.stl");
File.WriteAllBytes(up, Tunnel.Random(1500000));
await c.Upload(up);
try { await c.Pair(args[1]); Need(false, "interop: код одноразовий"); } catch (NotPaired) { Need(true, "interop: код одноразовий"); }
// Правильний ідентифікатор, але без ключа: підроблений запис має бути відкинутий.
using (var tcp = new TcpClient("127.0.0.1", 8080))
{
    var t = new Tunnel(tcp);
    var n = Tunnel.Random(32);
    await t.Raw(Encoding.ASCII.GetBytes("S3T1"), Tunnel.Id(c.Key), n);
    var h = await t.Exact(37);
    t.Secure(Tunnel.Random(32), n, h.Skip(5).ToArray(), false);
    var q = Encoding.ASCII.GetBytes("GET /scans HTTP/1.1\r\n\r\n");
    await t.Send(q, q.Length);
    try { await t.Exact(1); Need(false, "interop: підробка"); } catch (Exception e) when (e is IOException) { Need(true, "interop: підробку відхилено"); }
}
