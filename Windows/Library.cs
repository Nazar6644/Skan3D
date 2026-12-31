using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Skan3D
{
    /// Тека зі сканами на ноутбуці.
    static class Library
    {
        public class Scan { public string Folder, What; public long Size; public DateTime When; }

        public static bool IsRoom(string d) => File.Exists(Path.Combine(d, "kimnata.json")) || File.Exists(Path.Combine(d, "plan.dxf"));

        /// Дата з назви теки, яку дав телефон.
        public static DateTime When(string d)
        {
            var m = System.Text.RegularExpressions.Regex.Match(Path.GetFileName(d), @"\d{4}-\d\d-\d\d \d\d-\d\d-\d\d");
            return m.Success && DateTime.TryParseExact(m.Value, "yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : Directory.GetCreationTime(d);
        }

        public static List<Scan> Scans(string root)
        {
            var o = new List<Scan>();
            if (!Directory.Exists(root)) return o;
            foreach (var d in Directory.GetDirectories(root))
                try
                {
                    var f = new DirectoryInfo(d).GetFiles(); if (f.Length == 0) continue;
                    bool Has(string e) => f.Any(x => x.Extension.Equals(e, StringComparison.OrdinalIgnoreCase));
                    int shots = f.Count(x => x.Name.StartsWith("foto-"));
                    var what = File.Exists(Path.Combine(d, "kimnata.json")) ? (shots > 0 ? $"Кімната, план, фото: {shots}" : "Кімната, план") : IsRoom(d) ? "Кімната, план" : Has(".s3d") ? (Has(".ply") ? "Модель, складена ноутбуком" : "Запис для ноутбука") : Has(".stl") || Has(".ply") || Has(".obj") || Has(".usdz") ? "3D-модель" : Has(".zip") ? "Архів фото" : "Файли";
                    o.Add(new Scan { Folder = d, What = what, Size = f.Sum(x => x.Length), When = When(d) });
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return o.OrderByDescending(x => x.When).ToList();
        }

        static readonly string[] Kinds = { ".json", ".dxf", ".jpg", ".png", ".bin", ".txt", ".pdf", ".stl", ".obj", ".mtl", ".ply", ".usdz", ".s3d" };

        /// Чи це скан, а не файл для телефона.
        public static bool IsScan(string f)
        {
            if (Directory.Exists(f)) return true;
            var n = Path.GetFileName(f).ToLowerInvariant();
            return n == "kimnata.json" || n == "plan.dxf" || n.EndsWith(".zip");
        }

        /// Додає скан, перенесений будь-яким способом: архівом, текою чи файлом із теки кімнати.
        public static string Import(string f, string root)
        {
            Directory.CreateDirectory(root);
            string Free(string name) { name = Client.Safe(name); var p = Path.Combine(root, name); for (int i = 2; Directory.Exists(p); i++) p = Path.Combine(root, name + " (" + i + ")"); return p; }
            if (!Directory.Exists(f) && !f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) f = Path.GetDirectoryName(f);
            if (Directory.Exists(f))
            {
                if (Path.GetFullPath(f).StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar)) return f;
                var files = Directory.GetFiles(f).Where(x => Kinds.Contains(Path.GetExtension(x).ToLowerInvariant())).ToArray();
                if (files.Length == 0) throw new InvalidDataException("у теці немає скану");
                var to = Free(Path.GetFileName(f)); Directory.CreateDirectory(to);
                foreach (var x in files) File.Copy(x, Path.Combine(to, Path.GetFileName(x)));
                return to;
            }
            using (var z = ZipFile.OpenRead(f))
            {
                // Беремо лише імена файлів: шляхи з архіву не виведуть за межі теки.
                var list = z.Entries.Where(e => e.Name != "" && !e.FullName.StartsWith("__MACOSX") && Kinds.Contains(Path.GetExtension(e.Name).ToLowerInvariant())).ToList();
                if (list.Count == 0) throw new InvalidDataException("в архіві немає скану");
                if (list.Sum(e => e.Length) > 4000000000L) throw new InvalidDataException("архів завеликий");
                var top = list[0].FullName.Split('/', '\\'); var to = Free(top.Length > 1 && top[0] != "" ? top[0] : Path.GetFileNameWithoutExtension(f)); Directory.CreateDirectory(to);
                foreach (var e in list) e.ExtractToFile(Path.Combine(to, Client.Safe(e.Name)), true);
                return to;
            }
        }
    }
}
