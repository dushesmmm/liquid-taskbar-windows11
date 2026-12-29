using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

// Окно выбора: что показывать, какие клавиши брать, где живёшь.
static class View
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref Margins m);
    [StructLayout(LayoutKind.Sequential)] struct Margins { public int L, R, T, B; }

    // Имена переключателей совпадают с именами настроек бара.
    static readonly string[] Plain = { "ShowMusic", "GlassIcons", "ShowLoad", "ShowTokens", "ShowWeather", "WinKey", "AltTab", "WinTab", "WinV", "VolumeKeys", "PicturePeek", "AllScreens" };

    sealed class Town { public string Name, Where; public double Latitude, Longitude; public override string ToString() { return Name + (Where.Length > 0 ? " - " + Where : ""); } }

    static Window window;
    // Что написано на окне: по этому списку оно переводится заново, когда меняют язык.
    static readonly Dictionary<FrameworkElement, Func<string>> labels = new Dictionary<FrameworkElement, Func<string>>();
    static bool languagePicked;
    static Town town;
    static bool done;
    static string asked;

    static T Get<T>(string name) where T : class { return window.FindName(name) as T; }
    static bool On(string name) { return Get<CheckBox>(name).IsChecked == true; }

    static void Write(string name, Func<string> text)
    {
        var e = Get<FrameworkElement>(name);
        labels[e] = text;
        Put(e, text());
    }

    static void Write(string name, string russian) { Write(name, () => Lang.T(russian)); }

    static void Put(FrameworkElement e, string text)
    {
        var block = e as TextBlock;
        if (block != null) block.Text = text; else ((ContentControl)e).Content = text;
    }

    static void Collect(DependencyObject from)
    {
        foreach (var e in LogicalTreeHelper.GetChildren(from).OfType<FrameworkElement>())
        {
            var block = e as TextBlock; var control = e as ContentControl;
            var russian = block != null ? block.Text : control != null ? control.Content as string : null;
            if (!string.IsNullOrEmpty(russian)) labels[e] = () => Lang.T(russian);
            Collect(e);
        }
    }

    static void Translate() { foreach (var l in labels) Put(l.Key, l.Value()); }

    static void AddLanguages()
    {
        foreach (var l in Lang.All)
        {
            var code = l.Key;
            var b = new RadioButton { Content = l.Value, IsChecked = code == Lang.Code };
            b.Checked += (_, __) => { Lang.Use(code); languagePicked = true; Translate(); };
            Get<StackPanel>("Languages").Children.Add(b);
        }
    }

    public static int Run()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("window.xaml")) using (var text = new StreamReader(s)) window = (Window)XamlReader.Parse(text.ReadToEnd());
        Collect(window);
        Translate();
        AddLanguages();
        window.SourceInitialized += (_, __) => Glass();
        Get<CheckBox>("ShowTokens").IsChecked = Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude"))
            || Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Claude"));
        FillOld();

        var weather = Get<CheckBox>("ShowWeather");
        RoutedEventHandler show = (_, __) => Get<StackPanel>("Town").Visibility = On("ShowWeather") ? Visibility.Visible : Visibility.Collapsed;
        weather.Checked += show; weather.Unchecked += show; show(null, null);
        var typed = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        typed.Tick += async (_, __) => { typed.Stop(); await FindTown(); };
        Get<TextBox>("TownName").TextChanged += (_, __) => { typed.Stop(); typed.Start(); };
        Get<ListBox>("TownList").SelectionChanged += (_, __) => PickTown(Get<ListBox>("TownList").SelectedItem as Town);
        Get<Button>("Go").Click += async (_, __) => await Install(false);
        Get<Button>("Try").Click += async (_, __) => await Install(true);
        if (Setup.Installed) Get<Button>("Try").Visibility = Visibility.Collapsed; // уже стоит, пробовать нечего
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
        new Application().Run(window);
        return done ? 0 : 2;
    }

    static void Glass()
    {
        var h = new WindowInteropHelper(window).Handle;
        HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = Color.FromArgb(0, 0, 0, 0);
        var all = new Margins { L = -1, R = -1, T = -1, B = -1 };
        DwmExtendFrameIntoClientArea(h, ref all);
        int dark = 1, acrylic = 3;
        DwmSetWindowAttribute(h, 20, ref dark, 4);
        // Старые сборки Windows 11 такого стекла не знают, там просто тёмное окно.
        if (DwmSetWindowAttribute(h, 38, ref acrylic, 4) != 0) window.Background = new SolidColorBrush(Color.FromRgb(27, 29, 39));
        else window.Background = new SolidColorBrush(Color.FromArgb(0x70, 27, 29, 39));
    }

    // Ставят поверх прежнего: показываем то, что уже выбрано.
    static void FillOld()
    {
        var old = Setup.ReadSettings();
        foreach (var name in Plain) if (old.ContainsKey(name) && old[name] is bool) Get<CheckBox>(name).IsChecked = (bool)old[name];
        if (old.ContainsKey("NativeTaskbar") && old["NativeTaskbar"] is bool) Get<CheckBox>("Replace").IsChecked = !(bool)old["NativeTaskbar"];
        object place, lat, lon;
        if (old.TryGetValue("WeatherLatitude", out lat) && lat != null && old.TryGetValue("WeatherLongitude", out lon) && lon != null)
        {
            old.TryGetValue("WeatherPlace", out place);
            town = new Town { Name = place as string ?? Lang.T("Прежнее место"), Where = "", Latitude = Convert.ToDouble(lat), Longitude = Convert.ToDouble(lon) };
            Get<TextBox>("TownName").Text = town.Name;
            Write("TownNote", "Стоит сейчас. Чтобы сменить, напиши другой город");
        }
        else Get<CheckBox>("ShowWeather").IsChecked = false;
        if (old.Count > 0) Write("Go", "Обновить");
    }

    static async Task FindTown()
    {
        var name = Get<TextBox>("TownName").Text.Trim();
        var list = Get<ListBox>("TownList");
        if (name.Length < 2 || name == asked) return;
        asked = name;
        Write("TownNote", "Ищу");
        try
        {
            List<Town> found;
            using (var web = new WebClient { Encoding = System.Text.Encoding.UTF8 })
                found = Parse(await web.DownloadStringTaskAsync("https://geocoding-api.open-meteo.com/v1/search?count=6&language=" + Lang.Code + "&format=json&name=" + Uri.EscapeDataString(name)));
            if (name != asked) return; // пока ждали, набрали другое
            list.ItemsSource = found;
            list.Visibility = found.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            Write("TownNote", found.Count > 0 ? "Выбери из списка" : "Такого города не нашлось");
            if (found.Count > 0) list.SelectedIndex = 0;
        }
        catch (WebException) { Write("TownNote", "Нет интернета. Город можно выбрать потом: правый клик по бару, «Погода»"); }
    }

    static List<Town> Parse(string json)
    {
        var root = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
        object results;
        if (!root.TryGetValue("results", out results)) return new List<Town>();
        return ((System.Collections.ArrayList)results).Cast<Dictionary<string, object>>().Select(p => new Town
        {
            Name = Text(p, "name"), Where = string.Join(", ", new[] { Text(p, "admin1"), Text(p, "country") }.Where(s => s.Length > 0).Distinct()),
            Latitude = Convert.ToDouble(p["latitude"]), Longitude = Convert.ToDouble(p["longitude"]),
        }).ToList();
    }

    static string Text(Dictionary<string, object> p, string key) { object v; return p.TryGetValue(key, out v) ? v as string ?? "" : ""; }

    static void PickTown(Town t)
    {
        if (t == null) return;
        town = t;
        Write("TownNote", () => Lang.T("Погода будет для:") + " " + t);
    }

    static async Task Install(bool trial)
    {
        var go = Get<Button>("Go");
        if (done) { window.Close(); return; }
        if (On("ShowWeather") && town == null) { Write("Note", "Для погоды нужен город: напиши его или выключи погоду."); return; }
        var chosen = Plain.ToDictionary(n => n, n => (object)On(n));
        chosen["NativeTaskbar"] = !On("Replace");
        if (town != null) { chosen["WeatherLatitude"] = town.Latitude; chosen["WeatherLongitude"] = town.Longitude; chosen["WeatherPlace"] = town.Name; }
        if (languagePicked) chosen["Language"] = Lang.Code; // иначе бар берёт язык Windows
        var auto = On("Auto");
        chosen["TrialEnds"] = null;
        if (trial) { Setup.AddTrial(chosen, auto); auto = false; }
        Get<Button>("Try").IsEnabled = false;
        go.IsEnabled = Get<Grid>("Choices").IsEnabled = Get<StackPanel>("Languages").IsEnabled = false;
        try
        {
            await Task.Run(() => Setup.Install(chosen, auto, s => window.Dispatcher.Invoke(() => Write("Note", () => s))));
            done = true;
            Setup.Launch();
            Write("Note", trial ? "Бар внизу экрана. Через 15 минут он спросит, остаться ему или удалиться." : "Готово, бар внизу экрана. Правый клик по нему - все настройки. Удалить можно в «Параметрах», «Установленные приложения».");
            Write("Go", "Закрыть");
        }
        catch (Exception e) { Write("Note", () => Lang.T("Не получилось:") + " " + e.Message); Get<Grid>("Choices").IsEnabled = Get<StackPanel>("Languages").IsEnabled = Get<Button>("Try").IsEnabled = true; }
        go.IsEnabled = true;
    }
}
