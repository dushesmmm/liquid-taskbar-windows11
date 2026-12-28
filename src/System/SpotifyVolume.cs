using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using WindowsBar.Native;

namespace WindowsBar.Sys;

/// <summary>Чем крутит громкость панель песни.</summary>
interface ISongVolume : IDisposable
{
    /// <summary>Сколько делений у ползунка.</summary>
    int Top { get; }
    int Level { get; }
    void Set(int level);
}

/// <summary>Громкость внутри Spotify: его собственный ползунок в окне, найденный через UI Automation. Микшер не трогаем, в Spotify видно то же число.
/// Окно может быть свёрнуто, но страница в нём появляется, только когда его хоть раз показали. Шаг у Spotify 10%.</summary>
sealed partial class SpotifyVolume : ISongVolume
{
    const int Button = 50000, CheckBox = 50002, Slider = 50015, ControlType = 30003, IsEnabled = 30010, RangeValue = 10003, InvokePattern = 10000, Name = 30005, Descendants = 4;
    static readonly object gate = new(); // окно Spotify может зависнуть, поэтому говорим с ним из чужого потока и по одному
    static IUIAutomation? automation;
    static IRangeValue? range;
    static nint window;
    static volatile int level = -1, wanted = -1;
    static IUIAutomationElement? shuffle, repeat;
    static Task asking = Task.CompletedTask;

    /// <summary>Выключил ли Spotify эти кнопки у себя: так бывает у диджея и рекламы. Windows при этом уверяет, что они работают.</summary>
    public static volatile bool ShuffleOff, RepeatOff;

    /// <summary>Включено умное перемешивание. Windows о нём не знает и говорит просто «включено».</summary>
    public static volatile bool Smart;

    // Подпись у кнопки говорит, что будет дальше: «отключить Умное перемешивание» - значит, оно включено.
    [GeneratedRegex("отключить умн|(disable|turn off) smart|(关闭|停用|禁用|關閉).{0,3}(智能|智慧)", RegexOptions.IgnoreCase)] private static partial Regex SmartName();

    /// <summary>Нажать кнопку перемешивания в самом Spotify: там по кругу обычное, умное, выключено.</summary>
    /// <returns>false - кнопки не видно, остаётся просить Windows.</returns>
    public static bool Shuffle()
    {
        if (shuffle is not { } button) return false;
        Task.Run(() =>
        {
            try
            {
                lock (gate)
                {
                    if (button.GetCurrentPattern(InvokePattern, out var o) < 0 || o is not IInvoke press || press.Invoke() < 0) { Lose(); return; }
                    // Подпись меняется, когда ответит сервер Spotify.
                    foreach (var ms in new[] { 200, 300, 500 }) 
                    {
                        Thread.Sleep(ms);
                        // Свёрнутый Spotify отдаёт прошлую подпись, пока его не тронешь: ставим громкость, какая и была.
                        if (wanted < 0 && range != null && range.Value(out var same) >= 0) { range.SetValue(same); Thread.Sleep(60); }
                        Read(0);
                    }
                }
            }
            catch (Exception e) when (e is COMException or InvalidCastException) { Lose(); }
        });
        return true;
    }

    public int Top => 10;
    public int Level => wanted is >= 0 and var w ? w : Math.Max(0, level);

    /// <param name="spotify">Окно Spotify, 0 - на экране его нет, тогда берём прежнее.</param>
    /// <returns>null - ползунка не видно: Spotify закрыт или его окно ещё ни разу не открывали.</returns>
    public static SpotifyVolume? Of(nint spotify)
    {
        Ask(spotify).Wait(200);
        return level >= 0 ? new() : null;
    }

    /// <summary>Перечитать. Заодно Spotify узнаёт, что его спрашивают, и готовит ползунок к следующему разу.</summary>
    public static Task Ask(nint spotify = 0)
    {
        if (!asking.IsCompleted) return asking;
        return asking = Task.Run(() =>
        {
            try { lock (gate) Read(spotify); }
            catch (Exception e) when (e is COMException or InvalidCastException) { Lose(); } // окно закрыли посреди запроса
        });
    }

    static void Read(nint spotify)
    {
        if (spotify != 0 && spotify != window) (window, range) = (spotify, null);
        // Страницу Spotify мог пересоздать: прежний ползунок молчит, ищем заново.
        double v = 0;
        if (range == null || range.Value(out v) < 0)
        {
            range = window == 0 ? null : Find();
            if (range == null || range.Value(out v) < 0) { Lose(); return; }
        }
        level = (int)Math.Round(v * 10);
        (ShuffleOff, RepeatOff) = (Off(shuffle), Off(repeat));
        Smart = shuffle != null && shuffle.GetCurrentPropertyValue(Name, out var name) >= 0 && name is string says && SmartName().IsMatch(says);
    }

    static void Lose()
    {
        (range, shuffle, repeat, level) = (null, null, null, -1);
        ShuffleOff = RepeatOff = Smart = false;
    }

    static bool Off(IUIAutomationElement? e) => e != null && e.GetCurrentPropertyValue(IsEnabled, out var on) >= 0 && on is false;
    static int Kind(IUIAutomationElement? e) => e != null && e.GetCurrentPropertyValue(ControlType, out var k) >= 0 && k is int kind ? kind : 0;

    // Подпись у ползунка на языке Spotify, поэтому узнаём его по пределам: от 0 до 1 только громкость.
    static IRangeValue? Find()
    {
        automation ??= (IUIAutomation)new CUIAutomation();
        if (automation.ElementFromHandle(window, out var root) < 0 || root == null) return null;
        object? only = null;
        foreach (var kind in new[] { Slider, Button, CheckBox })
        {
            if (automation.CreatePropertyCondition(ControlType, kind, out var one) < 0 || one == null) return null;
            if (only == null) only = one;
            else if (automation.CreateOrCondition(only, one, out only) < 0 || only == null) return null;
        }
        if (root.FindAll(Descendants, only!, out var found) < 0 || found == null) return null;
        found.Length(out var n);
        for (var i = 0; i < n; i++)
            if (found.GetElement(i, out var e) >= 0 && e != null && Kind(e) == Slider && e.GetCurrentPattern(RangeValue, out var o) >= 0 && o is IRangeValue r
                && r.Minimum(out var min) >= 0 && r.Maximum(out var max) >= 0 && min == 0 && max == 1)
            {
                Buttons(found, i);
                return r;
            }
        return null;
    }

    // Внизу окна по порядку: перемешать, назад, играть, дальше, повтор (он флажок), место в песне и громкость. Порядок не сошёлся - верим Windows.
    static void Buttons(IUIAutomationElementArray all, int volume)
    {
        IUIAutomationElement? At(int i) => i >= 0 && all.GetElement(i, out var e) >= 0 ? e : null;
        (shuffle, repeat) = (null, null);
        for (var i = volume - 1; i >= Math.Max(4, volume - 14); i--)
        {
            if (Kind(At(i)) != CheckBox) continue;
            if (Kind(At(i + 1)) != Slider || !Enumerable.Range(i - 4, 4).All(k => Kind(At(k)) == Button)) return;
            (shuffle, repeat) = (At(i - 4), At(i));
            return;
        }
    }

    public void Set(int to)
    {
        // Ползунок тянут быстрее, чем Spotify отвечает: до него доходит последнее значение.
        if (Interlocked.Exchange(ref wanted, Math.Clamp(to, 0, Top)) >= 0) return;
        Task.Run(() =>
        {
            lock (gate)
                while (wanted is >= 0 and var v)
                {
                    try
                    {
                        if (range?.SetValue(v / 10.0) >= 0) level = v;
                        // Свёрнутый Spotify громкость меняет, но отвечает прежним числом, пока не тронешь его ещё раз.
                        Thread.Sleep(60);
                        if (wanted == v) range?.SetValue(v / 10.0);
                    }
                    catch (COMException) { }
                    Interlocked.CompareExchange(ref wanted, -1, v);
                }
        });
    }

    /// <summary>До версии 2.2 бар крутил Spotify микшером и мог оставить его прижатым. Один раз переносим это в сам Spotify, микшер возвращаем на полную.</summary>
    public void TakeOver()
    {
        if (Settings.Current.SpotifyMixerFreed || AppVolume.Of("Spotify.exe") is not { } mixer) return;
        using (mixer)
            if (mixer.Level is > 0 and < 100 and var was)
            {
                Set(Math.Max(1, Level * was / 100));
                mixer.Set(100);
            }
        Settings.Current.SpotifyMixerFreed = true;
        Settings.Current.Save();
    }

    public void Dispose() { }
}
