using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Skan3D
{
    /// Файл Word: один документ або весь пакет, із заголовками, змістом, колонтитулами й кресленнями на своїх аркушах.
    static class WordPack
    {
        public class Part { public string Name; public Pages Text; public List<byte[]> Pics; }
        const string NS = "xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\" xmlns:wp=\"http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing\" xmlns:a=\"http://schemas.openxmlformats.org/drawingml/2006/main\" xmlns:pic=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"";
        const int Wide = 9640;
        static string X(string s) => new string((s ?? "").Where(c => c >= ' ' || c == '\n' || c == '\t').ToArray()).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        static string Run(string t, bool b = false, int size = 0, string color = null) => string.Join("<w:r><w:br/></w:r>", Inlay.Clean(t).Split('\n').Select(l => $"<w:r><w:rPr>{(b ? "<w:b/>" : "")}{(color != null ? $"<w:color w:val=\"{color}\"/>" : "")}{(size > 0 ? $"<w:sz w:val=\"{size}\"/>" : "")}</w:rPr><w:t xml:space=\"preserve\">{X(l)}</w:t></w:r>"));
        static string Par(string inner, string align = null, int after = -1, string style = null, int left = 0, bool keep = false) => $"<w:p><w:pPr>{(style != null ? $"<w:pStyle w:val=\"{style}\"/>" : "")}{(keep ? "<w:keepNext/>" : "")}{(after >= 0 ? $"<w:spacing w:after=\"{after}\"/>" : "")}{(left > 0 ? $"<w:ind w:left=\"{left}\" w:hanging=\"{left}\"/>" : "")}{(align != null ? $"<w:jc w:val=\"{align}\"/>" : "")}</w:pPr>{inner}</w:p>";
        static bool Digits(string t) => t.Length > 0 && t.Length < 16 && t.All(c => char.IsDigit(c) || ",.- \u00a0%–".IndexOf(c) >= 0);
        static string Grid(double[] w, IEnumerable<(string[] cells, bool bold)> rows, bool lines, bool head, bool box = false)
        {
            double sum = w.Sum(); var z = w.Select(v => (int)(v / sum * Wide)).ToArray(); string Edge(string s, int k) => $"<w:{s} w:val=\"single\" w:sz=\"{k}\" w:space=\"0\" w:color=\"{(k > 6 ? "1D2B2B" : "C3CECA")}\"/>"; var o = new StringBuilder($"<w:tbl><w:tblPr><w:tblW w:w=\"{Wide}\" w:type=\"dxa\"/>"); if (lines) o.Append("<w:tblBorders>" + (box ? string.Concat(new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(s => Edge(s, 4))) : Edge("bottom", 4) + Edge("insideH", 4)) + "</w:tblBorders>"); o.Append("<w:tblLayout w:type=\"fixed\"/></w:tblPr><w:tblGrid>" + string.Concat(z.Select(v => $"<w:gridCol w:w=\"{v}\"/>")) + "</w:tblGrid>"); int n = 0;
            foreach (var (c0, b) in rows) { var c = c0.Select(Inlay.Clean).ToArray(); bool top = head && n++ == 0; o.Append("<w:tr><w:trPr><w:cantSplit/>" + (top ? "<w:tblHeader/>" : "") + "</w:trPr>"); for (int i = 0; i < z.Length; i++) { string t = i < c.Length ? c[i] : ""; o.Append($"<w:tc><w:tcPr><w:tcW w:w=\"{z[i]}\" w:type=\"dxa\"/>{(top ? "<w:tcBorders>" + Edge("bottom", 12) + "</w:tcBorders>" : "")}</w:tcPr>{Par(Run(t, b || top, lines ? 18 : 0, top ? "5D6D6A" : null), !top && i > 0 && Digits(t) ? "right" : null, 30)}</w:tc>"); } o.Append("</w:tr>"); }
            return o.Append("</w:tbl>").ToString();
        }
        static string Body(Pages doc, string name, int mark)
        {
            var o = new StringBuilder(); bool titled = false; string Head1(string t) { titled = true; return Par($"<w:bookmarkStart w:id=\"{mark}\" w:name=\"d{mark}\"/>{Run(t)}<w:bookmarkEnd w:id=\"{mark}\"/>", null, -1, "Heading1"); } foreach (var k in doc) switch (k.Kind)
                {
                    case "cover": o.Append(Par("", null, 1600)); o.Append(Par(Run(k.Text, true, 64), null, 120)); titled = true; o.Append(Par(Run(k.Right, false, 28, "5D6D6A"), null, 700)); o.Append(Grid(k.Rows.Select(r => 1.0).ToArray(), new[] { (k.Rows.Select(r => r[0]).ToArray(), true), (k.Rows.Select(r => r[1]).ToArray(), false) }, false, false)); o.Append(Par("", null, 400)); break;
                    case "title": o.Append(titled ? Par(Run(k.Text, true, 28), null, 120) : Head1(k.Text)); if (k.Right != "") o.Append(Par(Run(k.Right, false, 0, "5D6D6A"), null, 200)); break; case "head": o.Append(Par(Run(k.Text), null, -1, "Heading2")); break; case "text": o.Append(Par(Run(k.Text))); break; case "item": o.Append(Par(Run("–\u00a0\u00a0" + k.Text), null, 50, null, 360)); break;
                    case "field": { string v = Inlay.Clean(k.Right); o.Append(Grid(new[] { 0.34, 0.66 }, new[] { (new[] { k.Text, v == "" ? "______________________________" : v }, false) }, false, false)); o.Append("<w:p><w:pPr><w:spacing w:after=\"0\" w:line=\"60\" w:lineRule=\"exact\"/></w:pPr></w:p>"); break; }
                    case "total": o.Append(Par(Run(k.Text + ":  ", true) + Run(k.Right == "" ? "______________ грн" : k.Right, true, 32, "0B6470"), "right", 160)); break; case "gap": o.Append(Par("", null, 160)); break; case "page": o.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>"); break;
                    case "sign": o.Append(Par("", null, 160)); o.Append(Grid(new[] { 0.5, 0.5 }, new[] { (new[] { k.Text == "" ? "" : k.Text + "\n\n____________________  ____________", k.Right == "" ? "" : k.Right + "\n\n____________________  ____________" }, false) }, false, false)); o.Append(Par("")); break;
                    case "table": o.Append(Grid(k.Widths, new[] { (k.Cols, true) }.Concat(k.Rows.Select(r => r.Length > 0 && r[0] == "∑" ? (new[] { "" }.Concat(r.Skip(1)).ToArray(), true) : (r, false))), true, true, k.Blank)); o.Append(Par("", null, 100)); break;
                }
            return titled ? o.ToString() : Head1(name) + o;
        }
        /// Кілька документів – один файл. Креслення йдуть картинками на альбомних аркушах.
        public static byte[] Make(List<Part> parts, string head, string foot)
        {
            var body = new StringBuilder(); var pics = new List<byte[]>(); int id = 1; bool many = parts.Count > 1;
            string Sect(bool land, bool cover) => $"<w:sectPr><w:headerReference w:type=\"default\" r:id=\"rIdH\"/><w:footerReference w:type=\"default\" r:id=\"rIdF\"/>{(cover ? "<w:headerReference w:type=\"first\" r:id=\"rIdE\"/><w:footerReference w:type=\"first\" r:id=\"rIdE2\"/>" : "")}<w:type w:val=\"nextPage\"/>{(land ? "<w:pgSz w:w=\"16838\" w:h=\"11906\" w:orient=\"landscape\"/><w:pgMar w:top=\"567\" w:right=\"567\" w:bottom=\"567\" w:left=\"567\" w:header=\"284\" w:footer=\"284\" w:gutter=\"0\"/>" : "<w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1300\" w:right=\"850\" w:bottom=\"1000\" w:left=\"1400\" w:header=\"560\" w:footer=\"450\" w:gutter=\"0\"/>")}{(cover ? "<w:titlePg/>" : "")}</w:sectPr>";
            string Toc() => Par(Run("Зміст", true, 32), null, 160) + "<w:p><w:r><w:fldChar w:fldCharType=\"begin\" w:dirty=\"true\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> TOC \\o \"1-1\" \\h \\z \\u </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r></w:p>" + string.Concat(parts.Select((p, i) => (p, i)).Where(x => x.p.Text == null || !x.p.Text.Any(k => k.Kind == "cover")).Select(x => Par($"<w:hyperlink w:anchor=\"d{x.i + 1}\" w:history=\"1\">{Run(x.p.Name)}</w:hyperlink>", null, 60))) + "<w:p><w:r><w:fldChar w:fldCharType=\"end\"/></w:r></w:p>";
            // Кожен розділ Word закінчується власним описом аркуша.
            var sections = new List<(string xml, bool land, bool cover)>(); bool toc = many; for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i]; bool cover = p.Text != null && p.Text.Any(k => k.Kind == "cover"); if (toc && !cover) { sections.Add((Toc(), false, false)); toc = false; } if (p.Text != null) sections.Add((Body(p.Text, p.Name, i + 1), false, cover));
                else { bool first = true; foreach (var b in p.Pics) { int pw, ph; using (var m = new MemoryStream(b)) using (var im = Image.FromStream(m)) { pw = im.Width; ph = im.Height; } bool land = pw > ph; double w = land ? 15600 : 9600, h = land ? 9900 : 14000, k = Math.Min(w / pw, h / ph); long cx = (long)(pw * k * 635), cy = (long)(ph * k * 635); pics.Add(b); int no = pics.Count; string pic = $"<w:r><w:drawing><wp:inline distT=\"0\" distB=\"0\" distL=\"0\" distR=\"0\"><wp:extent cx=\"{cx}\" cy=\"{cy}\"/><wp:docPr id=\"{no}\" name=\"Креслення {no}\" descr=\"{X(p.Name)}\"/><a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/picture\"><pic:pic><pic:nvPicPr><pic:cNvPr id=\"{no}\" name=\"{no}.jpg\"/><pic:cNvPicPr/></pic:nvPicPr><pic:blipFill><a:blip r:embed=\"rIdP{no}\"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill><pic:spPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"{cx}\" cy=\"{cy}\"/></a:xfrm><a:prstGeom prst=\"rect\"><a:avLst/></a:prstGeom></pic:spPr></pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>"; sections.Add(((first ? Par($"<w:bookmarkStart w:id=\"{i + 1}\" w:name=\"d{i + 1}\"/>{Run(p.Name, false, 18, "5D6D6A")}<w:bookmarkEnd w:id=\"{i + 1}\"/>", null, 0, "Heading1") : "") + Par(pic, "center", 0), land, false)); first = false; } }
                id++;
            }
            for (int i = 0; i < sections.Count; i++) { var (xml, land, cover) = sections[i]; body.Append(xml); string s = Sect(land, cover); body.Append(i + 1 < sections.Count ? $"<w:p><w:pPr><w:spacing w:after=\"0\" w:line=\"20\" w:lineRule=\"exact\"/>{s}</w:pPr></w:p>" : s); }
            string Field(string f) => $"<w:r><w:fldChar w:fldCharType=\"begin\"/></w:r><w:r><w:instrText xml:space=\"preserve\"> {f} </w:instrText></w:r><w:r><w:fldChar w:fldCharType=\"separate\"/></w:r><w:r><w:t>1</w:t></w:r><w:r><w:fldChar w:fldCharType=\"end\"/></w:r>";
            using (var m = new MemoryStream())
            {
                using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                {
                    void E(string n, string t) { using (var s = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(false))) s.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + t); } const string C = "application/vnd.openxmlformats-officedocument.wordprocessingml.", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";
                    E("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Default Extension=\"jpg\" ContentType=\"image/jpeg\"/>" + $"<Override PartName=\"/word/document.xml\" ContentType=\"{C}document.main+xml\"/><Override PartName=\"/word/styles.xml\" ContentType=\"{C}styles+xml\"/><Override PartName=\"/word/header1.xml\" ContentType=\"{C}header+xml\"/><Override PartName=\"/word/footer1.xml\" ContentType=\"{C}footer+xml\"/><Override PartName=\"/word/header2.xml\" ContentType=\"{C}header+xml\"/><Override PartName=\"/word/footer2.xml\" ContentType=\"{C}footer+xml\"/></Types>");
                    E("_rels/.rels", $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"{R}officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                    E("word/_rels/document.xml.rels", $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rIdS\" Type=\"{R}styles\" Target=\"styles.xml\"/><Relationship Id=\"rIdH\" Type=\"{R}header\" Target=\"header1.xml\"/><Relationship Id=\"rIdF\" Type=\"{R}footer\" Target=\"footer1.xml\"/><Relationship Id=\"rIdE\" Type=\"{R}header\" Target=\"header2.xml\"/><Relationship Id=\"rIdE2\" Type=\"{R}footer\" Target=\"footer2.xml\"/>{string.Concat(pics.Select((p, i) => $"<Relationship Id=\"rIdP{i + 1}\" Type=\"{R}image\" Target=\"media/{i + 1}.jpg\"/>"))}</Relationships>");
                    string font = "<w:rFonts w:ascii=\"Segoe UI\" w:hAnsi=\"Segoe UI\" w:cs=\"Segoe UI\" w:eastAsia=\"Segoe UI\"/>"; string H(int n, int size, int before) => $"<w:style w:type=\"paragraph\" w:styleId=\"Heading{n}\"><w:name w:val=\"heading {n}\"/><w:basedOn w:val=\"Normal\"/><w:next w:val=\"Normal\"/><w:qFormat/><w:pPr><w:keepNext/><w:spacing w:before=\"{before}\" w:after=\"90\"/><w:outlineLvl w:val=\"{n - 1}\"/></w:pPr><w:rPr><w:b/><w:sz w:val=\"{size}\"/></w:rPr></w:style>";
                    E("word/styles.xml", $"<w:styles {NS}><w:docDefaults><w:rPrDefault><w:rPr>{font}<w:color w:val=\"1D2B2B\"/><w:sz w:val=\"20\"/><w:lang w:val=\"uk-UA\"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after=\"100\"/></w:pPr></w:pPrDefault></w:docDefaults><w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/><w:qFormat/></w:style>{H(1, 36, 0)}{H(2, 24, 220)}<w:style w:type=\"paragraph\" w:styleId=\"TOC1\"><w:name w:val=\"toc 1\"/><w:basedOn w:val=\"Normal\"/><w:pPr><w:tabs><w:tab w:val=\"right\" w:leader=\"dot\" w:pos=\"{Wide}\"/></w:tabs></w:pPr></w:style></w:styles>");
                    E("word/header1.xml", $"<w:hdr {NS}><w:p><w:pPr><w:pBdr><w:bottom w:val=\"single\" w:sz=\"6\" w:space=\"4\" w:color=\"C3CECA\"/></w:pBdr></w:pPr>{Run(head, false, 17, "5D6D6A")}</w:p></w:hdr>"); E("word/footer1.xml", $"<w:ftr {NS}><w:p><w:pPr><w:jc w:val=\"right\"/></w:pPr>{Run(foot + "   Аркуш ", false, 17, "5D6D6A")}{Field("PAGE")}{Run(" з ", false, 17, "5D6D6A")}{Field("NUMPAGES")}</w:p></w:ftr>"); E("word/header2.xml", $"<w:hdr {NS}><w:p/></w:hdr>"); E("word/footer2.xml", $"<w:ftr {NS}><w:p/></w:ftr>");
                    E("word/document.xml", $"<w:document {NS}><w:body>{body}</w:body></w:document>"); for (int i = 0; i < pics.Count; i++) using (var s = z.CreateEntry($"word/media/{i + 1}.jpg", CompressionLevel.NoCompression).Open()) s.Write(pics[i], 0, pics[i].Length);
                }
                return m.ToArray();
            }
        }

        /// Свій шаблон: поля {{адреса}}, {{замовник}} тощо замінюються, {{кошторис}} стає таблицею. Оформлення шаблону не міняється.
        public static byte[] Fill(byte[] file, Dictionary<string, string> v, Pages money, out int count)
        {
            int n = 0; using (var m = new MemoryStream())
            {
                m.Write(file, 0, file.Length); using (var z = new ZipArchive(m, ZipArchiveMode.Update, true)) foreach (var e in z.Entries.Where(e => Regex.IsMatch(e.FullName, @"^word/(document|header\d*|footer\d*)\.xml$")).ToList())
                    {
                        string t; using (var r = new StreamReader(e.Open(), Encoding.UTF8)) t = r.ReadToEnd(); string o = Regex.Replace(t, @"<w:p[ >](?:(?!<w:p[ >]).)*?</w:p>", p =>
                        {
                            var w = Regex.Matches(p.Value, @"<w:t(?: [^>]*)?>([^<]*)</w:t>"); string all = string.Concat(w.Cast<Match>().Select(q => q.Groups[1].Value)); if (!all.Contains("{{")) return p.Value; if (Regex.IsMatch(all, @"\{\{\s*кошторис\s*\}\}", RegexOptions.IgnoreCase)) { n++; return string.Concat(money.Where(k => k.Kind == "table").Select(k => Grid(k.Widths, new[] { (k.Cols, true) }.Concat(k.Rows.Select(r => r.Length > 0 && r[0] == "∑" ? (new[] { "" }.Concat(r.Skip(1)).ToArray(), true) : (r, false))), true, true) + "<w:p/>")); }
                            string now = Regex.Replace(all, @"\{\{\s*([^{}]+?)\s*\}\}", q => { if (!v.TryGetValue(q.Groups[1].Value.ToLower(), out var x)) return q.Value; n++; return X(x == "" ? "____________" : x); }); if (now == all) return p.Value; bool first = true; return Regex.Replace(p.Value, @"<w:t(?: [^>]*)?>[^<]*</w:t>", q => { if (!first) return "<w:t></w:t>"; first = false; return "<w:t xml:space=\"preserve\">" + now + "</w:t>"; });
                        }, RegexOptions.Singleline); if (o == t) continue; string name = e.FullName; e.Delete(); using (var s = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false))) s.Write(o);
                    }
                count = n; return m.ToArray();
            }
        }
    }

    /// Поле, яке можна змінити просто на аркуші: назва, підказка й теперішнє значення одним рядком.
    static class Inlay
    {
        const char A = '\u0001', B = '\u0002'; public static string Of(string key, string value, string hint = "") => A + key + B + hint + B + value; public static bool Is(string s) => s != null && s.Length > 0 && s[0] == A;
        public static (string key, string hint, string value) Read(string s) { var p = s.Substring(1).Split(new[] { B }, 3); return (p[0], p[1], p[2]); } public static string Clean(string s) => Is(s) ? Read(s).value : s ?? "";
    }
    /// Місце поля на зображенні аркуша.
    class Spot { public RectangleF R; public string Key, Hint, Value; }
}
