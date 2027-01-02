using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Предмет тривимірної сцени. Вершини в метрах: X праворуч, Y вгору, Z до глядача – як у glTF, тож план – це X і Z.
    class Solid
    {
        public string Name = "", Group = "", Note = ""; /* Напрям угору файл не вказав. */ public bool Loose; public float[] V = new float[0]; public int Count => V.Length / 9; public float[] Color = { 0.8f, 0.8f, 0.8f, 1 };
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
            var nodes = List(j, "nodes").Select(Map).ToList(); var meshes = List(j, "meshes").Select(Map).ToList(); var outp = new List<Solid>();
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
                    var f = new List<float>(); foreach (var pr in List(meshes[I(mi)], "primitives").Select(Map))
                    {
                        if (pr.TryGetValue("mode", out var md) && I(md) != 4) continue; var at = Map(pr["attributes"]); if (!at.TryGetValue("POSITION", out var pa)) continue; var p = Read(I(pa), 3); var ix = pr.TryGetValue("indices", out var ia) ? Read(I(ia), 1).Select(v => (int)v).ToArray() : Enumerable.Range(0, p.Length / 3).ToArray();
                        for (int k = 0; k + 2 < ix.Length; k += 3) for (int c = 0; c < 3; c++) { int q = ix[k + c] * 3; double x = p[q], y = p[q + 1], z = p[q + 2]; f.Add((float)(m[0] * x + m[4] * y + m[8] * z + m[12])); f.Add((float)(m[1] * x + m[5] * y + m[9] * z + m[13])); f.Add((float)(m[2] * x + m[6] * y + m[10] * z + m[14])); }
                    }
                    string note = n.TryGetValue("extras", out var ex) && Map(ex).TryGetValue("voltum", out var vo) ? vo as string ?? "" : ""; outp.Add(new Solid { Name = name != "" ? name : meshes[I(mi)].TryGetValue("name", out var mn) ? (string)mn : "", Group = group, Note = note, V = f.ToArray() });
                }
                foreach (var c in List(n, "children")) Walk(I(c), m, group == "" ? name : group + "/" + name, deep + 1);
            }
            var scenes = List(j, "scenes").Select(Map).ToList(); var roots = scenes.Count > 0 ? List(scenes[j.TryGetValue("scene", out var si) ? I(si) : 0], "nodes").Select(I).ToList() : Enumerable.Range(0, nodes.Count).ToList(); var one = new double[16]; one[0] = one[5] = one[10] = one[15] = 1; foreach (var r in roots) Walk(r, one, "", 0); return outp;
        }

        // MARK: OBJ

        static List<Solid> Obj(string file)
        {
            var v = new List<float>(); var o = new List<Solid>(); var now = new List<float>(); string name = ""; void Close() { if (now.Count > 0) o.Add(new Solid { Name = name, V = now.ToArray(), Loose = true }); now = new List<float>(); }
            foreach (var line in File.ReadLines(file))
            {
                var t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (t.Length == 0) continue;
                if (t[0] == "v" && t.Length >= 4) for (int i = 1; i < 4; i++) v.Add(float.Parse(t[i], CultureInfo.InvariantCulture)); else if (t[0] == "o" || t[0] == "g" && now.Count == 0) { Close(); name = string.Join(" ", t.Skip(1)); }
                else if (t[0] == "f") { var ix = t.Skip(1).Select(x => { int k = int.Parse(x.Split('/')[0], CultureInfo.InvariantCulture); return k < 0 ? v.Count / 3 + k : k - 1; }).ToArray(); if (ix.Any(k => k < 0 || 3 * k + 2 >= v.Count)) throw new InvalidDataException("Файл .obj пошкоджено"); foreach (int k in Fan(ix, v)) { now.Add(v[3 * k]); now.Add(v[3 * k + 1]); now.Add(v[3 * k + 2]); } }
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
            var o = new List<Solid>(); var bin = File.ReadAllBytes(at + ".bin"); int p = 0; foreach (var m in Js().Deserialize<List<Dictionary<string, object>>>(File.ReadAllText(at + ".json", Encoding.UTF8))) { int n = I(m["n"]); var v = new float[n]; Buffer.BlockCopy(bin, p, v, 0, n * 4); p += n * 4; var s = new Solid { Name = (string)m["name"], Group = (string)m["group"], Note = (string)m["note"], V = v }; s.Map((x, y, z) => (x, z, -y)); o.Add(s); } return o;
        }
        public const string Reader = @"import bpy, sys, json, numpy as np
src, out = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.open_mainfile(filepath=src, load_ui=False, use_scripts=False)
sc = bpy.context.scene
k = sc.unit_settings.scale_length if sc.unit_settings.system != 'NONE' else 1.0
dg = bpy.context.evaluated_depsgraph_get()
items, data, many = [], [], {}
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
        note = src_ob.get('voltum', '')
        items.append(dict(name=src_ob.name, group='/'.join(names), note=note if isinstance(note, str) else '', n=int(v.size))); data.append(v)
    ob.to_mesh_clear()
with open(out + '.json', 'w', encoding='utf-8') as f: json.dump(items, f, ensure_ascii=False)
with open(out + '.bin', 'wb') as f:
    for v in data: f.write(v.tobytes())
";
        /// Складає сцену з файлу glTF у справжній .blend: метри, вигляд зверху-збоку, кожна кімната – своя колекція.
        public const string Writer = @"import bpy, sys
src, out = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1.0
for top in [o for o in list(sc.objects) if o.parent is None and o.type == 'EMPTY']:
    col = bpy.data.collections.new(top.name); sc.collection.children.link(col)
    for ob in top.children_recursive:
        mw = ob.matrix_world.copy()
        for c in list(ob.users_collection): c.objects.unlink(ob)
        if ob.type == 'EMPTY': continue
        ob.parent = None; ob.matrix_world = mw; col.objects.link(ob)
    for ob in [o for o in top.children_recursive if o.type == 'EMPTY'] + [top]: bpy.data.objects.remove(ob)
bpy.ops.wm.save_as_mainfile(filepath=out)
";

        // MARK: запис

        /// Групи стають порожніми батьками: у Blender це кімнати.
        public static byte[] Glb(List<Solid> all, string title)
        {
            var bin = new MemoryStream(); var nodes = new List<object>(); var meshes = new List<object>(); var views = new List<object>(); var acc = new List<object>(); var mats = new List<object>(); var tint = new Dictionary<string, int>(); var roots = new List<int>();
            foreach (var g in all.GroupBy(s => s.Group))
            {
                var kids = new List<int>(); foreach (var s in g.Where(s => s.Count > 0))
                {
                    string key = string.Join(",", s.Color); if (!tint.TryGetValue(key, out int mat)) { mat = tint[key] = mats.Count; var m = new Dictionary<string, object> { ["name"] = "Колір " + (mat + 1), ["doubleSided"] = true, ["pbrMetallicRoughness"] = new Dictionary<string, object> { ["baseColorFactor"] = s.Color, ["metallicFactor"] = 0, ["roughnessFactor"] = 0.8 } }; if (s.Color[3] < 1) m["alphaMode"] = "BLEND"; mats.Add(m); }
                    // Однакові вершини зливаються, тож у Blender виходить звичайна сітка, яку зручно правити.
                    var seen = new Dictionary<(float, float, float), uint>(); var pos = new List<float>(); var ix = new List<uint>(); for (int i = 0; i < s.V.Length; i += 3) { var p = (s.V[i], s.V[i + 1], s.V[i + 2]); if (!seen.TryGetValue(p, out uint k)) { k = seen[p] = (uint)(pos.Count / 3); pos.Add(p.Item1); pos.Add(p.Item2); pos.Add(p.Item3); } ix.Add(k); }
                    int View(byte[] b, int target) { while (bin.Length % 4 != 0) bin.WriteByte(0); views.Add(new Dictionary<string, object> { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = b.Length, ["target"] = target }); bin.Write(b, 0, b.Length); return views.Count - 1; } var pb = new byte[pos.Count * 4]; Buffer.BlockCopy(pos.ToArray(), 0, pb, 0, pb.Length); var ib = new byte[ix.Count * 4]; Buffer.BlockCopy(ix.ToArray(), 0, ib, 0, ib.Length);
                    acc.Add(new Dictionary<string, object> { ["bufferView"] = View(pb, 34962), ["componentType"] = 5126, ["count"] = pos.Count / 3, ["type"] = "VEC3", ["min"] = new[] { s.Box[0], s.Box[1], s.Box[2] }, ["max"] = new[] { s.Box[3], s.Box[4], s.Box[5] } }); acc.Add(new Dictionary<string, object> { ["bufferView"] = View(ib, 34963), ["componentType"] = 5125, ["count"] = ix.Count, ["type"] = "SCALAR" });
                    meshes.Add(new Dictionary<string, object> { ["name"] = s.Name, ["primitives"] = new[] { new Dictionary<string, object> { ["attributes"] = new Dictionary<string, object> { ["POSITION"] = acc.Count - 2 }, ["indices"] = acc.Count - 1, ["material"] = mat } } }); var n = new Dictionary<string, object> { ["name"] = s.Name, ["mesh"] = meshes.Count - 1 }; if (s.Note != "") n["extras"] = new Dictionary<string, object> { ["voltum"] = s.Note }; nodes.Add(n); kids.Add(nodes.Count - 1);
                }
                if (kids.Count == 0) continue; nodes.Add(new Dictionary<string, object> { ["name"] = g.Key == "" ? title : g.Key, ["children"] = kids }); roots.Add(nodes.Count - 1);
            }
            while (bin.Length % 4 != 0) bin.WriteByte(0); var j = Js().Serialize(new Dictionary<string, object> { ["asset"] = new Dictionary<string, object> { ["version"] = "2.0", ["generator"] = "VOLTUM" }, ["scene"] = 0, ["scenes"] = new[] { new Dictionary<string, object> { ["name"] = title, ["nodes"] = roots } }, ["nodes"] = nodes, ["meshes"] = meshes, ["materials"] = mats, ["accessors"] = acc, ["bufferViews"] = views, ["buffers"] = new[] { new Dictionary<string, object> { ["byteLength"] = bin.Length } } });
            var t = Encoding.UTF8.GetBytes(j).ToList(); while (t.Count % 4 != 0) t.Add(0x20); var o = new MemoryStream(); using (var w = new BinaryWriter(o)) { w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(28 + t.Count + bin.Length)); w.Write((uint)t.Count); w.Write(0x4E4F534Au); w.Write(t.ToArray()); w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin.ToArray()); } return o.ToArray();
        }
    }
}
