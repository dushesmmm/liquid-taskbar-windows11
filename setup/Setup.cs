using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Ставит и удаляет бар. Без прав администратора, всё лежит у текущего пользователя.
// Собран под .NET Framework 4.8: он есть в каждой Windows 11, поэтому установщик запускается сразу.
static class Setup
{
    public const string Product = "Liquid Taskbar", Author = "dushesmmm", Home = "https://github.com/dushesmmm/liquid-taskbar-windows11";
    // LIQUID_TEST - проверка: другие имена в реестре и своя папка, чтобы не задеть установленный бар.
    static readonly string Test = Environment.GetEnvironmentVariable("LIQUID_TEST");
    static readonly string Mark = Test == null ? "" : ".Test";
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Folder = Test ?? Path.Combine(Local, "Programs", "LiquidTaskbar");
    static readonly string Data = Environment.GetEnvironmentVariable("WINDOWSBAR_DATA") ?? Path.Combine(Local, "WindowsBar");
    static readonly string Exe = Path.Combine(Folder, "WindowsBar.exe"), SettingsFile = Path.Combine(Data, "settings.json");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Product + Mark + ".lnk");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    static readonly string RunName = "WindowsBar" + Mark, UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LiquidTaskbar" + Mark;

    static Stream Payload { get { return Assembly.GetExecutingAssembly().GetManifestResourceStream("app.zip"); } }
    public static bool IsUninstaller { get { using (var p = Payload) return p == null; } }
    public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

    [STAThread]
    static int Main(string[] args)
    {
        var silent = args.Contains("/silent");
        object saved;
        Lang.Start(ReadSettings().TryGetValue("Language", out saved) ? saved as string : null);
        try
        {
            if (Environment.OSVersion.Version.Build < 22000 && !silent)
                return Say(Lang.T("Нужна Windows 11: на десятке нет такого стекла."));
            if (IsUninstaller) return Uninstaller(args, silent);
            if (!silent) return View.Run();
            var chosen = new Dictionary<string, object>();
            var trial = args.Contains("/trial") && !Installed;
            if (trial) AddTrial(chosen, true);
            // Обновление просит сам бар: автозапуск остаётся как был, потом поднимаем его снова. Сорвалось - поднимаем прежний.
            var update = args.Contains("/update") && Installed;
            try { Install(chosen, update ? Autostarts : !trial, _ => { }); }
            finally { if (update && File.Exists(Exe)) Launch(); }
            return 0;
        }
        catch (Exception e)
        {
            if (silent) { Console.Error.WriteLine(e); return 1; }
            return Say(Lang.T("Не получилось:") + " " + e.Message);
        }
    }

    static int Say(string text)
    {
        System.Windows.MessageBox.Show(text, Product);
        return 1;
    }

    // ---- установка

    public static Dictionary<string, object> ReadSettings()
    {
        try { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(SettingsFile)) ?? new Dictionary<string, object>(); }
        catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException || e is UnauthorizedAccessException) { return new Dictionary<string, object>(); }
    }

    /// <summary>Меняет только выбранное, остальные настройки остаются прежними.</summary>
    public static void Install(Dictionary<string, object> chosen, bool autostart, Action<string> tell)
    {
        tell(Lang.T("Закрываю прежний бар"));
        Stop();
        tell(Lang.T("Распаковываю"));
        var fresh = Folder + ".new";
        if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
        using (var p = Payload) using (var zip = new ZipArchive(p)) zip.ExtractToDirectory(fresh);
        // Сначала рядом, потом на место: сбой посередине не оставит половину программы.
        var old = Folder + ".old";
        Remove(old);
        if (Directory.Exists(Folder)) { Check(Folder); Patiently(() => Directory.Move(Folder, old)); }
        try { Patiently(() => Directory.Move(fresh, Folder)); }
        catch { if (Directory.Exists(old) && !Directory.Exists(Folder)) Directory.Move(old, Folder); throw; }
        Remove(old);

        tell(Lang.T("Записываю настройки"));
        if (chosen.Count > 0)
        {
            var all = ReadSettings();
            foreach (var c in chosen) all[c.Key] = c.Value;
            Directory.CreateDirectory(Data);
            File.WriteAllText(SettingsFile, new JavaScriptSerializer().Serialize(all));
        }
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            if (autostart) run.SetValue(RunName, "\"" + Exe + "\" --autostart"); else run.DeleteValue(RunName, false);
        using (var a = Registry.CurrentUser.CreateSubKey(Approved)) a.DeleteValue(RunName, false);
        using (var u = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            var uninstall = Path.Combine(Folder, "Uninstall.exe");
            u.SetValue("DisplayName", Product);
            u.SetValue("DisplayVersion", Version);
            u.SetValue("Publisher", Author);
            u.SetValue("URLInfoAbout", Home);
            u.SetValue("DisplayIcon", Exe);
            u.SetValue("InstallLocation", Folder);
            u.SetValue("UninstallString", "\"" + uninstall + "\"");
            u.SetValue("QuietUninstallString", "\"" + uninstall + "\" /silent");
            u.SetValue("EstimatedSize", (int)(new DirectoryInfo(Folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
            u.SetValue("NoModify", 1, RegistryValueKind.DWord);
            u.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        MakeShortcut();
    }

    static bool Autostarts { get { using (var run = Registry.CurrentUser.OpenSubKey(RunKey)) return run != null && run.GetValue(RunName) != null; } }

    public const int TrialMinutes = 15;

    public static bool Installed { get { using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey)) return k != null; } }

    /// <summary>Проба: без автозапуска, через 15 минут бар сам спросит, остаться ему или удалиться.</summary>
    public static void AddTrial(Dictionary<string, object> chosen, bool autostart)
    {
        chosen["TrialEnds"] = DateTime.UtcNow.AddMinutes(TrialMinutes).ToString("o");
        chosen["TrialAutostart"] = autostart;
        chosen["TrialForget"] = !File.Exists(SettingsFile);
    }

    public static void Launch() { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false, WorkingDirectory = Folder }); }

    static void MakeShortcut()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(Shortcut);
        link.TargetPath = Exe;
        link.WorkingDirectory = Folder;
        link.Description = Product;
        link.Save();
    }

    // Бар могли поставить и в другую папку, поэтому просим его закрыться по имени процесса.
    static void Stop()
    {
        if (Test != null) return;
        var own = Process.GetCurrentProcess().Id;
        foreach (var p in Process.GetProcessesByName("WindowsBar"))
            using (p)
            {
                string path = null;
                try { path = p.MainModule.FileName; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
                if (path == null || p.Id == own) continue;
                Start(path, "--restore", 6000); // закрывает и возвращает родную панель
                try { if (!p.WaitForExit(3000)) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            }
        for (var i = 0; i < 30 && Process.GetProcessesByName("WindowsBarGuard").Length > 0; i++) Thread.Sleep(100);
    }

    static void Start(string exe, string args, int wait)
    {
        using (var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(wait);
    }

    // Удаляем только то, что похоже на нашу папку: вдруг путь указывает не туда.
    static void Remove(string folder)
    {
        if (!Directory.Exists(folder)) return;
        Check(folder);
        Patiently(() => Directory.Delete(folder, true));
    }

    static void Check(string folder)
    {
        if (Directory.EnumerateFileSystemEntries(folder).Any() && !File.Exists(Path.Combine(folder, "WindowsBar.dll")))
            throw new InvalidOperationException("в папке " + folder + " лежит что-то чужое");
    }

    static void Patiently(Action act)
    {
        for (var i = 0; ; i++)
            try { act(); return; }
            catch (Exception e) when (i < 20 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(200); } // файл ещё занят
    }

    // ---- удаление

    static int Uninstaller(string[] args, bool silent)
    {
        // Свой файл из папки не удалить, пока он запущен: дальше работает копия из временной папки.
        if (!args.Contains("/copy"))
        {
            var forget = args.Contains("/forget");
            if (!silent)
            {
                var a = System.Windows.MessageBox.Show(Lang.T("Удалить Liquid Taskbar?\n\nДа - удалить вместе с настройками.\nНет - удалить, настройки оставить."), Product, System.Windows.MessageBoxButton.YesNoCancel);
                if (a == System.Windows.MessageBoxResult.Cancel || a == System.Windows.MessageBoxResult.None) return 0;
                forget = a == System.Windows.MessageBoxResult.Yes;
            }
            var copy = Path.Combine(Path.GetTempPath(), "LiquidTaskbarUninstall.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, copy, true);
            var more = "/copy" + (silent ? " /silent" : "") + (forget ? " /forget" : "");
            using (var p = Process.Start(new ProcessStartInfo(copy, more) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })) if (silent) { }
            return 0;
        }
        Stop();
        if (File.Exists(Exe)) Start(Exe, "--claude-off", 4000);
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey)) run.DeleteValue(RunName, false);
        using (var a = Registry.CurrentUser.CreateSubKey(Approved)) a.DeleteValue(RunName, false);
        Start(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/delete /f /tn WindowsBar", 4000); // см. src/System/LogonTask.cs
        if (File.Exists(Shortcut)) File.Delete(Shortcut);
        Remove(Folder);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        if (args.Contains("/forget") && Directory.Exists(Data)) Directory.Delete(Data, true);
        if (!silent) System.Windows.MessageBox.Show(Lang.T("Готово, бар удалён. Родная панель на месте."), Product);
        return 0;
    }
}
