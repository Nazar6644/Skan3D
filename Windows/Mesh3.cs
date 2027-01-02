using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Матеріал: колір у лінійному просторі, прозорість і візерунок плитки чи дощок – розмір, зсув рядів, другий колір і шов.
    class Ton { public float R = 0.8f, G = 0.8f, B = 0.8f, A = 1, W, H, Off, Seam, R2, G2, B2, Rs, Gs, Bs; public static Ton Of(float[] v) { float At(int i) => i < v.Length ? v[i] : 0; return new Ton { R = At(0), G = At(1), B = At(2), A = v.Length > 3 ? v[3] : 1, W = At(4), H = At(5), Off = At(6), Seam = At(7), R2 = At(8), G2 = At(9), B2 = At(10), Rs = At(11), Gs = At(12), Bs = At(13) }; } public float[] All => new[] { R, G, B, A, W, H, Off, Seam, R2, G2, B2, Rs, Gs, Bs }; }

    /// Предмет тривимірної сцени. Вершини в метрах: X праворуч, Y вгору, Z до глядача – як у glTF, тож план – це X і Z.
    class Solid
    {
        public string Name = "", Group = "", Note = ""; /* Напрям угору файл не вказав. */ public bool Loose; public float[] V = new float[0]; public int Count => V.Length / 9; public float[] Color = { 0.8f, 0.8f, 0.8f, 1 }; /// Матеріали з файлу й номер матеріалу кожного трикутника; null – увесь предмет кольору Color.
        public Ton[] Tons; public byte[] Skin; /// 0 – звичайний, 1 – стіни, двері й вікна, 2 – стеля та все під нею, 3 – тонке на стіні (картини, молдинги, штори): зрізається разом зі стіною. Lift – на скільки піднято поверх. Floor – поверх, з якого предмет.
        public int Role, Floor; public float Lift; /// Тека кімнати, для якої програма побудувала цей предмет.
        public string Dir = ""; /// Предмет із файлу Blender, а не побудований із креслення.
        public bool Model;
        float[] box; public float[] Box { get { if (box != null) return box; var b = new[] { 1e9f, 1e9f, 1e9f, -1e9f, -1e9f, -1e9f }; for (int i = 0; i < V.Length; i++) { int k = i % 3; if (V[i] < b[k]) b[k] = V[i]; if (V[i] > b[3 + k]) b[3 + k] = V[i]; } return box = b; } }
        public void Map(Func<float, float, float, (double x, double y, double z)> f) { for (int i = 0; i < V.Length; i += 3) { var p = f(V[i], V[i + 1], V[i + 2]); V[i] = (float)p.x; V[i + 1] = (float)p.y; V[i + 2] = (float)p.z; } box = null; }
    }

    /// Сцена з файлу: .glb і .gltf читаються самі, .obj теж, .blend – через Blender на цьому комп'ютері.
    static class Scene3
    {
        static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };
        static double D(object o) => Convert.ToDouble(o, CultureInfo.InvariantCulture); static int I(object o) => Convert.ToInt32(o, CultureInfo.InvariantCulture);
        static Dictionary<string, object> Map(object o) => o as Dictionary<string, object> ?? new Dictionary<string, object>(); static List<object> List(Dictionary<string, object> m, string k) => m.TryGetValue(k, out var v) && v is System.Collections.IEnumerable e && !(v is string) ? e.Cast<object>().ToList() : new List<object>();

        public static List<Solid> Open(string file)
        {
            var ext = Path.GetExtension(file).ToLowerInvariant(); var s = ext == ".glb" || ext == ".gltf" ? Gltf(file) : ext == ".obj" ? Obj(file) : ext == ".blend" ? Blend(file) : throw new InvalidDataException("Підтримуються файли .blend, .glb, .gltf і .obj");
            s.RemoveAll(o => o.Count == 0); if (s.Count == 0) throw new InvalidDataException("У файлі немає жодного предмета з поверхнею"); return s;
        }

        // MARK: glTF

        static List<Solid> Gltf(string file)
        {
            var raw = File.ReadAllBytes(file); byte[] bin = null; string text; if (raw.Length > 20 && BitConverter.ToUInt32(raw, 0) == 0x46546C67)
            {
                int at = 12; text = null; while (at + 8 <= raw.Length) { int n = BitConverter.ToInt32(raw, at); uint kind = BitConverter.ToUInt32(raw, at + 4); if (n < 0 || at + 8 + n > raw.Length) throw new InvalidDataException("Файл .glb обірваний"); if (kind == 0x4E4F534A) text = Encoding.UTF8.GetString(raw, at + 8, n); else if (kind == 0x004E4942 && bin == null) { bin = new byte[n]; Buffer.BlockCopy(raw, at + 8, bin, 0, n); } at += 8 + n; }
                if (text == null) throw new InvalidDataException("У файлі .glb немає опису сцени");
            }
            else text = Encoding.UTF8.GetString(raw).TrimStart('\uFEFF');
            var j = Js().Deserialize<Dictionary<string, object>>(text); if (List(j, "extensionsRequired").Any(x => (string)x == "KHR_draco_mesh_compression" || (string)x == "EXT_meshopt_compression")) throw new InvalidDataException("Файл стиснено. В експорті Blender вимкни «Compression»");
            var bufs = List(j, "buffers").Select((b, i) => { var m = Map(b); if (!m.TryGetValue("uri", out var u)) return bin; var s = (string)u; if (s.StartsWith("data:")) return Convert.FromBase64String(s.Substring(s.IndexOf(',') + 1)); var p = Path.Combine(Path.GetDirectoryName(file), Uri.UnescapeDataString(s)); if (Path.GetFullPath(p).StartsWith(Path.GetFullPath(Path.GetDirectoryName(file))) && File.Exists(p)) return File.ReadAllBytes(p); throw new InvalidDataException("Поруч немає файлу " + s); }).ToList();
            var views = List(j, "bufferViews").Select(Map).ToList(); var acc = List(j, "accessors").Select(Map).ToList();
            double[] Read(int a, int width)
            {
                var m = acc[a]; int n = I(m["count"]), type = I(m["componentType"]); var o = new double[n * width]; if (!m.TryGetValue("bufferView", out var bv)) return o; var v = views[I(bv)]; var b = bufs[I(v["buffer"])]; int size = type == 5126 || type == 5125 ? 4 : type == 5123 || type == 5122 ? 2 : 1, at = (v.TryGetValue("byteOffset", out var x) ? I(x) : 0) + (m.TryGetValue("byteOffset", out var y) ? I(y) : 0), step = v.TryGetValue("byteStride", out var s) ? I(s) : size * width;
                for (int i = 0; i < n; i++) for (int k = 0; k < width; k++) { int p = at + i * step + k * size; o[i * width + k] = type == 5126 ? BitConverter.ToSingle(b, p) : type == 5125 ? BitConverter.ToUInt32(b, p) : type == 5123 ? BitConverter.ToUInt16(b, p) : type == 5122 ? BitConverter.ToInt16(b, p) : b[p]; } return o;
            }
            var nodes = List(j, "nodes").Select(Map).ToList(); var meshes = List(j, "meshes").Select(Map).ToList(); var looks = List(j, "materials").Select(Map).Select(m => { var pb = m.TryGetValue("pbrMetallicRoughness", out var pm) ? Map(pm) : new Dictionary<string, object>(); var c = pb.ContainsKey("baseColorFactor") ? List(pb, "baseColorFactor").Select(x => (float)D(x)).ToArray() : new[] { 0.8f, 0.8f, 0.8f, 1 }; var t = Ton.Of(c); if (!(m.TryGetValue("alphaMode", out var am) && (string)am != "OPAQUE")) t.A = 1; if (m.TryGetValue("extensions", out var ex0) && Map(ex0).TryGetValue("KHR_materials_transmission", out var tr) && Map(tr).TryGetValue("transmissionFactor", out var tf) && D(tf) > 0.3) t.A = 0.3f; if (m.TryGetValue("extras", out var ex2) && Map(ex2).ContainsKey("voltum_brick")) { var q = List(Map(ex2), "voltum_brick").Select(x => (float)D(x)).ToArray(); if (q.Length == 10) t = Ton.Of(new[] { t.R, t.G, t.B, t.A }.Concat(q).ToArray()); } return t; }).ToList(); var outp = new List<Solid>();
            double[] Local(Dictionary<string, object> n)
            {
                if (n.ContainsKey("matrix")) return List(n, "matrix").Select(D).ToArray(); double[] V(string k, params double[] d) => n.ContainsKey(k) ? List(n, k).Select(D).ToArray() : d; var t = V("translation", 0, 0, 0); var q = V("rotation", 0, 0, 0, 1); var s = V("scale", 1, 1, 1); double x = q[0], y = q[1], z = q[2], w = q[3];
                return new[] { (1 - 2 * (y * y + z * z)) * s[0], 2 * (x * y + z * w) * s[0], 2 * (x * z - y * w) * s[0], 0, 2 * (x * y - z * w) * s[1], (1 - 2 * (x * x + z * z)) * s[1], 2 * (y * z + x * w) * s[1], 0, 2 * (x * z + y * w) * s[2], 2 * (y * z - x * w) * s[2], (1 - 2 * (x * x + y * y)) * s[2], 0, t[0], t[1], t[2], 1 };
            }
            double[] Mul(double[] a, double[] b) { var o = new double[16]; for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) for (int k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; }
            void Walk(int i, double[] up, string group, int deep)
            {
                if (deep > 60) return; var n = nodes[i]; var m = Mul(up, Local(n)); string name = n.TryGetValue("name", out var nm) ? (string)nm : ""; if (n.TryGetValue("mesh", out var mi))
                {
                    var f = new List<float>(); var skin = new List<byte>(); var tons = new List<Ton>(); foreach (var pr in List(meshes[I(mi)], "primitives").Select(Map))
                    {
                        if (pr.TryGetValue("mode", out var md) && I(md) != 4) continue; var at = Map(pr["attributes"]); if (!at.TryGetValue("POSITION", out var pa)) continue; var p = Read(I(pa), 3); var ix = pr.TryGetValue("indices", out var ia) ? Read(I(ia), 1).Select(v => (int)v).ToArray() : Enumerable.Range(0, p.Length / 3).ToArray();
                        for (int k = 0; k + 2 < ix.Length; k += 3) for (int c = 0; c < 3; c++) { int q = ix[k + c] * 3; double x = p[q], y = p[q + 1], z = p[q + 2]; f.Add((float)(m[0] * x + m[4] * y + m[8] * z + m[12])); f.Add((float)(m[1] * x + m[5] * y + m[9] * z + m[13])); f.Add((float)(m[2] * x + m[6] * y + m[10] * z + m[14])); }
                        var ton = pr.TryGetValue("material", out var mt) && I(mt) < looks.Count ? looks[I(mt)] : new Ton(); int tn = tons.IndexOf(ton); if (tn < 0 && tons.Count < 255) { tn = tons.Count; tons.Add(ton); } for (int k = 0; k + 2 < ix.Length; k += 3) skin.Add((byte)Math.Max(0, tn));
                    }
                    string note = n.TryGetValue("extras", out var ex) && Map(ex).TryGetValue("voltum", out var vo) ? vo as string ?? "" : ""; outp.Add(new Solid { Name = name != "" ? name : meshes[I(mi)].TryGetValue("name", out var mn) ? (string)mn : "", Group = group, Note = note, V = f.ToArray(), Tons = tons.ToArray(), Skin = skin.ToArray(), Color = tons.Count > 0 ? new[] { tons[0].R, tons[0].G, tons[0].B, tons[0].A } : new[] { 0.8f, 0.8f, 0.8f, 1 } });
                }
                else if (n.TryGetValue("extras", out var ex1) && Map(ex1).TryGetValue("voltum", out var an) && an is string tag && tag.StartsWith("room:")) { float x = (float)m[12], y = (float)m[13], z = (float)m[14]; outp.Add(new Solid { Name = name, Group = group, Note = tag, V = new[] { x, y, z, x + 0.01f, y, z, x, y, z + 0.01f } }); }
                foreach (var c in List(n, "children")) Walk(I(c), m, group == "" ? name : group + "/" + name, deep + 1);
            }
            var scenes = List(j, "scenes").Select(Map).ToList(); var roots = scenes.Count > 0 ? List(scenes[j.TryGetValue("scene", out var si) ? I(si) : 0], "nodes").Select(I).ToList() : Enumerable.Range(0, nodes.Count).ToList(); var one = new double[16]; one[0] = one[5] = one[10] = one[15] = 1; foreach (var r in roots) Walk(r, one, "", 0); return outp;
        }

        // MARK: OBJ

        static List<Solid> Obj(string file)
        {
            var tons = new List<Ton>(); var skin = new List<byte>(); var look = new Ton(); var looks = new Dictionary<string, Ton>(); float N(string q) => float.Parse(q, CultureInfo.InvariantCulture); void Mtl(string path) { if (!File.Exists(path)) return; Ton t0 = null; foreach (var l in File.ReadLines(path)) { var q = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (q.Length < 2) continue; if (q[0] == "newmtl") looks[string.Join(" ", q.Skip(1))] = t0 = new Ton(); else if (t0 != null && q[0] == "Kd" && q.Length > 3) { t0.R = (float)Math.Pow(N(q[1]), 2.2); t0.G = (float)Math.Pow(N(q[2]), 2.2); t0.B = (float)Math.Pow(N(q[3]), 2.2); } else if (t0 != null && q[0] == "d") t0.A = Math.Max(0.15f, N(q[1])); } }
            var v = new List<float>(); var o = new List<Solid>(); var now = new List<float>(); string name = ""; void Close() { if (now.Count > 0) o.Add(new Solid { Name = name, V = now.ToArray(), Loose = true, Tons = tons.ToArray(), Skin = skin.ToArray(), Color = tons.Count > 0 ? new[] { tons[0].R, tons[0].G, tons[0].B, tons[0].A } : new[] { 0.8f, 0.8f, 0.8f, 1 } }); now = new List<float>(); skin.Clear(); tons = new List<Ton>(); }
            foreach (var line in File.ReadLines(file))
            {
                var t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (t.Length == 0) continue;
                if (t[0] == "v" && t.Length >= 4) for (int i = 1; i < 4; i++) v.Add(float.Parse(t[i], CultureInfo.InvariantCulture)); else if (t[0] == "o" || t[0] == "g" && now.Count == 0) { Close(); name = string.Join(" ", t.Skip(1)); }
                else if (t[0] == "mtllib") { var near = Path.Combine(Path.GetDirectoryName(file), Path.GetFileName(string.Join(" ", t.Skip(1)))); try { Mtl(near); } catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException) { } } else if (t[0] == "usemtl") look = looks.TryGetValue(string.Join(" ", t.Skip(1)), out var lk) ? lk : new Ton();
                else if (t[0] == "f") { int had = now.Count; var ix = t.Skip(1).Select(x => { int k = int.Parse(x.Split('/')[0], CultureInfo.InvariantCulture); return k < 0 ? v.Count / 3 + k : k - 1; }).ToArray(); if (ix.Any(k => k < 0 || 3 * k + 2 >= v.Count)) throw new InvalidDataException("Файл .obj пошкоджено"); foreach (int k in Fan(ix, v)) { now.Add(v[3 * k]); now.Add(v[3 * k + 1]); now.Add(v[3 * k + 2]); } int tn = tons.IndexOf(look); if (tn < 0 && tons.Count < 255) { tn = tons.Count; tons.Add(look); } for (int i = had; i < now.Count; i += 9) skin.Add((byte)Math.Max(0, tn)); }
            }
            Close(); return o;
        }

        /// Багатокутник на трикутники. Стіна з вікном в OBJ – один увігнутий контур, тож віялом її ділити не можна.
        static IEnumerable<int> Fan(int[] ix, List<float> v)
        {
            if (ix.Length < 5) { for (int i = 1; i + 1 < ix.Length; i++) { yield return ix[0]; yield return ix[i]; yield return ix[i + 1]; } yield break; } double nx = 0, ny = 0, nz = 0; for (int i = 0; i < ix.Length; i++) { int a = 3 * ix[i], b = 3 * ix[(i + 1) % ix.Length]; nx += (v[a + 1] - v[b + 1]) * (double)(v[a + 2] + v[b + 2]); ny += (v[a + 2] - v[b + 2]) * (double)(v[a] + v[b]); nz += (v[a] - v[b]) * (double)(v[a + 1] + v[b + 1]); }
            double mx = Math.Abs(nx), my = Math.Abs(ny), mz = Math.Abs(nz); P2 Flat(int k) => mx >= my && mx >= mz ? new P2(v[3 * k + 1], nx > 0 ? v[3 * k + 2] : -v[3 * k + 2]) : my >= mz ? new P2(v[3 * k + 2], ny > 0 ? v[3 * k] : -v[3 * k]) : new P2(v[3 * k], nz > 0 ? v[3 * k + 1] : -v[3 * k + 1]); foreach (var t in Model3.Fan(ix.Select(Flat).ToArray())) { yield return ix[t.Item1]; yield return ix[t.Item2]; yield return ix[t.Item3]; }
        }

        // MARK: Blender

        /// Де стоїть Blender; null – не знайдено. Mine – шлях, який людина вказала сама.
        public static string Mine; public static string Exe()
        {
            if (Mine != null && File.Exists(Mine)) return Mine; var all = new List<string>(); foreach (var root in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Where(x => !string.IsNullOrEmpty(x)).Distinct()) { var d = Path.Combine(root, "Blender Foundation"); if (Directory.Exists(d)) all.AddRange(Directory.GetDirectories(d).Select(x => Path.Combine(x, "blender.exe"))); all.Add(Path.Combine(root, @"Steam\steamapps\common\Blender\blender.exe")); }
            try { using (var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"blendfile\shell\open\command") ?? Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"Applications\blender.exe\shell\open\command")) if (k?.GetValue("") is string c) { var q = c.Trim(); q = q.StartsWith("\"") ? q.Substring(1).Split('"')[0] : q.Split(new[] { " \"" }, StringSplitOptions.None)[0]; all.Add(q.Replace("blender-launcher.exe", "blender.exe")); } } catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is TypeInitializationException) { }
            return all.Where(File.Exists).OrderByDescending(f => { var m = System.Text.RegularExpressions.Regex.Match(f, @"Blender (\d+)\.(\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) * 100 + int.Parse(m.Groups[2].Value) : 0; }).FirstOrDefault();
        }
        /// Запускає Blender без вікна. Скрипти, що лежать усередині чужого файлу, не виконуються.
        public static void Run(string script, params string[] args)
        {
            var exe = Exe() ?? throw new FileNotFoundException("Blender на цьому комп'ютері не знайдено"); var py = Path.Combine(Path.GetTempPath(), "voltum-" + Guid.NewGuid().ToString("N") + ".py"); File.WriteAllText(py, script, new UTF8Encoding(false));
            try
            {
                string Q(string s) => "\"" + s.TrimEnd('\\') + "\""; using (var p = new System.Diagnostics.Process { StartInfo = new System.Diagnostics.ProcessStartInfo(exe, $"--background --factory-startup --disable-autoexec --python-exit-code 3 --python {Q(py)} -- {string.Join(" ", args.Select(Q))}") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } })
                { var say = new StringBuilder(); p.OutputDataReceived += (s, e) => { lock (say) say.AppendLine(e.Data); }; p.ErrorDataReceived += (s, e) => { lock (say) say.AppendLine(e.Data); }; p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine(); if (!p.WaitForExit(300000)) { p.Kill(); throw new InvalidDataException("Blender не впорався за 5 хвилин"); } p.WaitForExit(); if (p.ExitCode != 0) { string t; lock (say) t = say.ToString(); var last = t.Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Contains("Error")); throw new InvalidDataException("Blender не зміг обробити файл" + (last != null ? ": " + last : "")); } }
            }
            finally { try { File.Delete(py); } catch (IOException) { } }
        }
        static List<Solid> Blend(string file)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "voltum-" + Guid.NewGuid().ToString("N")); try { Run(Reader, file, tmp); return Dump(tmp); } finally { foreach (var f in new[] { tmp + ".json", tmp + ".bin" }) try { File.Delete(f); } catch (IOException) { } }
        }
        /// Те, що віддав скрипт: перелік предметів і їхні трикутники.
        public static List<Solid> Dump(string at)
        {
            var o = new List<Solid>(); var bin = File.ReadAllBytes(at + ".bin"); int p = 0; var top = Map(Js().DeserializeObject(File.ReadAllText(at + ".json", Encoding.UTF8))); var mats = List(top, "mats").Select(m => Ton.Of(((System.Collections.IEnumerable)m).Cast<object>().Select(x => (float)D(x)).ToArray())).ToList();
            foreach (var m in List(top, "items").Select(Map)) { int n = I(m["n"]); var v = new float[n]; Buffer.BlockCopy(bin, p, v, 0, n * 4); p += n * 4; var use = List(m, "mats").Select(I).ToArray(); var skin = new byte[n / 9]; Buffer.BlockCopy(bin, p, skin, 0, skin.Length); p += skin.Length; var s = new Solid { Name = (string)m["name"], Group = (string)m["group"], Note = (string)m["note"], V = v, Skin = skin, Tons = use.Select(q => mats[q]).ToArray() }; if (s.Tons.Length > 0) s.Color = new[] { s.Tons[0].R, s.Tons[0].G, s.Tons[0].B, s.Tons[0].A }; s.Map((x, y, z) => (x, z, -y)); o.Add(s); } return o;
        }
        public const string Reader = @"import bpy, sys, json, numpy as np
src, out = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
sc = bpy.context.scene
k = sc.unit_settings.scale_length if sc.unit_settings.system != 'NONE' else 1.0
dg = bpy.context.evaluated_depsgraph_get()
items, data, many = [], [], {}
mats, known = [], {}
def mean(img):
    try:
        w, h = img.size
        if not w or not h or w * h > 40000000: return None
        a = np.empty(w * h * img.channels, dtype=np.float32); img.pixels.foreach_get(a)
        a = a.reshape(-1, img.channels)[::max(1, w * h // 20000), :3]
        c = a.mean(axis=0)
        return [float(x) ** 2.2 for x in c] if img.colorspace_settings.name == 'sRGB' else [float(x) for x in c]
    except Exception: return None
def tint(sock, deep=0):
    if not sock.is_linked or deep > 12:
        v = sock.default_value
        return list(v)[:3] if hasattr(v, '__len__') else [float(v)] * 3
    n = sock.links[0].from_node
    if n.type == 'RGB': return list(n.outputs[0].default_value)[:3]
    if n.type == 'TEX_IMAGE' and n.image: return mean(n.image) or [0.5, 0.5, 0.5]
    if n.type == 'VALTORGB':
        e = [x.color[:3] for x in n.color_ramp.elements]; return [sum(c[i] for c in e) / len(e) for i in range(3)]
    cs = [i for i in n.inputs if i.type == 'RGBA' and i.enabled and i.name != 'Mortar']
    if cs:
        t = [tint(i, deep + 1) for i in cs[:2]]; return [sum(c[i] for c in t) / len(t) for i in range(3)]
    return [0.6, 0.6, 0.6]
def upstream(n, seen):
    for i in n.inputs:
        for l in i.links:
            if l.from_node.name not in seen: seen[l.from_node.name] = l.from_node; upstream(l.from_node, seen)
    return seen
def look(m):
    if m is None: return [0.8, 0.8, 0.8, 1]
    if m.name in known: return known[m.name]
    c = list(m.diffuse_color); al = 1.0; pat = []
    try:
        t = m.node_tree
        out = next((n for n in t.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None) if t else None
        ns = list(upstream(out, {}).values()) if out else []
        b = next((n for n in ns if n.type == 'BSDF_PRINCIPLED'), None) or next((n for n in ns if n.type.startswith('BSDF') or n.type == 'EMISSION'), None)
        if b:
            s = b.inputs.get('Base Color') or b.inputs.get('Color')
            if s:
                d = list(s.default_value)[:3]; stale = all(abs(x - 0.8) < 0.002 for x in d) or max(d) < 0.001 or min(d) > 0.999
                c = tint(s) if s.is_linked and stale else d
            if b.type == 'BSDF_PRINCIPLED':
                al = float(b.inputs['Alpha'].default_value) if not b.inputs['Alpha'].is_linked else 1.0
                tr = b.inputs.get('Transmission Weight') or b.inputs.get('Transmission')
                if tr and tr.default_value > 0.3: al = min(al, 0.3)
                em = b.inputs.get('Emission Strength'); ec = b.inputs.get('Emission Color') or b.inputs.get('Emission')
                if em and ec and em.default_value > 0.5 and not ec.is_linked and max(ec.default_value[:3]) > 0.05: c = [min(1.0, x) for x in ec.default_value[:3]]
            elif b.type in ('BSDF_GLASS', 'BSDF_TRANSPARENT', 'BSDF_REFRACTION'): al = 0.3
            br = next((n for n in (upstream(b, {}).values()) if n.type == 'TEX_BRICK'), None)
            if br:
                f = lambda k: br.inputs[k].default_value
                sc0 = f('Scale') or 1.0
                pat = [f('Brick Width') / sc0, f('Row Height') / sc0, br.offset, max(f('Mortar Size') / sc0, 0.001)] + list(f('Color2'))[:3] + list(f('Mortar'))[:3]; c = list(f('Color1'))[:3]
    except Exception: pass
    r = known[m.name] = [float(x) for x in list(c)[:3]] + [float(al)] + [float(x) for x in pat]
    return r
idx = {}
def number(m):
    k = m.name if m else ''
    if k not in idx: idx[k] = len(mats); mats.append(look(m))
    return idx[k]
for inst in dg.object_instances:
    ob = inst.object
    if inst.is_instance:
        many[ob.name] = many.get(ob.name, 0) + 1
        if many[ob.name] > 200: continue
    if ob.type not in {'MESH', 'CURVE', 'SURFACE', 'FONT', 'META'}: continue
    src_ob = (inst.instance_object.original if inst.is_instance and inst.instance_object else ob.original)
    if not inst.show_self: continue
    try: me = ob.to_mesh()
    except RuntimeError: continue
    if me is None: continue
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    if n:
        ix = np.empty(n * 3, dtype=np.int32); me.loop_triangles.foreach_get('vertices', ix)
        co = np.empty(len(me.vertices) * 3, dtype=np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
        m = np.array(inst.matrix_world, dtype=np.float64)
        w = (co @ m[:3, :3].T + m[:3, 3]) * k
        v = w[ix].astype('<f4').ravel()
        names = [c.name for c in src_ob.users_collection]
        par = src_ob.parent
        while par is not None: names.append(par.name); par = par.parent
        mi = np.empty(n, dtype=np.int32); me.loop_triangles.foreach_get('material_index', mi)
        slots = [s.material for s in ob.material_slots] or [None]
        use = [number(m) for m in slots][:255]; mi = np.clip(mi, 0, len(use) - 1).astype('u1')
        note = src_ob.get('voltum', '')
        items.append(dict(name=src_ob.name, group='/'.join(names), note=note if isinstance(note, str) else '', n=int(v.size), mats=use)); data.append(v); data.append(mi)
    ob.to_mesh_clear()
for o in sc.objects:
    note = o.get('voltum', '')
    if o.type == 'EMPTY' and isinstance(note, str) and note.startswith('room:'):
        p = [x * k for x in o.matrix_world.translation]
        v = np.array([p[0], p[1], p[2], p[0] + 0.01, p[1], p[2], p[0], p[1] - 0.01, p[2]], dtype='<f4')
        items.append(dict(name=o.name, group='', note=note, n=9, mats=[])); data.append(v); data.append(np.zeros(1, dtype='u1'))
with open(out + '.json', 'w', encoding='utf-8') as f: json.dump(dict(items=items, mats=mats), f, ensure_ascii=False)
with open(out + '.bin', 'wb') as f:
    for v in data: f.write(v.tobytes())
";
        /// Складає сцену з файлу glTF у справжній .blend: метри, вигляд зверху-збоку, кожна кімната – своя колекція.
        /// Спільне для запису: плитка й дошки матеріалом Blender, кімнати – колекціями.
        const string Common = @"import bpy, sys, mathutils
def bricks(mats):
    for m in mats:
        q = m.get('voltum_brick')
        if q is None or len(q) != 10 or not m.use_nodes: continue
        q = [float(x) for x in q]; t = m.node_tree
        p = next((n for n in t.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if p is None: continue
        b = t.nodes.new('ShaderNodeTexBrick'); g = t.nodes.new('ShaderNodeNewGeometry'); b.location = (-300, 300); g.location = (-520, 300)
        b.inputs['Scale'].default_value = 1; b.inputs['Brick Width'].default_value = q[0]; b.inputs['Row Height'].default_value = q[1]; b.offset = q[2]; b.inputs['Mortar Size'].default_value = q[3]
        b.inputs['Color1'].default_value = tuple(p.inputs['Base Color'].default_value)[:3] + (1,); b.inputs['Color2'].default_value = tuple(q[4:7]) + (1,); b.inputs['Mortar'].default_value = tuple(q[7:10]) + (1,)
        t.links.new(g.outputs['Position'], b.inputs['Vector']); t.links.new(b.outputs['Color'], p.inputs['Base Color'])
def sets(tops, parent, k=1.0):
    bpy.context.view_layer.update()
    for top in tops:
        col = bpy.data.collections.new(top.name); parent.children.link(col)
        kids = list(top.children_recursive); at = {o.name: o.matrix_world.copy() for o in kids}
        for ob in kids:
            for c in list(ob.users_collection): c.objects.unlink(ob)
            if ob.type == 'EMPTY' and not isinstance(ob.get('voltum'), str): continue
            m = at[ob.name]; ob.parent = None; ob.matrix_world = mathutils.Matrix.Scale(k, 4) @ m; col.objects.link(ob)
            if ob.type == 'EMPTY': ob.empty_display_size = 0.05; ob.hide_render = True
            if str(ob.get('voltum', '')).startswith('zone:'): ob.hide_render = True
        for ob in [o for o in kids if o.type == 'EMPTY' and not isinstance(o.get('voltum'), str)] + [top]: bpy.data.objects.remove(ob)
";
        public const string Writer = Common + @"src, out = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1.0
bricks(bpy.data.materials)
sets([o for o in list(sc.objects) if o.parent is None and o.type == 'EMPTY'], sc.collection)
bpy.ops.wm.save_as_mainfile(filepath=out)
";
        /// Дописує електрику в сцену людини окремою колекцією VOLTUM. Решта файлу – світло, камери, матеріали, модифікатори – лишається як була.
        public const string Joiner = Common + @"src, add, out = sys.argv[sys.argv.index('--') + 1:][:3]
bpy.ops.wm.open_mainfile(filepath=src, use_scripts=False)
sc = bpy.context.scene
if bpy.context.object and bpy.context.object.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
def ours(o):
    n = o.get('voltum', '')
    return isinstance(n, str) and (n.startswith('{') or n.startswith('room:') or n.startswith('zone:') or n == 'skip' and o.name.startswith('Кабель '))
for o in [o for o in bpy.data.objects if ours(o)]: bpy.data.objects.remove(o)
old = [c for c in bpy.data.collections if c.get('voltum')]
for c in old: bpy.data.collections.remove(c)
had = set(o.name for o in bpy.data.objects); was = set(m.name for m in bpy.data.materials); cols = set(c.name for c in bpy.data.collections)
bpy.ops.import_scene.gltf(filepath=add)
new = [o for o in bpy.data.objects if o.name not in had]
root = bpy.data.collections.new('VOLTUM'); root['voltum'] = 1; sc.collection.children.link(root)
k = sc.unit_settings.scale_length if sc.unit_settings.system != 'NONE' else 1.0
bricks([m for m in bpy.data.materials if m.name not in was])
sets([o for o in new if o.parent is None and o.type == 'EMPTY'], root, 1.0 / (k or 1.0))
for c in root.children: c['voltum'] = 1
for c in [c for c in bpy.data.collections if c.name not in cols and not c.get('voltum') and not c.all_objects and c.users == 0]: bpy.data.collections.remove(c)
bpy.ops.wm.save_as_mainfile(filepath=out)
";

        // MARK: запис

        /// Групи стають порожніми батьками: у Blender це кімнати.
        public static byte[] Glb(List<Solid> all, string title)
        {
            var bin = new MemoryStream(); var nodes = new List<object>(); var meshes = new List<object>(); var views = new List<object>(); var acc = new List<object>(); var mats = new List<object>(); var tint = new Dictionary<string, int>(); var roots = new List<int>();
            int View(byte[] b, int target) { while (bin.Length % 4 != 0) bin.WriteByte(0); views.Add(new Dictionary<string, object> { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = b.Length, ["target"] = target }); bin.Write(b, 0, b.Length); return views.Count - 1; }
            // c – колір і прозорість, за ними, якщо є, візерунок плитки чи дощок: його читає і скрипт запису, і наш імпорт.
            int Paint(float[] c)
            {
                string key = string.Join(",", c); if (tint.TryGetValue(key, out int mat)) return mat; mat = tint[key] = mats.Count; var m = new Dictionary<string, object> { ["name"] = "Колір " + (mat + 1), ["doubleSided"] = true, ["pbrMetallicRoughness"] = new Dictionary<string, object> { ["baseColorFactor"] = c.Take(4).Select(x => Math.Max(0, Math.Min(1, x))).ToArray(), ["metallicFactor"] = 0, ["roughnessFactor"] = 0.8 } }; if (c[3] < 1) m["alphaMode"] = "BLEND"; if (c.Length == 14) m["extras"] = new Dictionary<string, object> { ["voltum_brick"] = c.Skip(4).ToArray() }; mats.Add(m); return mat;
            }
            // Однакові вершини зливаються, тож у Blender виходить звичайна сітка, яку зручно правити.
            object Part(IEnumerable<float> v0, int mat)
            {
                var v = v0 as float[] ?? v0.ToArray(); var seen = new Dictionary<(float, float, float), uint>(); var pos = new List<float>(); var ix = new List<uint>(); var lo = new[] { 1e9f, 1e9f, 1e9f }; var hi = new[] { -1e9f, -1e9f, -1e9f }; for (int i = 0; i < v.Length; i += 3) { var p = (v[i], v[i + 1], v[i + 2]); if (!seen.TryGetValue(p, out uint k)) { k = seen[p] = (uint)(pos.Count / 3); for (int c = 0; c < 3; c++) { pos.Add(v[i + c]); lo[c] = Math.Min(lo[c], v[i + c]); hi[c] = Math.Max(hi[c], v[i + c]); } } ix.Add(k); }
                var pb = new byte[pos.Count * 4]; Buffer.BlockCopy(pos.ToArray(), 0, pb, 0, pb.Length); var ib = new byte[ix.Count * 4]; Buffer.BlockCopy(ix.ToArray(), 0, ib, 0, ib.Length); acc.Add(new Dictionary<string, object> { ["bufferView"] = View(pb, 34962), ["componentType"] = 5126, ["count"] = pos.Count / 3, ["type"] = "VEC3", ["min"] = lo, ["max"] = hi }); acc.Add(new Dictionary<string, object> { ["bufferView"] = View(ib, 34963), ["componentType"] = 5125, ["count"] = ix.Count, ["type"] = "SCALAR" });
                return new Dictionary<string, object> { ["attributes"] = new Dictionary<string, object> { ["POSITION"] = acc.Count - 2 }, ["indices"] = acc.Count - 1, ["material"] = mat };
            }
            foreach (var g in all.GroupBy(s => s.Group))
            {
                var kids = new List<int>(); foreach (var s in g.Where(s => s.Count > 0))
                {
                    var n = new Dictionary<string, object> { ["name"] = s.Name }; if (s.Note != "") n["extras"] = new Dictionary<string, object> { ["voltum"] = s.Note };
                    if (s.Note.StartsWith("room:")) n["translation"] = new[] { s.V[0], s.V[1], s.V[2] };
                    else
                    {
                        // Предмет із файлу Blender: кожен матеріал – своя частина тієї самої сітки.
                        var parts = new List<object>(); if (s.Tons == null || s.Tons.Length == 0) parts.Add(Part(s.V, Paint(s.Color))); else for (int k = 0; k < s.Tons.Length; k++) { var q = s.Tons[k]; var v = new List<float>(); for (int i = 0; i < s.Count; i++) if (Math.Min(s.Skin[i], s.Tons.Length - 1) == k) v.AddRange(new ArraySegment<float>(s.V, i * 9, 9)); if (v.Count > 0) parts.Add(Part(v, Paint(q.W > 0 ? q.All : q.All.Take(4).ToArray()))); }
                        meshes.Add(new Dictionary<string, object> { ["name"] = s.Name, ["primitives"] = parts.ToArray() }); n["mesh"] = meshes.Count - 1;
                    }
                    nodes.Add(n); kids.Add(nodes.Count - 1);
                }
                if (kids.Count == 0) continue; nodes.Add(new Dictionary<string, object> { ["name"] = g.Key == "" ? title : g.Key, ["children"] = kids }); roots.Add(nodes.Count - 1);
            }
            while (bin.Length % 4 != 0) bin.WriteByte(0); var j = Js().Serialize(new Dictionary<string, object> { ["asset"] = new Dictionary<string, object> { ["version"] = "2.0", ["generator"] = "VOLTUM" }, ["scene"] = 0, ["scenes"] = new[] { new Dictionary<string, object> { ["name"] = title, ["nodes"] = roots } }, ["nodes"] = nodes, ["meshes"] = meshes, ["materials"] = mats, ["accessors"] = acc, ["bufferViews"] = views, ["buffers"] = new[] { new Dictionary<string, object> { ["byteLength"] = bin.Length } } });
            var t = Encoding.UTF8.GetBytes(j).ToList(); while (t.Count % 4 != 0) t.Add(0x20); var o = new MemoryStream(); using (var w = new BinaryWriter(o)) { w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(28 + t.Count + bin.Length)); w.Write((uint)t.Count); w.Write(0x4E4F534Au); w.Write(t.ToArray()); w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray()); } return o.ToArray();
        }
    }
}
