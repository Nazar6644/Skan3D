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
    class Deal { public string No = "", Date = "", Phone = "", Code = "", Days = "", Start = "", End = "", Number = "", Version = "1"; public double Ahead = 50, Guard = 24, Off; /// Поля бланків, які людина вписала сама: «документ:назва поля».
        public Dictionary<string, string> Free = new Dictionary<string, string>(); }
    class Extra { public string Name = "", Unit = "шт."; public double Count = 1, Price; }

    /// Частина текстового документа. Kind: title, head, text, item, field, table, sign, gap, page, logo.
    class Block { public string Kind, Text = "", Right = ""; public string[] Cols; public double[] Widths; public List<string[]> Rows; public bool Blank; }
    class Pages : List<Block>
    {
        /// Титул: назва, підзаголовок і чотири головні числа.
        public Pages Cover(string t, string sub, params (string v, string n)[] big) { Add(new Block { Kind = "cover", Text = t, Right = sub, Rows = big.Select(q => new[] { q.v, q.n }).ToList() }); return this; }
        /// Підсумок великими цифрами. Widths: знижка у відсотках, ПДВ 1 або 0 – для формул Excel.
        public Pages Total(string t, string v, double off, bool vat) { Add(new Block { Kind = "total", Text = t, Right = v, Widths = new[] { off, vat ? 1.0 : 0 } }); return this; }
        public Pages Title(string t, string sub = "") { Add(new Block { Kind = "title", Text = t, Right = sub }); return this; } public Pages Head(string t) { Add(new Block { Kind = "head", Text = t }); return this; } public Pages Text(string t) { Add(new Block { Kind = "text", Text = t }); return this; } public Pages Item(string t) { Add(new Block { Kind = "item", Text = t }); return this; }
        public Pages Field(string t, string v) { Add(new Block { Kind = "field", Text = t, Right = v ?? "" }); return this; } public Pages Gap() { Add(new Block { Kind = "gap" }); return this; } public Pages Break() { Add(new Block { Kind = "page" }); return this; } public Pages Logo() { Add(new Block { Kind = "logo" }); return this; }
        public Pages Table(string[] cols, double[] w, IEnumerable<string[]> rows) { Add(new Block { Kind = "table", Cols = cols, Widths = w, Rows = rows.ToList() }); return this; }
        /// Два стовпці підписів: ліворуч виконавець, праворуч замовник.
        public Pages Sign(string a, string b) { Add(new Block { Kind = "sign", Text = a, Right = b }); return this; }
    }

    /// Складає текстовий документ: аркуші A4 для друку або файл Word.
    static class Papers
    {
        public const int W = 1654, H = 2339; const float Left = 134, Edge = 80;
        /// На екрані порожні поля жовті й на них можна клацнути; у файлах замість них чиста лінія.
        [ThreadStatic] public static bool Live; static readonly Color Ink0 = Color.FromArgb(29, 43, 43), Soft0 = Color.FromArgb(93, 109, 106), Line0 = Color.FromArgb(195, 206, 202), Main0 = Color.FromArgb(11, 100, 112);
        [ThreadStatic] static Bitmap mark; /// Логотип фірми або знак програми.
        static void Mark(Graphics g, RectangleF r) { var was = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; try { var l = Firm.Me.Logo; if (l != "" && File.Exists(l)) using (var b = new Bitmap(l)) { float s = Math.Min(r.Width * 3 / b.Width, r.Height / b.Height); g.DrawImage(b, r.X, r.Y + (r.Height - b.Height * s) / 2, b.Width * s, b.Height * s); return; } } catch (ArgumentException) { } finally { g.InterpolationMode = was; } if (mark == null) try { using (var i = Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location)) mark = i.ToBitmap(); } catch (Exception e) when (e is ArgumentException || e is IOException || e is NotSupportedException) { mark = new Bitmap(1, 1); } if (Firm.Me.Logo == "" && Ink.Logo is Bitmap big) g.DrawImage(big, r.X, r.Y, r.Height, r.Height); }
        static float MarkW(float h) { try { var l = Firm.Me.Logo; if (l != "" && File.Exists(l)) using (var b = new Bitmap(l)) return b.Width * Math.Min(h * 3 / b.Width, h / b.Height); } catch (ArgumentException) { } return Ink.Logo == null ? 0 : h; }
        /// Малює значення поля; порожнє – жовтою підказкою. Повертає місце для клацання.
        public static Spot Value(Graphics g, string s, Font f, Brush ink, RectangleF r, StringFormat sf = null)
        {
            if (!Inlay.Is(s)) { g.DrawString(s, f, ink, r, sf ?? StringFormat.GenericDefault); return null; } var (key, hint, v) = Inlay.Read(s); if (v != "") g.DrawString(v, f, ink, r, sf ?? StringFormat.GenericDefault); else if (Live && hint != "") { var z = g.MeasureString(hint, f); bool far = sf?.Alignment == StringAlignment.Far; var q = new RectangleF(far ? r.Right - z.Width : r.X, r.Y, z.Width, z.Height); using (var b = new SolidBrush(Color.FromArgb(255, 243, 207))) using (var p = Ink.Round(q, 7)) g.FillPath(b, p); using (var b = new SolidBrush(Color.FromArgb(122, 90, 0))) g.DrawString(hint, f, b, q.X, q.Y); } return new Spot { R = r, Key = key, Hint = hint, Value = v };
        }
        public static List<Bitmap> Draw(Pages doc, string foot, string top = "")
        {
            var all = new List<Bitmap>(); Graphics g = null; float y = 0; const float bottom = H - 130; List<Spot> spots = null; bool cover = doc.Any(k => k.Kind == "cover"); var line = new Pen(Line0, 1.6f); var rule = new Pen(Ink0, 3);
            using (var f = new Font("Segoe UI", 27, GraphicsUnit.Pixel)) using (var small = new Font("Segoe UI", 24, GraphicsUnit.Pixel)) using (var bold = new Font("Segoe UI Semibold", 27, GraphicsUnit.Pixel)) using (var sb = new Font("Segoe UI Semibold", 24, GraphicsUnit.Pixel)) using (var head = new Font("Segoe UI Semibold", 33, GraphicsUnit.Pixel)) using (var title = new Font("Segoe UI Semibold", 60, GraphicsUnit.Pixel)) using (var giant = new Font("Segoe UI Semibold", 92, GraphicsUnit.Pixel)) using (var big = new Font("Segoe UI Semibold", 52, GraphicsUnit.Pixel)) using (var ink = new SolidBrush(Ink0)) using (var soft = new SolidBrush(Soft0)) using (var main = new SolidBrush(Main0)) using (var right = new StringFormat { Alignment = StringAlignment.Far })
            {
                float L = cover ? Left + 92 : Left, wide = W - L - (cover ? Edge + 92 : Edge); void Hit(Spot s) { if (s != null) spots.Add(s); }
                void Page()
                {
                    g?.Dispose(); var b = new Bitmap(W, H, PixelFormat.Format24bppRgb); b.SetResolution(96, 96); all.Add(b); b.Tag = spots = new List<Spot>(); g = Graphics.FromImage(b); g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; float s = cover ? 108 : 62, ty = cover ? 175 : 78, tx = L + MarkW(s) + (MarkW(s) > 0 ? 26 : 0); var me = Firm.Me; string name = Inlay.Of("firm", me.Name, "впиши назву фірми"); if (cover) g.DrawRectangle(line, Left, Edge, W - Left - Edge, H - 2 * Edge); Mark(g, new RectangleF(L, ty, s, s));
                    if (cover) { Hit(Value(g, name, head, ink, new RectangleF(tx, ty + 8, wide * 0.6f, 48))); g.DrawString(string.Join(", ", new[] { me.Phone, me.Mail, me.Address }.Where(x => x != "")), small, soft, new RectangleF(tx, ty + 58, wide * 0.6f, 70)); g.DrawString(top, small, soft, new RectangleF(L, ty + 14, wide, 90), right); y = 300; }
                    else { Hit(Value(g, name, bold, ink, new RectangleF(tx, ty + 12, wide * 0.5f, 42))); g.DrawString(top.Replace("\n", ", "), small, soft, new RectangleF(L, ty + 16, wide, 40), right); g.DrawLine(rule, L, 156, L + wide, 156); y = 190; }
                }
                void Need(float h) { if (y + h > bottom) Page(); } SizeF M(string t, Font q, float w) { if (Inlay.Is(t)) { var z = Inlay.Read(t); t = z.value == "" ? Live ? z.hint : "" : z.value; } return g.MeasureString(string.IsNullOrEmpty(t) ? " " : t, q, (int)Math.Max(1, w)); }
                void Put(string t, Font q, float x, float w, Brush c) { foreach (var part in (t ?? "").Split('\n')) { var z = M(part, q, w); Need(z.Height); g.DrawString(part, q, c, new RectangleF(x, y, w, z.Height + 4)); y += z.Height; } }
                Page(); foreach (var k in doc)
                    switch (k.Kind)
                    {
                        case "cover": { y = 650; g.FillRectangle(main, L, y, 130, 10); y += 52; Put(k.Text, giant, L - 6, wide + 10, ink); y += 24; Put(k.Right, head, L, wide, soft); y += 110; g.DrawLine(rule, L, y, L + wide, y); float w = wide / k.Rows.Count; for (int i = 0; i < k.Rows.Count; i++) { g.DrawString(k.Rows[i][0], big, ink, L + i * w - 4, y + 24); g.DrawString(k.Rows[i][1], f, soft, L + i * w, y + 92); } y += 156; g.DrawLine(line, L, y, L + wide, y); y += 62; break; }
                        case "title": y += y > 200 ? 26 : 16; Put(k.Text, title, L - 4, wide, ink); if (k.Right != "") { y += 4; Put(k.Right, f, L, wide, soft); } y += 26; break;
                        case "head": Need(210); y += 18; Put(k.Text, head, L, wide, ink); y += 8; break;
                        case "text": Put(k.Text, f, L, wide, ink); y += 10; break;
                        case "item": { var z = M(k.Text, f, wide - 44); Need(z.Height); g.DrawString("–", f, soft, L + 2, y); Put(k.Text, f, L + 40, wide - 44, ink); y += 5; break; }
                        case "field": { float lw = wide * 0.32f; var a = M(k.Text, f, lw - 10); var b = M(k.Right, f, wide - lw); float h = Math.Max(a.Height, b.Height) + 20; Need(h); g.DrawString(k.Text, f, soft, new RectangleF(L, y + 9, lw - 10, a.Height + 4)); Hit(Value(g, k.Right, f, ink, new RectangleF(L + lw, y + 9, wide - lw, b.Height + 4))); g.DrawLine(line, L, y + h, L + wide, y + h); y += h; break; }
                        case "gap": y += 34; break; case "page": Page(); break; case "logo": break;
                        case "total": { Need(150); y += 26; float x = L + wide * 0.42f; g.DrawLine(rule, x, y, L + wide, y); y += 20; g.DrawString(k.Text, head, ink, x, y + 12); g.DrawString(k.Right == "" ? "____________ грн" : k.Right, big, main, new RectangleF(x, y, L + wide - x, 80), right); y += 92; break; }
                        case "sign": { Need(230); y += 46; float half = wide / 2 - 60; float y0 = y, low = 0; foreach (var (t, x) in new[] { (k.Text, L), (k.Right, L + wide / 2 + 60) }) { if (t == "") continue; var z = M(t, f, half); g.DrawString(t, f, ink, new RectangleF(x, y0, half, z.Height + 4)); float yy = y0 + z.Height + 76; g.DrawLine(rule, x, yy, x + half * 0.56f, yy); g.DrawString("підпис", small, soft, x, yy + 4); g.DrawLine(rule, x + half * 0.62f, yy, x + half, yy); g.DrawString("дата", small, soft, x + half * 0.62f, yy + 4); low = Math.Max(low, yy + 48); } y = low; break; }
                        case "table":
                            {
                                double sum = k.Widths.Sum(); var w = k.Widths.Select(v => (float)(v / sum * wide)).ToArray(); const float pad = 8; bool Far(int c, string t) { t = Inlay.Clean(t); return c > 0 && (k.Cols[c].StartsWith("Ціна") || k.Cols[c].StartsWith("Сума") || t.Length > 0 && t.Length < 16 && t.All(ch => char.IsDigit(ch) || ",.- \u00a0%–".IndexOf(ch) >= 0)); } var far = Enumerable.Range(0, w.Length).Select(c => k.Cols[c].StartsWith("Ціна") || k.Cols[c].StartsWith("Сума") || k.Rows.Any(r => c < r.Length && !string.IsNullOrEmpty(Inlay.Clean(r[c]))) && k.Rows.Where(r => c < r.Length && !string.IsNullOrEmpty(Inlay.Clean(r[c]))).All(r => Far(c, r[c]))).ToArray();
                                float High(string[] r, Font q) { float h = 0; for (int c = 0; c < w.Length; c++) h = Math.Max(h, M(c < r.Length ? r[c] : "", q, w[c] - 2 * pad).Height); return h + 20; }
                                void Row(string[] r, Font q, bool top0) { float h = High(r, q), x = L; for (int c = 0; c < w.Length; c++) { string t = c < r.Length ? r[c] ?? "" : ""; bool num = far[c] || !top0 && Far(c, t); using (var s = new StringFormat { Alignment = num ? StringAlignment.Far : StringAlignment.Near }) { var s0 = Value(g, t, q, top0 ? soft : ink, new RectangleF(x + pad, y + 10, w[c] - 2 * pad + 2, h - 10), s); Hit(s0); } if (k.Blank) g.DrawRectangle(line, x, y, w[c], h); x += w[c]; } y += h; g.DrawLine(top0 ? rule : line, L, y, L + wide, y); }
                                Need(High(k.Cols, sb) + 60); Row(k.Cols, sb, true); foreach (var r in k.Rows) { bool total = r.Length > 0 && r[0] == "∑"; var q = total ? sb : small; var v = total ? new[] { "" }.Concat(r.Skip(1)).ToArray() : r; if (y + High(v, q) > bottom) { Page(); Row(k.Cols, sb, true); } Row(v, q, false); } y += 20; break;
                            }
                    }
                g.Dispose(); for (int i = 0; i < all.Count; i++) using (var q = Graphics.FromImage(all[i])) { q.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; if (cover) { float yy = H - 260; q.DrawString("Виконавець", f, ink, L, yy - 34); q.DrawLine(rule, L + 170, yy, L + 520, yy); q.DrawString("підпис, печатка", small, soft, L, yy + 10); q.DrawString(DateTime.Now.ToString("dd.MM.yyyy"), f, ink, new RectangleF(L, yy - 34, wide, 44), right); continue; } q.DrawLine(line, L, H - 96, L + wide, H - 96); q.DrawString(foot, small, soft, new RectangleF(L, H - 84, wide - 260, 40), new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter }); if (Live && all.Count > 1) q.DrawString($"{i + 1} з {all.Count}", small, soft, new RectangleF(L, H - 84, wide, 40), right); }
            }
            line.Dispose(); rule.Dispose(); return all;
        }
        public static byte[] Word(Pages doc) => WordPack.Make(new List<WordPack.Part> { new WordPack.Part { Name = "Документ", Text = doc } }, Firm.Me.Name, "");
        /// Таблиці документа для Excel.
        public static string Csv(Pages doc) { string Q(string s) => "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; var o = new StringBuilder(); foreach (var k in doc.Where(k => k.Kind == "table")) { o.AppendLine(string.Join(";", k.Cols.Select(Q))); foreach (var r in k.Rows) o.AppendLine(string.Join(";", r.Select(c => Q(c == "∑" ? "" : Inlay.Clean(c))))); o.AppendLine(); } return o.ToString(); }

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
