using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Skan3D
{
    /// Реквізити виконавця: одні на всі проєкти, лежать на цьому комп'ютері.
    class Firm
    {
        public string Name = "", Code = "", Address = "", Phone = "", Mail = "", Iban = "", Bank = "", Person = "", Post = "Керівник", Tax = "", Papers = "", Logo = ""; public bool Vat;
        /// Ціни: матеріали за назвою зі специфікації, роботи за власною назвою.
        public List<Cord> Cords = new List<Cord>(); public List<Appliance> Tools = new List<Appliance>(); public Dictionary<string, double> Prices = new Dictionary<string, double>();
        /// Тека з файлом реквізитів; null – нічого не зберігати.
        public static string Home; static Firm me; static JavaScriptSerializer Js() => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; static string FileOf => Path.Combine(Home, "firma.json");
        public static Firm Me { get { if (me != null) return me; try { if (Home != null && File.Exists(FileOf)) me = Js().Deserialize<Firm>(File.ReadAllText(FileOf, Encoding.UTF8)); } catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException || e is UnauthorizedAccessException) { } return me ?? (me = new Firm()); } set => me = value; }
        public void Save() { me = this; if (Home == null) return; Directory.CreateDirectory(Home); var t = FileOf + ".part"; File.WriteAllText(t, Js().Serialize(this), Encoding.UTF8); if (File.Exists(FileOf)) File.Delete(FileOf); File.Move(t, FileOf); }
        public string Title => Name != "" ? Name : "____________________________"; public double Price(string name) => Prices.TryGetValue(name, out var p) ? p : 0;
    }

    /// Умови роботи з клієнтом: для договору, пропозиції й актів.
    class Deal { public string No = "", Date = "", Phone = "", Code = "", Days = "", Start = "", End = ""; public double Ahead = 50, Guard = 24, Off; }
    class Extra { public string Name = "", Unit = "шт."; public double Count = 1, Price; }

    /// Частина текстового документа. Kind: title, head, text, item, field, table, sign, gap, page, logo.
    class Block { public string Kind, Text = "", Right = ""; public string[] Cols; public double[] Widths; public List<string[]> Rows; public bool Blank; }
    class Pages : List<Block>
    {
        public Pages Title(string t, string sub = "") { Add(new Block { Kind = "title", Text = t, Right = sub }); return this; } public Pages Head(string t) { Add(new Block { Kind = "head", Text = t }); return this; } public Pages Text(string t) { Add(new Block { Kind = "text", Text = t }); return this; } public Pages Item(string t) { Add(new Block { Kind = "item", Text = t }); return this; }
        public Pages Field(string t, string v) { Add(new Block { Kind = "field", Text = t, Right = v ?? "" }); return this; } public Pages Gap() { Add(new Block { Kind = "gap" }); return this; } public Pages Break() { Add(new Block { Kind = "page" }); return this; } public Pages Logo() { Add(new Block { Kind = "logo" }); return this; }
        public Pages Table(string[] cols, double[] w, IEnumerable<string[]> rows) { Add(new Block { Kind = "table", Cols = cols, Widths = w, Rows = rows.ToList() }); return this; }
        /// Два стовпці підписів: ліворуч виконавець, праворуч замовник.
        public Pages Sign(string a, string b) { Add(new Block { Kind = "sign", Text = a, Right = b }); return this; }
    }

    /// Складає текстовий документ: аркуші A4 для друку або файл Word.
    static class Papers
    {
        public const int W = 1654, H = 2339; const float Left = 158, Edge = 110;
        public static List<Bitmap> Draw(Pages doc, string foot)
        {
            var all = new List<Bitmap>(); Graphics g = null; float y = 0; const float bottom = H - 130; var line = new Pen(Color.FromArgb(120, 130, 128), 1.5f);
            using (var f = new Font("Segoe UI", 29, GraphicsUnit.Pixel)) using (var small = new Font("Segoe UI", 25, GraphicsUnit.Pixel)) using (var bold = new Font("Segoe UI Semibold", 29, GraphicsUnit.Pixel)) using (var sb = new Font("Segoe UI Semibold", 25, GraphicsUnit.Pixel)) using (var head = new Font("Segoe UI Semibold", 34, GraphicsUnit.Pixel)) using (var title = new Font("Segoe UI Semibold", 46, GraphicsUnit.Pixel)) using (var ink = new SolidBrush(Color.FromArgb(30, 38, 37))) using (var soft = new SolidBrush(Color.FromArgb(100, 112, 109))) using (var mid = new StringFormat { Alignment = StringAlignment.Center })
            {
                void Page() { g?.Dispose(); var b = new Bitmap(W, H, PixelFormat.Format24bppRgb); b.SetResolution(96, 96); all.Add(b); g = Graphics.FromImage(b); g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; y = 110; }
                float wide = W - Left - Edge; void Need(float h) { if (y + h > bottom) Page(); } SizeF M(string t, Font q, float w) => g.MeasureString(t == "" ? " " : t, q, (int)w);
                void Put(string t, Font q, float x, float w, Brush c, StringFormat s = null) { var z = M(t, q, w); Need(z.Height); g.DrawString(t, q, c, new RectangleF(x, y, w, z.Height + 4), s ?? StringFormat.GenericDefault); y += z.Height; }
                Page(); foreach (var k in doc)
                    switch (k.Kind)
                    {
                        case "title": y += y > 120 ? 20 : 0; Put(k.Text, title, Left, wide, ink, mid); if (k.Right != "") { y += 6; Put(k.Right, f, Left, wide, soft, mid); } y += 26; break;
                        case "head": Need(210); y += 18; Put(k.Text, head, Left, wide, ink); y += 8; break;
                        case "text": Put(k.Text, f, Left, wide, ink); y += 10; break;
                        case "item": { var z = M(k.Text, f, wide - 44); Need(z.Height); g.DrawString("–", f, ink, Left + 6, y); Put(k.Text, f, Left + 44, wide - 44, ink); y += 5; break; }
                        case "field": { float lw = wide * 0.4f; var a = M(k.Text, f, lw - 10); var b = M(k.Right, bold, wide - lw); float h = Math.Max(a.Height, b.Height) + 8; Need(h); g.DrawString(k.Text, f, soft, new RectangleF(Left, y, lw - 10, a.Height + 4)); g.DrawString(k.Right, bold, ink, new RectangleF(Left + lw, y, wide - lw, b.Height + 4)); if (k.Right == "") g.DrawLine(line, Left + lw, y + h - 8, Left + wide, y + h - 8); y += h; break; }
                        case "gap": y += 34; break; case "page": Page(); break;
                        case "logo": try { var l = Firm.Me.Logo; if (l != "" && File.Exists(l)) using (var b = new Bitmap(l)) { float s = Math.Min(420f / b.Width, 150f / b.Height); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(b, Left, y, b.Width * s, b.Height * s); y += b.Height * s + 20; } } catch (ArgumentException) { } break;
                        case "sign": { Need(190); y += 24; float half = wide / 2 - 30; float y0 = y, low = 0; foreach (var (t, x) in new[] { (k.Text, Left), (k.Right, Left + wide / 2 + 30) }) { if (t == "") continue; var z = M(t, f, half); g.DrawString(t, f, ink, new RectangleF(x, y0, half, z.Height + 4)); float yy = y0 + z.Height + 62; g.DrawLine(line, x, yy, x + half * 0.5f, yy); g.DrawString("підпис", small, soft, x, yy + 2); g.DrawLine(line, x + half * 0.56f, yy, x + half, yy); g.DrawString("дата", small, soft, x + half * 0.56f, yy + 2); low = Math.Max(low, yy + 44); } y = low; break; }
                        case "table":
                            {
                                double sum = k.Widths.Sum(); var w = k.Widths.Select(v => (float)(v / sum * wide)).ToArray(); const float pad = 8;
                                float High(string[] r, Font q) { float h = 0; for (int c = 0; c < w.Length; c++) h = Math.Max(h, M(c < r.Length ? r[c] : "", q, w[c] - 2 * pad).Height); return h + 12; }
                                void Row(string[] r, Font q, bool top) { float h = High(r, q), x = Left; if (top) using (var b = new SolidBrush(Color.FromArgb(232, 238, 235))) g.FillRectangle(b, Left, y, wide, h); for (int c = 0; c < w.Length; c++) { string t = c < r.Length ? r[c] ?? "" : ""; bool num = !top && c > 0 && t.Length > 0 && t.Length < 14 && t.All(ch => char.IsDigit(ch) || ",.- \u00a0%–".IndexOf(ch) >= 0); using (var s = new StringFormat { Alignment = num ? StringAlignment.Far : StringAlignment.Near }) g.DrawString(t, q, ink, new RectangleF(x + pad, y + 6, w[c] - 2 * pad + 2, h), s); g.DrawRectangle(line, x, y, w[c], h); x += w[c]; } y += h; }
                                Need(High(k.Cols, sb) + 60); Row(k.Cols, sb, true); foreach (var r in k.Rows) { var q = r.Length > 0 && r[0] == "∑" ? sb : small; var v = r.Length > 0 && r[0] == "∑" ? new[] { "" }.Concat(r.Skip(1)).ToArray() : r; if (y + High(v, q) > bottom) { Page(); Row(k.Cols, sb, true); } Row(v, q, false); } y += 20; break;
                            }
                    }
                g.Dispose(); for (int i = 0; i < all.Count; i++) using (var q = Graphics.FromImage(all[i])) { q.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; q.DrawLine(line, Left, H - 96, W - Edge, H - 96); q.DrawString(foot, small, soft, Left, H - 84); using (var s = new StringFormat { Alignment = StringAlignment.Far }) q.DrawString(all.Count > 1 ? $"{i + 1} з {all.Count}" : "", small, soft, W - Edge, H - 84, s); }
            }
            line.Dispose(); return all;
        }

        static string X(string s) => new string((s ?? "").Where(c => c >= ' ' || c == '\n' || c == '\t').ToArray()).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        /// Файл Word: умови договору чи пропозицію можна правити далі.
        public static byte[] Word(Pages doc)
        {
            string Run(string t, bool b = false, int size = 22, string color = null) => string.Join("<w:r><w:br/></w:r>", (t ?? "").Split('\n').Select(l => $"<w:r><w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\" w:cs=\"Calibri\"/>{(b ? "<w:b/>" : "")}{(color != null ? $"<w:color w:val=\"{color}\"/>" : "")}<w:sz w:val=\"{size}\"/><w:lang w:val=\"uk-UA\"/></w:rPr><w:t xml:space=\"preserve\">{X(l)}</w:t></w:r>"));
            string Par(string inner, string align = null, int after = 100, bool keep = false, int left = 0, int hang = 0) => $"<w:p><w:pPr>{(keep ? "<w:keepNext/>" : "")}<w:spacing w:after=\"{after}\"/>{(left > 0 ? $"<w:ind w:left=\"{left}\" w:hanging=\"{hang}\"/>" : "")}{(align != null ? $"<w:jc w:val=\"{align}\"/>" : "")}</w:pPr>{inner}</w:p>";
            string Grid(double[] w, IEnumerable<(string[] cells, bool bold)> rows, bool lines, bool head) { const int all = 9600; double sum = w.Sum(); var z = w.Select(v => (int)(v / sum * all)).ToArray(); var o = new StringBuilder("<w:tbl><w:tblPr><w:tblW w:w=\"9600\" w:type=\"dxa\"/>"); if (lines) o.Append("<w:tblBorders>" + string.Concat(new[] { "top", "left", "bottom", "right", "insideH", "insideV" }.Select(s => $"<w:{s} w:val=\"single\" w:sz=\"4\" w:space=\"0\" w:color=\"8A9491\"/>")) + "</w:tblBorders>"); o.Append("<w:tblLayout w:type=\"fixed\"/></w:tblPr><w:tblGrid>" + string.Concat(z.Select(v => $"<w:gridCol w:w=\"{v}\"/>")) + "</w:tblGrid>"); int n = 0; foreach (var (c, b) in rows) { bool top = head && n++ == 0; o.Append("<w:tr><w:trPr><w:cantSplit/>" + (top ? "<w:tblHeader/>" : "") + "</w:trPr>"); for (int i = 0; i < z.Length; i++) o.Append($"<w:tc><w:tcPr><w:tcW w:w=\"{z[i]}\" w:type=\"dxa\"/>{(top ? "<w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"E8EEEB\"/>" : "")}</w:tcPr>{Par(Run(i < c.Length ? c[i] : "", b || top, lines ? 19 : 22), null, 20)}</w:tc>"); o.Append("</w:tr>"); } return o.Append("</w:tbl>" + Par("", null, 80)).ToString(); }
            var body = new StringBuilder(); foreach (var k in doc) switch (k.Kind)
                {
                    case "title": body.Append(Par(Run(k.Text, true, 32), "center", k.Right == "" ? 240 : 40)); if (k.Right != "") body.Append(Par(Run(k.Right, false, 22, "64706D"), "center", 240)); break; case "head": body.Append(Par(Run(k.Text, true, 25), null, 80, true)); break; case "text": body.Append(Par(Run(k.Text))); break; case "item": body.Append(Par(Run("–\u00a0\u00a0" + k.Text), null, 50, false, 360, 360)); break;
                    case "field": body.Append(Grid(new[] { 0.4, 0.6 }, new[] { (new[] { k.Text, k.Right == "" ? "______________________________" : k.Right }, false) }, false, false).Replace(Par("", null, 80), "")); body.Append("<w:p><w:pPr><w:spacing w:after=\"0\" w:line=\"60\" w:lineRule=\"exact\"/></w:pPr></w:p>"); break; case "gap": body.Append(Par("", null, 160)); break; case "page": body.Append("<w:p><w:r><w:br w:type=\"page\"/></w:r></w:p>"); break;
                    case "sign": body.Append(Par("", null, 160)); body.Append(Grid(new[] { 0.5, 0.5 }, new[] { (new[] { k.Text == "" ? "" : k.Text + "\n\n____________________  ____________", k.Right == "" ? "" : k.Right + "\n\n____________________  ____________" }, false) }, false, false)); break;
                    case "table": body.Append(Grid(k.Widths, new[] { (k.Cols, true) }.Concat(k.Rows.Select(r => r.Length > 0 && r[0] == "∑" ? (new[] { "" }.Concat(r.Skip(1)).ToArray(), true) : (r, false))), true, true)); break;
                }
            using (var m = new MemoryStream())
            {
                using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                {
                    void E(string n, string t) { using (var s = new StreamWriter(z.CreateEntry(n).Open(), new UTF8Encoding(false))) s.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" + t); }
                    E("[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
                    E("_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                    E("word/document.xml", $"<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>{body}<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1000\" w:right=\"850\" w:bottom=\"1000\" w:left=\"1400\" w:header=\"500\" w:footer=\"500\" w:gutter=\"0\"/></w:sectPr></w:body></w:document>");
                }
                return m.ToArray();
            }
        }
        /// Таблиці документа для Excel.
        public static string Csv(Pages doc) { string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; var o = new StringBuilder(); foreach (var k in doc.Where(k => k.Kind == "table")) { o.AppendLine(string.Join(";", k.Cols.Select(Q))); foreach (var r in k.Rows) o.AppendLine(string.Join(";", r.Select(c => Q(c == "∑" ? "" : c)))); o.AppendLine(); } return o.ToString(); }

        static readonly string[] Ones = { "", "один", "два", "три", "чотири", "п'ять", "шість", "сім", "вісім", "дев'ять", "десять", "одинадцять", "дванадцять", "тринадцять", "чотирнадцять", "п'ятнадцять", "шістнадцять", "сімнадцять", "вісімнадцять", "дев'ятнадцять" }, Tens = { "", "", "двадцять", "тридцять", "сорок", "п'ятдесят", "шістдесят", "сімдесят", "вісімдесят", "дев'яносто" }, Hundreds = { "", "сто", "двісті", "триста", "чотириста", "п'ятсот", "шістсот", "сімсот", "вісімсот", "дев'ятсот" };
        static string End(long n, string a, string b, string c) { long d = n % 100, e = n % 10; return d > 10 && d < 20 ? c : e == 1 ? a : e > 1 && e < 5 ? b : c; }
        static string Three(int n, bool she) { var o = new List<string>(); if (n >= 100) o.Add(Hundreds[n / 100]); n %= 100; if (n >= 20) { o.Add(Tens[n / 10]); n %= 10; } if (n > 0) o.Add(she && n == 1 ? "одна" : she && n == 2 ? "дві" : Ones[n]); return string.Join(" ", o); }
        /// Сума словами: «дванадцять тисяч триста гривень 50 копійок».
        public static string Words(double sum)
        {
            long kop = (long)Math.Round(sum * 100), n = kop / 100; kop %= 100; var o = new List<string>(); int mil = (int)(n / 1000000 % 1000), th = (int)(n / 1000 % 1000), un = (int)(n % 1000);
            if (mil > 0) o.Add(Three(mil, false) + " " + End(mil, "мільйон", "мільйони", "мільйонів")); if (th > 0) o.Add(Three(th, true) + " " + End(th, "тисяча", "тисячі", "тисяч")); if (un > 0) o.Add(Three(un, true)); if (o.Count == 0) o.Add("нуль"); var t = string.Join(" ", o); return char.ToUpper(t[0]) + t.Substring(1) + " " + End(n, "гривня", "гривні", "гривень") + $" {kop:00} " + End(kop, "копійка", "копійки", "копійок");
        }
        public static string Uah(double v) => v.ToString("#,0.00", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = "\u00a0", NumberDecimalSeparator = "," });
    }
}
