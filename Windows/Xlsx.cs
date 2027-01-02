using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace Skan3D
{
    /// Справжній файл Excel: аркуші, числа як числа, шапка закріплена, суми – формулами.
    static class Xlsx
    {
        static string Col(int i) { string s = ""; for (i++; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s; return s; } static string X(string t) => SecurityElement.Escape(new string((t ?? "").Where(c => c >= ' ' || c == '\n' || c == '\t').ToArray()));
        static bool Num(string t, out double v) { v = 0; t = Inlay.Clean(t).Replace("\u00A0", "").Replace(" ", ""); return Regex.IsMatch(t, @"^-?\d{1,12}([.,]\d+)?$") && !(t.Length > 1 && t[0] == '0' && char.IsDigit(t[1])) && double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }
        /// Кожен документ – аркуш; усі його таблиці одна під одною.
        public static byte[] Make(IEnumerable<(string name, Pages doc)> sheets)
        {
            var list = sheets.ToList(); using (var m = new MemoryStream())
            {
                using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                {
                    void F(string n, string t) { using (var w = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(false))) w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + t); } const string M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", P = "http://schemas.openxmlformats.org/package/2006/relationships", C = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
                    F("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"" + C + "sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"" + C + "styles+xml\"/>" + string.Concat(list.Select((s, i) => $"<Override PartName=\"/xl/worksheets/sheet{i + 1}.xml\" ContentType=\"{C}worksheet+xml\"/>")) + "</Types>");
                    F("_rels/.rels", $"<Relationships xmlns=\"{P}\"><Relationship Id=\"rId1\" Type=\"{R}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"); var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase); string Name(string n) { n = Regex.Replace(n, @"[\\/?*\[\]:']", " ").Trim(); if (n.Length > 28) n = n.Substring(0, 28).Trim(); string u = n; for (int k = 2; !names.Add(u); k++) u = n + " " + k; return u; }
                    F("xl/workbook.xml", $"<workbook xmlns=\"{M}\" xmlns:r=\"{R}\"><sheets>{string.Concat(list.Select((s, i) => $"<sheet name=\"{X(Name(s.name))}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>"))}</sheets><calcPr fullCalcOnLoad=\"1\"/></workbook>"); F("xl/_rels/workbook.xml.rels", $"<Relationships xmlns=\"{P}\">{string.Concat(list.Select((s, i) => $"<Relationship Id=\"rId{i + 1}\" Type=\"{R}/worksheet\" Target=\"worksheets/sheet{i + 1}.xml\"/>"))}<Relationship Id=\"rId{list.Count + 1}\" Type=\"{R}/styles\" Target=\"styles.xml\"/></Relationships>");
                    // Стилі: 0 – звичайний, 1 – заголовок аркуша, 2 – шапка, 3 – клітинка з переносом, 4 – число, 5 – число жирне, 6 – текст жирний.
                    string side = "<left style=\"thin\"><color rgb=\"FFCFD9D3\"/></left><right style=\"thin\"><color rgb=\"FFCFD9D3\"/></right><top style=\"thin\"><color rgb=\"FFCFD9D3\"/></top><bottom style=\"thin\"><color rgb=\"FFCFD9D3\"/></bottom><diagonal/>"; string Xf(int font, int fill, int border, int fmt, string al) => $"<xf numFmtId=\"{fmt}\" fontId=\"{font}\" fillId=\"{fill}\" borderId=\"{border}\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyNumberFormat=\"1\" applyAlignment=\"1\">{al}</xf>"; string wrap = "<alignment vertical=\"top\" wrapText=\"1\"/>", top = "<alignment vertical=\"top\"/>";
                    F("xl/styles.xml", $"<styleSheet xmlns=\"{M}\"><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.##\"/></numFmts><fonts count=\"4\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"15\"/><color rgb=\"FF12474F\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF0B6470\"/><bgColor indexed=\"64\"/></patternFill></fill></fills><borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border>{side}</border></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"7\">{Xf(0, 0, 0, 0, top)}{Xf(1, 0, 0, 0, top)}{Xf(2, 2, 1, 0, wrap)}{Xf(0, 0, 1, 0, wrap)}{Xf(0, 0, 1, 164, top)}{Xf(3, 0, 1, 164, top)}{Xf(3, 0, 1, 0, wrap)}</cellXfs></styleSheet>");
                    for (int i = 0; i < list.Count; i++) F($"xl/worksheets/sheet{i + 1}.xml", Sheet(list[i].name, list[i].doc, M));
                }
                return m.ToArray();
            }
        }
        /// Назви й ціни з таблиці, яку правили в Excel. Шукаємо рядок із «Назва» та «Ціна».
        public static List<(string name, double price)> Prices(byte[] file)
        {
            var o = new List<(string, double)>(); using (var z = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read))
            {
                System.Xml.XmlDocument Load(ZipArchiveEntry e) { var d = new System.Xml.XmlDocument { XmlResolver = null }; using (var s = e.Open()) d.Load(s); return d; } var shared = new List<string>(); var se = z.GetEntry("xl/sharedStrings.xml"); if (se != null) foreach (System.Xml.XmlNode si in Load(se).GetElementsByTagName("si")) shared.Add(string.Concat(((System.Xml.XmlElement)si).GetElementsByTagName("t").Cast<System.Xml.XmlNode>().Where(t => t.ParentNode.LocalName != "rPh").Select(t => t.InnerText)));
                foreach (var e in z.Entries.Where(e => Regex.IsMatch(e.FullName, @"^xl/worksheets/[^/]+\.xml$")))
                {
                    string name = null, price = null; foreach (System.Xml.XmlNode row in Load(e).GetElementsByTagName("row"))
                    {
                        var v = new Dictionary<string, string>(); foreach (System.Xml.XmlNode c in row.ChildNodes) { var x = c as System.Xml.XmlElement; if (x == null) continue; string at = Regex.Replace(x.GetAttribute("r"), @"\d", ""), t = x.GetAttribute("t"), val = t == "inlineStr" ? string.Concat(x.GetElementsByTagName("t").Cast<System.Xml.XmlNode>().Select(q => q.InnerText)) : x.GetElementsByTagName("v").Cast<System.Xml.XmlNode>().FirstOrDefault()?.InnerText ?? ""; if (t == "s" && int.TryParse(val, out int i) && i < shared.Count) val = shared[i]; if (at != "") v[at] = val; }
                        var n = v.FirstOrDefault(q => q.Value.Trim() == "Назва").Key; var p = v.FirstOrDefault(q => q.Value.Trim().StartsWith("Ціна")).Key; if (n != null && p != null) { name = n; price = p; continue; } if (name == null || !v.TryGetValue(name, out var a) || !v.TryGetValue(price, out var b) || a.Trim() == "" || !double.TryParse(b.Trim().Replace("\u00a0", "").Replace(" ", "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) continue; o.Add((a.Trim(), Math.Round(d, 2)));
                    }
                }
            }
            return o;
        }
        static string Sheet(string name, Pages doc, string ns)
        {
            var o = new StringBuilder(); int row = 1; var width = new List<double>(); string T(string c, string t0, int s) => Inlay.Clean(t0) is var t && string.IsNullOrEmpty(t) ? $"<c r=\"{c}\" s=\"{s}\"/>" : $"<c r=\"{c}\" s=\"{s}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{X(t)}</t></is></c>"; string N(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
            o.Append($"<row r=\"1\">{T("A1", name, 1)}</row>"); row = 3; var sums = new List<string>(); int first = 0, heads = doc.Count(b => b.Kind == "table");
            foreach (var b in doc)
            {
                if (b.Kind == "head" && heads > 1) { o.Append($"<row r=\"{row}\">{T("A" + row, b.Text, 0)}</row>"); row++; continue; } if (b.Kind == "total" && sums.Count > 0)
                {
                    // Підсумок кошторису: знижка й ПДВ – клітинки, які можна змінити, решта рахується.
                    void Line(string t, string cell, int s) { o.Append($"<row r=\"{row}\">{T("B" + row, t, 6)}{cell.Replace("@", "F" + row).Replace("~", s.ToString())}</row>"); row++; } Line("Разом", $"<c r=\"@\" s=\"~\"><f>{string.Join("+", sums)}</f></c>", 5); int a0 = row - 1; Line("Знижка, %", $"<c r=\"@\" s=\"~\"><v>{N(b.Widths[0])}</v></c>", 4); int d0 = row - 1; Line("ПДВ, %", $"<c r=\"@\" s=\"~\"><v>{(b.Widths[1] > 0 ? 20 : 0)}</v></c>", 4); int v0 = row - 1; Line("До сплати", $"<c r=\"@\" s=\"~\"><f>ROUND(F{a0}*(1-F{d0}/100)*(1+F{v0}/100),2)</f></c>", 5); row++; continue;
                }
                if (b.Kind != "table") continue; if (first == 0) first = row; for (int c = 0; c < b.Cols.Length; c++) { while (width.Count <= c) width.Add(8); width[c] = Math.Max(width[c], Math.Min(52, Math.Max(b.Cols[c].Length, b.Rows.Select(r => c < r.Length ? Inlay.Clean(r[c]).Length : 0).DefaultIfEmpty(0).Max()) * 1.08 + 2)); }
                o.Append($"<row r=\"{row}\">{string.Concat(b.Cols.Select((t, c) => T(Col(c) + row, t, 2)))}</row>"); int start = ++row; int pw = Array.IndexOf(b.Cols, "Рвст, кВт"), pr = Array.IndexOf(b.Cols, "Ррозр, кВт"), kp = Array.IndexOf(b.Cols, "Кп"), cos = Array.IndexOf(b.Cols, "cos φ"), amp = Array.IndexOf(b.Cols, "I, А"), len = Array.IndexOf(b.Cols, "Довжина, м"); bool loads = pw >= 0 && pr >= 0 && kp >= 0; int cnt = Array.IndexOf(b.Cols, "К-сть"), price = Array.FindIndex(b.Cols, t => t.StartsWith("Ціна")), sum = Array.FindIndex(b.Cols, t => t.StartsWith("Сума")); bool money = cnt >= 0 && price >= 0 && sum >= 0;
                foreach (var r in b.Rows)
                {
                    bool total = r.Length > 0 && r[0] == "∑"; o.Append($"<row r=\"{row}\">"); for (int c = 0; c < b.Cols.Length; c++)
                    {
                        string t = c < r.Length ? Inlay.Clean(r[c]) : "", at = Col(c) + row; if (!total && loads && c == kp && Num(r[pw], out var z0) && z0 > 0) { o.Append($"<c r=\"{at}\" s=\"4\"><f>ROUND({Col(pr)}{row}/{Col(pw)}{row},2)</f></c>"); continue; } if (!total && loads && c == amp && cos >= 0 && Num(r[cos], out var z1) && z1 > 0) { o.Append($"<c r=\"{at}\" s=\"4\"><f>ROUND({Col(pr)}{row}*1000/(230*{Col(cos)}{row}),1)</f></c>"); continue; } if (total && (loads && c == pw || c == len) && row > start && !string.IsNullOrEmpty(t)) { o.Append($"<c r=\"{at}\" s=\"5\"><f>SUM({Col(c)}{start}:{Col(c)}{row - 1})</f></c>"); continue; } if (money && c == sum) { if (total) sums.Add(at); o.Append(total ? $"<c r=\"{at}\" s=\"5\"><f>SUM({Col(c)}{start}:{Col(c)}{row - 1})</f></c>" : $"<c r=\"{at}\" s=\"4\"><f>{Col(cnt)}{row}*{Col(price)}{row}</f></c>"); continue; }
                        o.Append(Num(t, out var v) ? $"<c r=\"{at}\" s=\"{(total ? 5 : 4)}\"><v>{N(v)}</v></c>" : T(at, t, total ? 6 : 3));
                    }
                    o.Append("</row>"); row++;
                }
                row++;
            }
            string pane = first > 0 && heads == 1 ? $"<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"{first}\" topLeftCell=\"A{first + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>" : "";
            return $"<worksheet xmlns=\"{ns}\">{pane}<cols>{string.Concat((width.Count == 0 ? new List<double> { 10 } : width).Select((w, i) => $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{N(w)}\" customWidth=\"1\"/>"))}</cols><sheetData>{o}</sheetData><pageSetup paperSize=\"9\" orientation=\"landscape\"/></worksheet>";
        }
    }
}
