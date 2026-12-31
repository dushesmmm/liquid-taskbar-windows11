using WindowsBar.Bar;
using WindowsBar.Graphics;
using WindowsBar.Native;

namespace WindowsBar;

static class Program
{
    /// <summary>Обычный запуск. С --try бар стоит рядом с родной панелью и клавишу Win не берёт.</summary>
    public static bool CanReplace { get; private set; }

    /// <summary>Собирать значки трея. С --try - только по ключу --tray.</summary>
    public static bool ShowTray { get; private set; }

    // Для проверки: печатает, что нашлось бы на каждый запрос.
    static void Find(string[] queries)
    {
        using var output = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false));
        Settings.Load(); // язык
        var engine = new Search.Engine();
        engine.Refresh();
        foreach (var q in queries)
        {
            using var done = new ManualResetEventSlim();
            List<Search.FoundFile> files = [];
            engine.FindFiles("  ", _ => { });
            engine.Refresh(done.Set);
            done.Wait();
            var time = System.Diagnostics.Stopwatch.StartNew();
            var quick = engine.Quick(q);
            var first = time.ElapsedMilliseconds;
            if (q.Trim().Length > 1)
            {
                done.Reset();
                engine.FindFiles(q, f => { files = f; done.Set(); });
                done.Wait(5000);
            }
            output.WriteLine($"[{q}] {first} мс, с файлами {time.ElapsedMilliseconds} мс");
            foreach (var r in engine.Merge(quick, files)) output.WriteLine($"   {r.Score,3} {r.Kind,-6} {r.Title} | {r.Note}");
        }
    }

    static void Prepare(string[] args)
    {
        Settings.Load();
        Sys.News.Start();
        if (args.Contains("--all-screens")) Screen.Override = true;
        CanReplace = !args.Contains("--try");
        Taskbar.Replaced = CanReplace && !Settings.Current.NativeTaskbar;
        ShowTray = CanReplace || args.Contains("--tray");
        if (Array.IndexOf(args, "--theme") is >= 0 and var at && at + 1 < args.Length
            && Enum.TryParse<ThemeMode>(args[at + 1], true, out var mode)) Theme.Override = mode;
        Icons.Prepare(Settings.Current.Pins ?? [], Theme.Current, Screen.ForBar()[0].Scale * BarWindow.Zoom);
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--claude-status"))
        {
            // Зовёт Claude Code на каждый ответ. Ошибка здесь не должна мешать ему.
            try { Sys.ClaudeLimits.Receive(Console.OpenStandardInput()); }
            catch (Exception e) { Log.Error(e); }
            return 0;
        }
        if (args is ["--find", ..])
        {
            Find(args[1..]);
            return 0;
        }
        if (args.Contains("--claude-off"))
        {
            // Зовёт программа удаления: в настройках Claude Code не должна остаться ссылка на удалённый файл.
            Sys.ClaudeLimits.Forget();
            return 0;
        }
        if (args is ["--claude-limits", ..]) // что показало бы кольцо, для проверок. Файлы после ключа читает как записи приложения Claude
        {
            using var output = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false));
            var limits = new Sys.ClaudeLimits();
            limits.Refresh();
            output.WriteLine($"сейчас: {limits.Now}, приложение есть: {Sys.ClaudeApp.Installed}, Claude Code есть: {Sys.ClaudeLimits.HasCode}");
            foreach (var file in args[1..])
                if (Directory.Exists(file)) output.WriteLine($"папка вместо LocalAppData: {new Sys.ClaudeApp(file).Latest()?.ToString() ?? "записей нет"}");
                else try { output.WriteLine($"{Path.GetFileName(file)}: {Sys.ClaudeApp.Read(file)?.ToString() ?? "записей нет"}"); }
                catch (Exception e) { output.WriteLine($"{Path.GetFileName(file)}: {e.GetType().Name}"); }
            return 0;
        }
        if (args.Contains("--next")) // что программа видит в очереди Spotify и находит ли обложки, для проверок
        {
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true });
            var queue = Sys.SpotifyQueue.Read(99);
            Console.WriteLine($"Песен в очереди: {queue.Count}");
            foreach (var song in queue.Take(14))
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                string found;
                try { found = Sys.CoverSearch.Find(song.Title, song.Artist, "").GetAwaiter().GetResult() is { } file ? $"обложка {file.Length / 1024} КБ" : "обложки нет"; }
                catch (Exception e) { found = e.GetType().Name + ": " + e.Message; }
                Console.WriteLine($"{song.Artist} - {song.Title}: {found}, {clock.ElapsedMilliseconds} мс");
            }
            var list = Sys.SpotifyQueue.Playlist();
            Console.WriteLine($"Песен в открытом плейлисте: {list.Count}");
            foreach (var song in list) Console.WriteLine($"{song.Artist} - {song.Title}");
            return 0;
        }
        if (args.Contains("--wallpaper")) // живые обои, отдельным процессом
        {
            try { return Wallpaper.Wall.Run(); }
            catch (Exception e) { Log.Error(e); return 3; }
        }
        if (args.Contains("--wallpaper-quit"))
        {
            Wallpaper.WallLink.Quit();
            return 0;
        }
        if (args.Contains("--quit"))
        {
            var host = Win32.FindWindowW(Window.ClassName, BarHost.Title);
            if (host != 0) Win32.PostMessageW(host, BarHost.QuitMessage, 0, 0);
            return 0;
        }
        if (args is [("--guard" or "--guard-stay") and var mode0, var text] && int.TryParse(text, out var pid))
        {
            if (mode0 == "--guard") Guard.Launch(pid);
            else Guard.Stay(pid);
            return 0;
        }
        if (args.Contains("--restore"))
        {
            // Закрыть бар и вернуть панель, даже если он завис или его уже нет.
            for (var i = 0; i < 30 && Win32.FindWindowW(Window.ClassName, BarHost.Title) is not 0 and var host; i++)
            {
                if (i == 0) Win32.PostMessageW(host, BarHost.QuitMessage, 0, 0);
                Thread.Sleep(100);
            }
            Taskbar.Restore();
            Reserve.Forget();
            return 0;
        }
        Again.Wait(args);
        // Автозапусков два, задача и строка в Run: выключили в диспетчере задач - молчат оба.
        if (args.Contains("--autostart") && !Sys.Autostart.On) return 0;
        using var single = new Mutex(true, @"Local\WindowsBar", out var first);
        if (!first) return 1;
        // При входе в Windows проводник может ещё не встать.
        if (args.Contains("--autostart")) for (var i = 0; i < 6000 && !Taskbar.Ready; i++) Thread.Sleep(20);
        Gfx.WarmFonts();
        Sys.Network.Warm();
        var ready = Task.Run(() => Prepare(args)); // настройки и значки читаются, пока главный поток поднимает графику
        Peek.Reset();
        try
        {
            Gfx.Init(args.Contains("--plain-glass"));
            ready.GetAwaiter().GetResult();
            using var host = new BarHost();
            Wallpaper.WallLink.Sync();
            if (CanReplace) Task.Run(Sys.LogonTask.Sync);
            while (true)
            {
                if (Gfx.Lost && Again.Start(args)) return 4;
                if (host.Animating)
                {
                    // Сначала вся очередь, потом кадр: мышь не ждёт анимацию.
                    while (Win32.PeekMessageW(out var p, 0, 0, 0, 1 /* REMOVE */))
                    {
                        if (p.Message == 0x12 /* WM_QUIT */) return 0;
                        Win32.TranslateMessage(ref p);
                        Win32.DispatchMessageW(ref p);
                    }
                    host.Step();
                    Gfx.Commit();
                    Win32.DwmFlush();
                    continue;
                }
                if (Win32.GetMessageW(out var m, 0, 0, 0) <= 0) return 0;
                Win32.TranslateMessage(ref m);
                Win32.DispatchMessageW(ref m);
                Gfx.Commit();
            }
        }
        catch (Exception e)
        {
            Log.Error(e);
            return 3;
        }
        finally
        {
            Peek.Hide();
            if (Taskbar.Hidden) Taskbar.Restore();
            if (CanReplace) Wallpaper.WallLink.Quit(); // держат тот же exe, обновление его не заменит
        }
    }
}
