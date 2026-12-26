using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;

// Режиссёр видео: свои окна, свой курсор, подписи. Мышь и клавиатуру пользователя не трогает, сообщения идут прямо в окна бара.
public static class Show
{
    public struct Box { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct P2 { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int g, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetPropW(IntPtr h, string n, IntPtr v);
    [DllImport("user32.dll")] static extern int GetWindowRgn(IntPtr h, IntPtr r); [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d); [DllImport("gdi32.dll")] static extern bool PtInRegion(IntPtr r, int x, int y);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref P2 at, ref Size size, IntPtr src, ref P2 from, int key, ref Blend b, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IStore s);
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid F; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct Var { public ushort Type; public ushort A, B, C; public IntPtr P; public IntPtr Q; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IStore { int GetCount(out int n); int GetAt(int i, out Key k); int GetValue(ref Key k, out Var v); int SetValue(ref Key k, ref Var v); int Commit(); }

    class Quiet : Form
    {
        readonly int ex;
        public Quiet(int ex) { this.ex = ex; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= ex | 8; return p; } }
        public void Draw(Bitmap b, int x, int y, byte alpha)
        {
            IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bits = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bits);
            var at = new P2 { X = x, Y = y }; var from = new P2(); var size = b.Size; var blend = new Blend { Alpha = alpha, Format = 1 };
            UpdateLayeredWindow(Handle, screen, ref at, ref size, dc, ref from, 0, ref blend, 2);
            SelectObject(dc, old); DeleteObject(bits); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    static readonly Stopwatch clock = new Stopwatch();
    static readonly StringBuilder log = new StringBuilder();
    // Надписи на другом языке: tools/demo/en.txt. Имена окон бара не переводятся.
    static readonly Dictionary<string, string> words = new Dictionary<string, string>();
    static string T(string s) { string t; return words.TryGetValue(s, out t) ? t : s; }
    public static void Speak(string file) { foreach (var l in File.ReadAllLines(file, Encoding.UTF8)) { var i = l.IndexOf(" = "); if (i > 0) words[l.Substring(0, i)] = l.Substring(i + 3); } }
    static string art; static Quiet pointer; static Bitmap arrow; static float px = 960, py = 700; static IntPtr mouse, core; static Box bar;
    static readonly Dictionary<string, Quiet> windows = new Dictionary<string, Quiet>();

    static void Wait(int ms) { var t = Stopwatch.StartNew(); if (pointer != null) SetWindowPos(pointer.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); while (t.ElapsedMilliseconds < ms) { Application.DoEvents(); if (pointer != null && t.ElapsedMilliseconds % 60 < 4) SetWindowPos(pointer.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); System.Threading.Thread.Sleep(2); } }
    static IntPtr At(float x, float y) { return new IntPtr(((int)y << 16) | ((int)x & 0xFFFF)); }
    static IntPtr Pop(string n) { return FindWindow("WindowsBar.Window", "Бар: " + n); }
    static void Send(IntPtr h, uint m, int w, float x, float y) { PostMessageW(h, m, new IntPtr(w), At(x, y)); }
    static Box Rect(IntPtr h) { Box r; GetWindowRect(h, out r); return r; }
    static void Cam(float x, float y, float zoom) { log.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0:0.000} {1:0} {2:0} {3:0.00}", clock.Elapsed.TotalSeconds, x, y, zoom)); }

    const int Room = 45, Row = 67; // середина кнопок от верха окна бара: над ними место под тень
    static int[] Islands()
    {
        mouse = Pop("мышь"); bar = Rect(mouse); // после смены темы и размера окно другое
        var r = CreateRectRgn(0, 0, 0, 0); GetWindowRgn(mouse, r); var o = new List<int>(); var was = false;
        for (var x = 0; x < 1920; x++) { var now = PtInRegion(r, x, Row); if (now != was) o.Add(x); was = now; }
        DeleteObject(r); return o.ToArray();
    }

    static void Glide(float x, float y, int ms, IntPtr over)
    {
        float fx = px, fy = py; var t = Stopwatch.StartNew();
        while (true)
        {
            var k = Math.Min(1f, t.ElapsedMilliseconds / (float)ms); var e = k * k * k * (k * (6 * k - 15) + 10);
            px = fx + (x - fx) * e; py = fy + (y - fy) * e - (float)Math.Sin(k * Math.PI) * Math.Min(24, Math.Abs(x - fx) * 0.05f);
            pointer.Draw(arrow, (int)px - 3, (int)py - 2, 255); SetWindowPos(pointer.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
            if (over != IntPtr.Zero) { var r = Rect(over); if (px >= r.L && px < r.R && py >= r.T && py < r.B) Send(over, 0x200, 0, px - r.L, py - r.T); }
            if (k >= 1) break;
            Wait(5);
        }
    }
    static void Tap(IntPtr h, bool right = false) { var r = Rect(h); uint m = right ? 0x204u : 0x201u; Send(h, m, 0, px - r.L, py - r.T); Wait(70); Send(h, m + 1, 0, px - r.L, py - r.T); }
    static void OnBar(float x, int ms, bool click = false, bool right = false) { Glide(bar.L + x, bar.T + Row + 4, ms, mouse); if (click || right) { Wait(120); Tap(mouse, right); } }
    static void Drop(string n) { if (Pop(n) != IntPtr.Zero) Esc(n); }
    static void LeaveBar() { PostMessageW(mouse, 0x2A3, IntPtr.Zero, IntPtr.Zero); Drop("окна"); Drop("скорость сети"); }
    // Точка от угла самой панели, без места под тень.
    static void OnPanel(string n, float x, float y, int ms, bool click = false) { OnPop(n, x + Room, y + Room, ms, click); }
    static void Scroll(int steps, int times, int ms) { for (var i = 0; i < times; i++) { PostMessageW(mouse, 0x20A, new IntPtr(steps * 120 << 16), At(px, py)); Wait(ms); } }
    static void Drag(float from, float to, int ms)
    {
        OnBar(from, 600); Wait(150); Send(mouse, 0x201, 0, px - bar.L, py - bar.T); Wait(150);
        OnBar(to, ms); Wait(250); Send(mouse, 0x202, 0, px - bar.L, py - bar.T); Wait(700);
    }
    static void Pick(int item) { Press("меню", 0x28, item, 75); Wait(150); Press("меню", 0x0D, 1, 700); }
    static void Command(uint m, int w) { PostMessageW(core, m, new IntPtr(w), IntPtr.Zero); }
    static void OnPop(string n, float x, float y, int ms, bool click = false) { var h = Pop(n); if (h == IntPtr.Zero) { Console.WriteLine("нет окна: " + n + " на " + clock.Elapsed.TotalSeconds.ToString("0.0")); return; } var r = Rect(h); Glide(r.L + x, r.T + y, ms, h); if (click) { Wait(120); Tap(h); } }
    static void Esc(string n) { var h = Pop(n); if (h != IntPtr.Zero) PostMessageW(h, 0x100, new IntPtr(0x1B), IntPtr.Zero); Wait(250); }
    static void Type(string n, string s, int ms) { foreach (var c in s) { PostMessageW(Pop(n), 0x102, new IntPtr(c), IntPtr.Zero); Wait(ms); } }
    static void Clear(string n) { PostMessageW(Pop(n), 0x102, new IntPtr(1), IntPtr.Zero); PostMessageW(Pop(n), 0x102, new IntPtr(8), IntPtr.Zero); Wait(200); }
    static void Press(string n, int key, int times, int ms) { for (var i = 0; i < times; i++) { PostMessageW(Pop(n), 0x100, new IntPtr(key), IntPtr.Zero); Wait(ms); } }

    // Подписи кладёт монтаж: на записи они уехали бы вместе с камерой.
    static void Say(string text, string small = "") { log.AppendLine(string.Format(CultureInfo.InvariantCulture, "say {0:0.000}|{1}|{2}", clock.Elapsed.TotalSeconds, text, small)); }

    // Сцена всегда поверх всего: иначе на записи окажутся окна пользователя.
    static void Lift(Form f) { SetWindowPos(f.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    // Окна «поверх всех» подглядывание не прячет, поэтому на записи прячем их сами. null - вернуть все.
    static void Only(string name) { foreach (var p in windows) { int hide = name != null && p.Key != name ? 1 : 0; DwmSetWindowAttribute(p.Value.Handle, 13 /* CLOAK */, ref hide, 4); } }

    static void Open(string name, string title, string id, int x, int y, bool small = false)
    {
        var f = new Quiet(0x40000 /* APPWINDOW */) { Text = title }; var im = Image.FromFile(Path.Combine(art, name + ".png"));
        f.BackgroundImage = im; f.Bounds = new Rectangle(x, y, im.Width, im.Height);
        var h = f.Handle; SetPropW(h, "BarDemo", new IntPtr(1)); int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4);
        IStore s; var iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); SHGetPropertyStoreForWindow(h, ref iid, out s);
        var k = new Key { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; var v = new Var { Type = 31, P = Marshal.StringToCoTaskMemUni(id) }; s.SetValue(ref k, ref v); s.Commit();
        if (small) f.WindowState = FormWindowState.Minimized;
        f.Show(); windows[name] = f; if (!small) Lift(f);
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
    // Подглядывание прячет все окна, кроме этих: иначе на записи был бы рабочий стол пользователя.
    static void Keep(Form f) { int on = 1; DwmSetWindowAttribute(f.Handle, 12 /* EXCLUDED_FROM_PEEK */, ref on, 4); }

    /// <summary>Готовит сцену. Потом запускают бар и запись, потом Play.</summary>
    public static void Prepare(string folder)
    {
        art = folder; arrow = new Bitmap(Path.Combine(art, "cursor.png"));
        // Две половины: одно окно на весь экран бар принял бы за игру и спрятался.
        var wall = (Bitmap)Image.FromFile(Path.Combine(art, "wall.png"));
        for (var i = 0; i < 2; i++) { var f = new Quiet(0x80 | 0x08000000) { Bounds = new Rectangle(i * 960, 0, 960, 1080), BackgroundImage = wall.Clone(new Rectangle(i * 960, 0, 960, 1080), wall.PixelFormat) }; Keep(f); f.Show(); Lift(f); }
        Open("photo", T("Горы.jpg"), "Microsoft.Paint_8wekyb3d8bbwe!App", 1090, 470); Open("code", "bar.jsx", "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App", 70, 560);
        Open("shop", T("Растения для дома"), "Chrome", 1000, 90); Open("site", T("Стекло, а не панель"), "Chrome", 420, 330);
        pointer = new Quiet(0x80000 | 0x20 | 0x80 | 0x08000000); pointer.Show(); Keep(pointer); timeBeginPeriod(1);
        Wait(300);
    }

    static readonly List<NotifyIcon> tray = new List<NotifyIcon>();
    static void Tray()
    {
        foreach (var c in new[] { Color.DodgerBlue, Color.MediumSeaGreen, Color.Tomato, Color.MediumOrchid })
        {
            var b = new Bitmap(32, 32); using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; using (var s = new SolidBrush(c)) g.FillEllipse(s, 2, 2, 28, 28); if (tray.Count % 2 == 0) g.FillEllipse(Brushes.White, 11, 11, 10, 10); else g.FillRectangle(Brushes.White, 9, 13, 14, 6); }
            var n = new NotifyIcon { Icon = Icon.FromHandle(b.GetHicon()), Text = new[] { T("Почта"), T("Облако"), T("Запись экрана"), T("Синхронизация") }[tray.Count], Visible = true };
            var w = (NativeWindow)typeof(NotifyIcon).GetField("window", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(n); SetPropW(w.Handle, "BarDemo", new IntPtr(1)); tray.Add(n);
        }
    }

    public static void Meet() { mouse = Pop("мышь"); core = Pop("ядро"); bar = Rect(mouse); Tray(); Wait(500); }

    public static void Play(string logFile)
    {
        clock.Start(); Cam(960, 540, 1);
        Say("Liquid Taskbar", T("стеклянный бар для Windows 11")); Wait(1900);
        // Островки: «Пуск», музыка, программы, нагрузка, Claude, сеть и часы. У каждого начало и конец.
        var e = Islands(); int last = e.Length; if (last != 12) Console.WriteLine("островков " + last / 2 + ", ждали 6");
        Cam(960, 1080, 1.75f); OnBar(e[0] + 26, 900); OnBar(e[last - 1] - 30, 1700); Wait(200); LeaveBar();

        Say(T("Живые превью окон"), T("наведи на программу")); Cam(900, 980, 1.6f);
        var chrome = e[4] + 7 + 23 + 46; OnBar(chrome, 900); Wait(1500);
        var w = Rect(Pop("окна")); Say(T("Подглядеть в окно"), T("остальные на секунду исчезают")); Cam(960, 700, 1.15f); OnPop("окна", (w.R - w.L) * 0.7f, (w.B - w.T) * 0.55f, 700); Wait(400); Only("shop"); Wait(1500); OnPop("окна", (w.R - w.L) * 0.3f, (w.B - w.T) * 0.55f, 600); Wait(150); Only("site"); Wait(1400); Only(null); LeaveBar(); Wait(300);
        Say(T("Правый клик"), T("у каждой программы свои действия")); Cam(900, 940, 1.7f); OnBar(chrome, 500, false, true); Wait(1700); Esc("меню"); LeaveBar();

        Say(T("Свой «Пуск» и поиск"), T("без рекламы и новостей")); Cam(960, 540, 1.5f);
        OnBar(e[0] + 26, 900, true); Wait(1500); LeaveBar(); Type("пуск", T("кальк"), 110); Wait(900);
        Clear("пуск"); Say(T("Не та раскладка? Поймёт"), T("rfkmrekznjh")); Type("пуск", T("rfkmrekznjh"), 65); Wait(1000);
        Clear("пуск"); Say(T("Знает сокращения"), T("ds, тг, вк")); Type("пуск", "ds", 160); Wait(1200);
        Clear("пуск"); Say(T("И считает")); Type("пуск", "1250*12%", 100); Wait(1200); Esc("пуск"); Drop("пуск");

        Say(T("Музыка из любого плеера"), T("Spotify, браузер и другие")); Cam((e[2] + e[3]) / 2f, 1080, 3f); OnBar(e[2] + 90, 900); Wait(5200);
        Say(T("Пауза прямо на баре")); OnBar(e[3] - 24, 500, true); Wait(1700); OnBar(e[3] - 24, 100, true); Wait(1700);
        Open("player", T("Плеер"), "DemoPlayer", 570, 250, true); Wait(1300);
        Say(T("Клик по песне открывает плеер")); Cam(900, 700, 1.25f); OnBar(e[2] + 60, 500, true); Wait(2000); windows["player"].Close(); LeaveBar(); Wait(1200);

        Say(T("Процессор и память")); Cam((e[6] + e[7]) / 2f, 1080, 3.2f); OnBar((e[6] + e[7]) / 2f, 700); Wait(2200);
        Say(T("Лимит Claude Code"), T("наведи - увидишь процент")); Cam((e[8] + e[9]) / 2f, 1080, 3.2f); OnBar((e[8] + e[9]) / 2f, 600); Wait(1700); Cam((e[8] + e[9]) / 2f, 1000, 2f); Tap(mouse); Wait(1900); Esc("меню"); LeaveBar();

        Say(T("Скорость сети"), T("наведи на Wi-Fi")); Cam(e[last - 2], 960, 2f); OnBar(e[last - 2] + 24, 700); Wait(3200);
        Say(T("Быстрые настройки"), T("сеть, звук, яркость каждого монитора")); Cam(e[last - 2] + 40, 850, 1.7f); Tap(mouse); Wait(1800); PostMessageW(mouse, 0x2A3, IntPtr.Zero, IntPtr.Zero);
        const string quick = "быстрые настройки";
        Say(T("Куда выводить звук")); OnPanel(quick, 156, 105, 600, true); Wait(1500); Esc("меню");
        Say(T("Трей под стрелкой")); OnPanel(quick, 28, 386, 600, true); Wait(1700); Esc("значки");
        Say(T("Кнопка «Работа»"), T("одним кликом открывает твой набор")); OnPanel(quick, 299, 324, 600); Wait(900); Tap(Pop(quick), true); Wait(2200); Esc("Работа"); Drop(quick); Wait(200);
        OnBar(e[last - 2] + 24, 500, true); Wait(700); PostMessageW(mouse, 0x2A3, IntPtr.Zero, IntPtr.Zero); Say(T("Сети Wi-Fi в том же стекле")); OnPanel(quick, 156, 40, 600, true); Wait(1900); Esc("Wi-Fi"); Drop(quick);

        Say(T("Громкость колесом"), T("прямо на значке")); Cam(e[last - 2] + 60, 1080, 3.2f); OnBar(e[last - 2] + 56, 600); Wait(300); Drop("скорость сети"); Scroll(-1, 5, 170); Wait(400); Scroll(1, 5, 170); Wait(700); LeaveBar();
        Say(T("И клавишами"), T("со своей плашкой")); Cam(960, 1000, 2f); foreach (var id in Volume) { Command(0x312, id); Wait(230); } Wait(900);

        Say(T("Погода и календарь")); Cam(e[last - 1] - 60, 860, 1.8f);
        OnBar(e[last - 1] - 105, 700, true); Wait(1800); Esc("погода"); OnBar(e[last - 1] - 32, 500, true); Wait(1700); Esc("календарь");
        Say(T("Часы под себя"), T("секунды, день недели, дата")); OnBar(e[last - 1] - 32, 200, false, true); Wait(1100); Pick(1); Cam(e[last - 1] - 60, 1080, 3f); Wait(2600); LeaveBar();

        Say(T("Всё перетаскивается"), T("и программы, и целые блоки")); Cam(960, 1080, 1.9f); e = Islands();
        Drag(e[4] + 30, e[4] + 30 + 46 * 3, 1000); Drag(e[2] + 60, (e[6] + e[7]) / 2f, 1300); e = Islands(); LeaveBar(); Wait(500);

        Say("Alt+Tab"); Cam(960, 540, 1.2f); Command(0x800B, 1); Wait(1000); Command(0x800B, 1); Wait(600); Command(0x800B, 1); Wait(700); Command(0x800B, 8); Wait(350);
        Say("Win+Tab"); Cam(960, 540, 1.05f); Command(0x312, 15); Wait(2000); Drop("все окна"); Wait(200);
        Say("Win+V", T("закреплённое всегда сверху")); Cam(960, 760, 1.6f); Command(0x312, 11); Wait(2300); Esc("Буфер обмена");

        Open("folder", T("Картинки"), "Microsoft.Windows.Explorer", 480, 200); Say(T("Пробел в проводнике"), T("показывает картинку крупно")); Cam(960, 540, 1.15f); Glide(700, 460, 800, IntPtr.Zero); Wait(700); Command(0x800B, 9); Wait(2000); Command(0x800B, 10); Wait(400); windows["folder"].Close(); Wait(300);

        Say(T("Высота, отступ, прозрачность"), T("окна подстраиваются сами")); Cam(820, 900, 1.6f); e = Islands();
        OnBar(e[0] + 26, 700, false, true); Wait(900); Pick(4); LeaveBar(); Press("вид", 0x27, 14, 60); Wait(700); Press("вид", 0x25, 14, 45); Press("вид", 0x28, 2, 150); Press("вид", 0x25, 12, 60); Wait(600); Press("вид", 0x27, 12, 45); Wait(300); Esc("вид");
        Say(T("Цветные значки")); Cam(960, 1080, 1.9f); Menu(6); Wait(1500); Menu(6);
        Say(T("Без стекла")); Menu(5); Wait(1500); Menu(5);
        Say(T("Светлая тема")); Menu(3); Wait(1000); e = Islands(); OnBar(e[last - 1] - 30, 1200); Wait(500); LeaveBar();
        Say("Liquid Taskbar", "github.com/dushesmmm"); Cam(960, 540, 1); Glide(1500, 800, 900, IntPtr.Zero); Wait(2200);
        File.WriteAllText(logFile, log.ToString()); foreach (var n in tray) n.Dispose();
    }

    // Пункт меню всего бара. После него бар собирается заново.
    static void Menu(int item) { var e = Islands(); OnBar(e[0] + 26, 450, false, true); Wait(500); Pick(item); LeaveBar(); Wait(500); }
    public static int[] Volume = { 2, 2, 2, 3, 3, 3 };
}
