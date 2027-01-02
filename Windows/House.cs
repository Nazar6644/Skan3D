using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Skan3D
{
    /// Будинок, знайдений у тривимірній сцені: кімнати з кутами, дверима, вікнами й меблями, готові лягти в креслення.
    class House
    {
        public readonly Draft Plan = new Draft(); public double Unit = 1, Wide, Long; public int Doors, Windows, Floors; public readonly List<string> Notes = new List<string>(); public readonly List<(DraftRoom r, P2 at, double h, string note, string name)> Marks = new List<(DraftRoom, P2, double, string, string)>();
        const double Cell = 0.02; enum Sort { Body, Door, Window, Gear, Mark, Skip }

        // MARK: назви

        static bool Has(string t, string words) => Regex.IsMatch(t, @"(^|[^\p{L}])(" + words + ")", RegexOptions.IgnoreCase);
        static readonly (string name, string words)[] Gear = { ("Верхня шафа", "верхн\\p{L}* (?:кухон\\p{L}* )?(?:шаф|тумб|фасад|полиц)|навісн|навесн|upper cab|wall ?cab|wall unit|hanging cab|overhead"), ("Барна стійка", "острів|островок|остров\\b|island|барн\\p{L}* (?:стій|стой|стіл\\b|стол\\b|counter)|стійк\\p{L}* барн|bar ?counter|breakfast bar|peninsula|рецепц|reception"), ("Холодильник", "холодильн|fridge|refrigerat"), ("Пральна", "пралк|пральн|стиральн|washing|washer"), ("Посудомийка", "посудом|dishwash"), ("Духовка", "духов|oven"), ("Плита", "плита|варильн|hob|cooktop|stove|cooker"), ("Ванна", "ванна|bath(?!room)|tub"), ("Душ", "душ|shower"), ("Унітаз", "унітаз|унитаз|toilet|wc"), ("Мийка", "мийка|раковин|умивальн|sink|basin|washbasin"), ("Крісло", "крісл|кресл|armchair"), ("Диван", "диван|sofa|couch|кушетк|тахт|канапе|софа|ottoman|daybed"), ("Котел", "котел|котёл|boiler"), ("Ліжко", "матрац|матрас|mattress|ліжк|кроват|bed(?!room)"), ("Стілець", "стілец|стільч|стул|табурет|пуф|chair|stool|bench|лавк|лава"), ("Стіл", "стіл(?!ьн)|стол(?!еш)|table|desk"), ("Телевізор", "телевіз|телевиз|tv\\b|television|monitor|тв\\b"), ("Тумба", "тумб|комод|стільниц|столешн|countertop|worktop|counter\\b|base (?:cab|unit)|lower cab|kitchen (?:unit|cab|set)|нижн\\p{L}* (?:шаф|тумб|фасад)|кухон\\p{L}* (?:гарн|мебл|мебел|блок|модул|тумб)|корпус(?! (?:буд|дом|зд))|^кут\\b(?! (?:стін|кімн|буд))|^угол\\b|шухляд|ящик|dresser|nightstand|vanity|sideboard"), ("Шафа", "шаф[аик]|шкаф|полиц|стелаж|стеллаж|пенал|cabinet|closet|wardrobe|shel|cupboard|bookcase"), ("Сходи", "сход|лестн|stair") };
        static readonly (string name, string words)[] Places = { ("Кухня", "кухн|kitchen|küche"), ("Ванна кімната", "ванн|bathroom|санвуз|bad(?!ge)"), ("Туалет", "туалет|toilet|wc"), ("Спальня", "спальн|bedroom|schlaf"), ("Дитяча", "дитяч|детск|kids|children|nursery"), ("Вітальня", "вітальн|гостин|living|lounge|wohn"), ("Коридор", "корид|перед|прихож|hall|corridor|flur"), ("Кабінет", "кабін|кабин|office|study"), ("Гараж", "гараж|garage"), ("Комора", "комор|клад|storage|pantry") };
        /// Дрібні частини предметів, що самі нічого на плані не значать.
        static bool Parts(string n) => Has(n, "ручк|наличник|філонк|фільонк|филенк|рамк|петл|поріг|порог|молдинг|плінтус|плинтус|handle|knob|casing|trim|molding|moulding|skirting|hinge|handle|люк|hatch");
        /// Предмет за назвою: вирішує слово, що стоїть раніше, тож «шафа над холодильником» – це шафа.
        static string Kit(string n) { string best = null; int at = int.MaxValue; foreach (var g in Gear) { var m = Regex.Match(n, @"(^|[^\p{L}])(" + g.words + ")", RegexOptions.IgnoreCase); if (m.Success && m.Index < at && !(g.name == "Телевізор" && Has(n, "панель|кріплен|крепл|mount"))) { at = m.Index; best = g.name; } } return best; }
        /// «Тумба під вікном» і «шафа з дверима» – меблі, а «вікно над тумбою» – вікно: важить, що названо першим.
        static bool Early(string n) { string k = Kit(n); if (k == null || k == "Ванна" || k == "Душ" || k == "Унітаз" || k == "Сходи" || k == "Котел") return false; var w = Regex.Match(n, @"(^|[^\p{L}])(" + k switch { "Верхня шафа" => "двер|door|вікн|окн|window", _ => Walls + "|двер|door|вікн|окн|window|скло|glass|підлог|floor|стел(?!аж|л)|ceiling|дах|roof" } + ")", RegexOptions.IgnoreCase); if (!w.Success) return false; foreach (var g in Gear) if (g.name == k) { var m = Regex.Match(n, @"(^|[^\p{L}])(" + g.words + ")", RegexOptions.IgnoreCase); return m.Success && m.Index < w.Index; } return false; }
        /// Колекції, у яких лежить предмет.
        static bool InSet(Solid s, string words) => s.Group.Split('/').Any(t => Regex.IsMatch(t.Trim(), "^(" + words + ")", RegexOptions.IgnoreCase));
        const string Walls = "стін|стен|wall|wand|перегород|partition|штукатур|plaster|сайдинг|siding|фасад|facade|кладк|masonry|цегл|кирпич|brick";
        static Sort Of(Solid s)
        {
            string n = s.Name.Replace('_', ' ').Replace('.', ' '); if (s.Note.StartsWith("{")) return Sort.Mark; if (s.Note.StartsWith("room:")) return Sort.Skip; if (s.Note == "door") return Sort.Door; if (s.Note == "window") return Sort.Window; if (s.Note.StartsWith("gear:")) return Sort.Gear; if (s.Note == "skip") return Sort.Skip;
            if (Early(n)) return Sort.Gear; if (Has(n, Walls + "|lintel|перемич")) return Sort.Body; if (Has(n, "підвіконн|подокон|sill|ринв|водост|водосток|gutter|downpipe|снігозатрим|паркан|забор|fence|огорож|хвіртк|калитк|стовп|столб|трав|газон|lawn|grass|бруківк|брусчат|асфальт|доріж|pavement|driveway|road|димар|дымоход|chimney|лічильник|счетчик")) return Sort.Skip; if (Parts(n)) return Sort.Skip; if (Has(n, "^рам[аи]|^frame") && Has(s.Group, "вікн|окн|window|двер|door")) return Sort.Window; if (Has(n, "двер|door|tür|tuer|gate|ворота")) return Sort.Door; if (Has(n, "вікн|окн|window|fenster|glass|скло|стекл|glazing|пвх|pvc")) return Sort.Window; if (Has(n, "підлог|пол\\b|floor|ground|terrain|земл|дах|крыш|roof|стел|потол|ceiling|slab|плит[аи] перекрит|foundation|фундамент|base")) return Sort.Body;
            if (Has(n, "light|lamp|люстр|світильн|светильн|camera|камер|curtain|штор|rug|carpet|килим|plant|рослин|дерев|tree|grass|car\\b|авто|person|людин|picture|картин|book|книг|vase|sun|sky|cushion|pillow|подуш")) return Sort.Skip; if (Kit(n) != null) return Sort.Gear; return Sort.Body;
        }

        // MARK: сцена

        readonly List<Solid> body = new List<Solid>(), doors = new List<Solid>(), windows = new List<Solid>(), gear = new List<Solid>(), marks = new List<Solid>();
        /// unit – скільки метрів в одиниці файлу; 0 – визначити самому.
        /// Модель лише зовні: суцільні об'єми без кімнат. Outer – товщина стін, на яку приміщення менші за фасад.
        public bool Shell; public double Outer = 0.4; public static House Find(List<Solid> all, double unit = 0, double outer = 0.4)
        {
            if (!all.Any(s => s.Loose)) { var h = new House { Outer = outer }; h.Read(all, unit); return h; }
            // OBJ буває і з віссю Z угору, а сам файл про це не каже: пробуємо обидва й беремо той, де кімнати людської висоти.
            var turned = all.Select(s => new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = (float[])s.V.Clone() }).ToList(); foreach (var s in turned) s.Map((x, y, z) => (x, z, -y)); House best = null; double most = -1; Exception bad = null; foreach (var what in new[] { all, turned }) { try { var h = new House { Outer = outer }; h.Read(what, unit); double v = h.Plan.Rooms.Sum(r => r.Area * (r.H > 3.7 ? 0.2 : 1)); if (v > most * 1.05) { most = v; best = h; } } catch (System.IO.InvalidDataException e) { bad = bad ?? e; } } return best ?? throw bad;
        }
        /// Плитка: прямокутники на підлозі й відрізки стін, уже в координатах креслення.
        public readonly List<(P2 lo, P2 hi)> Tiles = new List<(P2, P2)>(), TileWalls = new List<(P2, P2)>();
        void Tiled(List<Solid> all, P2 d)
        {
            foreach (var s in all.Where(s => Has(s.Name.Replace('_', ' '), "плитк|кахел|кафел|керамог|tile|porcelain") && !Has(s.Name.Replace('_', ' '), "поріг|порог|шов|стик|ceiling|стел|roof|дах"))) { double w = s.Box[3] - s.Box[0], h = s.Box[4] - s.Box[1], t = s.Box[5] - s.Box[2]; P2 lo = new P2(s.Box[0], s.Box[2]) + d, hi = new P2(s.Box[3], s.Box[5]) + d; if (h < 0.06 && Math.Min(w, t) > 0.1) { if (level.Count < 2 || level.Values.Any(y => Math.Abs(y - s.Box[1]) < 0.15)) Tiles.Add((lo, hi)); } else if (h > 0.8 && Math.Min(w, t) < 0.06 && Math.Max(w, t) > 0.2) TileWalls.Add((lo, hi)); }
        }
        /// Сцена цілою для 3D і плану: нічого не відкидаємо, крім тла далеко від дому.
        public Whole Model; void Keep(List<Solid> all, P2 d)
        {
            var hard = new HashSet<Solid>(body.Concat(doors).Concat(windows)); double x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9; foreach (var r in Plan.Rooms) for (int i = 0; i < r.N; i++) { var p = r.P(i); x0 = Math.Min(x0, p.X); x1 = Math.Max(x1, p.X); z0 = Math.Min(z0, p.Y); z1 = Math.Max(z1, p.Y); } double big = Math.Max(x1 - x0, z1 - z0); var tall0 = Plan.Rooms.GroupBy(r => r.Floor).ToDictionary(g => g.Key, g => g.Max(r => r.H)); var lv = level.Where(q => tall0.ContainsKey(q.Key)).OrderBy(q => q.Value).ToList(); if (lv.Count == 0) return; Model = new Whole { K = Unit, X = d.X, Z = d.Y }; foreach (var q in lv) Model.Y[q.Key] = q.Value; foreach (var r in Plan.Rooms) { r.Source = r.Id; r.Pose = null; }
            foreach (var s in all.Where(s => s.Count > 0 && !s.Note.StartsWith("{") && !s.Note.StartsWith("zone:") && !s.Note.StartsWith("room:") && !(s.Note == "skip" && s.Name.StartsWith("Кабель "))))
            {
                var b = s.Box; double cx = (b[0] + b[3]) / 2 + d.X, cz = (b[2] + b[5]) / 2 + d.Y, my = (b[1] + b[4]) / 2; if (cx < x0 - 3 || cx > x1 + 3 || cz < z0 - 3 || cz > z1 + 3 || Math.Max(b[3] - b[0], b[5] - b[2]) > 1.6 * big + 2) continue; var at = lv.LastOrDefault(q => q.Value - 0.35 <= my); if (at.Key == 0 && at.Value == 0 && !lv.Any(q => q.Key == 0)) at = lv[0]; double y = at.Value, high = tall0[at.Key]; string n = s.Name.Replace('_', ' ').Replace('.', ' ');
                bool roof = b[1] > y + high - 0.45 || InSet(s, "стел|потол|ceiling|дах|крыш|roof") && b[1] > y + 1.2 || Has(n, "стеля|потолок|ceiling|дах|крыша|roof") && b[1] > y + 1.5; bool wall = hard.Contains(s) && !(b[4] - b[1] < 0.3 && b[1] < y + 0.2) || InSet(s, "стін|стен|walls?\b|вікн|окн|window|двер|door") && b[4] > y + 1.25;
                var v = new float[s.V.Length]; for (int i = 0; i < v.Length; i += 3) { v[i] = s.V[i] + (float)d.X; v[i + 1] = s.V[i + 1] - (float)y; v[i + 2] = s.V[i + 2] + (float)d.Y; } Model.S.Add(new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = v, Color = s.Color, Tons = s.Tons ?? new[] { new Ton { R = s.Color[0], G = s.Color[1], B = s.Color[2], A = s.Color.Length > 3 ? s.Color[3] : 1 } }, Skin = s.Skin ?? new byte[v.Length / 9], Role = roof ? 2 : wall ? 1 : 0, Floor = at.Key, Model = true });
            }
            // Тонке й дрібне, що не торкається високих меблів, висить на стіні. Полиці, книжки й боковини шаф лишаються з шафою.
            double Slim(Solid s) => Math.Min(s.Box[3] - s.Box[0], s.Box[5] - s.Box[2]); double Broad(Solid s) => Math.Max(s.Box[3] - s.Box[0], s.Box[5] - s.Box[2]); var big0 = Model.S.Where(s => s.Role == 0 && s.Box[4] > 1.35 && Slim(s) >= 0.2 && Broad(s) >= 0.3).ToList();
            bool Near(Solid a, Solid b) { for (int k = 0; k < 3; k++) if (a.Box[k] > b.Box[k + 3] + 0.03f || b.Box[k] > a.Box[k + 3] + 0.03f) return false; return true; }
            foreach (var s in Model.S.Where(s => s.Role == 0 && s.Box[4] > 1.3 && (Slim(s) < 0.12 || s.Box[1] > 1.5 && Broad(s) < 0.45)).ToList()) if (!big0.Any(b => b != s && b.Floor == s.Floor && Near(s, b))) s.Role = 3;
        }
        List<Solid> scene; void Read(List<Solid> all, double unit)
        {
            scene = all; foreach (var s in all) { if (s.Note.StartsWith("zone:") || s.Box[4] - s.Box[1] < 0.06 * Math.Max(s.Box[3] - s.Box[0], s.Box[5] - s.Box[2]) && Has(s.Name.Replace('_', ' '), ".*(тепл\\w* підлог|тепл\\w* пол|underfloor|floor heating)")) { zones.Add(s); continue; } var k = Of(s); (k == Sort.Body ? body : k == Sort.Door ? doors : k == Sort.Window ? windows : k == Sort.Gear ? gear : k == Sort.Mark ? marks : null)?.Add(s); } if (body.Count == 0) throw new System.IO.InvalidDataException("Не знайдено стін: у файлі лише меблі чи окремі предмети");
            var before = body.ToList();
            // Автор сам розклав сцену по колекціях: стіни беремо лише з колекції стін, двері й вікна – лише з їхньої. Фасади кухні й дверцята шаф стінами не стають.
            var set = body.Where(s => InSet(s, "стін|стен|walls?\\b")).ToList(); if (set.Count > 0 && set.Sum(Tall) > 0) { double lo = set.Min(s => s.Box[1]), hi = set.Max(s => s.Box[4]); var keep = new HashSet<Solid>(set.Concat(body.Where(s => s.Box[4] - s.Box[1] < 0.1 * (hi - lo) && (InSet(s, "підлог|пол\\b|floor|стел|потол|ceiling") || Has(s.Name, "підлог|floor|стел|потол|ceiling|slab|перекрит"))))); body.RemoveAll(s => !keep.Contains(s)); }
            foreach (var (l, w) in new[] { (doors, "двер|door|.*\\bдвер|.*door"), (windows, "вікн|окн|window|.*\\bвікн|.*window") }) if (l.Any(s => InSet(s, w + "|стін|стен|walls?\\b"))) l.RemoveAll(s => !InSet(s, w + "|вікн|окн|window|двер|door|стін|стен|walls?\\b"));
            // Коли стіни названо, решту безіменного до них не беремо: там можуть бути меблі.
            Lights(all); var named = body.Where(s => Has(s.Name.Replace('_', ' ') + " " + s.Group.Replace('_', ' ').Replace('/', ' '), Walls)).ToList(); var flat = body.Where(s => s.Box[4] - s.Box[1] < 0.06 * Math.Max(s.Box[3] - s.Box[0], s.Box[5] - s.Box[2])).ToList(); if (named.Sum(s => Tall(s)) > 0.35 * body.Sum(s => Tall(s))) { var keep = new HashSet<Solid>(named.Concat(flat)); foreach (var s in body.ToList()) if (!keep.Contains(s) && !Has(s.Name.Replace('_', ' '), "floor|підлог|slab|ceiling|стел|перемич|lintel|house|home|будин|дім|building")) body.Remove(s); }
            Rest(before); Scale(all, unit); var apart = doors.SelectMany(Apart).ToList(); doors.Clear(); doors.AddRange(apart); apart = windows.SelectMany(Apart).ToList(); windows.Clear(); windows.AddRange(apart); gear.Sort((a, b) => 0); var whole = Merge(gear); gear.Clear(); gear.AddRange(whole); Shell = Mass(); var stories = Shell ? new List<(double, double)>() : Stories(); if (!Shell && stories.Count == 0) throw new System.IO.InvalidDataException("Не знайдено жодного поверху"); int no = Shell ? Plan.Rooms.Max(r => r.Floor) : 0; foreach (var (y, top) in stories) { int was = Plan.Rooms.Count; Storey(y, top, no + 1); if (Plan.Rooms.Count > was) { level[no + 1] = y; no++; } } Floors = no;
            if (Plan.Rooms.Count == 0) throw new System.IO.InvalidDataException("У цьому файлі не видно будинку зі стінами: схоже на дах чи окрему деталь, або між стінами є щілини. Вибери файл з усім будинком, найкраще .blend");
            // Креслення починається біля нуля, хоч би де стояв будинок у сцені.
            foreach (var q in level.ToList()) Porches(q.Value, q.Key); Zones(); double x0 = Plan.Rooms.Min(r => Enumerable.Range(0, r.N).Min(i => r.P(i).X)), z0 = Plan.Rooms.Min(r => Enumerable.Range(0, r.N).Min(i => r.P(i).Y)); var d = new P2(-x0, -z0); foreach (var r in Plan.Rooms) r.Move(d); for (int i = 0; i < Marks.Count; i++) { var m = Marks[i]; m.at += d; Marks[i] = m; } for (int i = 0; i < Zoned.Count; i++) { var z = Zoned[i]; z.lo += d; z.hi += d; Zoned[i] = z; } Tiled(all, d); Keep(all, d); Wide = Plan.Rooms.Max(r => Enumerable.Range(0, r.N).Max(i => r.P(i).X)); Long = Plan.Rooms.Max(r => Enumerable.Range(0, r.N).Max(i => r.P(i).Y));
            // Назви, які людина дала кімнатам у VOLTUM, повертаються разом зі сценою.
            foreach (var s in all.Where(s => s.Note.StartsWith("room:"))) { var c = new P2((s.Box[0] + s.Box[3]) / 2, (s.Box[2] + s.Box[5]) / 2) + d; double y = (s.Box[1] + s.Box[4]) / 2; var r = Plan.Rooms.FirstOrDefault(q => q.Inside(c) && (!level.TryGetValue(q.Floor, out double y0) || Math.Abs(y - y0) < 1.2)); if (r != null) own[r.Id] = s.Note.Substring(5); }
            Names(); Outers(); Plan.H = Math.Round(Plan.Rooms.Average(r => r.H), 2); Plan.Pair(); Doors = Plan.Rooms.Sum(r => r.Holes.Count(h => h.Kind != "windows" && !h.Slave)); Windows = Plan.Rooms.Sum(r => r.Holes.Count(h => h.Kind == "windows" && !h.Slave));
            if (Shell) Notes.Add("У файлі лише зовнішня модель, без кімнат усередині. Кожен поверх став одним приміщенням: поділи його в кресленні інструментом «Перегородка»."); if (guess && Marks.Count > 0) Notes.Add("Світло, вимикачі й розетки взято за назвами предметів. Потужність світильників приблизна."); if (Doors == 0) Notes.Add("Дверей не знайдено: постав їх у кресленні."); if (!Shell && Plan.Rooms.Count == 1 && Plan.Rooms[0].Area > 45) Notes.Add("Знайдено одну велику кімнату. Якщо в будинку їх більше, у дверей немає верхньої перемички: поділи кімнату в кресленні інструментом «Перегородка».");
        }
        /// Меблі з назвою, якої програма не знає: «Стінка», «Етажерка», «Інсталяція». Частини з однаковим першим словом, що торкаються, – один предмет.
        readonly List<Solid> rest = new List<Solid>(); static string First(Solid s) => Regex.Match(s.Name.Replace('_', ' ').Replace('.', ' ').Trim(), @"^[\p{L}’']+").Value;
        void Rest(List<Solid> before)
        {
            var left = new HashSet<Solid>(body); foreach (var s in before) if (!left.Contains(s) && s.Note == "" && First(s).Length > 2 && !InSet(s, "стін|стен|walls?\\b|підлог|пол\\b|floor|стел|потол|ceiling|дах|крыш|roof|світл|свет|light|люди|людин|people|person|human|вікн|окн|window|двер|door|двір|двор|yard|ландш|landsc|оточ|environ|референ|ref\\b|камер|camera") && !Has(First(s), "^(?:жінк|чолов|дитин|woman|man\\b|people|килим|коври|ковер|доріжк|дорожк|mat\\b|штор|тюль|карниз|гардин|картин|горщ|ваз|листя|стебл|троянд|квіт|flower|plant|ручк|плитк|tile|дзерк|зеркал|mirror|рушник|towel|арка|орнамент|напис|подушк|ковдр|покривал|одеял|іграш|toy|фасад|цокол|акцент|панел|кабел|труб|pipe|wire|краєвид|небо|текст|text|розмір|dimension|осі|axis|grid|сітк)")) rest.Add(s);
        }
        static bool Over(DraftThing t, P2 p) { var d = p - new P2(t.X, t.Y); return Math.Abs(d.X * t.Ux + d.Y * t.Uy) <= t.W / 2 + 0.03 && Math.Abs(-d.X * t.Uy + d.Y * t.Ux) <= t.D / 2 + 0.03; }
        /// Незнайомі предмети стають на план під своєю назвою, якщо стоять на підлозі, справді великі й на їхньому місці ще нічого немає.
        void Strange(DraftRoom r, double y, double roof)
        {
            foreach (var g in rest.Where(s => s.Box[1] < roof - 0.2 && s.Box[4] > y + 0.05 && r.Inside(new P2((s.Box[0] + s.Box[3]) / 2, (s.Box[2] + s.Box[5]) / 2))).GroupBy(s => First(s).ToLower()))
            {
                var piles = new List<(float[] b, List<Solid> l)>(); foreach (var s in g.Take(800)) { var b = (float[])s.Box.Clone(); var l = new List<Solid> { s }; for (int i = piles.Count - 1; i >= 0; i--) { var q = piles[i].b; if (!Enumerable.Range(0, 3).All(k => b[k] < q[k + 3] + 0.04f && q[k] < b[k + 3] + 0.04f)) continue; for (int k = 0; k < 3; k++) { b[k] = Math.Min(b[k], q[k]); b[k + 3] = Math.Max(b[k + 3], q[k + 3]); } l.AddRange(piles[i].l); piles.RemoveAt(i); } piles.Add((b, l)); }
                foreach (var (b, l) in piles) { var one = l.Count == 1 ? l[0] : new Solid { Name = l[0].Name, Group = l[0].Group, V = l.SelectMany(s => s.V).ToArray() }; var (c, u, w, d) = Span(one); double high = b[4] - y; if (b[1] > y + 0.3 || high < 0.25 || w * d < 0.12 || Math.Min(w, d) < 0.2 || Math.Max(w, d) > 5 || w * d > 0.6 * r.Area) continue; int n = 0, busy = 0; var v = new P2(-u.Y, u.X); for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) { n++; var p = c + u * (w * i / 5) + v * (d * j / 5); if (r.Things.Any(t => t.Low < 0.3 && Over(t, p))) busy++; } if (busy * 5 > n * 2) { var low = r.Things.FirstOrDefault(t => (t.Name == "Шафа" || t.Name == "Тумба") && t.Low < 0.3 && t.H < high - 0.3 && t.W * t.D > 0.6 * w * d && t.W * t.D < 1.5 * w * d && Over(t, c)); if (low != null) { low.H = Math.Round(high, 3); if (high > 1.3) low.Name = "Шафа"; } continue; } string name = First(l[0]); r.Things.Add(new DraftThing { Name = char.ToUpper(name[0]) + name.Substring(1), X = Math.Round(c.X, 3), Y = Math.Round(c.Y, 3), W = Math.Round(w, 3), D = Math.Round(d, 3), H = Math.Round(high, 3), Ux = Math.Round(u.X, 5), Uy = Math.Round(u.Y, 5) }); }
            }
        }
        /// Тумби внизу, техніка на них, верхні шафи згори.
        static int Level0(string n) => n == "Тумба" || n == "Барна стійка" ? 0 : n == "Верхня шафа" ? 2 : 1;
        /// Площа, справді накрита частинами: кутова кухня не має ставати суцільним прямокутником.
        static double Covered(List<Solid> l, float[] u) { const int N = 24; int n = 0; for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) { float x = u[0] + (u[3] - u[0]) * (i + 0.5f) / N, z = u[2] + (u[5] - u[2]) * (j + 0.5f) / N; if (l.Any(s => x > s.Box[0] - 0.015f && x < s.Box[3] + 0.015f && z > s.Box[2] - 0.015f && z < s.Box[5] + 0.015f)) n++; } return Math.Max(0.01, u[3] - u[0]) * Math.Max(0.01, u[5] - u[2]) * n / (N * N); }
        static double Tall(Solid s) { double a = 0; for (int i = 0; i < s.V.Length; i += 9) { var (n, area) = Normal(s.V, i); if (Math.Abs(n.y) < 0.2) a += area; } return a; }
        static ((double x, double y, double z) n, double area) Normal(float[] v, int i) { double ax = v[i + 3] - v[i], ay = v[i + 4] - v[i + 1], az = v[i + 5] - v[i + 2], bx = v[i + 6] - v[i], by = v[i + 7] - v[i + 1], bz = v[i + 8] - v[i + 2], x = ay * bz - az * by, y = az * bx - ax * bz, z = ax * by - ay * bx, l = Math.Sqrt(x * x + y * y + z * z); return l < 1e-12 ? ((0, 0, 0), 0) : ((x / l, y / l, z / l), l / 2); }
        /// Метри, сантиметри, міліметри чи дюйми: вибираємо те, за чого поверх має людську висоту.
        void Scale(List<Solid> all, double unit)
        {
            double tall = body.Max(s => s.Box[4]) - body.Min(s => s.Box[1]), side = Math.Max(body.Max(s => s.Box[3]) - body.Min(s => s.Box[0]), body.Max(s => s.Box[5]) - body.Min(s => s.Box[2])); double best = 1, cost = 1e9; if (unit > 0) best = unit; else foreach (double k in new[] { 1, 0.01, 0.001, 0.0254, 0.3048, 0.1, 10, 100 }) { double h = tall * k, w = side * k, c = (h < 2.1 ? (2.1 - h) * 20 : h > 14 ? (h - 14) * 3 : 0) + (w < 2.5 ? (2.5 - w) * 20 : w > 70 ? (w - 70) / 3 : 0) + (k == 1 ? 0 : k == 0.01 || k == 0.001 ? 1 : 3); if (c < cost) { cost = c; best = k; } }
            Unit = best; if (Math.Abs(best - 1) > 1e-9) { foreach (var s in all) s.Map((x, y, z) => (x * best, y * best, z * best)); if (unit <= 0) Notes.Add(best == 0.01 ? "Розміри у файлі в сантиметрах, переведено в метри." : best == 0.001 ? "Розміри у файлі в міліметрах, переведено в метри." : $"Масштаб файлу змінено у {best:0.####} раза. Перевір ширину будинку."); }
        }

        /// Стілець з ніжок, сидіння і спинки – один предмет: частини з тією самою назвою, що торкаються, складаємо докупи.
        static List<Solid> Merge(List<Solid> l)
        {
            var o = l.Where(s => s.Note != "").ToList(); foreach (var g in l.Where(s => s.Note == "").GroupBy(s => Kit(s.Name.Replace('_', ' ').Replace('.', ' ')) + "|" + s.Group))
            {
                var p = g.OrderByDescending(s => (s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2])).ToList(); if (p.Count > 600) { o.AddRange(p); continue; } double Foot(float[] b) => Math.Max(0.01, b[3] - b[0]) * Math.Max(0.01, b[5] - b[2]); var boxes = p.Select(s => (b: (float[])s.Box.Clone(), a: Foot(s.Box), l: new List<Solid> { s })).ToList(); for (bool go = true; go;) { go = false; for (int i = 0; i < boxes.Count && !go; i++) for (int j = i + 1; j < boxes.Count; j++) { var a = boxes[i]; var b = boxes[j]; if (!Enumerable.Range(0, 3).All(k => a.b[k] < b.b[k + 3] + 0.03 && b.b[k] < a.b[k + 3] + 0.03)) continue; var u = Enumerable.Range(0, 6).Select(k => k < 3 ? Math.Min(a.b[k], b.b[k]) : Math.Max(a.b[k], b.b[k])).ToArray(); double f = Foot(u); if (g.Key.StartsWith("Тумба") || g.Key.StartsWith("Верхня")) { if (f > 1.12 * Covered(a.l.Concat(b.l).ToList(), u)) continue; } else if (f > 1.35 * Math.Max(a.a, b.a) && f > 1.2 * (a.a + b.a) && f > 0.45) continue; a.l.AddRange(b.l); boxes[i] = (u, Math.Max(f, a.a), a.l); boxes.RemoveAt(j); go = true; break; } }
                foreach (var (_, _, q) in boxes) o.Add(q.Count == 1 ? q[0] : new Solid { Name = q[0].Name, Group = q[0].Group, V = q.SelectMany(s => s.V).ToArray() });
            }
            return o;
        }
        /// Світло, розетки й вимикачі чужої сцени: за назвою предмета. Люстра з багатьох частин – одна точка.
        void Lights(List<Solid> all)
        {
            if (marks.Count > 0) return; var lamps = new List<Solid>(); foreach (var s in all)
            {
                string n = s.Name.Replace('_', ' ').Replace('.', ' '); string kind = Has(n, "^розетк|^socket|^outlet|^power socket") ? "Розетка" : Has(n, "^вимикач|^выключател|^light switch|^switch") ? "Вимикач" : Has(n, "^щиток|^електрощит|^електричний щит|^fuse ?box|^distribution board") ? "Щит" : null;
                if (kind != null) { if (!marks.Any(m => m.Note.Contains(kind) && Gap(m, s) < 0.05)) marks.Add(Dot(new List<Solid> { s }, "{\"kind\":\"" + kind + "\"}")); continue; }
                if (Has(n, "^світильник|^светильник|^люстр|^бра\\b|^плафон|^підвіс|^подвес|^лампа|^chandelier|^sconce|^pendant|^downlight|^spot ?light|^ceiling (light|lamp)|^wall (light|lamp)") && !Has(n, "обід|баз|ніжк|шнур|cord|base|stand|стіл|table|desk|floor")) lamps.Add(s);
            }
            if (lamps.Count > 800) return; var boss = Enumerable.Range(0, lamps.Count).ToArray(); int Head(int i) { while (boss[i] != i) i = boss[i]; return i; } double big = all.Count == 0 ? 1 : body.Max(s => s.Box[4]) - body.Min(s => s.Box[1]); for (int i = 0; i < lamps.Count; i++) for (int j = i + 1; j < lamps.Count; j++) if (Gap(lamps[i], lamps[j]) < 0.05 * big) boss[Head(i)] = Head(j);
            foreach (var g in Enumerable.Range(0, lamps.Count).GroupBy(Head)) { var l = g.Select(i => lamps[i]).ToList(); double w = l.Max(s => s.Box[3]) - l.Min(s => s.Box[0]), d = l.Max(s => s.Box[5]) - l.Min(s => s.Box[2]), lo = l.Min(s => s.Box[1]), hi = l.Max(s => s.Box[4]), floor = body.Min(s => s.Box[1]); if (hi - floor < 0.5 * big) continue; bool small = Math.Max(w, d) < 0.06 * big; marks.Add(Dot(l, "{\"kind\":\"Світильник\",\"ceil\":true,\"lamp\":\"" + (small ? "led" : "pan") + "\"" + (small ? ",\"watts\":7" : "") + "}")); }
            if (marks.Count > 0) guess = true;
        }
        bool guess; static double Gap(Solid a, Solid b) { double g = 0; for (int k = 0; k < 3; k++) { double d = Math.Max(0, Math.Max(a.Box[k] - b.Box[k + 3], b.Box[k] - a.Box[k + 3])); g += d * d; } return Math.Sqrt(g); }
        static Solid Dot(List<Solid> l, string note) => new Solid { Name = l[0].Name, Group = l[0].Group, Note = note, V = l.SelectMany(s => s.V).ToArray() };
        /// Одним предметом часто буває все скло будинку: ділимо на окремі вікна за дотиком частин.
        static IEnumerable<Solid> Apart(Solid s)
        {
            int n = s.V.Length / 9; if (n < 2 || n > 200000) { yield return s; yield break; } var up = Enumerable.Range(0, n).ToArray(); int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var at = new Dictionary<(int, int, int), int>(); for (int i = 0; i < n; i++) for (int k = 0; k < 9; k += 3) { var q = ((int)Math.Round(s.V[9 * i + k] * 1000), (int)Math.Round(s.V[9 * i + k + 1] * 1000), (int)Math.Round(s.V[9 * i + k + 2] * 1000)); if (at.TryGetValue(q, out int j)) up[Top(i)] = Top(j); else at[q] = i; }
            var part = Enumerable.Range(0, n).GroupBy(Top).Select(g => new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = g.SelectMany(i => s.V.Skip(9 * i).Take(9)).ToArray() }).ToList(); if (part.Count < 2 || part.Count > 3000) { yield return s; yield break; } var boss = Enumerable.Range(0, part.Count).ToArray(); int Head(int i) { while (boss[i] != i) i = boss[i]; return i; } for (int i = 0; i < part.Count; i++) for (int j = i + 1; j < part.Count; j++) { var a = part[i].Box; var b = part[j].Box; if (Enumerable.Range(0, 3).All(k => a[k] < b[k + 3] + 0.1 && b[k] < a[k + 3] + 0.1)) boss[Head(i)] = Head(j); }
            foreach (var g in Enumerable.Range(0, part.Count).GroupBy(Head)) yield return new Solid { Name = s.Name, Group = s.Group, Note = s.Note, V = g.SelectMany(i => part[i].V).ToArray() };
        }

        // MARK: зовнішня модель

        /// Чи стіни – це суцільні об'єми. Якщо так, поверхи складаються з їхніх обрисів.
        bool Mass()
        {
            if (body.Any(s => s.Note != "") || body.Sum(s => s.V.Length / 9) > 400000) return false; var lump = new List<Solid>(); var wall = new List<Solid>(); foreach (var b in body) { string t = b.Name.Replace('_', ' '); if (Has(t, "дах|крыш|roof|покрівл|цокол|plinth|foundation|фундамент|плитк|сход|stair|slab|перекрит|жерст|ground|terrain|земл") || b.Box[4] - b.Box[1] < 1.5) continue; foreach (var s in Pieces(b)) { if (s.Box[4] - s.Box[1] < 1.5) continue; wall.Add(s); double w = s.Box[3] - s.Box[0], d = s.Box[5] - s.Box[2], box = w * d * (s.Box[4] - s.Box[1]), v = Volume(s); if (Math.Min(w, d) > 1.5 && w * d > 8 && v > 0.35 * box && Closed(s)) lump.Add(s); } }
            if (lump.Count == 0) return false; double foot = (lump.Max(s => s.Box[3]) - lump.Min(s => s.Box[0])) * (lump.Max(s => s.Box[5]) - lump.Min(s => s.Box[2])), all = (wall.Max(s => s.Box[3]) - wall.Min(s => s.Box[0])) * (wall.Max(s => s.Box[5]) - wall.Min(s => s.Box[2])); if (foot < 0.5 * all) return false;
            // Справжні стіни всередині об'єму означають, що кімнати в моделі таки є.
            if (wall.Count(s => !lump.Contains(s) && Math.Min(s.Box[3] - s.Box[0], s.Box[5] - s.Box[2]) < 0.6 && lump.Any(l => s.Box[0] > l.Box[0] + 0.05 && s.Box[3] < l.Box[3] - 0.05 && s.Box[2] > l.Box[2] + 0.05 && s.Box[5] < l.Box[5] - 0.05)) > 1) return false;
            Shell = true; var level = new List<(double y, List<Solid> l)>(); foreach (var s in lump.OrderBy(s => s.Box[1])) { int k = level.FindIndex(q => Math.Abs(q.y - s.Box[1]) < 0.9); if (k < 0) level.Add((s.Box[1], new List<Solid> { s })); else level[k].l.Add(s); } int floor = 0; for (int i = 0; i < level.Count; i++)
            {
                var (y, l) = level[i]; double top = l.Max(s => s.Box[4]); var cuts = new List<(double, double)>(); double tall0 = top - y;
                // Один високий об'єм на кілька поверхів ділимо рівно.
                int many = i + 1 < level.Count ? 1 : Math.Max(1, (int)Math.Round(l.OrderByDescending(s => (s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2])).First() is Solid big ? Eaves(big) / 2.9 : 1)); double step = many == 1 ? tall0 : l.Max(Eaves) / many; for (int q = 0; q < many; q++) { floor++; double lo = y + q * step; Outline(l.Where(s => s.Box[1] < lo + 0.95 && s.Box[4] > lo + 1.5).ToList(), lo, floor, many == 1 ? 0 : step - 0.3, i > 0 || q > 0); }
            }
            return Plan.Rooms.Count > 0;
        }
        /// Висота до карниза: найвища точка, на якій обрис ще повний.
        static double Eaves(Solid s) { double e = s.Box[4] - s.Box[1]; for (int i = 0; i < s.V.Length; i += 9) { var (n, a) = Normal(s.V, i); if (n.y > 0.1 && n.y < 0.9995 && a > 0.5) e = Math.Min(e, Math.Min(s.V[i + 1], Math.Min(s.V[i + 4], s.V[i + 7])) - s.Box[1]); } return e; }
        static IEnumerable<Solid> Pieces(Solid s)
        {
            int n = s.V.Length / 9; var up = Enumerable.Range(0, n).ToArray(); int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; } var at = new Dictionary<(int, int, int), int>(); for (int i = 0; i < n; i++) for (int k = 0; k < 9; k += 3) { var q = Key(s.V, 9 * i + k); if (at.TryGetValue(q, out int j)) up[Top(i)] = Top(j); else at[q] = i; } return Enumerable.Range(0, n).GroupBy(Top).Select(g => new Solid { Name = s.Name, Group = s.Group, V = g.SelectMany(i => new ArraySegment<float>(s.V, 9 * i, 9)).ToArray() });
        }
        static (int, int, int) Key(float[] v, int i) => ((int)Math.Round(v[i] * 1000), (int)Math.Round(v[i + 1] * 1000), (int)Math.Round(v[i + 2] * 1000));
        static double Volume(Solid s) { double o = 0; var v = s.V; for (int i = 0; i < v.Length; i += 9) o += v[i] * (v[i + 4] * (double)v[i + 8] - v[i + 5] * (double)v[i + 7]) - v[i + 1] * (v[i + 3] * (double)v[i + 8] - v[i + 5] * (double)v[i + 6]) + v[i + 2] * (v[i + 3] * (double)v[i + 7] - v[i + 4] * (double)v[i + 6]); return o / 6; }
        /// Кожне ребро належить парній кількості граней.
        static bool Closed(Solid s) { var e = new Dictionary<((int, int, int), (int, int, int)), int>(); for (int i = 0; i < s.V.Length; i += 9) for (int k = 0; k < 3; k++) { var a = Key(s.V, i + 3 * k); var b = Key(s.V, i + 3 * ((k + 1) % 3)); if (a.CompareTo(b) > 0) { var t = a; a = b; b = t; } e.TryGetValue((a, b), out int c); e[(a, b)] = c + 1; } return e.Values.Count(c => c % 2 != 0) < 0.02 * e.Count + 1; }
        void Outline(List<Solid> l, double y, int floor, double high, bool upper)
        {
            if (l.Count == 0) return; l = l.OrderByDescending(s => (s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2])).ToList(); double at = y + 1; var cut = l.Select(s => Slice(new[] { s }, Math.Max(at, s.Box[1] + 0.05))).ToList(); var all = cut.SelectMany(c => c).ToList(); if (all.Count < 3) return; var g = new Grid(all); var own0 = new int[g.C.Length];
            for (int k = 0; k < l.Count; k++) for (int z = 0; z < g.H; z++) { double pz = g.Z + (z + 0.5) * Cell; var xs = new List<double>(); foreach (var (a, b) in cut[k]) if (a.Y > pz != b.Y > pz) xs.Add(a.X + (b.X - a.X) * (pz - a.Y) / (b.Y - a.Y)); xs.Sort(); for (int i = 0; i + 1 < xs.Count; i += 2) for (int x = Math.Max(0, (int)Math.Ceiling((xs[i] - g.X) / Cell - 0.5)); x < g.W && g.X + (x + 0.5) * Cell < xs[i + 1]; x++) if (own0[z * g.W + x] == 0) own0[z * g.W + x] = k + 1; }
            var made = new List<List<P2>>(); int nth = 0; for (int k = 0; k < l.Count; k++)
            {
                // Найбільший шматок, що лишився цьому об'єму після більших сусідів.
                for (int i = 0; i < g.C.Length; i++) g.C[i] = (byte)(own0[i] == k + 1 ? 0 : 1); var piece = g.Rooms(0.9, true).OrderByDescending(q => q.Count).FirstOrDefault(); if (piece == null || piece.Count * Cell * Cell < 4) continue; var pts = Tidy(Snap(Tidy(Thin(g.Ring(piece), 0.045)), all)); if (pts == null || pts.Count < 3) continue; double area = 0; for (int i = 0; i < pts.Count; i++) area += pts[i].Cross(pts[(i + 1) % pts.Count]); if (area < 0) pts.Reverse(); made.Add(pts);
                int n = pts.Count; var line = new List<(P2 o, P2 u)>(); for (int i = 0; i < n; i++) { var a = pts[i]; var b = pts[(i + 1) % n]; var u = (b - a).Unit; double len = (b - a).Length, both = 0; foreach (var m in made.Where(m => m != pts)) for (int j = 0; j < m.Count; j++) { var c = m[j]; var d = m[(j + 1) % m.Count]; if (Math.Abs((d - c).Unit.Cross(u)) > 0.02 || Math.Abs((c - a).Cross(u)) > 0.06) continue; double x0 = (c - a).Dot(u), x1 = (d - a).Dot(u); both += Math.Max(0, Math.Min(len, Math.Max(x0, x1)) - Math.Max(0, Math.Min(x0, x1))); } double inset = both > 0.5 * len ? 0 : Outer; line.Add((a + new P2(-u.Y, u.X) * inset, u)); }
                var r = new DraftRoom { Id = Plan.Next(), Floor = floor }; for (int i = 0; i < n; i++) { var a = line[(i - 1 + n) % n]; var b = line[i]; double c = a.u.Cross(b.u); var p = Math.Abs(c) < 0.02 ? b.o : a.o + a.u * ((b.o - a.o).Cross(b.u) / c); r.Pts.Add(Math.Round(p.X, 4)); r.Pts.Add(Math.Round(p.Y, 4)); } if (r.Signed < 2) continue;
                var s = l[k]; double eaves = s.Box[1] + Eaves(s) - y, peak = s.Box[4] - y; r.H = Math.Round(Math.Max(2, Math.Min(6, high > 0 ? high : Math.Min(eaves > 2 ? (eaves + peak) / 2 : Math.Max(2.3, (eaves + peak) / 2), 6))), 2); Square(r); own[r.Id] = nth++ == 0 ? !upper ? "Основна частина" : eaves < 2 ? "Мансарда" : Room.FloorName(floor) : "Прибудова" + (nth > 2 ? " " + (nth - 1) : ""); Plan.Rooms.Add(r); foreach (var d in doors) Leaf(r, d, y, "doors"); foreach (var w in windows.OrderByDescending(w => w.Box[4] - w.Box[1])) Leaf(r, w, y, "windows"); Stuff(r, y, y + r.H);
            }
        }

        /// Рівні підлог: великі плоскі ділянки, над якими є стіни хоча б на два метри.
        List<(double y, double top)> Stories()
        {
            double lo = body.Min(s => s.Box[1]), hi = body.Max(s => s.Box[4]); var area = new SortedDictionary<int, double>(); var level = new Dictionary<int, double>(); double foot = (body.Max(s => s.Box[3]) - body.Min(s => s.Box[0])) * (body.Max(s => s.Box[5]) - body.Min(s => s.Box[2])); double walls = 1e9, crest = -1e9; foreach (var s in body) for (int i = 0; i < s.V.Length; i += 9) { var (n, a) = Normal(s.V, i); if (Math.Abs(n.y) > 0.98) { int k = (int)Math.Round(s.V[i + 1] / 0.02); area.TryGetValue(k, out var q); area[k] = q + a; level.TryGetValue(k, out q); level[k] = q + a * s.V[i + 1]; } else if (Math.Abs(n.y) < 0.2) { double y0 = Math.Min(s.V[i + 1], Math.Min(s.V[i + 4], s.V[i + 7])), y1 = Math.Max(s.V[i + 1], Math.Max(s.V[i + 4], s.V[i + 7])); if (y1 - y0 > 1) { walls = Math.Min(walls, y0); crest = Math.Max(crest, y1); } } }
            if (walls > 1e8) return new List<(double, double)>(); var big = area.Where(a => a.Value > 0.22 * foot).Select(a => Math.Round(level[a.Key] / a.Value, 4)).Where(y => y > walls - 0.35 && y < crest - 1.9).ToList(); big.Add(walls); big.Sort(); var at = new List<double>();
            // Плита має верх і низ: підлога – верхня з площин, що лежать ближче ніж за 60 см.
            foreach (var y in big) if (at.Count == 0 || y - at[at.Count - 1] > 1.9) at.Add(y); else if (y - at[at.Count - 1] < 0.6) at[at.Count - 1] = y; var o = new List<(double, double)>(); for (int i = 0; i < at.Count; i++) { double next = i + 1 < at.Count ? at[i + 1] : crest; if (next - at[i] > 1.9) o.Add((at[i], next)); } return o;
        }

        // MARK: поверх

        List<(P2 a, P2 b)> Slice(IEnumerable<Solid> what, double y)
        {
            var o = new List<(P2, P2)>(); foreach (var s in what) { if (s.Box[1] > y || s.Box[4] < y) continue; var v = s.V; for (int i = 0; i < v.Length; i += 9) { P2? a = null, b = null; for (int k = 0; k < 3; k++) { int p = i + 3 * k, q = i + 3 * ((k + 1) % 3); double u = v[p + 1] - y, w = v[q + 1] - y; if (u >= 0 == w >= 0) continue; double t = u / (u - w); var c = new P2(v[p] + (v[q] - v[p]) * t, v[p + 2] + (v[q + 2] - v[p + 2]) * t); if (a == null) a = c; else b = c; } if (a == null || b == null || (a.Value - b.Value).Length <= 1e-4) continue; /* Напрям відрізка: грань дивиться ліворуч від нього. */ double nx = (v[i + 4] - v[i + 1]) * (double)(v[i + 8] - v[i + 2]) - (v[i + 5] - v[i + 2]) * (double)(v[i + 7] - v[i + 1]), nz = (v[i + 3] - v[i]) * (double)(v[i + 7] - v[i + 1]) - (v[i + 4] - v[i + 1]) * (double)(v[i + 6] - v[i]); var d = b.Value - a.Value; if (-d.Y * nx + d.X * nz >= 0) o.Add((a.Value, b.Value)); else o.Add((b.Value, a.Value)); } } return o;
        }
        class Grid
        {
            public int W, H; public double X, Z; public byte[] C; public Grid(List<(P2 a, P2 b)> s)
            {
                seg = s;
                X = s.Min(q => Math.Min(q.a.X, q.b.X)) - 0.2; Z = s.Min(q => Math.Min(q.a.Y, q.b.Y)) - 0.2; W = (int)((s.Max(q => Math.Max(q.a.X, q.b.X)) + 0.2 - X) / Cell) + 1; H = (int)((s.Max(q => Math.Max(q.a.Y, q.b.Y)) + 0.2 - Z) / Cell) + 1; if ((long)W * H > 60000000) throw new System.IO.InvalidDataException("Сцена завелика: лиши у файлі лише будинок"); C = new byte[W * H];
                foreach (var (a, b) in s) { double l = (b - a).Length; int n = Math.Max(1, (int)(l / (Cell * 0.45))); for (int i = 0; i <= n; i++) { var p = a + (b - a) * ((double)i / n); int x = (int)((p.X - X) / Cell), z = (int)((p.Y - Z) / Cell); for (int dx = 0; dx < 2; dx++) for (int dz = 0; dz < 2; dz++) { int k = (z + dz) * W + x + dx; if (k >= 0 && k < C.Length) C[k] = 1; } } }
            }
            /// Замкнені порожнини, у які вміщається людина. Товща стіни й щілини відпадають.
            public List<List<int>> Rooms(double min, bool solid = false)
            {
                var o = new List<List<int>>(); var q = new Queue<int>(); for (int start = 0; start < C.Length; start++) { if (C[start] != 0) continue; var l = new List<int>(); bool edge = false; C[start] = 2; q.Enqueue(start); while (q.Count > 0) { int k = q.Dequeue(); l.Add(k); int x = k % W, z = k / W; if (x == 0 || z == 0 || x == W - 1 || z == H - 1) { edge = true; } foreach (int d in new[] { x > 0 ? k - 1 : -1, x < W - 1 ? k + 1 : -1, z > 0 ? k - W : -1, z < H - 1 ? k + W : -1 }) if (d >= 0 && C[d] == 0) { C[d] = 2; q.Enqueue(d); } } if (!edge && l.Count * Cell * Cell > 0.8 && Fits(l, min) && (solid || !Mass(l))) o.Add(l); } return o;
            }
            bool Fits(List<int> l, double r) { var on = new HashSet<int>(l); int n = (int)(r / Cell); int step = Math.Max(1, l.Count / 4000); for (int i = 0; i < l.Count; i += step) { int k = l[i]; bool ok = true; for (int d = 2; d <= n && ok; d += 3) ok = on.Contains(k + d) && on.Contains(k - d) && on.Contains(k + d * W) && on.Contains(k - d * W) && on.Contains(k + d * 7 / 10 * (W + 1)) && on.Contains(k - d * 7 / 10 * (W + 1)) && on.Contains(k + d * 7 / 10 * (W - 1)) && on.Contains(k - d * 7 / 10 * (W - 1)); if (ok) return true; } return false; }
            /// Товща стін, а не приміщення: усі грані дивляться з неї назовні.
            readonly List<(P2 a, P2 b)> seg; bool Mass(List<int> l)
            {
                var on = new HashSet<int>(l); double from = 0, into = 0; foreach (var (a, b) in seg) { double len = (b - a).Length; if (len < 0.02) continue; var n = (b - a).Unit; n = new P2(-n.Y, n.X) * (2.5 * Cell); for (int k = 0; k < 3; k++) { var m = a + (b - a) * (0.25 + 0.25 * k); bool In(P2 q) { int x = (int)((q.X - X) / Cell), z = (int)((q.Y - Z) / Cell); return x >= 0 && z >= 0 && x < W && z < H && on.Contains(z * W + x); } if (In(m + n)) into += len; if (In(m - n)) from += len; } } return from > 0.85 * (from + into);
            }
            /// Обвід порожнини кутами клітинок, за годинниковою стрілкою на екрані.
            public List<P2> Ring(List<int> l)
            {
                var on = new HashSet<int>(l); bool O(int x, int z) => x >= 0 && z >= 0 && x < W && z < H && on.Contains(z * W + x); int s = l.Min(); int sx = s % W, sz = s / W, cx = sx, cz = sz, dir = 0; var o = new List<P2>(); int guard = 0; do { o.Add(new P2(X + cx * Cell, Z + cz * Cell)); if (dir == 0) { cx++; if (O(cx, cz - 1)) dir = 3; else if (!O(cx, cz)) dir = 1; } else if (dir == 1) { cz++; if (O(cx, cz)) dir = 0; else if (!O(cx - 1, cz)) dir = 2; } else if (dir == 2) { cx--; if (O(cx - 1, cz)) dir = 1; else if (!O(cx - 1, cz - 1)) dir = 3; } else { cz--; if (O(cx - 1, cz - 1)) dir = 2; else if (!O(cx, cz - 1)) dir = 0; } } while ((cx != sx || cz != sz) && guard++ < 4000000); return o;
            }
        }
        void Storey(double y, double top, int floor)
        {
            var near = body.Where(s => s.Box[4] > y + 0.05 && s.Box[1] < top).ToList(); if (near.Count == 0) return; double h = top - y; Grid g = null; List<List<int>> best = null; List<(P2 a, P2 b)> cut = null; double score = -1;
            // Розріз вище за двері ділить будинок на кімнати. Де перемичок немає, двері закривають самі полотна.
            foreach (double at in new[] { 2.4, 2.3, 2.2, 2.12, 2.03, 1.8, 1.5, 1.1 }.Where(a => a < h - 0.03)) { var s = Slice(near, y + at); s.AddRange(Shut(doors.Concat(windows).Where(d => d.Box[1] < y + at && d.Box[4] > y + at))); if (at < 2.12) s.AddRange(Shut(doors.Where(d => d.Box[1] < y + 1 && d.Box[4] > y + 1))); if (s.Count < 3) continue; var t = new Grid(s); var r = t.Rooms(0.3); double v = r.Count + 0.001 * r.Sum(q => q.Count) * Cell * Cell / 10 + (at > 2 ? 0.3 : 0); if (v > score + 0.01) { score = v; best = r; g = t; cut = s; } } if (best == null || best.Count == 0) return;
            foreach (var l in best)
            {
                var pts = Tidy(Snap(Tidy(Thin(g.Ring(l), 0.045)), cut)); if (pts == null || pts.Count < 3) continue; var r = new DraftRoom { Id = Plan.Next(), Floor = floor }; foreach (var p in pts) { r.Pts.Add(Math.Round(p.X, 4)); r.Pts.Add(Math.Round(p.Y, 4)); } if (r.Area < 0.8) continue; Called(r, y, top); r.Order(); Square(r); Measure(r, cut); double roof = tall.TryGetValue(r.Id, out var known) ? y + known : Roof(r, y, top); r.H = Math.Round(Math.Max(2, Math.Min(6, roof - y)), 3); Plan.Rooms.Add(r); Holes(r, near, y); foreach (var d in doors) Leaf(r, d, y, "doors"); foreach (var w in windows) Leaf(r, w, y, "windows"); Stuff(r, y, roof);
            }
        }
        /// Балкони, лоджії й тераси: огорожа нижча за людину, тому розріз угорі їх не бачить. Шукаємо замкнені місця на висоті парапету, під якими є підлога.
        void Porches(double y, int floor)
        {
            var near = body.Where(s => s.Box[4] > y + 0.55 && s.Box[1] < y + 0.5).ToList(); if (near.Count == 0 || !Plan.Rooms.Any(r => r.Floor == floor)) return; var s0 = Slice(near, y + 0.5); s0.AddRange(Shut(doors.Concat(windows).Where(d => d.Box[1] < y + 1.2 && d.Box[4] > y + 0.6))); if (s0.Count < 3) return; var g = new Grid(s0); double high = Plan.Rooms.Where(r => r.Floor == floor).Average(r => r.H); var slabs = scene.Where(s => s.Box[4] > y - 0.3 && s.Box[4] < y + 0.12 && s.Box[4] - s.Box[1] < 0.5 && (s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2]) > 0.5).ToList();
            foreach (var l in g.Rooms(0.28))
            {
                int step = Math.Max(1, l.Count / 400), n = 0, mine = 0, held = 0; for (int i = 0; i < l.Count; i += step) { var p = new P2(g.X + (l[i] % g.W + 0.5) * Cell, g.Z + (l[i] / g.W + 0.5) * Cell); n++; if (Plan.Rooms.Any(r => r.Floor == floor && r.Inside(p))) mine++; if (slabs.Any(s => p.X > s.Box[0] && p.X < s.Box[3] && p.Y > s.Box[2] && p.Y < s.Box[5])) held++; } if (mine * 5 > n || held * 2 < n) continue;
                var pts = Tidy(Snap(Tidy(Thin(g.Ring(l), 0.045)), s0)); if (pts == null || pts.Count < 3) continue; pts = Plain(pts); var q = new DraftRoom { Id = Plan.Next(), Floor = floor }; foreach (var p in pts) { q.Pts.Add(Math.Round(p.X, 4)); q.Pts.Add(Math.Round(p.Y, 4)); } if (q.Area < 0.8) continue; q.Order(); Square(q); Measure(q, s0); q.H = Math.Round(high, 3); string say = string.Join(" ", slabs.Concat(near).Where(s => Away(s, new P2(q.Pts.Where((_, i) => i % 2 == 0).Average(), q.Pts.Where((_, i) => i % 2 == 1).Average())) < 0.9).Select(s => s.Name.ToLower())); own[q.Id] = Has(say, "терас|террас|terrace|patio|deck") ? "Тераса" : Has(say, "лоджі|лоджи|loggia") && !Has(say, "балкон|balcony") ? "Лоджія" : Has(say, "веранд|ґанок|крильц|porch") ? "Ґанок" : "Балкон"; Plan.Rooms.Add(q); Holes(q, near, y); foreach (var d in doors) Leaf(q, d, y, "doors"); foreach (var w in windows) Leaf(q, w, y, "windows"); Stuff(q, y, y + high);
            }
        }
        /// Прибирає виступи в товщу стіни там, де полотно дверей стоїть глибше за її грань.
        static List<P2> Plain(List<P2> p)
        {
            for (bool go = true; go && p.Count > 5;) { go = false; double turn = 0; for (int i = 0; i < p.Count; i++) turn += p[i].Cross(p[(i + 1) % p.Count]); for (int i = 0; i < p.Count && !go; i++) { int n = p.Count; P2 a = p[i], b = p[(i + 1) % n], c = p[(i + 2) % n], d = p[(i + 3) % n]; double e = (b - a).Length, w = (c - b).Length, f = (d - c).Length; if (w > 1.5 || e > 0.45 || f > 0.45 || Math.Abs(e - f) > 0.12) continue; double t0 = (b - a).Cross(c - b), t1 = (c - b).Cross(d - c); if (t0 * turn <= 0 || t1 * turn <= 0) continue; P2 u = (c - b).Unit, before = (a - p[(i + n - 1) % n]), after = p[(i + 4) % n] - d; if (Math.Abs(before.Unit.Cross(u)) > 0.1 || before.Dot(u) < 0 || Math.Abs(after.Unit.Cross(u)) > 0.1 || after.Dot(u) < 0) continue; var drop = new[] { (i + 1) % n, (i + 2) % n }; p = p.Where((_, k) => !drop.Contains(k)).ToList(); go = true; } } return Tidy(p) ?? p;
        }
        /// Полотна дверей і рами вікон як тонкі перегородки: їхня власна товщина обводу кімнати не змінює.
        static List<(P2, P2)> Shut(IEnumerable<Solid> what) { var o = new List<(P2, P2)>(); foreach (var d in what) { var (c, u, w, t) = Span(d); o.Add((c - u * (w / 2 + 0.06), c + u * (w / 2 + 0.06))); } return o; }
        /// Найменший прямокутник навколо предмета на плані: центр, напрям довшого боку, довжина, товщина.
        static (P2 c, P2 u, double w, double t) Span(Solid s)
        {
            var p = new List<P2>(); int step = Math.Max(1, s.V.Length / 3 / 3000); for (int i = 0; i + 2 < s.V.Length; i += 3 * step) p.Add(new P2(s.V[i], s.V[i + 2])); (P2, P2, double, double) best = (new P2(), new P2(1, 0), 0, 0); double area = 1e18; for (int a = 0; a < 90; a += 1) { var u = new P2(Math.Cos(a * Math.PI / 180), Math.Sin(a * Math.PI / 180)); var n = new P2(-u.Y, u.X); double x0 = 1e9, x1 = -1e9, y0 = 1e9, y1 = -1e9; foreach (var q in p) { double x = q.Dot(u), y = q.Dot(n); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); } double w = x1 - x0, t = y1 - y0, k = (w + 0.02) * (t + 0.02); if (k < area - 1e-9) { area = k; var c = u * ((x0 + x1) / 2) + n * ((y0 + y1) / 2); best = w >= t ? (c, u, w, t) : (c, n, t, w); } } return best;
        }
        static List<P2> Thin(List<P2> p, double eps)
        {
            if (p.Count < 4) return p; int far = 0; double d = 0; for (int go = 0; go < 2; go++) { /* Найдальша точка – завжди справжній кут, тож обхід починаємо з неї. */ d = 0; for (int i = 0; i < p.Count; i++) if ((p[i] - p[0]).Length > d) { d = (p[i] - p[0]).Length; far = i; } if (go == 0) p = p.Skip(far).Concat(p.Take(far)).ToList(); } List<P2> Cut(int a, int b) { var keep = new List<int>(); var st = new Stack<(int, int)>(); st.Push((a, b)); keep.Add(a); while (st.Count > 0) { var (i, j) = st.Pop(); var u = p[j % p.Count] - p[i]; double l = u.Length, m = 0; int k = -1; for (int q = i + 1; q < j; q++) { double e = l < 1e-9 ? (p[q] - p[i]).Length : Math.Abs(u.Cross(p[q] - p[i])) / l; if (e > m) { m = e; k = q; } } if (m > eps) { st.Push((i, k)); st.Push((k, j)); keep.Add(k); } } return keep.OrderBy(x => x).Select(x => p[x]).ToList(); } var o = Cut(0, far); o.AddRange(Cut(far, p.Count)); return o;
        }
        /// Ставить грані точно на площини стін, а кути – на їхній перетин.
        static List<P2> Snap(List<P2> p, List<(P2 a, P2 b)> cut)
        {
            // Дрібні зламані шматки біля кутів зникають, далі сусідні грані на одній прямій зливаються.
            for (bool go = true; go && p.Count > 3;) { go = false; for (int i = 0; i < p.Count && p.Count > 3; i++) if ((p[(i + 1) % p.Count] - p[i]).Length < 0.05) { p[i] = (p[i] + p[(i + 1) % p.Count]) * 0.5; p.RemoveAt((i + 1) % p.Count); go = true; } } var line = new List<(P2 o, P2 u)>(); int n = p.Count; for (int i = 0; i < n; i++)
            {
                P2 a = p[i], b = p[(i + 1) % n], u = (b - a).Unit, m = (a + b) * 0.5; double len = (b - a).Length; (P2 o, P2 u) hit = (m, u); double best = 0; var near = cut.Select(s => (s, d: (s.b - s.a).Unit)).Where(s => Math.Abs(s.d.Cross(u)) < (len > 0.5 ? 0.1 : 0.25) && Math.Abs(u.Cross(s.s.a - m)) < 0.07 && Math.Abs(u.Cross(s.s.b - m)) < 0.07).ToList();
                foreach (var s in near) { double x0 = (s.s.a - a).Dot(u), x1 = (s.s.b - a).Dot(u), over = Math.Min(len, Math.Max(x0, x1)) - Math.Max(0, Math.Min(x0, x1)); double all = near.Where(q => Math.Abs(s.d.Cross(q.s.a - s.s.a)) < 0.004 && Math.Abs(s.d.Cross(q.d)) < 0.01).Sum(q => (q.s.b - q.s.a).Length); if (over > 0.01 && Math.Min(all, len) * 10 + over > best) { best = Math.Min(all, len) * 10 + over; hit = (s.s.a, s.d.Dot(u) < 0 ? s.d * -1 : s.d); } } line.Add(hit);
            }
            for (int i = 0; i < line.Count && line.Count > 3; i++) { var a = line[i]; var b = line[(i + 1) % line.Count]; if (Math.Abs(a.u.Cross(b.u)) < 0.03 && Math.Abs(a.u.Cross(b.o - a.o)) < 0.03) { line.RemoveAt((i + 1) % line.Count); i = -1; } }
            var r = new List<P2>(); for (int i = 0; i < line.Count; i++) { var a = line[(i - 1 + line.Count) % line.Count]; var b = line[i]; double c = a.u.Cross(b.u); if (Math.Abs(c) < 0.03) { var foot = b.o + b.u * (a.o - b.o).Dot(b.u); var mid = p.OrderBy(q => Math.Abs(a.u.Cross(q - a.o)) + Math.Abs(b.u.Cross(q - b.o))).First(); r.Add(a.o + a.u * (mid - a.o).Dot(a.u)); r.Add(b.o + b.u * (mid - b.o).Dot(b.u)); } else r.Add(a.o + a.u * ((b.o - a.o).Cross(b.u) / c)); } return r.Count >= 3 ? r : null;
        }
        /// Сколоті кути й уступи в кілька сантиметрів – сліди сітки та стиків, а не справжні стіни.
        static List<P2> Tidy(List<P2> p)
        {
            for (int guard = 0; p != null && p.Count > 3 && guard < 200; guard++)
            {
                int n = p.Count, k = Enumerable.Range(0, n).Where(i => (p[(i + 1) % n] - p[i]).Length < 0.08).OrderBy(i => (p[(i + 1) % n] - p[i]).Length).Cast<int?>().FirstOrDefault(i => { P2 a = p[(i.Value - 1 + n) % n], b = p[i.Value], c = p[(i.Value + 1) % n], d = p[(i.Value + 2) % n]; return Math.Abs((b - a).Unit.Cross((d - c).Unit)) > 0.1 || (c - b).Length < 0.04 && n > 4; }) ?? -1; if (k < 0) break; int ka = (k - 1 + n) % n, kc = (k + 1) % n, kd = (k + 2) % n; P2 u = (p[k] - p[ka]).Unit, w = (p[kd] - p[kc]).Unit; double x = u.Cross(w);
                if (Math.Abs(x) > 0.1) { var at = p[ka] + u * ((p[kc] - p[ka]).Cross(w) / x); if ((at - p[k]).Length > 0.3) break; p[k] = at; p.RemoveAt(kc); }
                else { bool first = (p[k] - p[ka]).Length >= (p[kd] - p[kc]).Length; if (first) p[kd] = p[ka] + u * (p[kd] - p[ka]).Dot(u); else p[ka] = p[kc] + w * (p[ka] - p[kc]).Dot(w); foreach (int i in new[] { k, kc }.OrderByDescending(i => i)) p.RemoveAt(i); }
            }
            return p;
        }
        /// Майже прямі кути стають прямими.
        static void Square(DraftRoom r) { for (int i = 0; i < r.N; i++) { var a = r.P(i); var b = r.P(i + 1); if (Math.Abs(a.X - b.X) < 0.004 && a.X != b.X) { r.Put(i + 1, new P2(a.X, b.Y)); } else if (Math.Abs(a.Y - b.Y) < 0.004 && a.Y != b.Y) r.Put(i + 1, new P2(b.X, a.Y)); } }
        double Roof(DraftRoom r, double y, double top)
        {
            var o = new List<double>(); var c = r.Mid; foreach (var p in new[] { c }.Concat(Enumerable.Range(0, r.N).Select(i => c + (r.P(i) - c) * 0.6)).Where(r.Inside)) { double low = 1e9; foreach (var s in body) { if (s.Box[0] > p.X || s.Box[3] < p.X || s.Box[2] > p.Y || s.Box[5] < p.Y || s.Box[4] < y + 1.9) continue; var v = s.V; for (int i = 0; i < v.Length; i += 9) { double d = (v[i + 5] - v[i + 8]) * (v[i] - v[i + 6]) + (v[i + 6] - v[i + 3]) * (v[i + 2] - v[i + 8]); if (Math.Abs(d) < 1e-9) continue; double a = ((v[i + 5] - v[i + 8]) * (p.X - v[i + 6]) + (v[i + 6] - v[i + 3]) * (p.Y - v[i + 8])) / d, b = ((v[i + 8] - v[i + 2]) * (p.X - v[i + 6]) + (v[i] - v[i + 6]) * (p.Y - v[i + 8])) / d; if (a < -1e-6 || b < -1e-6 || a + b > 1 + 1e-6) continue; double h = a * v[i + 1] + b * v[i + 4] + (1 - a - b) * v[i + 7]; if (h > y + 1.9 && h < low) low = h; } } if (low < 1e8) o.Add(low); } o.Sort(); return o.Count > 0 ? Math.Min(o[o.Count / 2], Math.Max(top, y + 2)) : top;
        }

        // MARK: отвори

        void Holes(DraftRoom r, List<Solid> walls, double y)
        {
            const double c = 0.025; for (int e = 0; e < r.N; e++)
            {
                var a = r.P(e); var u = r.U(e); var n = new P2(u.Y, -u.X); double len = r.Len(e); if (len < 0.4) continue; int w = (int)Math.Ceiling(len / c), h = (int)Math.Ceiling(r.H / c); var on = new bool[w, h]; var xs = new List<double>(); var hs = new List<double>(); double box = len + 1; var mid = a + u * (len / 2);
                foreach (var s in walls)
                {
                    if (s.Box[0] > mid.X + box || s.Box[3] < mid.X - box || s.Box[2] > mid.Y + box || s.Box[5] < mid.Y - box) continue; var v = s.V; for (int i = 0; i < v.Length; i += 9)
                    {
                        double[] x = new double[3], z = new double[3], d = new double[3]; for (int k = 0; k < 3; k++) { var p = new P2(v[i + 3 * k], v[i + 3 * k + 2]) - a; x[k] = p.Dot(u); d[k] = p.Dot(n); z[k] = v[i + 3 * k + 1] - y; } if (d.Min() < -0.1 || d.Max() > 0.75 || x.Max() < 0 || x.Min() > len || z.Max() < 0 || z.Min() > r.H) continue; for (int k = 0; k < 3; k++) { xs.Add(x[k]); hs.Add(z[k]); }
                        double area = (x[1] - x[0]) * (z[2] - z[0]) - (x[2] - x[0]) * (z[1] - z[0]); if (Math.Abs(area) < 1e-6) continue; int x0 = Math.Max(0, (int)(x.Min() / c - 0.5)), x1 = Math.Min(w - 1, (int)(x.Max() / c)), z0 = Math.Max(0, (int)(z.Min() / c - 0.5)), z1 = Math.Min(h - 1, (int)(z.Max() / c)); for (int i0 = x0; i0 <= x1; i0++) for (int j0 = z0; j0 <= z1; j0++) { if (on[i0, j0]) continue; double px = (i0 + 0.5) * c, pz = (j0 + 0.5) * c; double Side(int p, int q) => ((x[q] - x[p]) * (pz - z[p]) - (px - x[p]) * (z[q] - z[p])) * Math.Sign(area); if (Side(0, 1) >= -1e-9 && Side(1, 2) >= -1e-9 && Side(2, 0) >= -1e-9) on[i0, j0] = true; }
                    }
                }
                var seen = new bool[w, h]; for (int i = 0; i < w; i++) for (int j = 0; j < h; j++)
                    {
                        if (on[i, j] || seen[i, j]) continue; var q = new Queue<(int x, int z)>(); q.Enqueue((i, j)); seen[i, j] = true; int x0 = i, x1 = i, z0 = j, z1 = j, count = 0; while (q.Count > 0) { var (x, z) = q.Dequeue(); count++; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z); foreach (var (p, t) in new[] { (x + 1, z), (x - 1, z), (x, z + 1), (x, z - 1) }) if (p >= 0 && t >= 0 && p < w && t < h && !on[p, t] && !seen[p, t]) { seen[p, t] = true; q.Enqueue((p, t)); } }
                        double Near(List<double> l, double v) => l.Where(k => Math.Abs(k - v) < 0.04).OrderBy(k => Math.Abs(k - v)).Cast<double?>().FirstOrDefault() ?? v; double left = Near(xs, x0 * c), right = Near(xs, (x1 + 1) * c), low = Near(hs, z0 * c), high = Near(hs, (z1 + 1) * c), wide = right - left, tall = high - low; if (wide < 0.35 || tall < 0.3 || count < 0.6 * (x1 - x0 + 1) * (z1 - z0 + 1) || low > r.H - 0.35 && high > r.H - 0.06) continue;
                        // Балконний блок: двері до підлоги, а поруч вікно з підвіконням. Ділимо там, де змінюється низ.
                        if (low < 0.15 && wide > 0.9) { var foot = Enumerable.Range(x0, x1 - x0 + 1).Select(x => { int z = z0; while (z <= z1 && on[x, z]) z++; return z * c; }).ToList(); int cutAt = Enumerable.Range(1, foot.Count - 1).FirstOrDefault(k => Math.Abs(foot[k] - foot[k - 1]) > 0.4); if (cutAt * c > 0.3 && (foot.Count - cutAt) * c > 0.3 && foot.Take(cutAt).Max() - foot.Take(cutAt).Min() < 0.15 && foot.Skip(cutAt).Max() - foot.Skip(cutAt).Min() < 0.15) { double x = Near(xs, (x0 + cutAt) * c), sill = Near(hs, Math.Max(foot[0], foot[foot.Count - 1])); bool first = foot[0] < 0.15; Put(r, e, first ? left : x, first ? x - left : right - x, 0, high, "doors"); Put(r, e, first ? x : left, first ? right - x : x - left, sill, high - sill, "windows"); continue; } }
                        bool whole = low < 0.15; if (whole) low = 0; if (whole && high > r.H - 0.06) { var mark = a + u * ((left + right) / 2); var d = doors.FirstOrDefault(q => q.Box[1] < y + 1 && q.Box[4] > y + 1 && Away(q, mark) < 0.3); if (d != null) { high = Math.Min(high, d.Box[4] - y); tall = high; } } if (whole && high > r.H - 0.06 && wide > len - 0.1) { Put(r, e, 0.01, len - 0.02, 0, r.H - 0.01, "openings"); continue; } var at = a + u * ((left + right) / 2); bool leaf = doors.Any(d => d.Box[1] < y + 1 && d.Box[4] > y + 1 && Away(d, at) < 0.45), glass = windows.Any(d => d.Box[1] < y + high && d.Box[4] > y + low && Away(d, at) < 0.45);
                        Put(r, e, left, wide, low, tall, !whole ? "windows" : leaf || wide <= 1.25 && tall < 2.6 || glass ? "doors" : "openings");
                    }
            }
        }
        /// Зони теплої підлоги, короби й балки з моделі.
        readonly List<Solid> zones = new List<Solid>(); public readonly List<(DraftRoom r, P2 lo, P2 hi, string note)> Zoned = new List<(DraftRoom, P2, P2, string)>();
        void Zones()
        {
            foreach (var s in zones) { P2 lo = new P2(s.Box[0], s.Box[2]), hi = new P2(s.Box[3], s.Box[5]), c = (lo + hi) * 0.5; if ((hi.X - lo.X) * (hi.Y - lo.Y) < 0.05) continue; bool Holds(DraftRoom q) { bool o = false; for (int i = 0; i < q.N; i++) { P2 a = q.P(i), b = q.P(i + 1); if (a.Y > c.Y != b.Y > c.Y && c.X < (b.X - a.X) * (c.Y - a.Y) / (b.Y - a.Y) + a.X) o = !o; } return o; } var near = Plan.Rooms.Where(Holds).ToList(); var r = near.OrderBy(q => Math.Abs(Level(q.Floor) - s.Box[1])).FirstOrDefault(); if (r != null) Zoned.Add((r, lo, hi, s.Note.StartsWith("zone:") ? s.Note.Substring(5) : "")); }
        }
        readonly Dictionary<int, double> level = new Dictionary<int, double>(); double Level(int floor) => level.TryGetValue(floor, out var y) ? y : 0;
        /// Товщина стін кімнати за розрізом: від внутрішньої грані до найближчої паралельної за нею.
        readonly Dictionary<int, double[]> walls = new Dictionary<int, double[]>(); void Measure(DraftRoom r, List<(P2 a, P2 b)> cut)
        {
            var t = new double[r.N]; for (int e = 0; e < r.N; e++) { var u = r.U(e); var n = new P2(u.Y, -u.X); double len = r.Len(e); var got = new List<double>(); foreach (double k in new[] { 0.15, 0.3, 0.5, 0.7, 0.85 }) { var p = r.P(e) + u * (len * k); double best = 9; foreach (var (a, b) in cut) { var d = (b - a).Unit; if (Math.Abs(d.Cross(u)) > 0.05) continue; double s = (a - p).Dot(u), q = (b - p).Dot(u), h = (a - p).Dot(n); if (Math.Min(s, q) < 0.01 && Math.Max(s, q) > -0.01 && h > 0.045 && h < 0.85) best = Math.Min(best, h); } if (best < 9) got.Add(best); } got.Sort(); t[e] = got.Count > 0 ? got[got.Count / 2] : 0; } walls[r.Id] = t;
        }
        /// Зовнішня товщина – найчастіша серед стін, за якими немає інших приміщень.
        void Outers()
        {
            foreach (var r in Plan.Rooms) { if (!walls.TryGetValue(r.Id, out var t)) { if (Shell) r.Outer = Math.Round(Outer, 3); continue; } var free = Enumerable.Range(0, r.N).Where(e => t.Length == r.N && t[e] > 0 && Lone(r, e)).Select(e => (w: t[e], l: r.Len(e))).OrderBy(x => x.w).ToList(); double half = free.Sum(x => x.l) / 2; foreach (var (w, l) in free) { half -= l; if (half <= 0) { r.Outer = Math.Round(w, 3); break; } } } var thin = Plan.Rooms.Where(r => walls.ContainsKey(r.Id)).SelectMany(r => walls[r.Id].Where((w, e) => w > 0 && e < r.N && !Lone(r, e))).OrderBy(w => w).ToList(); if (thin.Count > 0) Plan.Thick = Math.Round(Math.Max(0.05, Math.Min(0.3, thin[thin.Count / 2])), 3); var ext = Plan.Rooms.Where(r => r.Outer > 0).Select(r => r.Outer).OrderBy(w => w).ToList(); if (ext.Count > 0) Plan.Outer = ext[ext.Count / 2];
        }
        bool Lone(DraftRoom r, int e) { var was = r.Outer; r.Outer = 7; double d = Plan.Deep(r, e, 0, r.Len(e)); r.Outer = was; return d > 6; }
        static double Away(Solid s, P2 p) { double x = Math.Max(0, Math.Max(s.Box[0] - p.X, p.X - s.Box[3])), z = Math.Max(0, Math.Max(s.Box[2] - p.Y, p.Y - s.Box[5])); return Math.Sqrt(x * x + z * z); }
        bool Put(DraftRoom r, int e, double x, double w, double low, double tall, string kind)
        {
            var u = r.U(e); var at = r.P(e) + u * (x + w / 2); if (r.Holes.Any(h => h.Edge == e && x < h.X + h.W - 0.02 && h.X < x + w - 0.02)) return false;
            // Ті самі двері вже записано з боку сусідньої кімнати.
            foreach (var q in Plan.Rooms.Where(q => q != r && q.Floor == r.Floor)) foreach (var h in q.Holes.Where(h => h.Kind == "windows" == (kind == "windows"))) { var o = q.P(h.Edge) + q.U(h.Edge) * (h.X + h.W / 2); if (q.U(h.Edge).Dot(u) < -0.98 && Math.Abs((o - at).Dot(u)) < 0.3 && Math.Abs((o - at).Cross(u)) < 0.65) return false; }
            r.Holes.Add(new DraftHole { Id = Plan.Next(), Edge = e, X = Math.Round(Math.Max(0, x), 4), W = Math.Round(Math.Min(w, r.Len(e) - Math.Max(0, x)), 4), Bottom = Math.Round(low, 4), H = Math.Round(Math.Min(tall, r.H - low), 4), Kind = kind }); return true;
        }
        /// Двері чи вікно окремим предметом, коли в стіні отвору не прорізано.
        void Leaf(DraftRoom r, Solid s, double y, string kind)
        {
            double low = s.Box[1] - y, high = s.Box[4] - y, tall = high - low; if (Shell && low < 0.35 && tall > 1.8) { low = 0; tall = high; } if (high < 0.5 || low > r.H - 0.3 || tall < 0.4) return; var (c, u, w, t) = Span(s); if (w < 0.35 || w > 6 || t > 1.2) return; int best = -1; double near = Shell ? Outer + 0.25 : 0.5; for (int e = 0; e < r.N; e++) { if (Math.Abs(r.U(e).Dot(u)) < 0.9) continue; var v = c - r.P(e); double x = v.Dot(r.U(e)), d = Math.Abs(v.Cross(r.U(e))); if (x < 0.1 || x > r.Len(e) - 0.1 || d > near) continue; near = d; best = e; } if (best < 0) return; double at = (c - r.P(best)).Dot(r.U(best)), from = Math.Max(0, at - w / 2), to = Math.Min(r.Len(best), at + w / 2); if (to - from < 0.35) return; if (kind == "doors" || low < 0.15) low = Math.Max(0, low < 0.25 ? 0 : low); Put(r, best, from, to - from, low, Math.Min(high, r.H) - low, kind == "windows" && low < 0.15 ? "doors" : kind);
        }

        // MARK: меблі, точки, назви

        void Stuff(DraftRoom r, double y, double roof)
        {
            foreach (var s in gear) { double x = (s.Box[0] + s.Box[3]) / 2, z = (s.Box[2] + s.Box[5]) / 2; if (!r.Inside(new P2(x, z)) || s.Box[1] > roof - 0.2 || s.Box[4] < y + 0.05) continue; string name = s.Note.StartsWith("gear:") ? s.Note.Substring(5) : Kit(s.Name.Replace('_', ' ').Replace('.', ' ')); if (!s.Note.StartsWith("gear:") && (s.Box[1] > y + 1.25 && name != "Телевізор" && name != "Котел" && name != "Верхня шафа" || (s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2]) < 0.03 && name != "Телевізор" || name == "Шафа" && s.Box[4] - s.Box[1] < 0.12)) continue; if (name == "Шафа" && s.Note == "" && s.Box[1] - y > 0.8) name = "Верхня шафа"; var (c, u, w, d) = Span(s); if (w < 0.15 || w > 6 || name == "Ліжко" && d < 0.45 && s.Note == "" || name == "Тумба" && s.Note == "" && (Math.Min(w, d) < 0.25 || w * d < 0.1 || s.Box[4] - y < 0.4) || name == "Верхня шафа" && s.Note == "" && (Math.Min(w, d) < 0.12 || w * d < 0.06)) continue; bool hung = name == "Верхня шафа" || name == "Телевізор" || name == "Котел" || s.Note != ""; double low = hung && s.Box[1] - y > 0.3 ? s.Box[1] - y : 0; if (r.Things.Any(t => t.Name == name && (new P2(t.X, t.Y) - c).Length < 0.35)) continue; r.Things.Add(new DraftThing { Name = name, X = Math.Round(c.X, 3), Y = Math.Round(c.Y, 3), W = Math.Round(w, 3), D = Math.Round(Math.Max(0.05, d), 3), Low = Math.Round(low, 3), H = Math.Round(s.Note == "" || low > 0 ? s.Box[4] - y - low : s.Box[4] - s.Box[1], 3), Ux = Math.Round(u.X, 5), Uy = Math.Round(u.Y, 5) }); }
            Strange(r, y, roof); r.Things.Sort((a, b) => Level0(a.Name) != Level0(b.Name) ? Level0(a.Name) - Level0(b.Name) : Level0(a.Name) == 0 ? a.H.CompareTo(b.H) : 0);
            foreach (var s in marks) { var p = new P2((s.Box[0] + s.Box[3]) / 2, (s.Box[2] + s.Box[5]) / 2); double h = (s.Box[1] + s.Box[4]) / 2; string say = s.Note; if (guess && say.Contains("ceil") && s.Box[4] < roof - 0.15) { var edge = Enumerable.Range(0, r.N).Where(e => { double x = (p - r.P(e)).Dot(r.U(e)); return x > 0 && x < r.Len(e); }).Select(e => Math.Abs((p - r.P(e)).Cross(r.U(e)))).DefaultIfEmpty(9).Min(); if (edge < 0.3) say = "{\"kind\":\"Вивід світла\",\"lamp\":\"led\"}"; } if (h < y - 0.1 || h > roof + 0.1) continue; bool mine = r.Inside(p) || Enumerable.Range(0, r.N).Any(e => { var v = p - r.P(e); double x = v.Dot(r.U(e)); return x > 0 && x < r.Len(e) && Math.Abs(v.Cross(r.U(e))) < 0.05; }); if (mine && !Marks.Any(m => m.r.Floor == r.Floor && m.note == say && (m.at - p).Length < 0.01)) Marks.Add((r, p, h - y, say, s.Name)); }
        }
        void Names()
        {
            var used = new Dictionary<string, int>(); string Free(string n) { used.TryGetValue(n, out int k); used[n] = k + 1; return k == 0 ? n : n + " " + (k + 1); } var flat = body.Concat(gear).Concat(doors).ToList(); foreach (var r in Plan.Rooms)
            {
                string n = null; if (own.TryGetValue(r.Id, out var o)) n = o; if (n == null) { var t = new HashSet<string>(r.Things.Select(q => q.Name)); n = t.Contains("Ванна") || t.Contains("Душ") ? "Ванна кімната" : t.Contains("Унітаз") ? "Туалет" : t.Contains("Плита") || t.Contains("Холодильник") || t.Contains("Духовка") ? "Кухня" : t.Contains("Ліжко") ? "Спальня" : t.Contains("Диван") ? "Вітальня" : null; } r.Name = n == null ? "" : Free(n);
            }
            foreach (var r in Plan.Rooms.Where(r => r.Name == "")) r.Name = Free("Кімната");
        }
        readonly Dictionary<int, string> own = new Dictionary<int, string>(); readonly Dictionary<int, double> tall = new Dictionary<int, double>();
        /// Точка, що напевно лежить на підлозі, хоч би якої форми вона була.
        static P2 Middle(Solid s) { int at = 0; double most = -1; for (int i = 0; i < s.V.Length; i += 9) { var (n, a) = Normal(s.V, i); if (Math.Abs(n.y) > 0.9 && a > most) { most = a; at = i; } } return new P2((s.V[at] + s.V[at + 3] + s.V[at + 6]) / 3, (s.V[at + 2] + s.V[at + 5] + s.V[at + 8]) / 3); }
        /// Назва кімнати з назви її підлоги, групи чи колекції.
        void Called(DraftRoom r, double y, double top)
        {
            // Колекція, предметів з якої в кімнаті найбільше, і є її назвою.
            var votes = new Dictionary<string, int>(); foreach (var s in scene) { if (s.Note != "" || s.Box[1] > top - 0.2 || s.Box[4] < y - 0.3) continue; var c = new P2((s.Box[0] + s.Box[3]) / 2, (s.Box[2] + s.Box[5]) / 2); if (!r.Inside(c)) continue; foreach (var t in s.Group.Split('/').Select(t => t.Trim()).Where(t => t != "" && t.Length < 30 && (Has(t, "кімнат|комнат|room|кладов|балкон|лоджі") || Places.Any(q => Has(t, q.words)))).Distinct()) { votes.TryGetValue(t, out int k); votes[t] = k + 1; } }
            if (votes.Count > 0) { var t = votes.OrderByDescending(v => v.Value).First().Key; own[r.Id] = Regex.IsMatch(t, "[а-яіїєґ]", RegexOptions.IgnoreCase) ? Regex.Replace(t, @"\.\d+$", "") : Places.Where(q => Has(t, q.words)).Select(q => q.name).FirstOrDefault() ?? t; }
            // Порожня комора без речей: назву підказують самі стіни навколо неї.
            else
            {
                double x0 = Enumerable.Range(0, r.N).Min(i => r.P(i).X) - 0.3, x1 = Enumerable.Range(0, r.N).Max(i => r.P(i).X) + 0.3, z0 = Enumerable.Range(0, r.N).Min(i => r.P(i).Y) - 0.3, z1 = Enumerable.Range(0, r.N).Max(i => r.P(i).Y) + 0.3; var near = body.Where(s => s.Note == "" && s.Box[0] > x0 && s.Box[3] < x1 && s.Box[2] > z0 && s.Box[5] < z1 && Places.Any(p => Has(s.Name, p.words))).Select(s => Regex.Replace(s.Name, @"\.\d+$", "")).GroupBy(n => n).OrderByDescending(g => g.Count()).FirstOrDefault(); if (near != null && near.Count() > 1) own[r.Id] = near.Key;
            }
            foreach (var s in scene)
            {
                if (s.Box[1] > top - 0.2 || s.Box[4] < y - 0.3) continue; var c = s.Note.StartsWith("floor:") ? Middle(s) : new P2((s.Box[0] + s.Box[3]) / 2, (s.Box[2] + s.Box[5]) / 2); if (!r.Inside(c)) continue; if (s.Note.StartsWith("floor:")) { var w = s.Note.Split(new[] { ':' }, 3); own[r.Id] = w[w.Length - 1]; if (w.Length == 3 && double.TryParse(w[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var h)) tall[r.Id] = h; return; } if ((s.Box[3] - s.Box[0]) * (s.Box[5] - s.Box[2]) > r.Area * 2 || own.ContainsKey(r.Id)) continue;
                string t = (s.Name + " " + s.Group).Replace('_', ' ').Replace('.', ' ').Replace('/', ' '); var p = Places.FirstOrDefault(q => Has(t, q.words)); if (p.name != null && Of(s) == Sort.Body) own[r.Id] = p.name;
            }
        }
    }
}
