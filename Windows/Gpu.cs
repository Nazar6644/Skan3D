using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Skan3D
{
    /// Двигун на відеокарті: Direct2D для форм і DirectWrite для тексту, обидва є в кожному Windows.
    /// Коли відеокарта недоступна, усе малює Soft, і програма працює як раніше.
    static unsafe class Gpu
    {
        [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, ref Guid id, IntPtr opt, out IntPtr o); [DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, ref Guid id, out IntPtr o); [DllImport("user32.dll")] static extern IntPtr WindowFromDC(IntPtr dc);
        public static IntPtr Draw, Write; static bool tried; /// Вимкнено: немає відеокарти або вона відмовила.
        public static bool Dead; static readonly List<WeakReference<Control>> taken = new List<WeakReference<Control>>(); static readonly ConditionalWeakTable<Control, Face> faces = new ConditionalWeakTable<Control, Face>();
        /// Скільки кадрів намалювала відеокарта і чому вимкнулася.
        public static double Code, Card; public static long Frames; public static string Why = "";
        public static bool Ready { get { if (tried) return !Dead; tried = true; try { var a = new Guid("06152247-6f50-465a-9245-118bfd3b6007"); var b = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"); int x = D2D1CreateFactory(1, ref a, IntPtr.Zero, out Draw), y = x < 0 ? x : DWriteCreateFactory(0, ref b, out Write); if (x < 0 || y < 0) Stop("фабрика 0x" + Math.Min(x, y).ToString("X8")); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { Stop(e.GetType().Name); } return !Dead; } }
        static void Style1(Control c, ControlStyles s, bool on) => typeof(Control).GetMethod("SetStyle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(c, new object[] { s, on });
        /// Opaque – щоб Windows не зафарбовувала поле тлом перед кадром: саме це видно як мерехтіння.
        static void Style(Control c, bool buffer) { Style1(c, ControlStyles.OptimizedDoubleBuffer, buffer); Style1(c, ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true); Style1(c, ControlStyles.Opaque, !buffer && !Veil); }
        /// Лише для перевірки: повертає зафарбовування тлом, щоб перевірка мерехтіння мала з чим порівняти.
        public static bool Veil; public static void Veil0(Control c, bool on) { Veil = on; Style(c, false); Veil = false; }
        /// Поле малює відеокарта: власний буфер Windows йому не потрібен.
        public static void Take(Control c) { if (!Ready) return; Style(c, false); lock (taken) { if (taken.Count > 300) taken.RemoveAll(w => !w.TryGetTarget(out var x) || x.IsDisposed); } lock (taken) taken.Add(new WeakReference<Control>(c)); c.HandleDestroyed += (s, e) => { if (faces.TryGetValue(c, out var f)) { faces.Remove(c); f.Dispose(); } }; }
        /// Ніби відеокарта перезапустилася: поверхні всіх вікон створяться наново.
        public static void Reset0() { lock (taken) foreach (var w in taken) if (w.TryGetTarget(out var c) && faces.TryGetValue(c, out var f)) f.Dispose(); }
        public static void Stop(string why) { Dead = true; Why = why; lock (taken) { foreach (var w in taken) if (w.TryGetTarget(out var c) && !c.IsDisposed) { Style(c, true); if (c.IsHandleCreated) c.BeginInvoke(new Action(c.Invalidate)); } taken.Clear(); } }
        /// Починає кадр. Для друку вікна в картинку малюємо у її контекст, для екрана – просто у вікно.
        public static Graphics Begin(Control c, PaintEventArgs e)
        {
            if (!Ready || c.Width < 1 || c.Height < 1) return e.Graphics; var dc = e.Graphics.GetHdc(); bool screen = WindowFromDC(dc) != IntPtr.Zero; if (screen) { e.Graphics.ReleaseHdc(dc); var f = faces.GetValue(c, q => new Face()); var g = f.Open(c.Handle, IntPtr.Zero, c.Width, c.Height, c.DeviceDpi); if (g == null) return e.Graphics; g.Lost = () => { if (c.IsHandleCreated && !c.IsDisposed) c.BeginInvoke(new Action(c.Invalidate)); }; g.Clear(Back(c)); return g; }
            var one = new Face(); var p = one.Open(IntPtr.Zero, dc, c.Width, c.Height, c.DeviceDpi); if (p == null) { e.Graphics.ReleaseHdc(dc); return e.Graphics; } p.Done = () => { one.Dispose(); e.Graphics.ReleaseHdc(dc); }; p.Clear(Back(c)); return p;
        }
        /// Відеокарта лишає попередній кадр, тому кожен новий починається з тла.
        static Color Back(Control c) { var b = c.BackColor; for (var p = c.Parent; b.A < 255 && p != null; p = p.Parent) b = p.BackColor; return Color.FromArgb(255, b); }
        public static void* Slot(IntPtr o, int n) => (*(void***)o)[n]; public static void Free(ref IntPtr o) { if (o == IntPtr.Zero) return; ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(o, 2))(o); o = IntPtr.Zero; } public static void Free(IntPtr o) { if (o != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(o, 2))(o); }
    }

    [StructLayout(LayoutKind.Sequential)] struct F2 { public float X, Y; public F2(float x, float y) { X = x; Y = y; } }
    [StructLayout(LayoutKind.Sequential)] struct F4 { public float A, B, C, D; public F4(float a, float b, float c, float d) { A = a; B = b; C = c; D = d; } public static F4 Of(Color c) => new F4(c.R / 255f, c.G / 255f, c.B / 255f, c.A / 255f); }
    [StructLayout(LayoutKind.Sequential)] struct F6 { public float A, B, C, D, X, Y; public F6(float a, float b, float c, float d, float x, float y) { A = a; B = b; C = c; D = d; X = x; Y = y; } public static readonly F6 One = new F6(1, 0, 0, 1, 0, 0); /// Спершу m, потім ця.
        public static F6 operator *(F6 m, F6 n) => new F6(m.A * n.A + m.B * n.C, m.A * n.B + m.B * n.D, m.C * n.A + m.D * n.C, m.C * n.B + m.D * n.D, m.X * n.A + m.Y * n.C + n.X, m.X * n.B + m.Y * n.D + n.Y); public F2 At(float x, float y) => new F2(x * A + y * C + X, x * B + y * D + Y); public bool Flat => Math.Abs(B) < 1e-6f && Math.Abs(C) < 1e-6f; public float Scale => (float)Math.Sqrt(Math.Abs(A * D - B * C)); }

    /// Поверхня одного вікна разом із пензлями, картинками й написами, які лежать у відеопам'яті.
    unsafe sealed class Face : IDisposable
    {
        public IntPtr T; int w, h; bool window; public readonly Dictionary<int, IntPtr> Solid = new Dictionary<int, IntPtr>(); public ConditionalWeakTable<Image, Pic> Pics = new ConditionalWeakTable<Image, Pic>();
        public sealed class Pic { public IntPtr P; ~Pic() { if (P != IntPtr.Zero) Gpu.Free(ref P); } }
        [StructLayout(LayoutKind.Sequential)] struct Props { public int Type, Format, Alpha; public float DpiX, DpiY; public int Usage, Level; } [StructLayout(LayoutKind.Sequential)] struct WndProps { public IntPtr Wnd; public int W, H, Present; }
        public Sharp Open(IntPtr wnd, IntPtr dc, int ww, int hh, int dpi)
        {
            int hr = 0; if (T == IntPtr.Zero)
            {
                var p = new Props { DpiX = 96, DpiY = 96 }; IntPtr t; if (wnd != IntPtr.Zero) { var q = new WndProps { Wnd = wnd, W = ww, H = hh, Present = 2 }; hr = ((delegate* unmanaged[Stdcall]<IntPtr, Props*, WndProps*, IntPtr*, int>)Gpu.Slot(Gpu.Draw, 14))(Gpu.Draw, &p, &q, &t); window = true; } else { p.Format = 87; p.Alpha = 3; hr = ((delegate* unmanaged[Stdcall]<IntPtr, Props*, IntPtr*, int>)Gpu.Slot(Gpu.Draw, 16))(Gpu.Draw, &p, &t); } if (hr < 0) { Gpu.Stop("поверхня 0x" + hr.ToString("X8")); return null; } T = t; w = ww; h = hh;
            }
            if (window && (w != ww || h != hh)) { var z = stackalloc int[2] { ww, hh }; hr = ((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)Gpu.Slot(T, 58))(T, z); if (hr < 0) { Dispose(); return Open(wnd, dc, ww, hh, dpi); } w = ww; h = hh; } if (dc != IntPtr.Zero) { var r = stackalloc int[4] { 0, 0, ww, hh }; hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, int>)Gpu.Slot(T, 57))(T, dc, r); if (hr < 0) { Dispose(); return null; } }
            ((delegate* unmanaged[Stdcall]<IntPtr, void>)Gpu.Slot(T, 48))(T); Gpu.Frames++; return new Sharp(this, ww, hh, dpi);
        }
        public void Dispose() { foreach (var b in Solid.Values) Gpu.Free(b); Solid.Clear(); Pics = new ConditionalWeakTable<Image, Pic>(); Gpu.Free(ref T); }
        public IntPtr Brush(Color c) { int k = c.ToArgb(); if (Solid.TryGetValue(k, out var b)) return b; if (Solid.Count > 600) { foreach (var x in Solid.Values) Gpu.Free(x); Solid.Clear(); } var f = F4.Of(c); IntPtr o; ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, IntPtr*, int>)Gpu.Slot(T, 8))(T, &f, IntPtr.Zero, &o); return Solid[k] = o; }
        [StructLayout(LayoutKind.Sequential)] struct BmpProps { public int Format, Alpha; public float DpiX, DpiY; }
        /// Картинка один раз копіюється у відеопам'ять; далі її малювання майже безкоштовне.
        public IntPtr Picture(Image i) { if (Pics.TryGetValue(i, out var had)) return had.P; IntPtr o = IntPtr.Zero; var b = i as Bitmap; Bitmap made = null; try { if (b == null || b.PixelFormat == PixelFormat.Indexed || (b.PixelFormat & PixelFormat.Indexed) != 0) b = made = new Bitmap(i); var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); try { var p = new BmpProps { Format = 87, Alpha = 1, DpiX = 96, DpiY = 96 }; ((delegate* unmanaged[Stdcall]<IntPtr, long, IntPtr, int, BmpProps*, IntPtr*, int>)Gpu.Slot(T, 4))(T, (uint)b.Width | (long)b.Height << 32, d.Scan0, d.Stride, &p, &o); } finally { b.UnlockBits(d); } } finally { made?.Dispose(); } Pics.Add(i, new Pic { P = o }); return o; }
    }

    /// Накреслений текст: готова розкладка й розміри. Спільні для всіх вікон.
    static unsafe class Ink2
    {
        public sealed class Line { public IntPtr P; public float W, H, Em; public int Rows; ~Line() { if (P != IntPtr.Zero) Gpu.Free(ref P); } } struct Key : IEquatable<Key> { public string T, F; public float S, W, H; public int X; public bool Equals(Key o) => X == o.X && S == o.S && W == o.W && H == o.H && T == o.T && F == o.F; public override int GetHashCode() => unchecked((T.GetHashCode() * 31 + F.GetHashCode()) * 31 + S.GetHashCode() * 7 + W.GetHashCode() * 3 + H.GetHashCode() + X); public override bool Equals(object o) => o is Key k && Equals(k); }
        static readonly Dictionary<Key, Line> lines = new Dictionary<Key, Line>(); static readonly Dictionary<(string, float), IntPtr> formats = new Dictionary<(string, float), IntPtr>(); [StructLayout(LayoutKind.Sequential)] struct Metrics { public float Left, Top, Width, Trail, Height, LayW, LayH; public uint Bidi, Lines; }
        static IntPtr Format(string family, float size) { if (formats.TryGetValue((family, size), out var f)) return f; bool semi = family.EndsWith(" Semibold"); string n = semi ? family.Substring(0, family.Length - 9) : family.TrimEnd('!'); IntPtr o; fixed (char* a = n) fixed (char* l = "uk-ua") { int hr = ((delegate* unmanaged[Stdcall]<IntPtr, char*, IntPtr, int, int, int, float, char*, IntPtr*, int>)Gpu.Slot(Gpu.Write, 15))(Gpu.Write, a, IntPtr.Zero, semi ? 600 : family.EndsWith("!") ? 700 : 400, 0, 5, size, l, &o); if (hr < 0) o = IntPtr.Zero; } return formats[(family, size)] = o; }
        /// flags: 1 – в один рядок, 2 – три крапки в кінці, 4 – по центру, 8 – праворуч.
        public static Line Get(string t, Font f, float perPoint, float w, float h, int flags)
        {
            float em = (float)Math.Round(f.Unit == GraphicsUnit.Pixel ? f.Size : f.Size * perPoint, 2); var k = new Key { T = t, F = (f.OriginalFontName ?? f.Name) + ((f.Style & FontStyle.Bold) != 0 ? "!" : ""), S = em, W = w, H = h, X = flags }; lock (lines)
            {
                if (lines.TryGetValue(k, out var l)) return l; if (lines.Count > 6000) lines.Clear(); var fmt = Format(k.F, em); l = new Line { Em = em }; if (fmt != IntPtr.Zero) { IntPtr o; fixed (char* c = t) ((delegate* unmanaged[Stdcall]<IntPtr, char*, int, IntPtr, float, float, IntPtr*, int>)Gpu.Slot(Gpu.Write, 18))(Gpu.Write, c, t.Length, fmt, w, h, &o); if (o != IntPtr.Zero) { if ((flags & 1) != 0) ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Gpu.Slot(o, 5))(o, 1); if ((flags & 12) != 0) ((delegate* unmanaged[Stdcall]<IntPtr, int, int>)Gpu.Slot(o, 3))(o, (flags & 4) != 0 ? 2 : 1); if ((flags & 2) != 0) { IntPtr s; if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, int>)Gpu.Slot(Gpu.Write, 20))(Gpu.Write, fmt, &s) >= 0) { var tr = stackalloc int[3] { 1, 0, 0 }; ((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr, int>)Gpu.Slot(o, 9))(o, tr, s); Gpu.Free(ref s); } } Metrics m; ((delegate* unmanaged[Stdcall]<IntPtr, Metrics*, int>)Gpu.Slot(o, 60))(o, &m); l.P = o; l.W = m.Trail; l.H = m.Height; l.Rows = (int)m.Lines; } }
                return lines[k] = l;
            }
        }
    }

    /// Кадр на відеокарті.
    unsafe sealed class Sharp : Graphics
    {
        readonly Face face; readonly IntPtr T; readonly int w, h; readonly float per; public Action Done, Lost; F6 m = F6.One, sent = F6.One; readonly List<IntPtr> trash = new List<IntPtr>(); static readonly Dictionary<(int, int, int, int, float, string), IntPtr> strokes = new Dictionary<(int, int, int, int, float, string), IntPtr>(); static readonly Dictionary<string, IntPtr> glyphs = new Dictionary<string, IntPtr>(); bool over; readonly System.Diagnostics.Stopwatch lap = System.Diagnostics.Stopwatch.StartNew();
        class Clip { public Clip Up; public int Deep; public RectangleF R; public IntPtr G; } Clip clip, real; SmoothingMode smooth = SmoothingMode.None; int aa = -1, ta = -1; TextRenderingHint hint; InterpolationMode inter; PixelOffsetMode offset; CompositingMode comp;
        public Sharp(Face f, int w, int h, int dpi) { face = f; T = f.T; this.w = w; this.h = h; per = dpi / 72f; var i = F6.One; ((delegate* unmanaged[Stdcall]<IntPtr, F6*, void>)Gpu.Slot(T, 30))(T, &i); }
        public override bool Fast => true;
        public override SmoothingMode SmoothingMode { get => smooth; set => smooth = value; } public override TextRenderingHint TextRenderingHint { get => hint; set => hint = value; } public override InterpolationMode InterpolationMode { get => inter; set => inter = value; } public override PixelOffsetMode PixelOffsetMode { get => offset; set => offset = value; } public override CompositingMode CompositingMode { get => comp; set => comp = value; }
        public override void Dispose()
        {
            if (over) return; over = true; clip = null; Cut(); double t0 = lap.Elapsed.TotalMilliseconds; Gpu.Code += t0; int hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)Gpu.Slot(T, 49))(T, IntPtr.Zero, IntPtr.Zero); Gpu.Card += lap.Elapsed.TotalMilliseconds - t0; foreach (var g in trash) Gpu.Free(g); if (hr < 0) { face.Dispose(); Lost?.Invoke(); if (hr != unchecked((int)0x8899000C)) { if (Gpu.Why == "") Gpu.Why = "кадр 0x" + hr.ToString("X8"); if (++bad > 3) Gpu.Stop("кадр 0x" + hr.ToString("X8")); } } else bad = 0; Done?.Invoke();
        }
        static int bad;
        void Send(F6 x) { if (x.A == sent.A && x.B == sent.B && x.C == sent.C && x.D == sent.D && x.X == sent.X && x.Y == sent.Y) return; sent = x; ((delegate* unmanaged[Stdcall]<IntPtr, F6*, void>)Gpu.Slot(T, 30))(T, &x); }
        void Set() { if (!ReferenceEquals(clip, real)) Cut(); int a = smooth == SmoothingMode.None ? 1 : 0; if (a != aa) { aa = a; ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Gpu.Slot(T, 32))(T, a); } Send(m); }
        [StructLayout(LayoutKind.Sequential)] struct LayerP { public F4 Bounds; public IntPtr Mask; public int Aa; public F6 Mt; public float Opacity; public IntPtr Brush; public int Options; }
        /// Приводить обрізання на відеокарті до потрібного: знімає зайве, додає нове.
        void Cut()
        {
            Clip to = clip, a = to, b = real; var add = new Stack<Clip>(); while (a != null && (b == null || a.Deep > b.Deep)) { add.Push(a); a = a.Up; } while (b != null && (a == null || b.Deep > a.Deep)) { Pop(b); b = b.Up; } while (!ReferenceEquals(a, b)) { add.Push(a); a = a.Up; Pop(b); b = b.Up; } if (add.Count > 0) Send(F6.One);
            while (add.Count > 0) { var c = add.Pop(); if (c.G == IntPtr.Zero) { var r = new F4(c.R.X, c.R.Y, c.R.Right, c.R.Bottom); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, int, void>)Gpu.Slot(T, 45))(T, &r, 1); } else { var p = new LayerP { Bounds = new F4(-1e6f, -1e6f, 1e6f, 1e6f), Mask = c.G, Mt = F6.One, Opacity = 1 }; ((delegate* unmanaged[Stdcall]<IntPtr, LayerP*, IntPtr, void>)Gpu.Slot(T, 40))(T, &p, IntPtr.Zero); } } real = to;
        }
        void Pop(Clip c) => ((delegate* unmanaged[Stdcall]<IntPtr, void>)Gpu.Slot(T, c.G == IntPtr.Zero ? 46 : 41))(T);
        public override void SetClip(RectangleF r, CombineMode k) { if (k == CombineMode.Exclude) { using (var p = new GraphicsPath()) { p.AddRectangle(r); SetClip(p, k); } return; } var up = k == CombineMode.Replace ? null : clip; if (m.Flat) { var a = m.At(r.X, r.Y); var b = m.At(r.Right, r.Bottom); clip = new Clip { Up = up, Deep = (up?.Deep ?? 0) + 1, R = RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)) }; } else using (var p = new GraphicsPath()) { p.AddRectangle(r); SetClip(p, k); } }
        public override void SetClip(GraphicsPath p, CombineMode k) { var up = k == CombineMode.Replace ? null : clip; var g = Shape(p, m, k == CombineMode.Exclude); trash.Add(g); clip = new Clip { Up = up, Deep = (up?.Deep ?? 0) + 1, G = g }; } public override void ResetClip() => clip = null;
        public override Keep Save() => new Keep { O = (m, clip, smooth, hint, inter, offset, comp) }; public override void Restore(Keep k) => (m, clip, smooth, hint, inter, offset, comp) = ((F6, Clip, SmoothingMode, TextRenderingHint, InterpolationMode, PixelOffsetMode, CompositingMode))k.O;
        public override void TranslateTransform(float x, float y) => m = new F6(1, 0, 0, 1, x, y) * m; public override void RotateTransform(float d) { float c = (float)Math.Cos(d * Math.PI / 180), s = (float)Math.Sin(d * Math.PI / 180); m = new F6(c, s, -s, c, 0, 0) * m; } public override void ScaleTransform(float x, float y) => m = new F6(x, 0, 0, y, 0, 0) * m; public override void MultiplyTransform(Matrix q) { var e = q.Elements; m = new F6(e[0], e[1], e[2], e[3], e[4], e[5]) * m; } public override void ResetTransform() => m = F6.One;
        public override void Clear(Color c) { Set(); var f = F4.Of(c); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, void>)Gpu.Slot(T, 47))(T, &f); }

        // MARK: контури

        static IntPtr NewPath(out IntPtr sink, int fill) { IntPtr g, s; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Gpu.Slot(Gpu.Draw, 10))(Gpu.Draw, &g); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Gpu.Slot(g, 17))(g, &s); ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Gpu.Slot(s, 3))(s, fill); sink = s; return g; }
        static void Start(IntPtr s, F2 p, bool filled) => ((delegate* unmanaged[Stdcall]<IntPtr, F2, int, void>)Gpu.Slot(s, 5))(s, p, filled ? 0 : 1); static void End(IntPtr s, bool closed) => ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Gpu.Slot(s, 8))(s, closed ? 1 : 0); static void Finish(ref IntPtr s) { ((delegate* unmanaged[Stdcall]<IntPtr, int>)Gpu.Slot(s, 9))(s); Gpu.Free(ref s); }
        static void Lines(IntPtr s, F2* p, int n) => ((delegate* unmanaged[Stdcall]<IntPtr, F2*, int, void>)Gpu.Slot(s, 6))(s, p, n); static void Curves(IntPtr s, F2* p, int n) => ((delegate* unmanaged[Stdcall]<IntPtr, F2*, int, void>)Gpu.Slot(s, 7))(s, p, n);
        /// Контур із GraphicsPath; outside – усе, крім нього.
        static IntPtr Shape(GraphicsPath q, F6 x, bool outside = false)
        {
            var g = NewPath(out var s, outside ? 0 : (int)q.FillMode); if (outside) { var b = stackalloc F2[3] { new F2(1e5f, -1e5f), new F2(1e5f, 1e5f), new F2(-1e5f, 1e5f) }; Start(s, new F2(-1e5f, -1e5f), true); Lines(s, b, 3); End(s, true); } int n = q.PointCount; if (n > 0) { var d = q.PathData; var p = new F2[n]; for (int i = 0; i < n; i++) p[i] = x.At(d.Points[i].X, d.Points[i].Y); bool open = false; fixed (F2* a = p) for (int i = 0; i < n;) { int k = d.Types[i] & 7; if (k == 0) { if (open) End(s, false); Start(s, a[i], true); open = true; i++; continue; } int j = i; if (k == 1) { while (j < n && (d.Types[j] & 7) == 1) { j++; if ((d.Types[j - 1] & 0x80) != 0) break; } Lines(s, a + i, j - i); } else { while (j + 2 < n && (d.Types[j] & 7) == 3) { j += 3; if ((d.Types[j - 1] & 0x80) != 0) break; } if (j == i) break; Curves(s, a + i, (j - i) / 3); } if ((d.Types[j - 1] & 0x80) != 0) { End(s, true); open = false; } i = j; } if (open) End(s, false); } Finish(ref s); return g;
        }
        static IntPtr Poly(PointF[] q, bool closed) { var g = NewPath(out var s, 0); Start(s, new F2(q[0].X, q[0].Y), closed); fixed (PointF* p = q) Lines(s, (F2*)p + 1, q.Length - 1); End(s, closed); Finish(ref s); return g; }

        // MARK: пензлі й пера

        IntPtr Ink1(Brush b) { if (b is SolidBrush s) return face.Brush(s.Color); IntPtr o = IntPtr.Zero; if (b is LinearGradientBrush l) { var c = l.LinearColors; var r = l.Rectangle; var e = l.Transform.Elements; bool down = Math.Abs(e[1]) > Math.Abs(e[0]); var p = new[] { c[0], c[c.Length - 1] }; var st = Stops(p); var q = stackalloc F2[2] { new F2(r.X, r.Y), down ? new F2(r.X, r.Bottom) : new F2(r.Right, r.Y) }; ((delegate* unmanaged[Stdcall]<IntPtr, F2*, IntPtr, IntPtr, IntPtr*, int>)Gpu.Slot(T, 10))(T, q, IntPtr.Zero, st, &o); trash.Add(st); } else if (b is PathGradientBrush g) { var r = g.Rectangle; var c = g.CenterPoint; var st = Stops(new[] { g.CenterColor, g.SurroundColors[0] }); var q = stackalloc float[6] { c.X, c.Y, 0, 0, r.Width / 2, r.Height / 2 }; ((delegate* unmanaged[Stdcall]<IntPtr, float*, IntPtr, IntPtr, IntPtr*, int>)Gpu.Slot(T, 11))(T, q, IntPtr.Zero, st, &o); trash.Add(st); } else if (b is TextureBrush t) { var i = grains.GetValue(t, x => new Box { B = new Bitmap(x.Image) }).B; var p = stackalloc int[3] { 1, 1, 1 }; var e = t.Transform.Elements; var bp = new BrushP { Opacity = 1, M = new F6(e[0], e[1], e[2], e[3], e[4], e[5]) }; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, BrushP*, IntPtr*, int>)Gpu.Slot(T, 7))(T, face.Picture(i), p, &bp, &o); } else return face.Brush(Color.Gray); trash.Add(o); return o; }
        sealed class Box { public Bitmap B; } static readonly ConditionalWeakTable<TextureBrush, Box> grains = new ConditionalWeakTable<TextureBrush, Box>(); [StructLayout(LayoutKind.Sequential)] struct BrushP { public float Opacity; public F6 M; } [StructLayout(LayoutKind.Sequential)] struct Stop { public float At; public F4 C; }
        IntPtr Stops(Color[] c) { var s = stackalloc Stop[2]; for (int i = 0; i < 2; i++) { s[i].At = i; s[i].C = F4.Of(c[i]); } IntPtr o; ((delegate* unmanaged[Stdcall]<IntPtr, Stop*, int, int, int, IntPtr*, int>)Gpu.Slot(T, 9))(T, s, 2, 0, 0, &o); return o; }
        [StructLayout(LayoutKind.Sequential)] struct StrokeP { public int Start, End, Dash, Join; public float Miter; public int Style; public float Off; }
        static int Cap(LineCap c) => c == LineCap.Round ? 2 : c == LineCap.Square ? 1 : c == LineCap.Triangle ? 3 : 0;
        IntPtr Stroke(Pen p) { int a = Cap(p.StartCap), b = Cap(p.EndCap), j = p.LineJoin == LineJoin.Round ? 2 : p.LineJoin == LineJoin.Bevel ? 1 : 0; float[] d = p.DashStyle == DashStyle.Solid ? null : p.DashPattern; if (a == 0 && b == 0 && j == 0 && d == null && p.MiterLimit == 10) return IntPtr.Zero; var k = (a, b, j, 0, p.MiterLimit, d == null ? "" : string.Join(" ", d)); lock (strokes) { if (strokes.TryGetValue(k, out var s)) return s; var q = new StrokeP { Start = a, End = b, Dash = p.DashCap == DashCap.Round ? 2 : 0, Join = j, Miter = Math.Max(1, p.MiterLimit), Style = d == null ? 0 : 5 }; IntPtr o; fixed (float* f = d) ((delegate* unmanaged[Stdcall]<IntPtr, StrokeP*, float*, int, IntPtr*, int>)Gpu.Slot(Gpu.Draw, 11))(Gpu.Draw, &q, f, d?.Length ?? 0, &o); return strokes[k] = o; } }
        /// Тонша за піксель лінія лишається піксельною, як у звичайному малюванні.
        float Wide(Pen p) => Math.Max(p.Width, 1 / Math.Max(1e-4f, m.Scale)); IntPtr Of(Pen p) => p.PenType == PenType.SolidColor ? face.Brush(p.Color) : Ink1(p.Brush); float Half(float w0) => smooth == SmoothingMode.None ? 0 : ((int)Math.Round(w0 * m.Scale) & 1) == 1 ? 0.5f / Math.Max(1e-4f, m.Scale) : 0;

        // MARK: фігури

        public override void DrawLine(Pen p, float x0, float y0, float x1, float y1) { Set(); float q = Wide(p), d = m.Flat ? Half(q) : 0; ((delegate* unmanaged[Stdcall]<IntPtr, F2, F2, IntPtr, float, IntPtr, void>)Gpu.Slot(T, 15))(T, new F2(x0 + d, y0 + d), new F2(x1 + d, y1 + d), Of(p), q, Stroke(p)); }
        void Outline(Pen p, IntPtr g) { Set(); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, float, IntPtr, void>)Gpu.Slot(T, 22))(T, g, Of(p), Wide(p), Stroke(p)); Gpu.Free(g); } void Fill(Brush b, IntPtr g) { Set(); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, void>)Gpu.Slot(T, 23))(T, g, Ink1(b), IntPtr.Zero); Gpu.Free(g); }
        public override void DrawLines(Pen p, PointF[] q) { if (q.Length > 1) Outline(p, Poly(q, false)); } public override void DrawPolygon(Pen p, PointF[] q) { if (q.Length > 1) Outline(p, Poly(q, true)); } public override void FillPolygon(Brush b, PointF[] q) { if (q.Length > 2) Fill(b, Poly(q, true)); } public override void DrawPath(Pen p, GraphicsPath q) => Outline(p, Shape(q, F6.One)); public override void FillPath(Brush b, GraphicsPath q) => Fill(b, Shape(q, F6.One));
        public override void DrawRectangle(Pen p, float x, float y, float w0, float h0) { Set(); float q = Wide(p), d = m.Flat ? Half(q) : 0; var r = new F4(x + d, y + d, x + w0 + d, y + h0 + d); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, float, IntPtr, void>)Gpu.Slot(T, 16))(T, &r, Of(p), q, Stroke(p)); }
        public override void FillRectangle(Brush b, float x, float y, float w0, float h0)
        {
            if (b is HatchBrush k) { using (var s = new SolidBrush(k.BackgroundColor)) FillRectangle(s, x, y, w0, h0); var st = Save(); SetClip(new RectangleF(x, y, w0, h0), CombineMode.Intersect); float gap = (k.HatchStyle == HatchStyle.LightUpwardDiagonal ? 5 : 8) / Math.Max(1e-4f, m.Scale); using (var p = new Pen(k.ForegroundColor, 1 / Math.Max(1e-4f, m.Scale))) for (float v = -h0; v < w0 && (w0 + h0) / gap < 4000; v += gap) DrawLine(p, x + v, y + h0, x + v + h0, y); Restore(st); return; }
            Set(); var r = new F4(x, y, x + w0, y + h0); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, void>)Gpu.Slot(T, 17))(T, &r, Ink1(b));
        }
        public override void DrawEllipse(Pen p, float x, float y, float w0, float h0) { Set(); var e = new F4(x + w0 / 2, y + h0 / 2, w0 / 2, h0 / 2); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, float, IntPtr, void>)Gpu.Slot(T, 20))(T, &e, Of(p), Wide(p), Stroke(p)); } public override void FillEllipse(Brush b, float x, float y, float w0, float h0) { Set(); var e = new F4(x + w0 / 2, y + h0 / 2, w0 / 2, h0 / 2); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, void>)Gpu.Slot(T, 21))(T, &e, Ink1(b)); }
        public override void DrawArc(Pen p, float x, float y, float w0, float h0, float from, float sweep) { if (w0 <= 0 || h0 <= 0) return; using (var q = new GraphicsPath()) { q.AddArc(x, y, w0, h0, from, sweep); DrawPath(p, q); } } public override void DrawBezier(Pen p, PointF a, PointF b, PointF c, PointF d) { using (var q = new GraphicsPath()) { q.AddBezier(a, b, c, d); DrawPath(p, q); } }
        IntPtr sparks; int sparkOf; public override void Spark(PointF c, float k, Color color) { if (sparks == IntPtr.Zero || sparkOf != color.ToArgb()) { sparks = Stops(new[] { color, Color.FromArgb(0, color) }); sparkOf = color.ToArgb(); trash.Add(sparks); } var q = stackalloc float[6] { c.X, c.Y, 0, 0, k, k }; IntPtr o; ((delegate* unmanaged[Stdcall]<IntPtr, float*, IntPtr, IntPtr, IntPtr*, int>)Gpu.Slot(T, 11))(T, q, IntPtr.Zero, sparks, &o); Set(); var e = new F4(c.X, c.Y, k, k); ((delegate* unmanaged[Stdcall]<IntPtr, F4*, IntPtr, void>)Gpu.Slot(T, 21))(T, &e, o); trash.Add(o); }
        public override void Glyph(string name, GraphicsPath unit, float x, float y, float size, Color c) { IntPtr g; lock (glyphs) if (!glyphs.TryGetValue(name, out g)) glyphs[name] = g = Shape(unit, F6.One); var was = m; m = new F6(size / 22, 0, 0, size / 22, x, y) * m; Set(); using (var p = new Pen(c, 22 / 13f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, float, IntPtr, void>)Gpu.Slot(T, 22))(T, g, face.Brush(c), 22 / 13f, Stroke(p)); m = was; }

        // MARK: текст і картинки

        static int Flags(StringFormat s) => s == null ? 0 : ((s.FormatFlags & StringFormatFlags.NoWrap) != 0 ? 1 : 0) | (s.Trimming == StringTrimming.EllipsisCharacter || s.Trimming == StringTrimming.EllipsisWord || s.Trimming == StringTrimming.EllipsisPath ? 2 : 0) | (s.Alignment == StringAlignment.Center ? 4 : s.Alignment == StringAlignment.Far ? 8 : 0);
        static float Pad(Font f, float per) => (f.Unit == GraphicsUnit.Pixel ? f.Size : f.Size * per) / 6;
        void Lay(Ink2.Line l, float x, float y, Brush b) { if (l.P == IntPtr.Zero) return; Set(); int a = hint == TextRenderingHint.ClearTypeGridFit ? 1 : 2; if (a != ta) { ta = a; ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Gpu.Slot(T, 34))(T, a); } ((delegate* unmanaged[Stdcall]<IntPtr, F2, IntPtr, IntPtr, int, void>)Gpu.Slot(T, 28))(T, new F2(x, y), l.P, Ink1(b), 0); }
        public override void DrawString(string t, Font f, Brush b, float x, float y, StringFormat s) { if (string.IsNullOrEmpty(t)) return; int k = Flags(s); float pad = Pad(f, per); bool many = t.IndexOf('\n') >= 0 && (k & 12) != 0; var l = Ink2.Get(t, f, per, 1e5f, 1e5f, many ? k & 1 : k & ~12 & ~2); if (many) l = Ink2.Get(t, f, per, l.W + 1, 1e5f, k & ~2); float dx = (k & 4) != 0 ? -l.W / 2 : (k & 8) != 0 ? -l.W - pad : pad, dy = s?.LineAlignment == StringAlignment.Center ? -l.H / 2 : s?.LineAlignment == StringAlignment.Far ? -l.H : 0; Lay(l, x + dx, y + dy, b); }
        public override void DrawString(string t, Font f, Brush b, RectangleF r, StringFormat s) { if (string.IsNullOrEmpty(t)) return; if (r.Width <= 0 || r.Width > 9e4f) { DrawString(t, f, b, r.X, r.Y, s); return; } int k = Flags(s); float pad = Pad(f, per), ww = (float)Math.Round(Math.Max(1, r.Width - 2 * pad + 0.5f), 1); var l = Ink2.Get(t, f, per, ww, (k & 2) != 0 && r.Height > 0 ? (float)Math.Round(r.Height, 1) : 1e5f, k); float dy = s?.LineAlignment == StringAlignment.Center ? (r.Height - l.H) / 2 : s?.LineAlignment == StringAlignment.Far ? r.Height - l.H : 0; Lay(l, r.X + pad, r.Y + dy, b); }
        public override SizeF MeasureString(string t, Font f, int w0, StringFormat s) { if (string.IsNullOrEmpty(t)) return SizeF.Empty; float pad = Pad(f, per); int k = Flags(s) & 1; var l = Ink2.Get(t, f, per, w0 > 0 && k == 0 ? Math.Max(1, w0 - 2 * pad) : 1e5f, 1e5f, k); return new SizeF(l.W + 2 * pad, l.H); }
        public override void DrawImage(Image i, RectangleF to, RectangleF from) => Shade(i, to, from, 1); public override void Shade(Image i, RectangleF to, RectangleF from, float seen) { var p = face.Picture(i); if (p == IntPtr.Zero) return; Set(); var a = new F4(to.X, to.Y, to.Right, to.Bottom); var b = new F4(from.X, from.Y, from.Right, from.Bottom); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, F4*, float, int, F4*, void>)Gpu.Slot(T, 26))(T, p, &a, seen, inter == InterpolationMode.NearestNeighbor ? 0 : 1, &b); }
    }
}
